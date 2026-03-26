using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1000)]
public sealed class PaperPrototypeBootstrap : MonoBehaviour
{
    private const string GameplaySceneName = "SampleScene";
    private const string SelectedLevelKey = "selected_level";
    private static bool _isSubscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneBootstrap()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreateBootstrap(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreateBootstrap(scene);
    }

    private static void TryCreateBootstrap(Scene scene)
    {
        if (scene.name != GameplaySceneName)
        {
            return;
        }

        if (FindFirstObjectByType<PaperPrototypeBootstrap>() != null)
        {
            return;
        }

        var bootstrapObject = new GameObject("Paper Prototype Bootstrap");
        bootstrapObject.AddComponent<PaperPrototypeBootstrap>();
    }

    private void Awake()
    {
        ConfigureCamera();
        var selectedLevel = Mathf.Max(1, PlayerPrefs.GetInt(SelectedLevelKey, 1));

        var boardObject = new GameObject("Paper Prototype Board");
        var board = boardObject.AddComponent<PaperPrototypeBoard>();
        board.Initialize(28, 18, 0.6f, selectedLevel);

        var controllerObject = new GameObject("Paper Prototype Controller");
        var controller = controllerObject.AddComponent<PaperPrototypeGameController>();
        controller.Initialize(board);
    }

    private static void ConfigureCamera()
    {
        if (Camera.main == null)
        {
            return;
        }

        Camera.main.orthographic = true;
        Camera.main.orthographicSize = 6.5f;
        Camera.main.transform.position = new Vector3(0f, 0f, -10f);
        Camera.main.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
    }
}
