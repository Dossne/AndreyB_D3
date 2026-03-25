using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PaperPrototypeGameController : MonoBehaviour
{
    private const float InputDeadZone = 0.2f;
    private const int GrowthCost = 1;
    private const int WinCellTarget = 220;

    private PaperPrototypeBoard _board;
    private PaperPrototypeActor _player;
    private readonly List<PaperPrototypeActor> _enemies = new List<PaperPrototypeActor>();
    private TextMesh _status;
    private TextMesh _resourceCounter;
    private PaperPrototypeVirtualJoystick _virtualJoystick;
    private readonly List<Vector2Int> _enemyTargetCells = new List<Vector2Int>();
    private int? _lastPlayerGrowthRow;
    private readonly Dictionary<PaperFaction, int?> _lastEnemyGrowthRows = new Dictionary<PaperFaction, int?>();
    private bool _isGameOver;

    public void Initialize(PaperPrototypeBoard board)
    {
        _board = board;
        _player = CreateActor("Player", PaperFaction.Player, board.GetSpawnCell(PaperFaction.Player), new Color(0.35f, 1f, 1f, 1f));
        CreateEnemy("Enemy", PaperFaction.Enemy, new Color(1f, 0.8f, 0.35f, 1f));
        CreateEnemy("Enemy Two", PaperFaction.EnemyTwo, new Color(1f, 0.4f, 0.75f, 1f));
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
        UpdateEnemyDirections();

        _player.Tick(Time.deltaTime);
        for (var i = 0; i < _enemies.Count; i++)
        {
            _enemies[i].Tick(Time.deltaTime);
        }

        UpdateStatus();
        UpdateResourceCounter();
        CheckWinState();
    }

    public void ResolveCellEntry(PaperPrototypeActor actor)
    {
        if (actor.IsOutsideTerritory && actor.EnteredExistingTrailCell)
        {
            Kill(actor);
            return;
        }

        if (_player != actor && _player.HasTrailAt(actor.CurrentCell))
        {
            Kill(_player);
        }

        for (var i = 0; i < _enemies.Count; i++)
        {
            var enemy = _enemies[i];
            if (enemy == actor)
            {
                continue;
            }

            if (enemy.HasTrailAt(actor.CurrentCell))
            {
                Kill(enemy);
            }
        }

    }

    public void OnReturnedToTerritory(PaperPrototypeActor actor)
    {
        actor.ResolveClosedLoop();
        TryGrowTerritory(actor, GetClosestOpponentCell(actor));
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

    private void UpdateEnemyDirections()
    {
        for (var i = 0; i < _enemies.Count; i++)
        {
            var enemy = _enemies[i];
            if (ShouldPickNewEnemyTarget(enemy, _enemyTargetCells[i]))
            {
                _enemyTargetCells[i] = ChooseEnemyTargetCell(enemy);
            }

            var direction = (Vector2)(_board.GetWorldPosition(_enemyTargetCells[i]) - enemy.transform.position);
            if (direction.sqrMagnitude > 0.01f)
            {
                enemy.SetMoveDirection(direction.normalized);
            }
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

    private void CreateEnemy(string actorName, PaperFaction faction, Color color)
    {
        var enemy = CreateActor(actorName, faction, _board.GetSpawnCell(faction), color);
        _enemies.Add(enemy);
        _enemyTargetCells.Add(enemy.SpawnCell);
        _lastEnemyGrowthRows[faction] = null;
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
        var enemyCells = 0;
        for (var i = 0; i < _enemies.Count; i++)
        {
            enemyCells += _board.CountOwnedCells(_enemies[i].Faction);
        }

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
            "Bot A: " + (_enemies.Count > 0 ? _enemies[0].CollectedResources : 0) + "\n" +
            "Bot B: " + (_enemies.Count > 1 ? _enemies[1].CollectedResources : 0) + "\n" +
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
            var lastGrowthRow = actor == _player
                ? _lastPlayerGrowthRow
                : (_lastEnemyGrowthRows.ContainsKey(actor.Faction) ? _lastEnemyGrowthRows[actor.Faction] : null);
            if (_board.TryGetGrowthCellToward(actor.Faction, targetCell, lastGrowthRow, out var growthCell, out var selectedRow))
            {
                _board.SetOwner(growthCell, actor.Faction);
                if (actor == _player)
                {
                    _lastPlayerGrowthRow = selectedRow;
                }
                else
                {
                    _lastEnemyGrowthRows[actor.Faction] = selectedRow;
                }

                continue;
            }

            actor.RefundGrowthCost(GrowthCost);
            return;
        }
    }

    private bool ShouldPickNewEnemyTarget(PaperPrototypeActor enemy, Vector2Int currentTargetCell)
    {
        if (enemy.CurrentCell == currentTargetCell)
        {
            return true;
        }

        if (enemy.IsOutsideTerritory && enemy.TrailLength >= 8)
        {
            return _board.GetOwner(currentTargetCell) != enemy.Faction;
        }

        return !enemy.IsOutsideTerritory && _board.GetOwner(currentTargetCell) == enemy.Faction;
    }

    private Vector2Int ChooseEnemyTargetCell(PaperPrototypeActor enemy)
    {
        if (enemy.IsOutsideTerritory && enemy.TrailLength >= 8)
        {
            return enemy.SpawnCell;
        }

        if (!enemy.IsOutsideTerritory)
        {
            var preferred = FindNeutralCellNearPlayer(enemy);
            if (preferred != enemy.SpawnCell)
            {
                return preferred;
            }
        }

        return enemy.SpawnCell;
    }

    private Vector2Int FindNeutralCellNearPlayer(PaperPrototypeActor enemy)
    {
        var bestCell = enemy.SpawnCell;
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
                var distanceToEnemy = Mathf.Abs(cell.x - enemy.CurrentCell.x) + Mathf.Abs(cell.y - enemy.CurrentCell.y);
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
        var enemyCells = 0;
        for (var i = 0; i < _enemies.Count; i++)
        {
            enemyCells += _board.CountOwnedCells(_enemies[i].Faction);
        }

        if (playerCells < WinCellTarget && enemyCells < WinCellTarget)
        {
            return;
        }

        _isGameOver = true;
        _status.text =
            (playerCells >= WinCellTarget ? "Player Wins\n" : "Enemy Wins\n") +
            "Final Score " + playerCells + " : " + enemyCells;
    }

    private Vector2Int GetClosestOpponentCell(PaperPrototypeActor actor)
    {
        var bestCell = _player.CurrentCell;
        var bestDistance = int.MaxValue;

        if (actor != _player)
        {
            bestCell = _player.CurrentCell;
            bestDistance = Mathf.Abs(actor.CurrentCell.x - _player.CurrentCell.x) + Mathf.Abs(actor.CurrentCell.y - _player.CurrentCell.y);
        }

        for (var i = 0; i < _enemies.Count; i++)
        {
            var enemy = _enemies[i];
            if (enemy == actor)
            {
                continue;
            }

            var distance = Mathf.Abs(actor.CurrentCell.x - enemy.CurrentCell.x) + Mathf.Abs(actor.CurrentCell.y - enemy.CurrentCell.y);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestCell = enemy.CurrentCell;
            }
        }

        return bestCell;
    }
}
