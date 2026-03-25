using UnityEngine;

[DefaultExecutionOrder(-1000)]
public sealed class TerritoryPrototypeBootstrap : MonoBehaviour
{
    private bool _initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureBootstrap()
    {
        if (FindFirstObjectByType<TerritoryPrototypeBootstrap>() != null)
        {
            return;
        }

        var bootstrapObject = new GameObject("Territory Prototype Bootstrap");
        bootstrapObject.AddComponent<TerritoryPrototypeBootstrap>();
    }

    private void Awake()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ConfigureCamera();
        CreateBoard();
    }

    private static void ConfigureCamera()
    {
        var mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        mainCamera.transform.position = new Vector3(0f, 0f, -10f);
        mainCamera.orthographic = true;
        mainCamera.orthographicSize = 6.5f;
        mainCamera.backgroundColor = new Color(0.08f, 0.11f, 0.13f, 1f);
    }

    private static void CreateBoard()
    {
        if (FindFirstObjectByType<TerritoryPrototypeBoard>() != null)
        {
            return;
        }

        var boardObject = new GameObject("Territory Prototype Board");
        var board = boardObject.AddComponent<TerritoryPrototypeBoard>();
        board.Initialize(24, 14, 0.75f);

        var gameControllerObject = new GameObject("Territory Prototype Game Controller");
        var gameController = gameControllerObject.AddComponent<TerritoryPrototypeGameController>();
        gameController.Initialize(board);
    }
}
