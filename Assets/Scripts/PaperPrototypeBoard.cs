using System.Collections.Generic;
using UnityEngine;

public sealed class PaperPrototypeBoard : MonoBehaviour
{
    private struct GrowthCandidate
    {
        public Vector2Int Cell;
        public int TargetDistance;
        public int SpawnDistance;
        public int Support;
        public int SpreadAxisValue;
    }

    private sealed class CellData
    {
        public PaperFaction Owner;
        public bool HasResource;
        public SpriteRenderer Renderer;
    }

    private const int InitialResourceCount = 48;
    private static readonly Vector2Int[] NeighborOffsets =
    {
        Vector2Int.up,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.left
    };

    private CellData[,] _cells;
    private Sprite _sprite;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public float CellSize { get; private set; }

    public void Initialize(int width, int height, float cellSize)
    {
        Width = width;
        Height = height;
        CellSize = cellSize;
        _cells = new CellData[Width, Height];
        _sprite = CreateSprite();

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
                renderer.size = Vector2.one * (CellSize * 0.95f);
                renderer.sortingOrder = 0;

                _cells[x, y] = new CellData
                {
                    Owner = PaperFaction.Neutral,
                    Renderer = renderer
                };
            }
        }

        SeedTerritory(PaperFaction.Player, new RectInt(2, 7, 5, 5));
        SeedTerritory(PaperFaction.Enemy, new RectInt(Width - 7, 7, 5, 5));
        SpawnRandomResources(InitialResourceCount);
        RefreshAll();
    }

    public bool Contains(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < Width && cell.y >= 0 && cell.y < Height;
    }

    public PaperFaction GetOwner(Vector2Int cell)
    {
        return Contains(cell) ? _cells[cell.x, cell.y].Owner : PaperFaction.Neutral;
    }

    public void SetOwner(Vector2Int cell, PaperFaction faction)
    {
        if (!Contains(cell))
        {
            return;
        }

        _cells[cell.x, cell.y].Owner = faction;
        if (faction != PaperFaction.Neutral)
        {
            _cells[cell.x, cell.y].HasResource = false;
        }

        RefreshCell(cell);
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
        return faction == PaperFaction.Player
            ? new Vector2Int(4, 9)
            : new Vector2Int(Width - 5, 9);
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

    public bool TryGetGrowthCellToward(PaperFaction faction, Vector2Int targetCell, int? lastSpreadAxisValue, out Vector2Int growthCell, out int selectedSpreadAxisValue)
    {
        growthCell = default;
        selectedSpreadAxisValue = 0;
        var candidates = new List<GrowthCandidate>();
        var bestTargetBias = int.MaxValue;
        var growthDirection = targetCell - GetSpawnCell(faction);
        var spreadUsesX = Mathf.Abs(growthDirection.x) < Mathf.Abs(growthDirection.y);

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var ownedCell = new Vector2Int(x, y);
                if (GetOwner(ownedCell) != faction)
                {
                    continue;
                }

                for (var i = 0; i < NeighborOffsets.Length; i++)
                {
                    var candidate = ownedCell + NeighborOffsets[i];
                    if (!Contains(candidate) || GetOwner(candidate) != PaperFaction.Neutral)
                    {
                        continue;
                    }

                    var spawnDistance = Mathf.Abs(candidate.x - GetSpawnCell(faction).x) + Mathf.Abs(candidate.y - GetSpawnCell(faction).y);
                    var targetDistance = Mathf.Abs(candidate.x - targetCell.x) + Mathf.Abs(candidate.y - targetCell.y);
                    var support = CountAdjacentOwnedCells(candidate, faction);
                    bestTargetBias = Mathf.Min(bestTargetBias, targetDistance);
                    candidates.Add(new GrowthCandidate
                    {
                        Cell = candidate,
                        TargetDistance = targetDistance,
                        SpawnDistance = spawnDistance,
                        Support = support,
                        SpreadAxisValue = spreadUsesX ? candidate.x : candidate.y
                    });
                }
            }
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        var bestSupport = int.MinValue;
        for (var i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].TargetDistance <= bestTargetBias + 1)
            {
                bestSupport = Mathf.Max(bestSupport, candidates[i].Support);
            }
        }

        var shortlisted = new List<GrowthCandidate>();

        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (candidate.TargetDistance > bestTargetBias + 1 || candidate.Support < bestSupport)
            {
                continue;
            }

            shortlisted.Add(candidate);
        }

        if (shortlisted.Count == 0)
        {
            return false;
        }

        shortlisted.Sort((a, b) =>
        {
            var axisCompare = a.SpreadAxisValue.CompareTo(b.SpreadAxisValue);
            if (axisCompare != 0)
            {
                return axisCompare;
            }

            return a.SpawnDistance.CompareTo(b.SpawnDistance);
        });

        var selectedIndex = 0;
        if (lastSpreadAxisValue.HasValue)
        {
            for (var i = 0; i < shortlisted.Count; i++)
            {
                if (shortlisted[i].SpreadAxisValue > lastSpreadAxisValue.Value)
                {
                    selectedIndex = i;
                    break;
                }
            }
        }

        growthCell = shortlisted[selectedIndex].Cell;
        selectedSpreadAxisValue = shortlisted[selectedIndex].SpreadAxisValue;
        return true;
    }

    public bool HasResource(Vector2Int cell)
    {
        return Contains(cell) && _cells[cell.x, cell.y].HasResource;
    }

    public bool TryCollectResource(Vector2Int cell)
    {
        if (!Contains(cell) || !_cells[cell.x, cell.y].HasResource)
        {
            return false;
        }

        _cells[cell.x, cell.y].HasResource = false;
        RefreshCell(cell);
        SpawnRandomResource();
        return true;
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

    public List<Vector2Int> CaptureEnclosedArea(PaperFaction faction, IReadOnlyCollection<Vector2Int> trailCells)
    {
        var blocked = new bool[Width, Height];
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
        for (var x = rect.xMin; x < rect.xMax; x++)
        {
            for (var y = rect.yMin; y < rect.yMax; y++)
            {
                SetOwner(new Vector2Int(x, y), faction);
            }
        }
    }

    private void SpawnRandomResources(int count)
    {
        for (var i = 0; i < count; i++)
        {
            SpawnRandomResource();
        }
    }

    private void SpawnRandomResource()
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var cell = new Vector2Int(Random.Range(0, Width), Random.Range(0, Height));
            if (_cells[cell.x, cell.y].Owner != PaperFaction.Neutral || _cells[cell.x, cell.y].HasResource)
            {
                continue;
            }

            _cells[cell.x, cell.y].HasResource = true;
            RefreshCell(cell);
            return;
        }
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
        _cells[cell.x, cell.y].Renderer.color = GetColor(_cells[cell.x, cell.y].Owner, _cells[cell.x, cell.y].HasResource);
    }

    private static Color GetColor(PaperFaction faction, bool hasResource)
    {
        if (hasResource && faction == PaperFaction.Neutral)
        {
            return new Color(0.45f, 0.95f, 0.35f, 1f);
        }

        switch (faction)
        {
            case PaperFaction.Player:
                return new Color(0.25f, 0.8f, 0.95f, 1f);
            case PaperFaction.Enemy:
                return new Color(0.98f, 0.45f, 0.2f, 1f);
            default:
                return new Color(0.12f, 0.14f, 0.17f, 1f);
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
}
