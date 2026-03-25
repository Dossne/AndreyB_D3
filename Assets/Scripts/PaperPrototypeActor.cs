using System.Collections.Generic;
using UnityEngine;

public sealed class PaperPrototypeActor : MonoBehaviour
{
    private const float MoveSpeed = 2f;
    private const float TurnSpeed = 540f;
    private const float ResourcePickupHalfExtentMultiplier = 0.3f;

    private readonly List<Vector2Int> _trailCells = new List<Vector2Int>();
    private readonly Dictionary<Vector2Int, SpriteRenderer> _trailViews = new Dictionary<Vector2Int, SpriteRenderer>();

    private PaperPrototypeBoard _board;
    private PaperPrototypeGameController _controller;
    private Vector2 _moveDirection;
    private Sprite _sprite;

    public PaperFaction Faction { get; private set; }
    public Vector2Int CurrentCell { get; private set; }
    public Vector2Int SpawnCell { get; private set; }
    public bool IsOutsideTerritory { get; private set; }
    public bool EnteredExistingTrailCell { get; private set; }
    public IReadOnlyList<Vector2Int> TrailCells => _trailCells;
    public int TrailLength => _trailCells.Count;
    public int CollectedResources { get; private set; }

    public void Initialize(PaperPrototypeGameController controller, PaperPrototypeBoard board, PaperFaction faction, Vector2Int spawnCell, Color color)
    {
        _controller = controller;
        _board = board;
        Faction = faction;
        SpawnCell = spawnCell;
        CurrentCell = spawnCell;
        _moveDirection = faction == PaperFaction.Player ? Vector2.right : Vector2.left;
        _sprite = CreateSprite();

        var renderer = gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = _sprite;
        renderer.color = color;
        renderer.sortingOrder = 20;
        transform.position = board.GetWorldPosition(spawnCell) + new Vector3(0f, 0f, -0.1f);
        transform.localScale = Vector3.one * (board.CellSize * 0.7f);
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
        EnteredExistingTrailCell = false;
        UpdateVisualRotation();
        var nextWorldPosition = transform.position + (Vector3)(_moveDirection * (MoveSpeed * deltaTime));
        transform.position = _board.ClampWorld(nextWorldPosition);
        _controller.ResolveResourceContact(this);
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
        _moveDirection = Faction == PaperFaction.Player ? Vector2.right : Vector2.left;
        UpdateVisualRotation(true);
        IsOutsideTerritory = false;
    }

    public bool HasTrailAt(Vector2Int cell)
    {
        return _trailViews.ContainsKey(cell);
    }

    public bool TryCollectNearbyResource()
    {
        var halfExtents = Vector2.one * (_board.CellSize * ResourcePickupHalfExtentMultiplier);
        return _board.TryCollectResourceAtWorldPosition(transform.position, halfExtents);
    }

    public void ResolveClosedLoop()
    {
        var capturedCells = _board.CaptureEnclosedArea(Faction, _trailCells);
        var collected = _board.CollectResources(capturedCells);
        if (collected > 0)
        {
            AddResources(collected);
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
        if (_trailViews.ContainsKey(cell))
        {
            return true;
        }

        _trailCells.Add(cell);

        var trailObject = new GameObject(Faction + "_Trail_" + cell.x + "_" + cell.y);
        trailObject.transform.SetParent(transform.parent, false);
        trailObject.transform.position = _board.GetWorldPosition(cell) + new Vector3(0f, 0f, -0.05f);
        trailObject.transform.localScale = Vector3.one * (_board.CellSize * 0.38f);

        var renderer = trailObject.AddComponent<SpriteRenderer>();
        renderer.sprite = _sprite;
        renderer.color = Faction == PaperFaction.Player
            ? new Color(0.25f, 1f, 1f, 1f)
            : new Color(1f, 0.75f, 0.25f, 1f);
        renderer.sortingOrder = 12;

        _trailViews[cell] = renderer;
        return false;
    }

    private void ClearTrail()
    {
        foreach (var pair in _trailViews)
        {
            Destroy(pair.Value.gameObject);
        }

        _trailViews.Clear();
        _trailCells.Clear();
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

    public void AddResource()
    {
        CollectedResources++;
    }

    public void AddResources(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        CollectedResources += amount;
    }
}
