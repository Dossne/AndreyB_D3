using UnityEngine;

public sealed class PaperPrototypeActor : MonoBehaviour
{
    private const float MoveSpeed = 2f;

    private PaperPrototypeBoard _board;
    private Vector2 _moveDirection;

    public PaperFaction Faction { get; private set; }
    public Vector2Int CurrentCell { get; private set; }
    public Vector2Int SpawnCell { get; private set; }

    public void Initialize(PaperPrototypeBoard board, PaperFaction faction, Vector2Int spawnCell, Color color)
    {
        _board = board;
        Faction = faction;
        SpawnCell = spawnCell;
        CurrentCell = spawnCell;
        _moveDirection = faction == PaperFaction.Player ? Vector2.right : Vector2.left;

        var renderer = gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = CreateSprite();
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
        var nextWorldPosition = transform.position + (Vector3)(_moveDirection * (MoveSpeed * deltaTime));
        transform.position = _board.ClampWorld(nextWorldPosition);
        CurrentCell = _board.GetCellFromWorld(transform.position);
    }

    public void Respawn()
    {
        CurrentCell = SpawnCell;
        transform.position = _board.GetWorldPosition(SpawnCell) + new Vector3(0f, 0f, -0.1f);
        _moveDirection = Faction == PaperFaction.Player ? Vector2.right : Vector2.left;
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
