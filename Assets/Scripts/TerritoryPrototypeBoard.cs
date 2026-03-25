using System.Collections.Generic;
using UnityEngine;

public sealed class TerritoryPrototypeBoard : MonoBehaviour
{
    private static readonly Vector2Int[] NeighborOffsets =
    {
        Vector2Int.up,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.left
    };

    private sealed class CellData
    {
        public Vector2Int Coordinates;
        public TerritoryFaction Owner;
        public TerritoryResourceType ResourceType;
        public SpriteRenderer Renderer;
    }

    private readonly List<Vector2Int> _availableCells = new List<Vector2Int>();
    private CellData[,] _cells;
    private Sprite _cellSprite;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public float CellSize { get; private set; }

    public void Initialize(int width, int height, float cellSize)
    {
        Width = Mathf.Max(8, width);
        Height = Mathf.Max(8, height);
        CellSize = Mathf.Max(0.25f, cellSize);

        _cells = new CellData[Width, Height];
        _cellSprite = CreateCellSprite();

        CreateCells();
        SeedStartingTerritories();
        SpawnResources(48, 18, 10);
        RefreshAllCells();
    }

    public bool Contains(Vector2Int coordinates)
    {
        return coordinates.x >= 0 && coordinates.x < Width && coordinates.y >= 0 && coordinates.y < Height;
    }

    public Vector3 GetWorldPosition(Vector2Int coordinates)
    {
        var originX = -((Width - 1) * CellSize * 0.5f);
        var originY = -((Height - 1) * CellSize * 0.5f);
        return new Vector3(originX + (coordinates.x * CellSize), originY + (coordinates.y * CellSize), 0f);
    }

    public Vector2Int GetCellFromWorldPosition(Vector3 worldPosition)
    {
        var originX = -((Width - 1) * CellSize * 0.5f);
        var originY = -((Height - 1) * CellSize * 0.5f);
        var x = Mathf.RoundToInt((worldPosition.x - originX) / CellSize);
        var y = Mathf.RoundToInt((worldPosition.y - originY) / CellSize);
        return new Vector2Int(Mathf.Clamp(x, 0, Width - 1), Mathf.Clamp(y, 0, Height - 1));
    }

    public Vector3 ClampWorldPosition(Vector3 worldPosition)
    {
        var halfWidth = CellSize * 0.5f;
        var halfHeight = CellSize * 0.5f;
        var min = GetWorldPosition(Vector2Int.zero);
        var max = GetWorldPosition(new Vector2Int(Width - 1, Height - 1));

        worldPosition.x = Mathf.Clamp(worldPosition.x, min.x - halfWidth, max.x + halfWidth);
        worldPosition.y = Mathf.Clamp(worldPosition.y, min.y - halfHeight, max.y + halfHeight);
        worldPosition.z = -0.1f;
        return worldPosition;
    }

    public void SetOwner(Vector2Int coordinates, TerritoryFaction owner)
    {
        if (!Contains(coordinates))
        {
            return;
        }

        _cells[coordinates.x, coordinates.y].Owner = owner;
        RefreshCell(coordinates);
    }

    public TerritoryFaction GetOwner(Vector2Int coordinates)
    {
        if (!Contains(coordinates))
        {
            return TerritoryFaction.Neutral;
        }

        return _cells[coordinates.x, coordinates.y].Owner;
    }

    public void SetResource(Vector2Int coordinates, TerritoryResourceType resourceType)
    {
        if (!Contains(coordinates))
        {
            return;
        }

        _cells[coordinates.x, coordinates.y].ResourceType = resourceType;
        RefreshCell(coordinates);
    }

    public TerritoryResourceType GetResource(Vector2Int coordinates)
    {
        if (!Contains(coordinates))
        {
            return TerritoryResourceType.None;
        }

        return _cells[coordinates.x, coordinates.y].ResourceType;
    }

    public TerritoryResourceType ConsumeResource(Vector2Int coordinates)
    {
        if (!Contains(coordinates))
        {
            return TerritoryResourceType.None;
        }

        var cell = _cells[coordinates.x, coordinates.y];
        var resourceType = cell.ResourceType;
        cell.ResourceType = TerritoryResourceType.None;
        RefreshCell(coordinates);
        return resourceType;
    }

    public Vector2Int GetSpawnCell(TerritoryFaction faction)
    {
        if (faction == TerritoryFaction.Player)
        {
            return new Vector2Int(2, Height / 2);
        }

        if (faction == TerritoryFaction.Enemy)
        {
            return new Vector2Int(Width - 3, Height / 2);
        }

        return new Vector2Int(Width / 2, Height / 2);
    }

    public bool TryGetGrowthCell(TerritoryFaction owner, TerritoryGrowthDirection growthDirection, out Vector2Int selectedCell)
    {
        selectedCell = default;
        var hasCandidate = false;
        var bestDirectionalValue = int.MinValue;
        var bestResourceDistance = int.MaxValue;
        var bestSpawnDistance = int.MaxValue;
        var directionVector = ToVector(growthDirection);
        var spawnCell = GetSpawnCell(owner);

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var coordinates = new Vector2Int(x, y);
                if (GetOwner(coordinates) != owner)
                {
                    continue;
                }

                for (var i = 0; i < NeighborOffsets.Length; i++)
                {
                    var candidate = coordinates + NeighborOffsets[i];
                    if (!Contains(candidate) || GetOwner(candidate) != TerritoryFaction.Neutral)
                    {
                        continue;
                    }

                    var fromSpawn = candidate - spawnCell;
                    var directionalValue = (fromSpawn.x * directionVector.x) + (fromSpawn.y * directionVector.y);
                    var resourceDistance = GetNearestResourceDistance(candidate);
                    var spawnDistance = Mathf.Abs(fromSpawn.x) + Mathf.Abs(fromSpawn.y);

                    if (!hasCandidate
                        || directionalValue > bestDirectionalValue
                        || (directionalValue == bestDirectionalValue && resourceDistance < bestResourceDistance)
                        || (directionalValue == bestDirectionalValue && resourceDistance == bestResourceDistance && spawnDistance < bestSpawnDistance))
                    {
                        hasCandidate = true;
                        selectedCell = candidate;
                        bestDirectionalValue = directionalValue;
                        bestResourceDistance = resourceDistance;
                        bestSpawnDistance = spawnDistance;
                    }
                }
            }
        }

        return hasCandidate;
    }

    public bool TryFindFrontier(out Vector2Int playerCell, out Vector2Int enemyCell)
    {
        playerCell = default;
        enemyCell = default;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var coordinates = new Vector2Int(x, y);
                if (GetOwner(coordinates) != TerritoryFaction.Player)
                {
                    continue;
                }

                for (var i = 0; i < NeighborOffsets.Length; i++)
                {
                    var neighbor = coordinates + NeighborOffsets[i];
                    if (Contains(neighbor) && GetOwner(neighbor) == TerritoryFaction.Enemy)
                    {
                        playerCell = coordinates;
                        enemyCell = neighbor;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    public static Vector2Int ToVector(TerritoryGrowthDirection direction)
    {
        switch (direction)
        {
            case TerritoryGrowthDirection.Up:
                return Vector2Int.up;
            case TerritoryGrowthDirection.Right:
                return Vector2Int.right;
            case TerritoryGrowthDirection.Down:
                return Vector2Int.down;
            default:
                return Vector2Int.left;
        }
    }

    private void CreateCells()
    {
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var cellObject = new GameObject("Cell_" + x + "_" + y);
                cellObject.transform.SetParent(transform, false);
                cellObject.transform.localPosition = GetWorldPosition(new Vector2Int(x, y));

                var renderer = cellObject.AddComponent<SpriteRenderer>();
                renderer.sprite = _cellSprite;
                renderer.drawMode = SpriteDrawMode.Sliced;
                renderer.size = Vector2.one * (CellSize * 0.95f);
                renderer.sortingOrder = 0;

                _cells[x, y] = new CellData
                {
                    Coordinates = new Vector2Int(x, y),
                    Owner = TerritoryFaction.Neutral,
                    ResourceType = TerritoryResourceType.None,
                    Renderer = renderer
                };

                _availableCells.Add(new Vector2Int(x, y));
            }
        }
    }

    private void SeedStartingTerritories()
    {
        FillRect(1, 4, 4, 9, TerritoryFaction.Player);
        FillRect(Width - 5, Width - 2, 4, 9, TerritoryFaction.Enemy);
    }

    private void FillRect(int minX, int maxX, int minY, int maxY, TerritoryFaction owner)
    {
        for (var x = minX; x <= maxX; x++)
        {
            for (var y = minY; y <= maxY; y++)
            {
                SetOwner(new Vector2Int(x, y), owner);
            }
        }
    }

    private void SpawnResources(int growthCount, int chargeCount, int bombCount)
    {
        SpawnResourceType(TerritoryResourceType.Growth, growthCount);
        SpawnResourceType(TerritoryResourceType.Charge, chargeCount);
        SpawnResourceType(TerritoryResourceType.Bomb, bombCount);
    }

    private void SpawnResourceType(TerritoryResourceType resourceType, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var safety = 0;
            while (safety < 100)
            {
                safety++;
                var coordinates = _availableCells[Random.Range(0, _availableCells.Count)];
                var cell = _cells[coordinates.x, coordinates.y];
                if (cell.Owner != TerritoryFaction.Neutral || cell.ResourceType != TerritoryResourceType.None)
                {
                    continue;
                }

                cell.ResourceType = resourceType;
                break;
            }
        }
    }

    private void RefreshAllCells()
    {
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                RefreshCell(new Vector2Int(x, y));
            }
        }
    }

    private void RefreshCell(Vector2Int coordinates)
    {
        var cell = _cells[coordinates.x, coordinates.y];
        cell.Renderer.color = GetCellColor(cell.Owner, cell.ResourceType);
    }

    private static Color GetCellColor(TerritoryFaction owner, TerritoryResourceType resourceType)
    {
        if (owner == TerritoryFaction.Player)
        {
            return new Color(0.34f, 0.77f, 0.47f, 1f);
        }

        if (owner == TerritoryFaction.Enemy)
        {
            return new Color(0.86f, 0.36f, 0.36f, 1f);
        }

        switch (resourceType)
        {
            case TerritoryResourceType.Growth:
                return new Color(0.98f, 0.84f, 0.26f, 1f);
            case TerritoryResourceType.Charge:
                return new Color(1f, 0.56f, 0.22f, 1f);
            case TerritoryResourceType.Bomb:
                return new Color(0.18f, 0.18f, 0.18f, 1f);
            default:
                return new Color(0.16f, 0.2f, 0.24f, 1f);
        }
    }

    private static Sprite CreateCellSprite()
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

    private int GetNearestResourceDistance(Vector2Int origin)
    {
        var bestDistance = int.MaxValue;

        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                var coordinates = new Vector2Int(x, y);
                if (GetResource(coordinates) == TerritoryResourceType.None)
                {
                    continue;
                }

                var distance = Mathf.Abs(origin.x - coordinates.x) + Mathf.Abs(origin.y - coordinates.y);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                }
            }
        }

        return bestDistance == int.MaxValue ? 999 : bestDistance;
    }
}
