using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PaperPrototypeGameController : MonoBehaviour
{
    private const float InputDeadZone = 0.2f;
    private const int GrowthCost = 1;
    private const int WinCellTarget = 280;

    private PaperPrototypeBoard _board;
    private PaperPrototypeActor _player;
    private PaperPrototypeActor _enemy;
    private TextMesh _status;
    private TextMesh _resourceCounter;
    private PaperPrototypeVirtualJoystick _virtualJoystick;
    private Vector2Int _enemyTargetCell;
    private int? _lastPlayerGrowthAxisValue;
    private int? _lastEnemyGrowthAxisValue;
    private bool _isGameOver;

    public void Initialize(PaperPrototypeBoard board)
    {
        _board = board;
        _player = CreateActor("Player", PaperFaction.Player, board.GetSpawnCell(PaperFaction.Player), new Color(0.35f, 1f, 1f, 1f));
        _enemy = CreateActor("Enemy", PaperFaction.Enemy, board.GetSpawnCell(PaperFaction.Enemy), new Color(1f, 0.8f, 0.35f, 1f));
        _enemyTargetCell = _enemy.SpawnCell;
        CreateRuntimeUi();
        CreateStatus();
        CreateResourceCounter();
    }

    private void Update()
    {
        if (_isGameOver)
        {
            return;
        }

        HandlePlayerInput();
        UpdateEnemyDirection();

        _player.Tick(Time.deltaTime);
        _enemy.Tick(Time.deltaTime);

        UpdateStatus();
        UpdateResourceCounter();
        CheckWinState();
    }

    public void ResolveCellEntry(PaperPrototypeActor actor)
    {
        var opponent = actor == _player ? _enemy : _player;

        if (actor.IsOutsideTerritory && actor.EnteredExistingTrailCell)
        {
            Kill(actor);
            return;
        }

        if (opponent.HasTrailAt(actor.CurrentCell))
        {
            Kill(opponent);
        }

    }

    public void OnReturnedToTerritory(PaperPrototypeActor actor)
    {
        actor.ResolveClosedLoop();
        TryGrowTerritory(actor, actor == _player ? _enemy.CurrentCell : _player.CurrentCell);
    }

    private void HandlePlayerInput()
    {
        var direction = _virtualJoystick != null ? _virtualJoystick.Value : Vector2.zero;
        if (direction.magnitude >= InputDeadZone)
        {
            _player.SetMoveDirection(direction);
            return;
        }

        direction = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
        if (direction.magnitude >= InputDeadZone)
        {
            _player.SetMoveDirection(direction);
            return;
        }

        direction = Vector2.zero;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
        {
            direction.x -= 1f;
        }

        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
        {
            direction.x += 1f;
        }

        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
        {
            direction.y -= 1f;
        }

        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
        {
            direction.y += 1f;
        }

        if (direction.sqrMagnitude > 0.001f)
        {
            _player.SetMoveDirection(direction.normalized);
        }
    }

    private void UpdateEnemyDirection()
    {
        if (ShouldPickNewEnemyTarget())
        {
            _enemyTargetCell = ChooseEnemyTargetCell();
        }

        var direction = (Vector2)(_board.GetWorldPosition(_enemyTargetCell) - _enemy.transform.position);
        if (direction.sqrMagnitude > 0.01f)
        {
            _enemy.SetMoveDirection(direction.normalized);
        }
    }

    private PaperPrototypeActor CreateActor(string actorName, PaperFaction faction, Vector2Int spawnCell, Color color)
    {
        var actorObject = new GameObject(actorName);
        actorObject.transform.SetParent(transform, false);
        var actor = actorObject.AddComponent<PaperPrototypeActor>();
        actor.Initialize(this, _board, faction, spawnCell, color);
        return actor;
    }

    private void CreateRuntimeUi()
    {
        var canvasObject = new GameObject("Runtime UI");
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;

        canvasObject.AddComponent<GraphicRaycaster>();
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        EnsureEventSystem();
        _virtualJoystick = PaperPrototypeVirtualJoystick.Create(canvasObject.transform);
    }

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
        {
            return;
        }

        var eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<StandaloneInputModule>();
    }

    private void CreateStatus()
    {
        var textObject = new GameObject("Status");
        textObject.transform.SetParent(transform, false);
        textObject.transform.position = new Vector3(0f, 6.9f, -1f);

        _status = textObject.AddComponent<TextMesh>();
        _status.fontSize = 32;
        _status.characterSize = 0.08f;
        _status.anchor = TextAnchor.MiddleCenter;
        _status.alignment = TextAlignment.Center;
        _status.color = Color.white;
    }

    private void CreateResourceCounter()
    {
        var textObject = new GameObject("Resource Counter");
        textObject.transform.SetParent(transform, false);
        textObject.transform.position = new Vector3(-6.8f, 6.7f, -1f);

        _resourceCounter = textObject.AddComponent<TextMesh>();
        _resourceCounter.fontSize = 42;
        _resourceCounter.characterSize = 0.08f;
        _resourceCounter.anchor = TextAnchor.UpperLeft;
        _resourceCounter.alignment = TextAlignment.Left;
        _resourceCounter.color = new Color(0.45f, 0.95f, 0.35f, 1f);
    }

    private void UpdateStatus()
    {
        var playerCells = _board.CountOwnedCells(PaperFaction.Player);
        var enemyCells = _board.CountOwnedCells(PaperFaction.Enemy);
        var totalCells = _board.Width * _board.Height;

        _status.text =
            "Move: Stick / WASD / Arrows\n" +
            "Player: " + playerCells + " (" + Mathf.RoundToInt((playerCells / (float)totalCells) * 100f) + "%)" +
            "   Enemy: " + enemyCells + " (" + Mathf.RoundToInt((enemyCells / (float)totalCells) * 100f) + "%)";
    }

    private void UpdateResourceCounter()
    {
        if (_resourceCounter == null)
        {
            return;
        }

        _resourceCounter.text =
            "Resources\n" +
            "You: " + _player.CollectedResources + "\n" +
            "Bot: " + _enemy.CollectedResources + "\n" +
            "Growth " + _player.StoredGrowthResources + "/" + GrowthCost;
    }

    private void Kill(PaperPrototypeActor actor)
    {
        actor.Respawn();
    }

    private void TryGrowTerritory(PaperPrototypeActor actor, Vector2Int targetCell)
    {
        while (actor.TrySpendGrowthCost(GrowthCost))
        {
            var lastGrowthAxisValue = actor == _player ? _lastPlayerGrowthAxisValue : _lastEnemyGrowthAxisValue;
            if (_board.TryGetGrowthCellToward(actor.Faction, targetCell, lastGrowthAxisValue, out var growthCell, out var selectedSpreadAxisValue))
            {
                _board.SetOwner(growthCell, actor.Faction);
                if (actor == _player)
                {
                    _lastPlayerGrowthAxisValue = selectedSpreadAxisValue;
                }
                else
                {
                    _lastEnemyGrowthAxisValue = selectedSpreadAxisValue;
                }

                continue;
            }

            actor.RefundGrowthCost(GrowthCost);
            return;
        }
    }

    private bool ShouldPickNewEnemyTarget()
    {
        if (_enemy.CurrentCell == _enemyTargetCell)
        {
            return true;
        }

        if (_enemy.IsOutsideTerritory && _enemy.TrailLength >= 8)
        {
            return _board.GetOwner(_enemyTargetCell) != PaperFaction.Enemy;
        }

        return !_enemy.IsOutsideTerritory && _board.GetOwner(_enemyTargetCell) == PaperFaction.Enemy;
    }

    private Vector2Int ChooseEnemyTargetCell()
    {
        if (_enemy.IsOutsideTerritory && _enemy.TrailLength >= 8)
        {
            return _enemy.SpawnCell;
        }

        if (!_enemy.IsOutsideTerritory)
        {
            var preferred = FindNeutralCellNearPlayer();
            if (preferred != _enemy.SpawnCell)
            {
                return preferred;
            }
        }

        return _enemy.SpawnCell;
    }

    private Vector2Int FindNeutralCellNearPlayer()
    {
        var bestCell = _enemy.SpawnCell;
        var bestDistance = int.MaxValue;

        for (var x = 0; x < _board.Width; x++)
        {
            for (var y = 0; y < _board.Height; y++)
            {
                var cell = new Vector2Int(x, y);
                if (_board.GetOwner(cell) != PaperFaction.Neutral)
                {
                    continue;
                }

                var distanceToPlayer = Mathf.Abs(cell.x - _player.CurrentCell.x) + Mathf.Abs(cell.y - _player.CurrentCell.y);
                var distanceToEnemy = Mathf.Abs(cell.x - _enemy.CurrentCell.x) + Mathf.Abs(cell.y - _enemy.CurrentCell.y);
                var score = distanceToPlayer + distanceToEnemy;
                if (score < bestDistance)
                {
                    bestDistance = score;
                    bestCell = cell;
                }
            }
        }

        return bestCell;
    }

    private void CheckWinState()
    {
        var playerCells = _board.CountOwnedCells(PaperFaction.Player);
        var enemyCells = _board.CountOwnedCells(PaperFaction.Enemy);

        if (playerCells < WinCellTarget && enemyCells < WinCellTarget)
        {
            return;
        }

        _isGameOver = true;
        _status.text =
            (playerCells >= WinCellTarget ? "Player Wins\n" : "Enemy Wins\n") +
            "Final Score " + playerCells + " : " + enemyCells;
    }
}
