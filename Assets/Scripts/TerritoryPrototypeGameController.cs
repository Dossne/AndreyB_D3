using UnityEngine;

public sealed class TerritoryPrototypeGameController : MonoBehaviour
{
    private const float GrowthTickInterval = 0.55f;
    private const float PressureTickInterval = 0.65f;
    private const float JoystickDeadZone = 0.4f;

    private TerritoryPrototypeBoard _board;
    private TerritoryPrototypeActor _player;
    private TerritoryPrototypeActor _enemy;
    private TerritoryGrowthDirection _playerGrowthDirection = TerritoryGrowthDirection.Right;
    private TerritoryGrowthDirection _enemyGrowthDirection = TerritoryGrowthDirection.Left;
    private float _growthTimer;
    private float _pressureTimer;
    private SpriteRenderer _frontierRenderer;
    private TextMesh _statusText;

    public void Initialize(TerritoryPrototypeBoard board)
    {
        _board = board;
        _player = CreateActor("Player", TerritoryFaction.Player, board.GetSpawnCell(TerritoryFaction.Player), new Color(0.22f, 0.92f, 0.92f, 1f), Vector2Int.right);
        _enemy = CreateActor("Enemy", TerritoryFaction.Enemy, board.GetSpawnCell(TerritoryFaction.Enemy), new Color(1f, 0.82f, 0.3f, 1f), Vector2Int.left);
        CreateFrontierView();
        CreateStatusView();
    }

    private void Update()
    {
        if (_player == null || _enemy == null)
        {
            return;
        }

        HandlePlayerInput();
        UpdateEnemyDirection();
        _player.Tick(Time.deltaTime);
        _enemy.Tick(Time.deltaTime);
        TickGrowth(Time.deltaTime);
        TickPressure(Time.deltaTime);
        UpdateFrontierView();
        UpdateStatusView();
    }

    public void ResolveCellEntry(TerritoryPrototypeActor actor)
    {
        var opponent = actor == _player ? _enemy : _player;
        if (opponent != null)
        {
            if (opponent.HasTrailCell(actor.CurrentCell) || (actor.IsOutsideTerritory && actor.CurrentCell == opponent.CurrentCell))
            {
                KillActor(opponent);
                return;
            }
        }

        var resourceType = _board.GetResource(actor.CurrentCell);
        if (resourceType == TerritoryResourceType.None)
        {
            return;
        }

        _board.ConsumeResource(actor.CurrentCell);
        if (resourceType == TerritoryResourceType.Growth)
        {
            actor.AddGrowthResource();
        }
        else if (resourceType == TerritoryResourceType.Charge)
        {
            actor.AddChargeResource();
        }
        else if (resourceType == TerritoryResourceType.Bomb)
        {
            KillActor(actor);
        }
    }

    public void KillActor(TerritoryPrototypeActor actor)
    {
        actor.LoseChargeOnDeath();
        actor.Respawn();
    }

    private void HandlePlayerInput()
    {
        HandleJoystickMovementInput();

        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
        {
            _player.SetDirection(Vector2Int.up);
        }
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
        {
            _player.SetDirection(Vector2Int.down);
        }
        else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
        {
            _player.SetDirection(Vector2Int.left);
        }
        else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
        {
            _player.SetDirection(Vector2Int.right);
        }

        if (Input.GetKeyDown(KeyCode.I))
        {
            _playerGrowthDirection = TerritoryGrowthDirection.Up;
        }
        else if (Input.GetKeyDown(KeyCode.L))
        {
            _playerGrowthDirection = TerritoryGrowthDirection.Right;
        }
        else if (Input.GetKeyDown(KeyCode.K))
        {
            _playerGrowthDirection = TerritoryGrowthDirection.Down;
        }
        else if (Input.GetKeyDown(KeyCode.J))
        {
            _playerGrowthDirection = TerritoryGrowthDirection.Left;
        }
    }

    private void HandleJoystickMovementInput()
    {
        var horizontal = Input.GetAxisRaw("Horizontal");
        var vertical = Input.GetAxisRaw("Vertical");

        if (Mathf.Abs(horizontal) < JoystickDeadZone && Mathf.Abs(vertical) < JoystickDeadZone)
        {
            return;
        }

        if (Mathf.Abs(horizontal) > Mathf.Abs(vertical))
        {
            _player.SetDirection(horizontal > 0f ? Vector2Int.right : Vector2Int.left);
            return;
        }

        _player.SetDirection(vertical > 0f ? Vector2Int.up : Vector2Int.down);
    }

    private TerritoryPrototypeActor CreateActor(string actorName, TerritoryFaction faction, Vector2Int spawnCell, Color color, Vector2Int initialDirection)
    {
        var actorObject = new GameObject(actorName);
        actorObject.transform.SetParent(transform, false);

        var actor = actorObject.AddComponent<TerritoryPrototypeActor>();
        actor.Initialize(this, _board, faction, spawnCell, color, initialDirection);
        return actor;
    }

    private void UpdateEnemyDirection()
    {
        var targetCell = ChooseEnemyTargetCell();
        var bestDirection = Vector2Int.zero;
        var bestDistance = int.MaxValue;
        var candidateDirections = new[]
        {
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.right
        };

        for (var i = 0; i < candidateDirections.Length; i++)
        {
            var direction = candidateDirections[i];
            var nextCell = _enemy.CurrentCell + direction;
            if (!_board.Contains(nextCell) || _player.HasTrailCell(nextCell))
            {
                continue;
            }

            var distance = Mathf.Abs(targetCell.x - nextCell.x) + Mathf.Abs(targetCell.y - nextCell.y);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestDirection = direction;
            }
        }

        if (bestDirection != Vector2Int.zero)
        {
            _enemy.SetDirection(bestDirection);
        }

        _enemyGrowthDirection = targetCell.x <= _enemy.CurrentCell.x
            ? TerritoryGrowthDirection.Left
            : TerritoryGrowthDirection.Right;
    }

    private Vector2Int ChooseEnemyTargetCell()
    {
        var target = _player.CurrentCell;
        var bestDistance = int.MaxValue;

        for (var x = 0; x < _board.Width; x++)
        {
            for (var y = 0; y < _board.Height; y++)
            {
                var coordinates = new Vector2Int(x, y);
                var resourceType = _board.GetResource(coordinates);
                if (resourceType == TerritoryResourceType.None || resourceType == TerritoryResourceType.Bomb)
                {
                    continue;
                }

                var distance = Mathf.Abs(_enemy.CurrentCell.x - coordinates.x) + Mathf.Abs(_enemy.CurrentCell.y - coordinates.y);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    target = coordinates;
                }
            }
        }

        return target;
    }

    private void TickGrowth(float deltaTime)
    {
        _growthTimer -= deltaTime;
        if (_growthTimer > 0f)
        {
            return;
        }

        _growthTimer = GrowthTickInterval;
        TryGrowTerritory(_player, _playerGrowthDirection);
        TryGrowTerritory(_enemy, _enemyGrowthDirection);
    }

    private void TryGrowTerritory(TerritoryPrototypeActor actor, TerritoryGrowthDirection growthDirection)
    {
        if (!actor.TrySpendGrowthResource())
        {
            return;
        }

        if (_board.TryGetGrowthCell(actor.Faction, growthDirection, out var growthCell))
        {
            _board.SetOwner(growthCell, actor.Faction);
            _board.SetResource(growthCell, TerritoryResourceType.None);
            return;
        }

        actor.AddGrowthResource();
    }

    private void TickPressure(float deltaTime)
    {
        _pressureTimer -= deltaTime;
        if (_pressureTimer > 0f)
        {
            return;
        }

        _pressureTimer = PressureTickInterval;
        if (!_board.TryFindFrontier(out var playerCell, out var enemyCell))
        {
            return;
        }

        if (_player.ChargeResources > 0 && _enemy.ChargeResources > 0)
        {
            _player.TrySpendCharge(1);
            _enemy.TrySpendCharge(1);
            return;
        }

        if (_player.ChargeResources > 0 && _enemy.ChargeResources == 0)
        {
            _player.TrySpendCharge(1);
            _board.SetOwner(enemyCell, TerritoryFaction.Player);
            return;
        }

        if (_enemy.ChargeResources > 0 && _player.ChargeResources == 0)
        {
            _enemy.TrySpendCharge(1);
            _board.SetOwner(playerCell, TerritoryFaction.Enemy);
        }
    }

    private void CreateFrontierView()
    {
        var frontierObject = new GameObject("Frontier");
        frontierObject.transform.SetParent(transform, false);

        _frontierRenderer = frontierObject.AddComponent<SpriteRenderer>();
        _frontierRenderer.sprite = CreateSprite();
        _frontierRenderer.drawMode = SpriteDrawMode.Sliced;
        _frontierRenderer.sortingOrder = 12;
        _frontierRenderer.enabled = false;
    }

    private void UpdateFrontierView()
    {
        if (_frontierRenderer == null)
        {
            return;
        }

        if (!_board.TryFindFrontier(out var playerCell, out var enemyCell))
        {
            _frontierRenderer.enabled = false;
            return;
        }

        _frontierRenderer.enabled = true;
        var midpoint = (_board.GetWorldPosition(playerCell) + _board.GetWorldPosition(enemyCell)) * 0.5f;
        midpoint.z = -0.08f;
        _frontierRenderer.transform.position = midpoint;

        var delta = enemyCell - playerCell;
        if (Mathf.Abs(delta.x) > 0)
        {
            _frontierRenderer.size = new Vector2(_board.CellSize * 0.18f, _board.CellSize * 0.9f);
        }
        else
        {
            _frontierRenderer.size = new Vector2(_board.CellSize * 0.9f, _board.CellSize * 0.18f);
        }

        if (_player.ChargeResources > _enemy.ChargeResources)
        {
            _frontierRenderer.color = new Color(0.32f, 0.95f, 0.72f, 1f);
        }
        else if (_enemy.ChargeResources > _player.ChargeResources)
        {
            _frontierRenderer.color = new Color(1f, 0.62f, 0.28f, 1f);
        }
        else
        {
            _frontierRenderer.color = new Color(0.95f, 0.95f, 0.95f, 1f);
        }
    }

    private void CreateStatusView()
    {
        var statusObject = new GameObject("Status Text");
        statusObject.transform.SetParent(transform, false);
        statusObject.transform.position = new Vector3(0f, (_board.Height * _board.CellSize * 0.5f) + 0.8f, -1f);

        _statusText = statusObject.AddComponent<TextMesh>();
        _statusText.fontSize = 32;
        _statusText.characterSize = 0.08f;
        _statusText.anchor = TextAnchor.MiddleCenter;
        _statusText.alignment = TextAlignment.Center;
        _statusText.color = Color.white;
    }

    private void UpdateStatusView()
    {
        if (_statusText == null)
        {
            return;
        }

        _statusText.text =
            "Move: WASD / Arrows   Grow: IJKL\n" +
            "Player G:" + _player.GrowthResources +
            " C:" + _player.ChargeResources +
            " Dir:" + _playerGrowthDirection +
            " | Enemy G:" + _enemy.GrowthResources +
            " C:" + _enemy.ChargeResources;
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
