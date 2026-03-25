using System.Collections.Generic;
using UnityEngine;

public sealed class TerritoryPrototypeActor : MonoBehaviour
{
    private const float MoveStepInterval = 0.48f;

    private readonly List<Vector2Int> _trailCells = new List<Vector2Int>();
    private readonly Dictionary<Vector2Int, SpriteRenderer> _trailViews = new Dictionary<Vector2Int, SpriteRenderer>();

    private TerritoryPrototypeBoard _board;
    private TerritoryPrototypeGameController _controller;
    private Sprite _sprite;
    private Vector2Int _direction;
    private float _moveTimer;
    private SpriteRenderer _bodyRenderer;

    public TerritoryFaction Faction { get; private set; }
    public Vector2Int SpawnCell { get; private set; }
    public Vector2Int CurrentCell { get; private set; }
    public int GrowthResources { get; private set; }
    public int ChargeResources { get; private set; }

    public bool IsOutsideTerritory
    {
        get { return _board.GetOwner(CurrentCell) != Faction; }
    }

    public IReadOnlyList<Vector2Int> TrailCells
    {
        get { return _trailCells; }
    }

    public void Initialize(
        TerritoryPrototypeGameController controller,
        TerritoryPrototypeBoard board,
        TerritoryFaction faction,
        Vector2Int spawnCell,
        Color bodyColor,
        Vector2Int initialDirection)
    {
        _controller = controller;
        _board = board;
        Faction = faction;
        SpawnCell = spawnCell;
        CurrentCell = spawnCell;
        _direction = initialDirection;
        _sprite = CreateSprite();

        _bodyRenderer = gameObject.AddComponent<SpriteRenderer>();
        _bodyRenderer.sprite = _sprite;
        _bodyRenderer.sortingOrder = 20;
        _bodyRenderer.color = bodyColor;
        transform.position = _board.GetWorldPosition(CurrentCell) + new Vector3(0f, 0f, -0.1f);
        transform.localScale = Vector3.one * (board.CellSize * 0.7f);
    }

    public void SetDirection(Vector2Int direction)
    {
        if (direction == Vector2Int.zero)
        {
            return;
        }

        _direction = direction;
    }

    public void Tick(float deltaTime)
    {
        _moveTimer -= deltaTime;
        if (_moveTimer > 0f)
        {
            return;
        }

        _moveTimer = MoveStepInterval;
        StepForward();
    }

    public bool HasTrailCell(Vector2Int cell)
    {
        return _trailViews.ContainsKey(cell);
    }

    public void AddGrowthResource()
    {
        GrowthResources++;
    }

    public void AddChargeResource()
    {
        ChargeResources++;
    }

    public bool TrySpendGrowthResource()
    {
        if (GrowthResources <= 0)
        {
            return false;
        }

        GrowthResources--;
        return true;
    }

    public bool TrySpendCharge(int amount)
    {
        if (ChargeResources < amount)
        {
            return false;
        }

        ChargeResources -= amount;
        return true;
    }

    public void LoseChargeOnDeath()
    {
        ChargeResources = Mathf.Max(0, ChargeResources - 2);
        GrowthResources = Mathf.Max(0, GrowthResources - 1);
    }

    public void Respawn()
    {
        ClearTrail();
        CurrentCell = SpawnCell;
        transform.position = _board.GetWorldPosition(CurrentCell) + new Vector3(0f, 0f, -0.1f);
        _direction = Faction == TerritoryFaction.Player ? Vector2Int.right : Vector2Int.left;
    }

    private void StepForward()
    {
        var nextCell = CurrentCell + _direction;
        if (!_board.Contains(nextCell))
        {
            _direction = new Vector2Int(-_direction.x, -_direction.y);
            nextCell = CurrentCell + _direction;
        }

        if (!_board.Contains(nextCell))
        {
            return;
        }

        CurrentCell = nextCell;
        transform.position = _board.GetWorldPosition(CurrentCell) + new Vector3(0f, 0f, -0.1f);

        if (IsOutsideTerritory)
        {
            AddTrailCell(CurrentCell);
        }
        else if (_trailCells.Count > 0)
        {
            ClearTrail();
        }

        _controller.ResolveCellEntry(this);
    }

    private void AddTrailCell(Vector2Int cell)
    {
        if (_trailViews.ContainsKey(cell))
        {
            return;
        }

        _trailCells.Add(cell);
        var trailObject = new GameObject(Faction + "_Trail_" + cell.x + "_" + cell.y);
        trailObject.transform.SetParent(transform.parent, false);
        trailObject.transform.position = _board.GetWorldPosition(cell) + new Vector3(0f, 0f, -0.05f);
        trailObject.transform.localScale = Vector3.one * (_board.CellSize * 0.35f);

        var trailRenderer = trailObject.AddComponent<SpriteRenderer>();
        trailRenderer.sprite = _sprite;
        trailRenderer.sortingOrder = 15;
        trailRenderer.color = Faction == TerritoryFaction.Player
            ? new Color(0.3f, 0.95f, 0.85f, 1f)
            : new Color(1f, 0.68f, 0.32f, 1f);

        _trailViews[cell] = trailRenderer;
    }

    private void ClearTrail()
    {
        for (var i = 0; i < _trailCells.Count; i++)
        {
            var cell = _trailCells[i];
            if (_trailViews.TryGetValue(cell, out var renderer))
            {
                Destroy(renderer.gameObject);
            }
        }

        _trailCells.Clear();
        _trailViews.Clear();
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
