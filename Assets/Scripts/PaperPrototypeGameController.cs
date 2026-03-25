using UnityEngine;

public sealed class PaperPrototypeGameController : MonoBehaviour
{
    private const float InputDeadZone = 0.2f;

    private PaperPrototypeBoard _board;
    private PaperPrototypeActor _player;
    private PaperPrototypeActor _enemy;
    private TextMesh _status;

    public void Initialize(PaperPrototypeBoard board)
    {
        _board = board;
        _player = CreateActor("Player", PaperFaction.Player, board.GetSpawnCell(PaperFaction.Player), new Color(0.35f, 1f, 1f, 1f));
        _enemy = CreateActor("Enemy", PaperFaction.Enemy, board.GetSpawnCell(PaperFaction.Enemy), new Color(1f, 0.8f, 0.35f, 1f));
        CreateStatus();
    }

    private void Update()
    {
        HandlePlayerInput();
        UpdateEnemyDirection();

        _player.Tick(Time.deltaTime);
        _enemy.Tick(Time.deltaTime);

        UpdateStatus();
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
        actor.ConvertTrailToTerritory();
    }

    private void HandlePlayerInput()
    {
        var direction = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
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
        var direction = (Vector2)(_board.GetWorldPosition(_player.CurrentCell) - _enemy.transform.position);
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

    private void UpdateStatus()
    {
        _status.text =
            "Move: Stick / WASD / Arrows\n" +
            "Player: " + _board.CountOwnedCells(PaperFaction.Player) +
            "   Enemy: " + _board.CountOwnedCells(PaperFaction.Enemy);
    }

    private void Kill(PaperPrototypeActor actor)
    {
        actor.Respawn();
    }
}
