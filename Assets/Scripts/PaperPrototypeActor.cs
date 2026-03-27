using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class PaperPrototypeActor : MonoBehaviour
{
    private const float MoveSpeed = 2f;
    private const float TurnSpeed = 540f;
    private const float TrailPointSpacing = 0.12f;
    private const float AttackMagnetRadius = 0.65f;
    private const float DeathExplosionDuration = 0.42f;
    private static readonly Color ExplosionFlashColor = new Color(1f, 0.95f, 0.78f, 1f);
    private static readonly Color ExplosionShardColor = new Color(1f, 0.56f, 0.18f, 1f);
    private static readonly Color NoseSliceColor = new Color(0.95f, 0.98f, 1f, 0.72f);

    private readonly List<Vector2Int> _trailCells = new List<Vector2Int>();
    private readonly HashSet<Vector2Int> _trailLookup = new HashSet<Vector2Int>();
    private readonly List<Vector3> _trailWorldPoints = new List<Vector3>();

    private PaperPrototypeBoard _board;
    private PaperPrototypeGameController _controller;
    private Vector2 _moveDirection;
    private Sprite _sprite;
    private Sprite _glowSprite;
    private Sprite _noseSliceSprite;
    private LineRenderer _trailRenderer;
    private LineRenderer _trailGlowRenderer;
    private SpriteRenderer _shipRenderer;
    private SpriteRenderer _engineGlowRenderer;
    private SpriteRenderer _noseSliceRenderer;
    private Color _shipColor;
    private float _attackResourceCharge;
    private bool _isRespawning;

    public PaperFaction Faction { get; private set; }
    public Vector2Int CurrentCell { get; private set; }
    public Vector2Int SpawnCell { get; private set; }
    public bool IsOutsideTerritory { get; private set; }
    public bool EnteredExistingTrailCell { get; private set; }
    public bool IsRespawning => _isRespawning;
    public IReadOnlyList<Vector2Int> TrailCells => _trailCells;
    public int TrailLength => _trailCells.Count;
    public int CollectedResources { get; private set; }
    public int StoredGrowthResources { get; private set; }
    public int AttackResources => Mathf.FloorToInt(_attackResourceCharge);
    public float AttackCharge => _attackResourceCharge;

    public void Initialize(PaperPrototypeGameController controller, PaperPrototypeBoard board, PaperFaction faction, Vector2Int spawnCell, Color color)
    {
        _controller = controller;
        _board = board;
        Faction = faction;
        SpawnCell = spawnCell;
        CurrentCell = spawnCell;
        _moveDirection = GetDefaultDirection(faction);
        _shipColor = color;
        _sprite = CreateShipSprite();
        _glowSprite = CreateCircleSprite();
        _noseSliceSprite = CreateConeSprite();

        _shipRenderer = gameObject.AddComponent<SpriteRenderer>();
        _shipRenderer.sprite = _sprite;
        _shipRenderer.color = color;
        _shipRenderer.sortingOrder = 20;
        transform.position = board.GetWorldPosition(spawnCell) + new Vector3(0f, 0f, -0.1f);
        transform.localScale = Vector3.one * (board.CellSize * 0.95f);

        CreateEngineGlow(color);
        CreateNoseSlice();

        CreateTrailRenderer(color);
        UpdateVisualRotation(true);
    }

    public void SetMoveDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        _moveDirection = direction.normalized;
    }

    public void Tick(float deltaTime)
    {
        if (_isRespawning)
        {
            return;
        }

        EnteredExistingTrailCell = false;
        UpdateVisualRotation();
        UpdateEngineGlow();
        UpdateNoseSlice();
        var nextWorldPosition = ResolveMovement(deltaTime);
        transform.position = _board.ClampWorld(nextWorldPosition);
        CollectAttackResources();
        UpdateTrailVisual();
        var nextCell = _board.GetCellFromWorld(transform.position);
        if (nextCell == CurrentCell)
        {
            return;
        }

        CurrentCell = nextCell;
        UpdateTrailState();
        _controller.ResolveCellEntry(this);
    }

    public void Respawn()
    {
        ClearTrail();
        CurrentCell = SpawnCell;
        transform.position = _board.GetWorldPosition(SpawnCell) + new Vector3(0f, 0f, -0.1f);
        _moveDirection = GetDefaultDirection(Faction);
        UpdateVisualRotation(true);
        IsOutsideTerritory = false;
        EnteredExistingTrailCell = false;
        if (_shipRenderer != null)
        {
            _shipRenderer.enabled = true;
        }

        if (_engineGlowRenderer != null)
        {
            _engineGlowRenderer.enabled = true;
        }

        if (_noseSliceRenderer != null)
        {
            _noseSliceRenderer.enabled = true;
        }
    }

    public void BeginRespawnWithExplosion()
    {
        if (_isRespawning)
        {
            return;
        }

        StartCoroutine(ExplodeAndRespawnCoroutine());
    }

    public bool HasTrailAt(Vector2Int cell)
    {
        return _trailLookup.Contains(cell);
    }

    public void ResolveClosedLoop()
    {
        var capturedCells = _board.CaptureEnclosedArea(Faction, _trailCells);
        var collected = _board.CollectResources(_trailCells);
        collected += _board.CollectResources(capturedCells);
        var collectedAttack = _board.CollectForeignAttackResources(_trailCells, Faction);
        collectedAttack += _board.CollectForeignAttackResources(capturedCells, Faction);
        if (collected > 0)
        {
            AddResources(collected);
        }

        if (collectedAttack > 0)
        {
            AddAttackResources(collectedAttack);
        }

        ClearTrail();
    }

    private void UpdateTrailState()
    {
        var onOwnedCell = _board.GetOwner(CurrentCell) == Faction;
        if (!onOwnedCell)
        {
            IsOutsideTerritory = true;
            EnteredExistingTrailCell = AddTrailCell(CurrentCell);
            return;
        }

        if (IsOutsideTerritory && _trailCells.Count > 0)
        {
            _controller.OnReturnedToTerritory(this);
        }

        IsOutsideTerritory = false;
    }

    private bool AddTrailCell(Vector2Int cell)
    {
        if (_trailLookup.Contains(cell))
        {
            return true;
        }

        _trailCells.Add(cell);
        _trailLookup.Add(cell);
        return false;
    }

    private void ClearTrail()
    {
        _trailLookup.Clear();
        _trailCells.Clear();
        _trailWorldPoints.Clear();

        if (_trailRenderer != null)
        {
            _trailRenderer.positionCount = 0;
            _trailRenderer.enabled = false;
        }

        if (_trailGlowRenderer != null)
        {
            _trailGlowRenderer.positionCount = 0;
            _trailGlowRenderer.enabled = false;
        }
    }

    private void UpdateVisualRotation(bool snap = false)
    {
        if (_moveDirection.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        var targetAngle = Mathf.Atan2(_moveDirection.y, _moveDirection.x) * Mathf.Rad2Deg;
        var currentAngle = transform.eulerAngles.z;
        var nextAngle = snap
            ? targetAngle
            : Mathf.MoveTowardsAngle(currentAngle, targetAngle, TurnSpeed * Time.deltaTime);

        transform.rotation = Quaternion.Euler(0f, 0f, nextAngle);
    }

    private void CreateTrailRenderer(Color color)
    {
        var glowTrailObject = new GameObject(Faction + "_TrailGlow");
        glowTrailObject.transform.SetParent(transform.parent, false);

        _trailGlowRenderer = glowTrailObject.AddComponent<LineRenderer>();
        _trailGlowRenderer.material = new Material(Shader.Find("Sprites/Default"));
        _trailGlowRenderer.textureMode = LineTextureMode.Stretch;
        _trailGlowRenderer.alignment = LineAlignment.TransformZ;
        _trailGlowRenderer.startWidth = _board.CellSize * 0.48f;
        _trailGlowRenderer.endWidth = _board.CellSize * 0.16f;
        _trailGlowRenderer.numCapVertices = 8;
        _trailGlowRenderer.numCornerVertices = 8;
        _trailGlowRenderer.sortingOrder = 10;
        _trailGlowRenderer.positionCount = 0;
        _trailGlowRenderer.enabled = false;
        _trailGlowRenderer.colorGradient = CreateTrailGradient(Color.Lerp(color, Color.white, 0.38f), 0.34f, 0f);

        var trailObject = new GameObject(Faction + "_Trail");
        trailObject.transform.SetParent(transform.parent, false);

        _trailRenderer = trailObject.AddComponent<LineRenderer>();
        _trailRenderer.material = new Material(Shader.Find("Sprites/Default"));
        _trailRenderer.textureMode = LineTextureMode.Stretch;
        _trailRenderer.alignment = LineAlignment.TransformZ;
        _trailRenderer.startWidth = _board.CellSize * 0.24f;
        _trailRenderer.endWidth = _board.CellSize * 0.06f;
        _trailRenderer.numCapVertices = 8;
        _trailRenderer.numCornerVertices = 8;
        _trailRenderer.sortingOrder = 12;
        _trailRenderer.positionCount = 0;
        _trailRenderer.enabled = false;
        _trailRenderer.colorGradient = CreateTrailGradient(Color.Lerp(color, Color.white, 0.12f), 1f, 0f);
    }

    private void UpdateTrailVisual()
    {
        if (!IsOutsideTerritory)
        {
            return;
        }

        var point = transform.position + new Vector3(0f, 0f, 0.02f);
        if (_trailWorldPoints.Count == 0)
        {
            _trailWorldPoints.Add(point);
            _trailWorldPoints.Add(point);
            ApplyTrailPositions();
            return;
        }

        var lastIndex = _trailWorldPoints.Count - 1;
        if (Vector3.Distance(_trailWorldPoints[lastIndex - (_trailWorldPoints.Count > 1 ? 1 : 0)], point) >= TrailPointSpacing)
        {
            _trailWorldPoints.Insert(lastIndex, point);
        }

        _trailWorldPoints[_trailWorldPoints.Count - 1] = point;
        ApplyTrailPositions();
    }

    private void ApplyTrailPositions()
    {
        if (_trailRenderer == null)
        {
            return;
        }

        _trailRenderer.enabled = _trailWorldPoints.Count > 1;
        _trailRenderer.positionCount = _trailWorldPoints.Count;
        for (var i = 0; i < _trailWorldPoints.Count; i++)
        {
            _trailRenderer.SetPosition(i, _trailWorldPoints[i]);
        }

        if (_trailGlowRenderer == null)
        {
            return;
        }

        _trailGlowRenderer.enabled = _trailWorldPoints.Count > 1;
        _trailGlowRenderer.positionCount = _trailWorldPoints.Count;
        for (var i = 0; i < _trailWorldPoints.Count; i++)
        {
            _trailGlowRenderer.SetPosition(i, _trailWorldPoints[i]);
        }
    }

    private static Vector2 GetDefaultDirection(PaperFaction faction)
    {
        return faction == PaperFaction.Player ? Vector2.right : Vector2.left;
    }

    private void CreateEngineGlow(Color color)
    {
        var glowObject = new GameObject(Faction + "_EngineGlow");
        glowObject.transform.SetParent(transform, false);
        glowObject.transform.localPosition = new Vector3(-0.48f, 0f, 0.02f);
        glowObject.transform.localScale = Vector3.one * 0.82f;

        _engineGlowRenderer = glowObject.AddComponent<SpriteRenderer>();
        _engineGlowRenderer.sprite = _glowSprite;
        _engineGlowRenderer.color = Color.Lerp(color, Color.white, 0.45f);
        _engineGlowRenderer.sortingOrder = 19;
    }

    private void UpdateEngineGlow()
    {
        if (_engineGlowRenderer == null)
        {
            return;
        }

        var pulse = 0.78f + Mathf.Sin(Time.time * 20f + SpawnCell.x + SpawnCell.y) * 0.12f;
        _engineGlowRenderer.transform.localScale = Vector3.one * pulse;
        _engineGlowRenderer.color = new Color(
            Mathf.Lerp(_shipColor.r, 1f, 0.35f),
            Mathf.Lerp(_shipColor.g, 1f, 0.35f),
            Mathf.Lerp(_shipColor.b, 1f, 0.35f),
            0.78f);
    }

    private void CreateNoseSlice()
    {
        var sliceObject = new GameObject(Faction + "_NoseSlice");
        sliceObject.transform.SetParent(transform, false);
        sliceObject.transform.localPosition = new Vector3(0.54f, 0f, 0.015f);
        sliceObject.transform.localScale = new Vector3(0.34f, 0.18f, 1f);

        _noseSliceRenderer = sliceObject.AddComponent<SpriteRenderer>();
        _noseSliceRenderer.sprite = _noseSliceSprite;
        _noseSliceRenderer.color = NoseSliceColor;
        _noseSliceRenderer.sortingOrder = 21;
    }

    private void UpdateNoseSlice()
    {
        if (_noseSliceRenderer == null)
        {
            return;
        }

        var pulse = 0.86f + Mathf.Sin(Time.time * 18f) * 0.14f;
        var stretch = 1.02f + Mathf.Sin(Time.time * 12f + 0.5f) * 0.18f;
        _noseSliceRenderer.transform.localScale = new Vector3(0.34f * stretch, 0.18f * pulse, 1f);
        _noseSliceRenderer.color = new Color(
            NoseSliceColor.r,
            NoseSliceColor.g,
            NoseSliceColor.b,
            0.62f + Mathf.Sin(Time.time * 14f) * 0.1f);
    }

    private IEnumerator ExplodeAndRespawnCoroutine()
    {
        _isRespawning = true;
        var explosionPosition = transform.position;
        ClearTrail();

        if (_shipRenderer != null)
        {
            _shipRenderer.enabled = false;
        }

        if (_engineGlowRenderer != null)
        {
            _engineGlowRenderer.enabled = false;
        }

        if (_noseSliceRenderer != null)
        {
            _noseSliceRenderer.enabled = false;
        }

        var explosionRoot = new GameObject(Faction + "_Explosion");
        explosionRoot.transform.SetParent(transform.parent, false);
        explosionRoot.transform.position = explosionPosition + new Vector3(0f, 0f, -0.04f);

        var flashRenderer = CreateExplosionPart(
            explosionRoot.transform,
            _glowSprite,
            ExplosionFlashColor,
            Vector3.zero,
            Vector3.one * (_board.CellSize * 0.3f),
            24);

        var shards = new List<SpriteRenderer>();
        var shardDirections = new List<Vector3>();
        var shardScales = new List<Vector3>();
        const int shardCount = 6;
        for (var i = 0; i < shardCount; i++)
        {
            var angle = (360f / shardCount) * i + 12f;
            var direction = Quaternion.Euler(0f, 0f, angle) * Vector3.right;
            shardDirections.Add(direction);
            var shardScale = Vector3.one * (_board.CellSize * (0.13f + (i % 2) * 0.035f));
            shardScales.Add(shardScale);
            shards.Add(CreateExplosionPart(
                explosionRoot.transform,
                _glowSprite,
                ExplosionShardColor,
                direction * (_board.CellSize * 0.08f),
                shardScale,
                23));
        }

        var elapsed = 0f;
        while (elapsed < DeathExplosionDuration)
        {
            elapsed += Time.deltaTime;
            var progress = Mathf.Clamp01(elapsed / DeathExplosionDuration);
            var flashAlpha = Mathf.Lerp(0.95f, 0f, progress);
            if (flashRenderer != null)
            {
                flashRenderer.transform.localScale = Vector3.one * Mathf.Lerp(_board.CellSize * 0.3f, _board.CellSize * 1.35f, progress);
                flashRenderer.color = new Color(1f, 1f, 1f, flashAlpha);
            }

            for (var i = 0; i < shards.Count; i++)
            {
                var shard = shards[i];
                if (shard == null)
                {
                    continue;
                }

                shard.transform.localPosition = Vector3.Lerp(
                    shardDirections[i] * (_board.CellSize * 0.08f),
                    shardDirections[i] * (_board.CellSize * 0.82f),
                    progress);
                shard.transform.localScale = Vector3.Lerp(shardScales[i], shardScales[i] * 0.35f, progress);
                shard.color = new Color(
                    ExplosionShardColor.r,
                    ExplosionShardColor.g,
                    ExplosionShardColor.b,
                    Mathf.Lerp(0.92f, 0f, progress));
            }

            yield return new WaitForEndOfFrame();
        }

        Destroy(explosionRoot);
        Respawn();
        _isRespawning = false;
    }

    private static SpriteRenderer CreateExplosionPart(Transform parent, Sprite sprite, Color color, Vector3 localPosition, Vector3 localScale, int sortingOrder)
    {
        var partObject = new GameObject("Explosion Part");
        partObject.transform.SetParent(parent, false);
        partObject.transform.localPosition = localPosition;
        partObject.transform.localScale = localScale;

        var renderer = partObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    private static Gradient CreateTrailGradient(Color baseColor, float startAlpha, float endAlpha)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.Lerp(baseColor, Color.white, 0.35f), 0.14f),
                new GradientColorKey(baseColor, 0.45f),
                new GradientColorKey(baseColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(startAlpha, 0f),
                new GradientAlphaKey(startAlpha * 0.9f, 0.18f),
                new GradientAlphaKey(startAlpha * 0.45f, 0.6f),
                new GradientAlphaKey(endAlpha, 1f)
            });
        return gradient;
    }

    private static Sprite CreateShipSprite()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var clear = new Color(1f, 1f, 1f, 0f);
        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                texture.SetPixel(x, y, clear);
            }
        }

        var white = Color.white;
        for (var x = 18; x <= 57; x++)
        {
            var progress = (x - 18f) / 39f;
            var width = Mathf.RoundToInt(Mathf.Lerp(2f, 14f, progress));
            if (x > 46)
            {
                width = Mathf.RoundToInt(Mathf.Lerp(14f, 2f, (x - 46f) / 11f));
            }

            for (var y = 24 - width; y <= 24 + width; y++)
            {
                texture.SetPixel(x, y + 8, white);
            }
        }

        for (var x = 6; x <= 24; x++)
        {
            var wingHeight = Mathf.Max(2, 10 - Mathf.Abs(x - 16));
            for (var y = 32 - wingHeight; y <= 32 + wingHeight; y++)
            {
                texture.SetPixel(x, y, white);
            }
        }

        for (var x = 10; x <= 24; x++)
        {
            var offset = Mathf.RoundToInt((x - 10) * 0.65f);
            texture.SetPixel(x, 16 + offset, clear);
            texture.SetPixel(x, 48 - offset, clear);
        }

        for (var x = 0; x <= 12; x++)
        {
            var finHeight = Mathf.Max(1, 6 - Mathf.Abs(x - 8));
            for (var y = 32 - finHeight; y <= 32 + finHeight; y++)
            {
                texture.SetPixel(x, y, white);
            }
        }

        for (var x = 12; x <= 26; x++)
        {
            texture.SetPixel(x, 27, clear);
            texture.SetPixel(x, 37, clear);
        }

        for (var x = 24; x <= 42; x++)
        {
            var canopyWidth = Mathf.Max(1, 4 - Mathf.Abs(x - 33) / 3);
            for (var y = 32 - canopyWidth; y <= 32 + canopyWidth; y++)
            {
                texture.SetPixel(x, y, clear);
            }
        }

        for (var x = 46; x <= 60; x++)
        {
            texture.SetPixel(x, 32, clear);
        }

        for (var x = 48; x <= 57; x++)
        {
            texture.SetPixel(x, 25, clear);
            texture.SetPixel(x, 39, clear);
        }

        for (var y = 28; y <= 36; y++)
        {
            texture.SetPixel(14, y, clear);
            texture.SetPixel(16, y, clear);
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

    private static Sprite CreateCircleSprite()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = (size - 1) * 0.5f;
        var radius = size * 0.44f;
        var clear = new Color(1f, 1f, 1f, 0f);
        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                var alpha = Mathf.Clamp01(1f - (distance / radius));
                texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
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

    private static Sprite CreateConeSprite()
    {
        const int width = 96;
        const int height = 48;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        var centerY = (height - 1) * 0.5f;
        var clear = new Color(1f, 1f, 1f, 0f);

        for (var x = 0; x < width; x++)
        {
            var t = x / (float)(width - 1);
            var halfWidth = Mathf.Lerp(height * 0.42f, height * 0.04f, t);
            for (var y = 0; y < height; y++)
            {
                var distanceFromCenter = Mathf.Abs(y - centerY);
                if (distanceFromCenter > halfWidth)
                {
                    texture.SetPixel(x, y, clear);
                    continue;
                }

                var verticalFade = 1f - Mathf.Clamp01(distanceFromCenter / Mathf.Max(1f, halfWidth));
                var horizontalFade = Mathf.Lerp(0.95f, 0.1f, t);
                var alpha = verticalFade * horizontalFade;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, width, height),
            new Vector2(0f, 0.5f),
            width,
            0u,
            SpriteMeshType.FullRect);
    }

    public void AddResource()
    {
        CollectedResources++;
        StoredGrowthResources++;
    }

    public void AddResources(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        CollectedResources += amount;
        StoredGrowthResources += amount;
    }

    public bool TrySpendGrowthCost(int cost)
    {
        if (StoredGrowthResources < cost)
        {
            return false;
        }

        StoredGrowthResources -= cost;
        return true;
    }

    public void RefundGrowthCost(int cost)
    {
        if (cost <= 0)
        {
            return;
        }

        StoredGrowthResources += cost;
    }

    public void AddAttackResources(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        _attackResourceCharge += amount;
    }

    public void DrainAttackResources(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        _attackResourceCharge = Mathf.Max(0f, _attackResourceCharge - amount);
    }

    private void CollectAttackResources()
    {
        var collected = _board.CollectNearbyAttackResources(transform.position, _board.CellSize * AttackMagnetRadius, Faction);
        if (collected <= 0)
        {
            return;
        }

        AddAttackResources(collected);
    }

    private Vector3 ResolveMovement(float deltaTime)
    {
        var origin = transform.position;
        var step = _moveDirection * (MoveSpeed * deltaTime);
        var target = _board.ClampWorld(origin + (Vector3)step);
        if (!_board.IsBlocked(_board.GetCellFromWorld(target)))
        {
            return target;
        }

        var horizontalTarget = _board.ClampWorld(origin + new Vector3(step.x, 0f, 0f));
        if (!_board.IsBlocked(_board.GetCellFromWorld(horizontalTarget)))
        {
            return horizontalTarget;
        }

        var verticalTarget = _board.ClampWorld(origin + new Vector3(0f, step.y, 0f));
        if (!_board.IsBlocked(_board.GetCellFromWorld(verticalTarget)))
        {
            return verticalTarget;
        }

        return origin;
    }
}
