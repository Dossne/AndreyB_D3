using UnityEngine;

public sealed class TerritoryPrototypeGameController : MonoBehaviour
{
    private TerritoryPrototypeBoard _board;
    private TerritoryPrototypeActor _player;
    private TerritoryPrototypeActor _enemy;

    public void Initialize(TerritoryPrototypeBoard board)
    {
        _board = board;
        _player = CreateActor("Player", TerritoryFaction.Player, board.GetSpawnCell(TerritoryFaction.Player), new Color(0.22f, 0.92f, 0.92f, 1f), Vector2Int.right);
        _enemy = CreateActor("Enemy", TerritoryFaction.Enemy, board.GetSpawnCell(TerritoryFaction.Enemy), new Color(1f, 0.82f, 0.3f, 1f), Vector2Int.left);
    }

    private void Update()
    {
        if (_player == null || _enemy == null)
        {
            return;
        }

        HandlePlayerInput();
        _player.Tick(Time.deltaTime);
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
    }

    private TerritoryPrototypeActor CreateActor(string actorName, TerritoryFaction faction, Vector2Int spawnCell, Color color, Vector2Int initialDirection)
    {
        var actorObject = new GameObject(actorName);
        actorObject.transform.SetParent(transform, false);

        var actor = actorObject.AddComponent<TerritoryPrototypeActor>();
        actor.Initialize(this, _board, faction, spawnCell, color, initialDirection);
        return actor;
    }
}
