using System.Collections.Generic;
using UnityEngine;

public sealed class PaperPrototypeActor : MonoBehaviour
{
    private const float MoveSpeed = 2f;
    private const float TurnSpeed = 540f;
    private const float TrailPointSpacing = 0.12f;
    private const float AttackMagnetRadius = 0.65f;

    private readonly List<Vector2Int> _trailCells = new List<Vector2Int>();
    private readonly HashSet<Vector2Int> _trailLookup = new HashSet<Vector2Int>();
    private readonly List<Vector3> _trailWorldPoints = new List<Vector3>();

    private PaperPrototypeBoard _board;
    private PaperPrototypeGameController _controller;
    private Vector2 _moveDirection;
    private Sprite _sprite;
    private LineRenderer _trailRenderer;
    private float _attackResourceCharge;

    public PaperFaction Faction { get; private set; }
    public Vector2Int CurrentCell { get; private set; }
    public Vector2Int SpawnCell { get; private set; }
    public bool IsOutsideTerritory { get; private set; }
    public bool EnteredExistingTrailCell { get; private set; }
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
        _sprite = CreateSprite();
        CreateShadow(board);

        var renderer = gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = _sprite;
        renderer.color = color;
        renderer.sortingOrder = 20;
        transform.position = board.GetWorldPosition(spawnCell) + new Vector3(0f, 0f, -0.1f);
        transform.localScale = Vector3.one * (board.CellSize * 0.68f);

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
        EnteredExistingTrailCell = false;
        UpdateVisualRotation();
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
        var trailObject = new GameObject(Faction + "_Trail");
        trailObject.transform.SetParent(transform.parent, false);

        _trailRenderer = trailObject.AddComponent<LineRenderer>();
        _trailRenderer.material = new Material(Shader.Find("Sprites/Default"));
        _trailRenderer.textureMode = LineTextureMode.Stretch;
        _trailRenderer.alignment = LineAlignment.TransformZ;
        _trailRenderer.startWidth = _board.CellSize * 0.22f;
        _trailRenderer.endWidth = _board.CellSize * 0.22f;
        _trailRenderer.numCapVertices = 6;
        _trailRenderer.numCornerVertices = 6;
        _trailRenderer.startColor = Color.Lerp(color, Color.white, 0.08f);
        _trailRenderer.endColor = Color.Lerp(color, Color.black, 0.12f);
        _trailRenderer.sortingOrder = 12;
        _trailRenderer.positionCount = 0;
        _trailRenderer.enabled = false;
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
    }

    private static Vector2 GetDefaultDirection(PaperFaction faction)
    {
        return faction == PaperFaction.Player ? Vector2.right : Vector2.left;
    }

    private static Sprite CreateSprite()
    {
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        var outerRadius = size * 0.44f;
        var innerRadius = size * 0.3f;
        var clear = new Color(1f, 1f, 1f, 0f);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), center);
                if (distance > outerRadius)
                {
                    texture.SetPixel(x, y, clear);
                    continue;
                }

                var color = distance > innerRadius ? new Color(1f, 1f, 1f, 0.92f) : Color.white;
                texture.SetPixel(x, y, color);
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

    private void CreateShadow(PaperPrototypeBoard board)
    {
        var shadowObject = new GameObject(Faction + "_Shadow");
        shadowObject.transform.SetParent(transform, false);
        shadowObject.transform.localPosition = new Vector3(0.08f, -0.08f, 0.05f);

        var shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = _sprite;
        shadowRenderer.color = new Color(0.01f, 0.02f, 0.05f, 0.35f);
        shadowRenderer.sortingOrder = 19;
        shadowObject.transform.localScale = Vector3.one * 1.08f;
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
