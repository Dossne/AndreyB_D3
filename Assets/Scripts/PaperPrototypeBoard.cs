using System.IO;
using System.Collections.Generic;
using UnityEngine;

public sealed class PaperPrototypeBoard : MonoBehaviour
{
    private const int LevelOne = 1;
    private const int LevelTwo = 2;
    private const int LevelThree = 3;
    private const int LevelFour = 4;
    private const int LevelFive = 5;

    public struct FrontierSegment
    {
        public Vector3 Start;
        public Vector3 End;
        public PaperFaction FirstFaction;
        public PaperFaction SecondFaction;
    }

    private sealed class CellData
    {
        public PaperFaction Owner;
        public bool IsBlocked;
        public bool HasResource;
        public bool HasAttackResource;
        public Transform RootTransform;
        public SpriteRenderer Renderer;
        public SpriteRenderer GrowthResourceBackgroundRenderer;
        public SpriteRenderer GrowthResourceRenderer;
        public SpriteRenderer AttackResourceRenderer;
        public Coroutine OwnershipAnimation;
    }

    private const int InitialResourceCount = 96;
    private const float ResourceRespawnInterval = 5f;
    private static readonly Vector2Int[] NeighborOffsets =
    {
        Vector2Int.up,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.left
    };

    private CellData[,] _cells;
    private Sprite _sprite;
    private Sprite _growthResourceSprite;
    private Sprite _circleSprite;
    private Sprite _baseSprite;
    private Sprite _spaceNebulaSprite;
    private Sprite _spaceStarsFarSprite;
    private Sprite _spaceStarsNearSprite;
    private readonly List<Vector2Int> _resourceGeneratorCells = new List<Vector2Int>();
    private readonly Dictionary<PaperFaction, Vector2Int> _spawnCells = new Dictionary<PaperFaction, Vector2Int>();
    private readonly HashSet<PaperFaction> _activeFactions = new HashSet<PaperFaction>();
    private float _resourceRespawnTimer;
    private bool _animateOwnershipChanges;
    private readonly List<SpriteRenderer> _resourceEffectPool = new List<SpriteRenderer>();
    private Transform _backgroundRoot;
    private SpriteRenderer _nebulaBackgroundRenderer;
    private SpriteRenderer _starsFarRenderer;
    private SpriteRenderer _starsNearRenderer;
    private readonly Dictionary<PaperFaction, SpriteRenderer> _baseRenderers = new Dictionary<PaperFaction, SpriteRenderer>();
    private float _starfieldTime;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public float CellSize { get; private set; }
    public int LevelIndex { get; private set; }

    public void Initialize(int width, int height, float cellSize, int levelIndex)
    {
        Width = width;
        Height = height;
        CellSize = cellSize;
        LevelIndex = levelIndex;
        _cells = new CellData[Width, Height];
        _sprite = CreateSprite();
        _growthResourceSprite = LoadGrowthResourceSprite();
        _circleSprite = CreateCircleSprite();
        _baseSprite = CreateBaseSprite();
        _spaceNebulaSprite = CreateSpaceNebulaSprite(512);
        _spaceStarsFarSprite = CreateStarfieldSprite(512, 110, new Color(0.52f, 0.86f, 1f, 1f), 0.55f, 2);
        _spaceStarsNearSprite = CreateStarfieldSprite(512, 75, new Color(1f, 0.56f, 0.92f, 1f), 1f, 4);
        _activeFactions.Clear();
        _spawnCells.Clear();

        CreateBackgroundVisuals();

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var cellObject = new GameObject("Cell_" + x + "_" + y);
                cellObject.transform.SetParent(transform, false);
                cellObject.transform.position = GetWorldPosition(new Vector2Int(x, y));

                var renderer = cellObject.AddComponent<SpriteRenderer>();
                renderer.sprite = _sprite;
                renderer.drawMode = SpriteDrawMode.Sliced;
                renderer.size = Vector2.one * (CellSize * 0.88f);
                renderer.sortingOrder = 0;

                var growthResourceBackgroundObject = new GameObject("Growth Resource Background");
                growthResourceBackgroundObject.transform.SetParent(cellObject.transform, false);
                growthResourceBackgroundObject.transform.localPosition = new Vector3(0f, 0f, -0.012f);

                var growthResourceBackgroundRenderer = growthResourceBackgroundObject.AddComponent<SpriteRenderer>();
                growthResourceBackgroundRenderer.sprite = _sprite;
                growthResourceBackgroundRenderer.drawMode = SpriteDrawMode.Sliced;
                growthResourceBackgroundRenderer.size = Vector2.one * (CellSize * 0.88f);
                growthResourceBackgroundRenderer.color = new Color(0f, 0f, 0f, 0f);
                growthResourceBackgroundRenderer.sortingOrder = 1;

                var growthResourceObject = new GameObject("Growth Resource");
                growthResourceObject.transform.SetParent(cellObject.transform, false);
                growthResourceObject.transform.localPosition = new Vector3(0f, 0f, -0.015f);

                var growthResourceRenderer = growthResourceObject.AddComponent<SpriteRenderer>();
                growthResourceRenderer.sprite = _growthResourceSprite;
                growthResourceRenderer.color = new Color(1f, 1f, 1f, 0f);
                growthResourceRenderer.sortingOrder = 2;
                growthResourceObject.transform.localScale = Vector3.one * (CellSize * 0.86f);

                var attackResourceObject = new GameObject("Attack Resource");
                attackResourceObject.transform.SetParent(cellObject.transform, false);
                attackResourceObject.transform.localPosition = new Vector3(0f, 0f, -0.02f);

                var attackResourceRenderer = attackResourceObject.AddComponent<SpriteRenderer>();
                attackResourceRenderer.sprite = _growthResourceSprite;
                attackResourceRenderer.color = new Color(1f, 0.18f, 0.65f, 0f);
                attackResourceRenderer.sortingOrder = 2;
                attackResourceObject.transform.localScale = Vector3.one * (CellSize * 0.82f);

                _cells[x, y] = new CellData
                {
                    Owner = PaperFaction.Neutral,
                    RootTransform = cellObject.transform,
                    Renderer = renderer,
                    GrowthResourceBackgroundRenderer = growthResourceBackgroundRenderer,
                    GrowthResourceRenderer = growthResourceRenderer,
                    AttackResourceRenderer = attackResourceRenderer
                };
            }
        }

        ConfigureLevel(levelIndex);
        CreateBaseMarkers();
        SpawnInitialResources();
        RefreshAll();
        _animateOwnershipChanges = true;
    }

    private void Update()
    {
        UpdateBackgroundAnimation();

        _resourceRespawnTimer += Time.deltaTime;
        if (_resourceRespawnTimer < ResourceRespawnInterval)
        {
            return;
        }

        _resourceRespawnTimer = 0f;
        RespawnResourcesRandomly();
    }

    private void CreateBackgroundVisuals()
    {
        _backgroundRoot = new GameObject("Space Background").transform;
        _backgroundRoot.SetParent(transform, false);

        _nebulaBackgroundRenderer = CreateBackgroundLayer("Nebula Layer", _spaceNebulaSprite, new Color(1f, 1f, 1f, 0.98f), -5, 1.42f);
        _starsFarRenderer = CreateBackgroundLayer("Stars Far", _spaceStarsFarSprite, new Color(1f, 1f, 1f, 0.8f), -4, 1.58f);
        _starsNearRenderer = CreateBackgroundLayer("Stars Near", _spaceStarsNearSprite, new Color(1f, 1f, 1f, 0.95f), -3, 1.7f);
    }

    private SpriteRenderer CreateBackgroundLayer(string layerName, Sprite sprite, Color color, int sortingOrder, float scaleMultiplier)
    {
        var layerObject = new GameObject(layerName);
        layerObject.transform.SetParent(_backgroundRoot, false);
        layerObject.transform.localPosition = new Vector3(0f, 0f, 0.9f);

        var renderer = layerObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;

        var boardWidth = Width * CellSize;
        var boardHeight = Height * CellSize;
        layerObject.transform.localScale = new Vector3(boardWidth * scaleMultiplier, boardHeight * scaleMultiplier, 1f);
        return renderer;
    }

    private void CreateBaseMarkers()
    {
        _baseRenderers.Clear();

        foreach (var entry in _spawnCells)
        {
            var spawnCell = entry.Value;
            var spawnRoot = _cells[spawnCell.x, spawnCell.y].RootTransform;
            var baseObject = new GameObject(entry.Key + " Base");
            baseObject.transform.SetParent(spawnRoot, false);
            baseObject.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            baseObject.transform.localScale = Vector3.one * (CellSize * 0.95f);

            var baseRenderer = baseObject.AddComponent<SpriteRenderer>();
            baseRenderer.sprite = _baseSprite;
            baseRenderer.color = GetBaseMarkerColor(entry.Key);
            baseRenderer.sortingOrder = 1;
            _baseRenderers[entry.Key] = baseRenderer;
        }
    }

    public void SetBaseMarkerVisible(PaperFaction faction, bool isVisible)
    {
        if (_baseRenderers.TryGetValue(faction, out var renderer) && renderer != null)
        {
            renderer.enabled = isVisible;
        }
    }

    private void UpdateBackgroundAnimation()
    {
        if (_backgroundRoot == null)
        {
            return;
        }

        _starfieldTime += Time.deltaTime;

        if (_nebulaBackgroundRenderer != null)
        {
            _nebulaBackgroundRenderer.transform.localPosition = new Vector3(
                Mathf.Sin(_starfieldTime * 0.12f) * 0.12f,
                Mathf.Cos(_starfieldTime * 0.1f) * 0.08f,
                0.9f);
            var nebulaPulse = 0.9f + Mathf.Sin(_starfieldTime * 0.35f) * 0.08f;
            _nebulaBackgroundRenderer.color = new Color(nebulaPulse, nebulaPulse, nebulaPulse, 0.98f);
        }

        if (_starsFarRenderer != null)
        {
            _starsFarRenderer.transform.localPosition = new Vector3(
                Mathf.Repeat(_starfieldTime * 0.1f, 1.2f) - 0.6f,
                Mathf.Sin(_starfieldTime * 0.18f) * 0.05f,
                0.92f);
        }

        if (_starsNearRenderer != null)
        {
            _starsNearRenderer.transform.localPosition = new Vector3(
                Mathf.Repeat(_starfieldTime * 0.22f, 1.8f) - 0.9f,
                Mathf.Cos(_starfieldTime * 0.24f) * 0.08f,
                0.94f);
        }
    }

    public bool Contains(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < Width && cell.y >= 0 && cell.y < Height;
    }

    public PaperFaction GetOwner(Vector2Int cell)
    {
        return Contains(cell) ? _cells[cell.x, cell.y].Owner : PaperFaction.Neutral;
    }

    public bool IsBlocked(Vector2Int cell)
    {
        return Contains(cell) && _cells[cell.x, cell.y].IsBlocked;
    }

    public void SetOwner(Vector2Int cell, PaperFaction faction)
    {
        if (!Contains(cell) || _cells[cell.x, cell.y].IsBlocked)
        {
            return;
        }

        var cellData = _cells[cell.x, cell.y];
        var previousOwner = cellData.Owner;

        cellData.Owner = faction;
        cellData.HasResource = false;
        cellData.HasAttackResource = false;

        RefreshCell(cell);

        if (_animateOwnershipChanges && previousOwner != faction)
        {
            PlayOwnershipAnimation(cell, faction);
        }
    }

    private void PlayOwnershipAnimation(Vector2Int cell, PaperFaction faction)
    {
        var cellData = _cells[cell.x, cell.y];
        if (cellData.OwnershipAnimation != null)
        {
            StopCoroutine(cellData.OwnershipAnimation);
        }

        cellData.OwnershipAnimation = StartCoroutine(AnimateOwnershipChange(cellData, GetColor(faction, false, false, false)));
    }

    private System.Collections.IEnumerator AnimateOwnershipChange(CellData cellData, Color targetColor)
    {
        var rootTransform = cellData.RootTransform;
        var renderer = cellData.Renderer;
        var startColor = Color.Lerp(targetColor, Color.white, 0.45f);
        const float duration = 0.2f;

        rootTransform.localScale = Vector3.one * 0.68f;
        renderer.color = startColor;

        var elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            var progress = Mathf.Clamp01(elapsed / duration);
            var eased = 1f - Mathf.Pow(1f - progress, 3f);
            var scale = Mathf.Lerp(0.68f, 1.08f, eased);

            if (progress > 0.72f)
            {
                var settleProgress = (progress - 0.72f) / 0.28f;
                scale = Mathf.Lerp(1.08f, 1f, settleProgress);
            }

            rootTransform.localScale = Vector3.one * scale;
            renderer.color = Color.Lerp(startColor, targetColor, progress);
            yield return null;
        }

        rootTransform.localScale = Vector3.one;
        renderer.color = targetColor;
        cellData.OwnershipAnimation = null;
    }

    public bool TryRemoveFrontierCell(PaperFaction losingFaction, PaperFaction winningFaction)
    {
        var losingSpawn = GetSpawnCell(losingFaction);
        var foundCell = false;
        var bestCell = Vector2Int.zero;
        var bestDistance = int.MinValue;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var cell = new Vector2Int(x, y);
                if (GetOwner(cell) != losingFaction || !HasAdjacentFaction(cell, winningFaction))
                {
                    continue;
                }

                var distance = Mathf.Abs(cell.x - losingSpawn.x) + Mathf.Abs(cell.y - losingSpawn.y);
                if (!foundCell || distance > bestDistance)
                {
                    foundCell = true;
                    bestDistance = distance;
                    bestCell = cell;
                }
            }
        }

        if (!foundCell)
        {
            return false;
        }

        SetOwner(bestCell, winningFaction);
        return true;
    }

    public void SetOwners(IEnumerable<Vector2Int> cells, PaperFaction faction)
    {
        foreach (var cell in cells)
        {
            SetOwner(cell, faction);
        }
    }

    public Vector3 GetWorldPosition(Vector2Int cell)
    {
        var offsetX = -((Width - 1) * CellSize * 0.5f);
        var offsetY = -((Height - 1) * CellSize * 0.5f);
        return new Vector3(offsetX + cell.x * CellSize, offsetY + cell.y * CellSize, 0f);
    }

    public Vector2Int GetCellFromWorld(Vector3 worldPosition)
    {
        var offsetX = -((Width - 1) * CellSize * 0.5f);
        var offsetY = -((Height - 1) * CellSize * 0.5f);
        var x = Mathf.RoundToInt((worldPosition.x - offsetX) / CellSize);
        var y = Mathf.RoundToInt((worldPosition.y - offsetY) / CellSize);
        return new Vector2Int(Mathf.Clamp(x, 0, Width - 1), Mathf.Clamp(y, 0, Height - 1));
    }

    public Vector3 ClampWorld(Vector3 worldPosition)
    {
        var min = GetWorldPosition(Vector2Int.zero);
        var max = GetWorldPosition(new Vector2Int(Width - 1, Height - 1));
        var half = CellSize * 0.5f;
        worldPosition.x = Mathf.Clamp(worldPosition.x, min.x - half, max.x + half);
        worldPosition.y = Mathf.Clamp(worldPosition.y, min.y - half, max.y + half);
        worldPosition.z = -0.1f;
        return worldPosition;
    }

    public Vector2Int GetSpawnCell(PaperFaction faction)
    {
        if (_spawnCells.TryGetValue(faction, out var spawnCell))
        {
            return spawnCell;
        }

        return new Vector2Int(Width / 2, Height / 2);
    }

    public bool IsFactionActive(PaperFaction faction)
    {
        return _activeFactions.Contains(faction);
    }

    public int CountOwnedCells(PaperFaction faction)
    {
        var count = 0;
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (_cells[x, y].Owner == faction)
                {
                    count++;
                }
            }
        }

        return count;
    }

    public int CountPlayableCells()
    {
        var count = 0;
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (!_cells[x, y].IsBlocked)
                {
                    count++;
                }
            }
        }

        return count;
    }

    public bool TryGetFactionWorldBounds(PaperFaction faction, out Bounds bounds)
    {
        var found = false;
        var min = Vector3.zero;
        var max = Vector3.zero;
        var halfCell = CellSize * 0.5f;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (_cells[x, y].Owner != faction)
                {
                    continue;
                }

                var center = GetWorldPosition(new Vector2Int(x, y));
                var cellMin = center - new Vector3(halfCell, halfCell, 0f);
                var cellMax = center + new Vector3(halfCell, halfCell, 0f);
                if (!found)
                {
                    min = cellMin;
                    max = cellMax;
                    found = true;
                    continue;
                }

                min = Vector3.Min(min, cellMin);
                max = Vector3.Max(max, cellMax);
            }
        }

        if (!found)
        {
            bounds = default;
            return false;
        }

        bounds = new Bounds((min + max) * 0.5f, max - min);
        return true;
    }

    public bool TryGetGrowthCellToward(PaperFaction faction, int? lastRowIndex, out Vector2Int growthCell, out int selectedRowIndex)
    {
        growthCell = default;
        selectedRowIndex = 0;
        var spawnCell = GetSpawnCell(faction);
        var startRow = lastRowIndex.HasValue ? (lastRowIndex.Value + 1) % Height : 0;
        var foundCandidate = false;
        var bestLayerDistance = int.MaxValue;
        var bestRowOffset = int.MaxValue;
        var bestResourceDistance = int.MaxValue;

        for (var rowOffset = 0; rowOffset < Height; rowOffset++)
        {
            var row = (startRow + rowOffset) % Height;
            if (!TryGetPriorityRowGrowthCell(faction, row, out var rowCandidate))
            {
                continue;
            }

            var layerDistance = Mathf.Abs(rowCandidate.x - spawnCell.x) + Mathf.Abs(rowCandidate.y - spawnCell.y);
            var resourceDistance = GetNearestResourceDistance(rowCandidate);

            if (!foundCandidate
                || layerDistance < bestLayerDistance
                || (layerDistance == bestLayerDistance && rowOffset < bestRowOffset)
                || (layerDistance == bestLayerDistance && rowOffset == bestRowOffset && resourceDistance < bestResourceDistance))
            {
                foundCandidate = true;
                growthCell = rowCandidate;
                selectedRowIndex = row;
                bestLayerDistance = layerDistance;
                bestRowOffset = rowOffset;
                bestResourceDistance = resourceDistance;
            }
        }

        return foundCandidate;
    }

    public bool HasResource(Vector2Int cell)
    {
        return Contains(cell) && _cells[cell.x, cell.y].HasResource;
    }

    public bool HasAttackResource(Vector2Int cell)
    {
        return Contains(cell) && _cells[cell.x, cell.y].HasAttackResource;
    }

    public bool TryCollectResource(Vector2Int cell)
    {
        if (!Contains(cell) || !_cells[cell.x, cell.y].HasResource)
        {
            return false;
        }

        PlayResourceDisappearEffect(cell, false);
        _cells[cell.x, cell.y].HasResource = false;
        RefreshCell(cell);
        return true;
    }

    public bool TryGetClosestResourceCell(Vector2Int origin, out Vector2Int resourceCell)
    {
        resourceCell = default;
        var foundResource = false;
        var bestDistance = int.MaxValue;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (!_cells[x, y].HasResource)
                {
                    continue;
                }

                var candidate = new Vector2Int(x, y);
                var distance = Mathf.Abs(origin.x - candidate.x) + Mathf.Abs(origin.y - candidate.y);
                if (foundResource && distance >= bestDistance)
                {
                    continue;
                }

                foundResource = true;
                bestDistance = distance;
                resourceCell = candidate;
            }
        }

        return foundResource;
    }

    public bool TryGetClosestTerritoryEdgeCell(PaperFaction faction, Vector2Int target, out Vector2Int edgeCell)
    {
        edgeCell = default;
        var foundCell = false;
        var bestDistance = int.MaxValue;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var cell = new Vector2Int(x, y);
                if (GetOwner(cell) != faction || !HasAdjacentOpenCell(cell, faction))
                {
                    continue;
                }

                var distance = Mathf.Abs(cell.x - target.x) + Mathf.Abs(cell.y - target.y);
                if (foundCell && distance >= bestDistance)
                {
                    continue;
                }

                foundCell = true;
                bestDistance = distance;
                edgeCell = cell;
            }
        }

        return foundCell;
    }

    public bool TryGetAdjacentOpenCellToward(Vector2Int originCell, PaperFaction faction, Vector2Int targetCell, out Vector2Int openCell)
    {
        openCell = default;
        var foundCell = false;
        var bestDistance = int.MaxValue;

        for (var i = 0; i < NeighborOffsets.Length; i++)
        {
            var candidate = originCell + NeighborOffsets[i];
            if (!Contains(candidate) || _cells[candidate.x, candidate.y].IsBlocked || GetOwner(candidate) == faction)
            {
                continue;
            }

            var distance = Mathf.Abs(candidate.x - targetCell.x) + Mathf.Abs(candidate.y - targetCell.y);
            if (foundCell && distance >= bestDistance)
            {
                continue;
            }

            foundCell = true;
            bestDistance = distance;
            openCell = candidate;
        }

        return foundCell;
    }

    public bool TryGetWeightedResourceCell(Vector2Int origin, Vector2Int pressureTarget, float pressureWeight, out Vector2Int resourceCell)
    {
        resourceCell = default;
        var foundResource = false;
        var bestScore = float.MaxValue;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (!_cells[x, y].HasResource)
                {
                    continue;
                }

                var candidate = new Vector2Int(x, y);
                var distanceFromOrigin = Mathf.Abs(origin.x - candidate.x) + Mathf.Abs(origin.y - candidate.y);
                var distanceFromPressure = Mathf.Abs(pressureTarget.x - candidate.x) + Mathf.Abs(pressureTarget.y - candidate.y);
                var score = distanceFromOrigin + distanceFromPressure * pressureWeight;
                if (foundResource && score >= bestScore)
                {
                    continue;
                }

                foundResource = true;
                bestScore = score;
                resourceCell = candidate;
            }
        }

        return foundResource;
    }

    public int CollectResources(IEnumerable<Vector2Int> cells)
    {
        var collectedCount = 0;
        foreach (var cell in cells)
        {
            if (TryCollectResource(cell))
            {
                collectedCount++;
            }
        }

        return collectedCount;
    }

    public int CollectNearbyAttackResources(Vector3 worldPosition, float radius, PaperFaction faction)
    {
        var collectedCount = 0;
        var sqrRadius = radius * radius;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var cell = _cells[x, y];
                if (!cell.HasAttackResource || cell.Owner != faction)
                {
                    continue;
                }

                var distance = (GetWorldPosition(new Vector2Int(x, y)) - worldPosition).sqrMagnitude;
                if (distance > sqrRadius)
                {
                    continue;
                }

                PlayResourceDisappearEffect(new Vector2Int(x, y), true);
                cell.HasAttackResource = false;
                collectedCount++;
                RefreshCell(new Vector2Int(x, y));
            }
        }

        return collectedCount;
    }

    public int CollectForeignAttackResources(IEnumerable<Vector2Int> cells, PaperFaction collectorFaction)
    {
        var collectedCount = 0;
        foreach (var cell in cells)
        {
            if (!Contains(cell))
            {
                continue;
            }

            var cellData = _cells[cell.x, cell.y];
            if (!cellData.HasAttackResource || cellData.Owner == collectorFaction || cellData.Owner == PaperFaction.Neutral)
            {
                continue;
            }

            PlayResourceDisappearEffect(cell, true);
            cellData.HasAttackResource = false;
            collectedCount++;
            RefreshCell(cell);
        }

        return collectedCount;
    }

    public List<FrontierSegment> GetFrontierSegments()
    {
        var segments = new List<FrontierSegment>();

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var cell = new Vector2Int(x, y);
                var owner = GetOwner(cell);
                if (owner == PaperFaction.Neutral)
                {
                    continue;
                }

                TryAddFrontierSegment(segments, cell, cell + Vector2Int.right, owner, true);
                TryAddFrontierSegment(segments, cell, cell + Vector2Int.up, owner, false);
            }
        }

        return segments;
    }

    public List<Vector2Int> CaptureEnclosedArea(PaperFaction faction, IReadOnlyCollection<Vector2Int> trailCells)
    {
        var blocked = new bool[Width, Height];
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                blocked[x, y] = _cells[x, y].IsBlocked;
            }
        }

        foreach (var trailCell in trailCells)
        {
            if (Contains(trailCell))
            {
                blocked[trailCell.x, trailCell.y] = true;
            }
        }

        var visited = new bool[Width, Height];
        var queue = new Queue<Vector2Int>();
        EnqueueOuterEdges(faction, blocked, visited, queue);

        var offsets = new[]
        {
            Vector2Int.up,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.left
        };

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            for (var i = 0; i < offsets.Length; i++)
            {
                var next = current + offsets[i];
                if (!Contains(next) || visited[next.x, next.y] || blocked[next.x, next.y] || GetOwner(next) == faction)
                {
                    continue;
                }

                visited[next.x, next.y] = true;
                queue.Enqueue(next);
            }
        }

        var captured = new List<Vector2Int>();
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (_cells[x, y].Owner == faction || blocked[x, y] || visited[x, y])
                {
                    continue;
                }

                captured.Add(new Vector2Int(x, y));
            }
        }

        return captured;
    }

    private void SeedTerritory(PaperFaction faction, RectInt rect)
    {
        _activeFactions.Add(faction);
        _spawnCells[faction] = new Vector2Int(rect.xMin + (rect.width / 2), rect.yMin + (rect.height / 2));

        for (var x = rect.xMin; x < rect.xMax; x++)
        {
            for (var y = rect.yMin; y < rect.yMax; y++)
            {
                SetOwner(new Vector2Int(x, y), faction);
            }
        }
    }

    private void SpawnInitialResources()
    {
        BuildRandomResourceGenerators();
        RespawnResourcesOnGenerators();
    }

    private void ConfigureLevel(int levelIndex)
    {
        switch (levelIndex)
        {
            case LevelTwo:
                SeedTerritory(PaperFaction.Player, new RectInt((Width / 2) - 2, (Height / 2) - 2, 5, 5));
                SeedTerritory(PaperFaction.Enemy, new RectInt(2, Height - 7, 5, 5));
                SeedTerritory(PaperFaction.EnemyTwo, new RectInt(Width - 7, 2, 5, 5));
                break;
            case LevelThree:
                SeedTerritory(PaperFaction.Player, new RectInt(2, 2, 5, 5));
                SeedTerritory(PaperFaction.Enemy, new RectInt(2, Height - 7, 5, 5));
                SeedTerritory(PaperFaction.EnemyTwo, new RectInt(Width - 7, Height - 7, 5, 5));
                SeedTerritory(PaperFaction.EnemyThree, new RectInt(Width - 7, 2, 5, 5));
                CreateCenterCrossBlock(11, 3);
                break;
            case LevelFour:
                SeedTerritory(PaperFaction.Player, new RectInt(2, 7, 5, 5));
                SeedTerritory(PaperFaction.Enemy, new RectInt(Width - 7, 11, 5, 5));
                SeedTerritory(PaperFaction.EnemyTwo, new RectInt(Width - 7, 3, 5, 5));
                SeedTerritory(PaperFaction.EnemyThree, new RectInt((Width / 2) - 2, Height - 7, 5, 5));
                CreateLevelFourWalls();
                break;
            case LevelFive:
                SeedTerritory(PaperFaction.Player, new RectInt((Width / 2) - 2, (Height / 2) - 2, 5, 5));
                SeedTerritory(PaperFaction.Enemy, new RectInt(1, Height - 6, 5, 5));
                SeedTerritory(PaperFaction.EnemyTwo, new RectInt(Width - 6, Height - 6, 5, 5));
                SeedTerritory(PaperFaction.EnemyThree, new RectInt(1, 1, 5, 5));
                SeedTerritory(PaperFaction.EnemyFour, new RectInt(Width - 6, 1, 5, 5));
                CreateLevelFiveWalls();
                break;
            case LevelOne:
            default:
                SeedTerritory(PaperFaction.Player, new RectInt(2, 7, 5, 5));
                SeedTerritory(PaperFaction.Enemy, new RectInt(Width - 7, 11, 5, 5));
                SeedTerritory(PaperFaction.EnemyTwo, new RectInt(Width - 7, 3, 5, 5));
                SeedTerritory(PaperFaction.EnemyThree, new RectInt((Width / 2) - 2, Height - 7, 5, 5));
                break;
        }
    }

    private void RespawnResourcesRandomly()
    {
        RespawnResourcesOnGenerators();
    }

    private void BuildRandomResourceGenerators()
    {
        _resourceGeneratorCells.Clear();
        var availableCells = new List<Vector2Int>();

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var cell = _cells[x, y];
                if (cell.Owner == PaperFaction.Neutral && !cell.IsBlocked)
                {
                    availableCells.Add(new Vector2Int(x, y));
                }
            }
        }

        var generatorCount = Mathf.Min(InitialResourceCount, availableCells.Count);
        for (var i = 0; i < generatorCount; i++)
        {
            var randomIndex = Random.Range(i, availableCells.Count);
            var generatorCell = availableCells[randomIndex];
            availableCells[randomIndex] = availableCells[i];
            availableCells[i] = generatorCell;
            _resourceGeneratorCells.Add(generatorCell);
        }
    }

    private void RespawnResourcesOnGenerators()
    {
        var frontierFactions = GetFrontierFactions();

        for (var i = 0; i < _resourceGeneratorCells.Count; i++)
        {
            var cell = _resourceGeneratorCells[i];
            var owner = _cells[cell.x, cell.y].Owner;
            if (_cells[cell.x, cell.y].IsBlocked)
            {
                continue;
            }

            var hasFrontier = owner != PaperFaction.Neutral && frontierFactions.Contains(owner);

            if (owner == PaperFaction.Neutral)
            {
                if (_cells[cell.x, cell.y].HasAttackResource)
                {
                    SetAttackResource(cell, false);
                }

                if (!_cells[cell.x, cell.y].HasResource)
                {
                    SetGrowthResource(cell, true);
                }

                continue;
            }

            if (_cells[cell.x, cell.y].HasResource)
            {
                SetGrowthResource(cell, false);
            }

            if (!hasFrontier)
            {
                if (_cells[cell.x, cell.y].HasAttackResource)
                {
                    SetAttackResource(cell, false);
                }

                continue;
            }

            if (!_cells[cell.x, cell.y].HasAttackResource)
            {
                SetAttackResource(cell, true);
            }
        }
    }

    private HashSet<PaperFaction> GetFrontierFactions()
    {
        var frontierFactions = new HashSet<PaperFaction>();
        var frontierSegments = GetFrontierSegments();
        for (var i = 0; i < frontierSegments.Count; i++)
        {
            frontierFactions.Add(frontierSegments[i].FirstFaction);
            frontierFactions.Add(frontierSegments[i].SecondFaction);
        }

        return frontierFactions;
    }

    private void SetGrowthResource(Vector2Int cell, bool hasResource)
    {
        if (!Contains(cell))
        {
            return;
        }

        if (_cells[cell.x, cell.y].IsBlocked)
        {
            _cells[cell.x, cell.y].HasResource = false;
            _cells[cell.x, cell.y].HasAttackResource = false;
            RefreshCell(cell);
            return;
        }

        _cells[cell.x, cell.y].HasResource = hasResource;
        if (hasResource)
        {
            _cells[cell.x, cell.y].HasAttackResource = false;
        }

        RefreshCell(cell);
    }

    private void SetAttackResource(Vector2Int cell, bool hasAttackResource)
    {
        if (!Contains(cell))
        {
            return;
        }

        if (_cells[cell.x, cell.y].IsBlocked)
        {
            _cells[cell.x, cell.y].HasAttackResource = false;
            _cells[cell.x, cell.y].HasResource = false;
            RefreshCell(cell);
            return;
        }

        _cells[cell.x, cell.y].HasAttackResource = hasAttackResource;
        if (hasAttackResource)
        {
            _cells[cell.x, cell.y].HasResource = false;
        }

        RefreshCell(cell);
    }

    private void EnqueueOuterEdges(PaperFaction faction, bool[,] blocked, bool[,] visited, Queue<Vector2Int> queue)
    {
        for (var x = 0; x < Width; x++)
        {
            TryEnqueue(new Vector2Int(x, 0), faction, blocked, visited, queue);
            TryEnqueue(new Vector2Int(x, Height - 1), faction, blocked, visited, queue);
        }

        for (var y = 0; y < Height; y++)
        {
            TryEnqueue(new Vector2Int(0, y), faction, blocked, visited, queue);
            TryEnqueue(new Vector2Int(Width - 1, y), faction, blocked, visited, queue);
        }
    }

    private void TryEnqueue(Vector2Int cell, PaperFaction faction, bool[,] blocked, bool[,] visited, Queue<Vector2Int> queue)
    {
        if (!Contains(cell) || visited[cell.x, cell.y] || blocked[cell.x, cell.y] || GetOwner(cell) == faction)
        {
            return;
        }

        visited[cell.x, cell.y] = true;
        queue.Enqueue(cell);
    }

    private void TryAddFrontierSegment(List<FrontierSegment> segments, Vector2Int cell, Vector2Int neighbor, PaperFaction owner, bool vertical)
    {
        if (!Contains(neighbor))
        {
            return;
        }

        var neighborOwner = GetOwner(neighbor);
        if (_cells[neighbor.x, neighbor.y].IsBlocked || neighborOwner == PaperFaction.Neutral || neighborOwner == owner)
        {
            return;
        }

        var cellCenter = GetWorldPosition(cell);
        var boundaryCenter = (cellCenter + GetWorldPosition(neighbor)) * 0.5f;
        var halfLength = CellSize * 0.46f;
        var offset = vertical ? Vector3.up * halfLength : Vector3.right * halfLength;

        segments.Add(new FrontierSegment
        {
            Start = boundaryCenter - offset,
            End = boundaryCenter + offset,
            FirstFaction = owner,
            SecondFaction = neighborOwner
        });
    }

    private bool TryGetPriorityRowGrowthCell(PaperFaction faction, int row, out Vector2Int growthCell)
    {
        growthCell = default;
        var foundCandidate = false;
        var bestResourceDistance = int.MaxValue;

        for (var x = 0; x < Width; x++)
        {
            var candidate = new Vector2Int(x, row);
            if (_cells[candidate.x, candidate.y].IsBlocked || GetOwner(candidate) != PaperFaction.Neutral)
            {
                continue;
            }

            var adjacentOwnedCount = CountAdjacentOwnedCells(candidate, faction);
            if (adjacentOwnedCount < 1)
            {
                continue;
            }

            if (adjacentOwnedCount >= 3)
            {
                growthCell = candidate;
                return true;
            }

            var resourceDistance = GetNearestResourceDistance(candidate);
            if (!foundCandidate || resourceDistance < bestResourceDistance)
            {
                foundCandidate = true;
                bestResourceDistance = resourceDistance;
                growthCell = candidate;
            }
        }

        return foundCandidate;
    }

    private int CountAdjacentOwnedCells(Vector2Int cell, PaperFaction faction)
    {
        var count = 0;
        for (var i = 0; i < NeighborOffsets.Length; i++)
        {
            var neighbor = cell + NeighborOffsets[i];
            if (Contains(neighbor) && GetOwner(neighbor) == faction)
            {
                count++;
            }
        }

        return count;
    }

    private bool HasAdjacentFaction(Vector2Int cell, PaperFaction faction)
    {
        for (var i = 0; i < NeighborOffsets.Length; i++)
        {
            var neighbor = cell + NeighborOffsets[i];
            if (Contains(neighbor) && GetOwner(neighbor) == faction)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasAdjacentOpenCell(Vector2Int cell, PaperFaction faction)
    {
        for (var i = 0; i < NeighborOffsets.Length; i++)
        {
            var neighbor = cell + NeighborOffsets[i];
            if (!Contains(neighbor) || _cells[neighbor.x, neighbor.y].IsBlocked)
            {
                continue;
            }

            if (GetOwner(neighbor) != faction)
            {
                return true;
            }
        }

        return false;
    }

    private int GetNearestResourceDistance(Vector2Int origin)
    {
        var bestDistance = int.MaxValue;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (!_cells[x, y].HasResource)
                {
                    continue;
                }

                var distance = Mathf.Abs(origin.x - x) + Mathf.Abs(origin.y - y);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                }
            }
        }

        return bestDistance == int.MaxValue ? 999 : bestDistance;
    }

    private void CreateCenterCrossBlock(int span, int thickness)
    {
        var centerX = Width / 2;
        var centerY = Height / 2;
        var halfSpan = span / 2;
        var halfThickness = thickness / 2;

        for (var x = centerX - halfThickness; x <= centerX + halfThickness; x++)
        {
            for (var y = centerY - halfSpan; y <= centerY + halfSpan; y++)
            {
                SetBlockedCell(new Vector2Int(x, y));
            }
        }

        for (var x = centerX - halfSpan; x <= centerX + halfSpan; x++)
        {
            for (var y = centerY - halfThickness; y <= centerY + halfThickness; y++)
            {
                SetBlockedCell(new Vector2Int(x, y));
            }
        }
    }

    private void CreateLevelFourWalls()
    {
        SetBlockedRect(new RectInt(8, 2, 2, 5));
        SetBlockedRect(new RectInt(8, 11, 2, 5));
        SetBlockedRect(new RectInt(18, 4, 2, 5));
        SetBlockedRect(new RectInt(18, 12, 2, 4));
    }

    private void CreateLevelFiveWalls()
    {
        SetBlockedRect(new RectInt((Width / 2) - 2, Height - 3, 4, 2));
        SetBlockedRect(new RectInt((Width / 2) - 2, 1, 4, 2));
        SetBlockedRect(new RectInt(1, (Height / 2) - 2, 2, 4));
        SetBlockedRect(new RectInt(Width - 3, (Height / 2) - 2, 2, 4));
    }

    private void SetBlockedRect(RectInt rect)
    {
        for (var x = rect.xMin; x < rect.xMax; x++)
        {
            for (var y = rect.yMin; y < rect.yMax; y++)
            {
                SetBlockedCell(new Vector2Int(x, y));
            }
        }
    }

    private void SetBlockedCell(Vector2Int cell)
    {
        if (!Contains(cell))
        {
            return;
        }

        _cells[cell.x, cell.y].IsBlocked = true;
        _cells[cell.x, cell.y].Owner = PaperFaction.Neutral;
        _cells[cell.x, cell.y].HasResource = false;
        _cells[cell.x, cell.y].HasAttackResource = false;
        RefreshCell(cell);
    }

    private void RefreshAll()
    {
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                RefreshCell(new Vector2Int(x, y));
            }
        }
    }

    private void RefreshCell(Vector2Int cell)
    {
        var cellData = _cells[cell.x, cell.y];
        var baseColor = GetColor(
            _cells[cell.x, cell.y].Owner,
            _cells[cell.x, cell.y].IsBlocked,
            _cells[cell.x, cell.y].HasResource,
            _cells[cell.x, cell.y].HasAttackResource);
        if (!cellData.IsBlocked && cellData.Owner == PaperFaction.Neutral && !cellData.HasResource && !cellData.HasAttackResource)
        {
            var band = ((cell.x + cell.y) & 1) == 0 ? 1.08f : 0.92f;
            baseColor = new Color(baseColor.r * band, baseColor.g * band, Mathf.Min(1f, baseColor.b * 1.08f), 1f);
        }

        cellData.Renderer.color = baseColor;

        if (cellData.GrowthResourceBackgroundRenderer != null)
        {
            cellData.GrowthResourceBackgroundRenderer.color = cellData.HasResource && !cellData.IsBlocked
                ? new Color(0f, 0f, 0f, 0.92f)
                : new Color(0f, 0f, 0f, 0f);
        }

        if (cellData.AttackResourceRenderer != null)
        {
            cellData.AttackResourceRenderer.color = cellData.HasAttackResource
                ? new Color(1f, 0.32f, 0.56f, 1f)
                : new Color(1f, 0.18f, 0.65f, 0f);
        }

        if (cellData.GrowthResourceRenderer != null)
        {
            cellData.GrowthResourceRenderer.color = cellData.HasResource && !cellData.IsBlocked
                ? new Color(0.92f, 1f, 0.95f, 1f)
                : new Color(1f, 1f, 1f, 0f);
        }
    }

    private void PlayResourceDisappearEffect(Vector2Int cell, bool isAttackResource)
    {
        var effectRenderer = GetPooledEffectRenderer();
        effectRenderer.gameObject.SetActive(true);
        effectRenderer.transform.position = GetWorldPosition(cell) + new Vector3(0f, 0f, -0.03f);
        effectRenderer.sprite = _growthResourceSprite;
        effectRenderer.drawMode = SpriteDrawMode.Simple;
        effectRenderer.size = Vector2.one;
        effectRenderer.transform.localScale = Vector3.one * (isAttackResource ? CellSize * 0.82f : CellSize * 0.86f);
        effectRenderer.color = isAttackResource
            ? new Color(1f, 0.32f, 0.56f, 1f)
            : new Color(0.92f, 1f, 0.95f, 1f);

        StartCoroutine(AnimateResourceDisappear(effectRenderer, isAttackResource));
    }

    private SpriteRenderer GetPooledEffectRenderer()
    {
        for (var i = 0; i < _resourceEffectPool.Count; i++)
        {
            if (!_resourceEffectPool[i].gameObject.activeSelf)
            {
                return _resourceEffectPool[i];
            }
        }

        var effectObject = new GameObject("Resource Effect");
        effectObject.transform.SetParent(transform, false);

        var effectRenderer = effectObject.AddComponent<SpriteRenderer>();
        effectRenderer.sortingOrder = 3;
        effectObject.SetActive(false);
        _resourceEffectPool.Add(effectRenderer);
        return effectRenderer;
    }

    private System.Collections.IEnumerator AnimateResourceDisappear(SpriteRenderer effectRenderer, bool isAttackResource)
    {
        var startColor = effectRenderer.color;
        var startScale = effectRenderer.transform.localScale;
        var targetScale = startScale * (isAttackResource ? 0.1f : 0.55f);
        const float duration = 0.16f;
        var elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            var progress = Mathf.Clamp01(elapsed / duration);
            var eased = 1f - Mathf.Pow(1f - progress, 2f);

            effectRenderer.transform.localScale = Vector3.Lerp(startScale, targetScale, eased);
            effectRenderer.color = Color.Lerp(startColor, new Color(startColor.r, startColor.g, startColor.b, 0f), progress);
            yield return null;
        }

        effectRenderer.gameObject.SetActive(false);
    }

    private static Color GetColor(PaperFaction faction, bool isBlocked, bool hasResource, bool hasAttackResource)
    {
        if (isBlocked)
        {
            return new Color(0.28f, 0.08f, 0.38f, 0.88f);
        }

        if (hasResource && faction == PaperFaction.Neutral)
        {
            return new Color(0.04f, 0.03f, 0.11f, 0.16f);
        }

        if (hasAttackResource && faction != PaperFaction.Neutral)
        {
            return GetColor(faction, isBlocked, false, false);
        }

        switch (faction)
        {
            case PaperFaction.Player:
                return new Color(1f, 1f, 1f, 0.34f);
            case PaperFaction.Enemy:
                return new Color(1f, 0.34f, 0.78f, 0.34f);
            case PaperFaction.EnemyTwo:
                return new Color(1f, 0.68f, 0.16f, 0.34f);
            case PaperFaction.EnemyThree:
                return new Color(0.7f, 0.45f, 1f, 0.34f);
            case PaperFaction.EnemyFour:
                return new Color(0.18f, 1f, 0.68f, 0.34f);
            default:
                return new Color(0.04f, 0.03f, 0.11f, 0.16f);
        }
    }

    private static Sprite CreateSprite()
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            1f,
            0u,
            SpriteMeshType.FullRect);
    }

    private Sprite LoadGrowthResourceSprite()
    {
        var assetPath = Path.Combine(Application.dataPath, "Art", "CrystalResource.png");
        if (!File.Exists(assetPath))
        {
            return _sprite;
        }

        var bytes = File.ReadAllBytes(assetPath);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!texture.LoadImage(bytes))
        {
            return _sprite;
        }

        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width,
            0u,
            SpriteMeshType.FullRect);
    }

    private static Sprite CreateCircleSprite()
    {
        const int size = 72;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var uv = new Vector2(
                    ((x / (float)(size - 1)) * 2f) - 1f,
                    ((y / (float)(size - 1)) * 2f) - 1f);

                var mainShard = DiamondMask(uv, new Vector2(0f, 0.08f), new Vector2(0.34f, 0.68f));
                var leftShard = DiamondMask(uv, new Vector2(-0.33f, -0.12f), new Vector2(0.2f, 0.28f));
                var rightShard = DiamondMask(uv, new Vector2(0.33f, -0.12f), new Vector2(0.2f, 0.28f));
                var shardMask = Mathf.Max(mainShard, Mathf.Max(leftShard, rightShard));

                var glowMain = DiamondMask(uv, new Vector2(0f, 0.08f), new Vector2(0.47f, 0.82f));
                var glowLeft = DiamondMask(uv, new Vector2(-0.33f, -0.12f), new Vector2(0.32f, 0.42f));
                var glowRight = DiamondMask(uv, new Vector2(0.33f, -0.12f), new Vector2(0.32f, 0.42f));
                var glowMask = Mathf.Max(glowMain, Mathf.Max(glowLeft, glowRight));

                var coreMain = DiamondMask(uv, new Vector2(0f, 0.15f), new Vector2(0.12f, 0.28f));
                var coreSide = Mathf.Max(
                    DiamondMask(uv, new Vector2(-0.22f, -0.08f), new Vector2(0.08f, 0.13f)),
                    DiamondMask(uv, new Vector2(0.22f, -0.08f), new Vector2(0.08f, 0.13f)));
                var coreMask = Mathf.Max(coreMain, coreSide);

                var alpha = 0f;
                if (glowMask > 0f)
                {
                    alpha = Mathf.Max(alpha, glowMask * 0.32f);
                }

                if (shardMask > 0f)
                {
                    alpha = Mathf.Max(alpha, 0.68f + shardMask * 0.32f);
                }

                if (coreMask > 0f)
                {
                    alpha = Mathf.Max(alpha, 0.92f + coreMask * 0.08f);
                }

                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
            }
        }

        texture.Apply();
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size,
            0u,
            SpriteMeshType.FullRect);
    }

    private static Sprite CreateBaseSprite()
    {
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var uv = new Vector2(
                    ((x / (float)(size - 1)) * 2f) - 1f,
                    ((y / (float)(size - 1)) * 2f) - 1f);

                var outerRing = RingMask(uv, 0.78f, 0.16f);
                var innerRing = RingMask(uv, 0.42f, 0.12f);
                var core = DiamondMask(uv, new Vector2(0f, 0f), new Vector2(0.18f, 0.26f));
                var leftWing = DiamondMask(uv, new Vector2(-0.36f, 0f), new Vector2(0.14f, 0.18f));
                var rightWing = DiamondMask(uv, new Vector2(0.36f, 0f), new Vector2(0.14f, 0.18f));
                var topNode = DiamondMask(uv, new Vector2(0f, 0.34f), new Vector2(0.1f, 0.14f));
                var bottomNode = DiamondMask(uv, new Vector2(0f, -0.34f), new Vector2(0.1f, 0.14f));

                var alpha = 0f;
                alpha = Mathf.Max(alpha, outerRing * 0.9f);
                alpha = Mathf.Max(alpha, innerRing * 0.75f);
                alpha = Mathf.Max(alpha, core * 1f);
                alpha = Mathf.Max(alpha, leftWing * 0.92f);
                alpha = Mathf.Max(alpha, rightWing * 0.92f);
                alpha = Mathf.Max(alpha, topNode * 0.88f);
                alpha = Mathf.Max(alpha, bottomNode * 0.88f);

                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
            }
        }

        texture.Apply();
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size,
            0u,
            SpriteMeshType.FullRect);
    }

    private static float DiamondMask(Vector2 uv, Vector2 center, Vector2 size)
    {
        var dx = Mathf.Abs((uv.x - center.x) / Mathf.Max(0.0001f, size.x));
        var dy = Mathf.Abs((uv.y - center.y) / Mathf.Max(0.0001f, size.y));
        return Mathf.Clamp01(1f - (dx + dy));
    }

    private static float RingMask(Vector2 uv, float radius, float thickness)
    {
        var distance = uv.magnitude;
        var delta = Mathf.Abs(distance - radius);
        return Mathf.Clamp01(1f - (delta / Mathf.Max(0.0001f, thickness)));
    }

    private static Color GetBaseMarkerColor(PaperFaction faction)
    {
        switch (faction)
        {
            case PaperFaction.Player:
                return new Color(1f, 1f, 1f, 1f);
            case PaperFaction.Enemy:
                return new Color(1f, 0.3f, 0.76f, 1f);
            case PaperFaction.EnemyTwo:
                return new Color(1f, 0.66f, 0.18f, 1f);
            case PaperFaction.EnemyThree:
                return new Color(0.78f, 0.42f, 1f, 1f);
            case PaperFaction.EnemyFour:
                return new Color(1f, 0.22f, 0.42f, 1f);
            default:
                return Color.white;
        }
    }


    private static Sprite CreateSpaceNebulaSprite(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = new Vector2(size * 0.5f, size * 0.5f);
        var clear = new Color(0f, 0f, 0f, 0f);
        var baseSpace = new Color(0.02f, 0.01f, 0.08f, 1f);

        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                var uv = new Vector2(x / (float)size, y / (float)size);
                var radial = Vector2.Distance(new Vector2(x, y), center) / (size * 0.6f);
                var nebulaA = Mathf.Clamp01(1f - radial);
                var noiseA = Mathf.PerlinNoise(uv.x * 3.8f + 0.2f, uv.y * 4.1f + 0.7f);
                var noiseB = Mathf.PerlinNoise(uv.x * 7.2f + 3.4f, uv.y * 6.5f + 1.6f);
                var cloud = Mathf.Clamp01(nebulaA * 0.55f + noiseA * 0.28f + noiseB * 0.17f);

                var magenta = new Color(0.78f, 0.18f, 0.8f, 1f) * (cloud * 0.45f);
                var cyan = new Color(0.08f, 0.8f, 1f, 1f) * (noiseA * nebulaA * 0.34f);
                var violet = new Color(0.34f, 0.18f, 0.8f, 1f) * (noiseB * 0.22f);
                var color = baseSpace + magenta + cyan + violet;
                color.a = 1f;
                texture.SetPixel(x, y, Color.Lerp(clear, color, Mathf.Clamp01(0.86f + cloud * 0.12f)));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0u, SpriteMeshType.FullRect);
    }

    private static Sprite CreateStarfieldSprite(int size, int starCount, Color starColor, float minAlpha, int maxRadius)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var clear = new Color(1f, 1f, 1f, 0f);

        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                texture.SetPixel(x, y, clear);
            }
        }

        var previousState = Random.state;
        Random.InitState(size + starCount + maxRadius * 97);
        for (var i = 0; i < starCount; i++)
        {
            var px = Random.Range(8, size - 8);
            var py = Random.Range(8, size - 8);
            var radius = Random.Range(1, maxRadius + 1);
            var alpha = Random.Range(minAlpha, 1f);

            for (var ox = -radius; ox <= radius; ox++)
            {
                for (var oy = -radius; oy <= radius; oy++)
                {
                    var tx = px + ox;
                    var ty = py + oy;
                    if (tx < 0 || ty < 0 || tx >= size || ty >= size)
                    {
                        continue;
                    }

                    var distance = Mathf.Sqrt((ox * ox) + (oy * oy));
                    if (distance > radius + 0.1f)
                    {
                        continue;
                    }

                    var falloff = 1f - Mathf.Clamp01(distance / Mathf.Max(1f, radius));
                    var color = starColor;
                    color.a = alpha * falloff;
                    var previous = texture.GetPixel(tx, ty);
                    texture.SetPixel(tx, ty, Color.Lerp(previous, color, color.a));
                }
            }
        }

        Random.state = previousState;
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0u, SpriteMeshType.FullRect);
    }
}
