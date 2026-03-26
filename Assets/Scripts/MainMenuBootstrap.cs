using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public sealed class MainMenuBootstrap : MonoBehaviour
{
    private const string MainMenuSceneName = "MainMenu";
    private const string GameplaySceneName = "SampleScene";
    private const string GameplayScenePath = "Assets/Scenes/SampleScene.unity";
    private static bool _isSubscribed;
    private RectTransform _startButtonRect;
    private bool _isLoading;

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
        if (scene.name != MainMenuSceneName)
        {
            return;
        }

        if (FindFirstObjectByType<MainMenuBootstrap>() != null)
        {
            return;
        }

        var bootstrapObject = new GameObject("Main Menu Bootstrap");
        bootstrapObject.AddComponent<MainMenuBootstrap>();
    }

    private void Awake()
    {
        ConfigureCamera();
        CreateMenuUi();
    }

    private void Update()
    {
        if (_isLoading || _startButtonRect == null)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
        {
            LoadGameplayScene();
            return;
        }

        if (Input.GetMouseButtonDown(0) && RectTransformUtility.RectangleContainsScreenPoint(_startButtonRect, Input.mousePosition, null))
        {
            LoadGameplayScene();
        }
    }

    private void CreateMenuUi()
    {
        var canvasObject = new GameObject("Main Menu Canvas");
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

        var title = CreateText("Title", canvasObject.transform, new Vector2(0f, 180f), new Vector2(900f, 140f), 72, "Territory Game");
        title.alignment = TextAnchor.MiddleCenter;
        title.color = Color.white;

        var subtitle = CreateText("Subtitle", canvasObject.transform, new Vector2(0f, 80f), new Vector2(900f, 80f), 28, "Capture territory and break the front");
        subtitle.alignment = TextAnchor.MiddleCenter;
        subtitle.color = new Color(0.8f, 0.85f, 0.9f, 1f);

        CreateStartButton(canvasObject.transform);
    }

    private void CreateStartButton(Transform parent)
    {
        var buttonObject = new GameObject("Start Button");
        buttonObject.transform.SetParent(parent, false);

        var rectTransform = buttonObject.AddComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(320f, 110f);
        rectTransform.anchoredPosition = new Vector2(0f, -40f);

        var image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.18f, 0.72f, 0.42f, 1f);

        _startButtonRect = rectTransform;

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(LoadGameplayScene);

        var buttonText = CreateText("Label", buttonObject.transform, Vector2.zero, rectTransform.sizeDelta, 42, "START");
        buttonText.alignment = TextAnchor.MiddleCenter;
        buttonText.color = Color.white;
    }

    private static Text CreateText(string objectName, Transform parent, Vector2 anchoredPosition, Vector2 size, int fontSize, string content)
    {
        var textObject = new GameObject(objectName);
        textObject.transform.SetParent(parent, false);

        var rectTransform = textObject.AddComponent<RectTransform>();
        rectTransform.sizeDelta = size;
        rectTransform.anchoredPosition = anchoredPosition;

        var text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.text = content;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private void LoadGameplayScene()
    {
        if (_isLoading)
        {
            return;
        }

        _isLoading = true;
        var buildIndex = SceneUtility.GetBuildIndexByScenePath(GameplayScenePath);
        if (buildIndex >= 0)
        {
            SceneManager.LoadScene(buildIndex);
            return;
        }

        SceneManager.LoadScene(GameplaySceneName);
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

    private static void ConfigureCamera()
    {
        if (Camera.main == null)
        {
            return;
        }

        Camera.main.orthographic = true;
        Camera.main.orthographicSize = 6.5f;
        Camera.main.transform.position = new Vector3(0f, 0f, -10f);
        Camera.main.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
    }
}
