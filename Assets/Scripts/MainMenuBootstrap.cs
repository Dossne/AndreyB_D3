using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public sealed class MainMenuBootstrap : MonoBehaviour
{
    private sealed class LevelNodeView
    {
        public RectTransform Rect;
        public Image FillImage;
        public Image OutlineImage;
        public Text Label;
    }

    private const string MainMenuSceneName = "MainMenu";
    private const string GameplaySceneName = "SampleScene";
    private const string GameplayScenePath = "Assets/Scenes/SampleScene.unity";
    private const string SelectedLevelKey = "selected_level";
    private static readonly Vector2[] LevelNodePositions =
    {
        new Vector2(-430f, -20f),
        new Vector2(-180f, 120f),
        new Vector2(80f, 10f),
        new Vector2(330f, 150f),
        new Vector2(520f, 0f)
    };

    private static bool _isSubscribed;
    private static Sprite _circleSprite;
    private static Sprite _spaceNebulaSprite;
    private static Sprite _spaceStarsFarSprite;
    private static Sprite _spaceStarsNearSprite;
    private readonly Dictionary<int, LevelNodeView> _levelNodeViews = new Dictionary<int, LevelNodeView>();
    private RectTransform _startButtonRect;
    private Text _selectionText;
    private RectTransform _nebulaRect;
    private RectTransform _starsFarRect;
    private RectTransform _starsNearRect;
    private Image _nebulaImage;
    private int _selectedLevel = 1;
    private bool _isLoading;
    private float _backgroundTime;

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
        _selectedLevel = Mathf.Max(1, PlayerPrefs.GetInt(SelectedLevelKey, 1));
        ConfigureCamera();
        CreateMenuUi();
        RefreshSelectedLevelUi();
    }

    private void Update()
    {
        UpdateBackgroundAnimation();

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
        CreateBackground(canvasObject.transform);

        var title = CreateText("Title", canvasObject.transform, new Vector2(0f, 350f), new Vector2(900f, 140f), 72, "Territory Game");
        title.alignment = TextAnchor.MiddleCenter;
        title.color = new Color(0.96f, 0.98f, 1f, 1f);

        var subtitle = CreateText("Subtitle", canvasObject.transform, new Vector2(0f, 260f), new Vector2(900f, 80f), 28, "Choose a route and launch the next clash");
        subtitle.alignment = TextAnchor.MiddleCenter;
        subtitle.color = new Color(0.7f, 0.9f, 1f, 1f);

        CreateLevelMap(canvasObject.transform);
        CreateStartButton(canvasObject.transform);
    }

    private void CreateBackground(Transform parent)
    {
        var backgroundRoot = new GameObject("Background Root");
        backgroundRoot.transform.SetParent(parent, false);
        backgroundRoot.transform.SetAsFirstSibling();

        _nebulaRect = CreateBackgroundImage("Nebula", backgroundRoot.transform, GetSpaceNebulaSprite(), new Color(1f, 1f, 1f, 0.96f), new Vector2(2200f, 1500f), out _nebulaImage);
        _starsFarRect = CreateBackgroundImage("Stars Far", backgroundRoot.transform, GetSpaceStarsFarSprite(), new Color(1f, 1f, 1f, 0.78f), new Vector2(2400f, 1600f), out _);
        _starsNearRect = CreateBackgroundImage("Stars Near", backgroundRoot.transform, GetSpaceStarsNearSprite(), new Color(1f, 1f, 1f, 0.94f), new Vector2(2500f, 1700f), out _);

        var vignette = CreatePanel("Vignette", parent, Vector2.zero, new Vector2(2200f, 1400f), new Color(0.02f, 0.01f, 0.07f, 0.42f));
        vignette.transform.SetAsFirstSibling();
        var glow = CreatePanel("Glow", parent, Vector2.zero, new Vector2(1600f, 820f), new Color(0.08f, 0.02f, 0.14f, 0.42f));
        glow.transform.SetAsFirstSibling();
    }

    private void UpdateBackgroundAnimation()
    {
        _backgroundTime += Time.unscaledDeltaTime;

        if (_nebulaRect != null)
        {
            _nebulaRect.anchoredPosition = new Vector2(
                Mathf.Sin(_backgroundTime * 0.11f) * 34f,
                Mathf.Cos(_backgroundTime * 0.09f) * 22f);
        }

        if (_nebulaImage != null)
        {
            var pulse = 0.92f + Mathf.Sin(_backgroundTime * 0.35f) * 0.06f;
            _nebulaImage.color = new Color(pulse, pulse, pulse, 0.96f);
        }

        if (_starsFarRect != null)
        {
            _starsFarRect.anchoredPosition = new Vector2(
                Mathf.Repeat(_backgroundTime * 18f, 240f) - 120f,
                Mathf.Sin(_backgroundTime * 0.18f) * 12f);
        }

        if (_starsNearRect != null)
        {
            _starsNearRect.anchoredPosition = new Vector2(
                Mathf.Repeat(_backgroundTime * 34f, 320f) - 160f,
                Mathf.Cos(_backgroundTime * 0.22f) * 18f);
        }
    }

    private void CreateLevelMap(Transform parent)
    {
        var mapRoot = new GameObject("Level Map");
        mapRoot.transform.SetParent(parent, false);
        var mapRect = mapRoot.AddComponent<RectTransform>();
        mapRect.sizeDelta = new Vector2(1300f, 520f);
        mapRect.anchoredPosition = new Vector2(0f, 20f);

        var frame = mapRoot.gameObject.AddComponent<Image>();
        frame.color = new Color(0.03f, 0.02f, 0.09f, 0.32f);
        frame.raycastTarget = false;

        DrawRoads(mapRect);

        for (var i = 0; i < LevelNodePositions.Length; i++)
        {
            CreateLevelNode(mapRect, i + 1, LevelNodePositions[i]);
        }

        _selectionText = CreateText("Selection", mapRect, new Vector2(0f, -210f), new Vector2(700f, 60f), 30, string.Empty);
        _selectionText.alignment = TextAnchor.MiddleCenter;
        _selectionText.color = new Color(0.96f, 0.98f, 1f, 1f);
    }

    private void DrawRoads(RectTransform parent)
    {
        for (var i = 0; i < LevelNodePositions.Length - 1; i++)
        {
            DrawWavyRoad(parent, LevelNodePositions[i], LevelNodePositions[i + 1], i);
        }
    }

    private void DrawWavyRoad(RectTransform parent, Vector2 start, Vector2 end, int seed)
    {
        const int segments = 14;
        Vector2 previousPoint = start;

        for (var i = 1; i <= segments; i++)
        {
            var t = i / (float)segments;
            var point = Vector2.Lerp(start, end, t);
            point.y += Mathf.Sin((t + seed * 0.17f) * Mathf.PI * 2f) * 26f;
            CreateRoadSegment(parent, previousPoint, point, new Color(0.1f, 0.95f, 1f, 0.95f), 18f);
            CreateRoadSegment(parent, previousPoint, point, new Color(1f, 0.24f, 0.78f, 0.82f), 8f);
            previousPoint = point;
        }
    }

    private void CreateRoadSegment(RectTransform parent, Vector2 start, Vector2 end, Color color, float thickness)
    {
        var roadObject = new GameObject("Road Segment");
        roadObject.transform.SetParent(parent, false);

        var rect = roadObject.AddComponent<RectTransform>();
        var direction = end - start;
        rect.sizeDelta = new Vector2(direction.magnitude, thickness);
        rect.anchoredPosition = (start + end) * 0.5f;
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);

        var image = roadObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private void CreateLevelNode(RectTransform parent, int levelNumber, Vector2 position)
    {
        var nodeObject = new GameObject("Level " + levelNumber);
        nodeObject.transform.SetParent(parent, false);

        var rect = nodeObject.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(116f, 116f);
        rect.anchoredPosition = position;

        var image = nodeObject.AddComponent<Image>();
        image.sprite = GetCircleSprite();
        image.type = Image.Type.Simple;
        image.color = GetNodeColor(levelNumber);

        var button = nodeObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => SelectLevel(levelNumber));

        var outlineObject = new GameObject("Outline");
        outlineObject.transform.SetParent(nodeObject.transform, false);
        var outlineRect = outlineObject.AddComponent<RectTransform>();
        outlineRect.sizeDelta = new Vector2(132f, 132f);
        var outlineImage = outlineObject.AddComponent<Image>();
        outlineImage.sprite = GetCircleSprite();
        outlineImage.type = Image.Type.Simple;
        outlineImage.color = new Color(0.1f, 0.95f, 1f, 0.4f);
        outlineImage.raycastTarget = false;
        outlineObject.transform.SetAsFirstSibling();

        var label = CreateText("Label", nodeObject.transform, Vector2.zero, rect.sizeDelta, 34, levelNumber.ToString());
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;

        _levelNodeViews[levelNumber] = new LevelNodeView
        {
            Rect = rect,
            FillImage = image,
            OutlineImage = outlineImage,
            Label = label
        };
    }

    private void CreateStartButton(Transform parent)
    {
        var buttonObject = new GameObject("Start Button");
        buttonObject.transform.SetParent(parent, false);

        var rectTransform = buttonObject.AddComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(360f, 110f);
        rectTransform.anchoredPosition = new Vector2(0f, -310f);

        var image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.08f, 0.82f, 1f, 1f);

        _startButtonRect = rectTransform;

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(LoadGameplayScene);

        var buttonText = CreateText("Label", buttonObject.transform, Vector2.zero, rectTransform.sizeDelta, 42, "START");
        buttonText.alignment = TextAnchor.MiddleCenter;
        buttonText.color = new Color(0.03f, 0.04f, 0.08f, 1f);
    }

    private void SelectLevel(int levelNumber)
    {
        _selectedLevel = levelNumber;
        PlayerPrefs.SetInt(SelectedLevelKey, _selectedLevel);
        PlayerPrefs.Save();
        RefreshSelectedLevelUi();
    }

    private void RefreshSelectedLevelUi()
    {
        if (_selectionText != null)
        {
            _selectionText.text = "Selected Level " + _selectedLevel;
        }

        foreach (var entry in _levelNodeViews)
        {
            var isSelected = entry.Key == _selectedLevel;
            var nodeView = entry.Value;
            if (nodeView == null)
            {
                continue;
            }

            if (nodeView.Rect != null)
            {
                nodeView.Rect.localScale = isSelected ? Vector3.one * 1.12f : Vector3.one;
            }

            if (nodeView.FillImage != null)
            {
                nodeView.FillImage.color = isSelected
                    ? Color.Lerp(GetNodeColor(entry.Key), Color.white, 0.28f)
                    : GetNodeColor(entry.Key);
            }

            if (nodeView.OutlineImage != null)
            {
                nodeView.OutlineImage.color = isSelected
                    ? new Color(1f, 0.95f, 0.6f, 0.9f)
                    : new Color(0.1f, 0.95f, 1f, 0.4f);
            }

            if (nodeView.Label != null)
            {
                nodeView.Label.fontSize = isSelected ? 40 : 34;
                nodeView.Label.color = isSelected ? new Color(0.04f, 0.04f, 0.1f, 1f) : new Color(0.96f, 0.98f, 1f, 1f);
            }
        }
    }

    private static Color GetNodeColor(int levelNumber)
    {
        switch (levelNumber)
        {
            case 1:
                return new Color(0.1f, 0.95f, 1f, 1f);
            case 2:
                return new Color(1f, 0.24f, 0.78f, 1f);
            case 3:
                return new Color(1f, 0.68f, 0.18f, 1f);
            case 4:
                return new Color(0.76f, 0.42f, 1f, 1f);
            default:
                return new Color(0.18f, 1f, 0.66f, 1f);
        }
    }

    private static Image CreatePanel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        var panelObject = new GameObject(name);
        panelObject.transform.SetParent(parent, false);

        var rect = panelObject.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var image = panelObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateBackgroundImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, out Image image)
    {
        var panelObject = new GameObject(name);
        panelObject.transform.SetParent(parent, false);

        var rect = panelObject.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;

        image = panelObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return rect;
    }

    private static Sprite GetCircleSprite()
    {
        if (_circleSprite != null)
        {
            return _circleSprite;
        }

        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        var radius = size * 0.5f - 2f;
        var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        var clear = new Color(1f, 1f, 1f, 0f);
        var solid = Color.white;

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var pixelCenter = new Vector2(x, y);
                var distance = Vector2.Distance(pixelCenter, center);
                texture.SetPixel(x, y, distance <= radius ? solid : clear);
            }
        }

        texture.Apply();
        _circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return _circleSprite;
    }

    private static Sprite GetSpaceNebulaSprite()
    {
        if (_spaceNebulaSprite != null)
        {
            return _spaceNebulaSprite;
        }

        _spaceNebulaSprite = CreateSpaceNebulaSprite(512);
        return _spaceNebulaSprite;
    }

    private static Sprite GetSpaceStarsFarSprite()
    {
        if (_spaceStarsFarSprite != null)
        {
            return _spaceStarsFarSprite;
        }

        _spaceStarsFarSprite = CreateStarfieldSprite(512, 120, new Color(0.48f, 0.82f, 1f, 1f), 0.5f, 2);
        return _spaceStarsFarSprite;
    }

    private static Sprite GetSpaceStarsNearSprite()
    {
        if (_spaceStarsNearSprite != null)
        {
            return _spaceStarsNearSprite;
        }

        _spaceStarsNearSprite = CreateStarfieldSprite(512, 84, new Color(1f, 0.52f, 0.92f, 1f), 0.9f, 4);
        return _spaceStarsNearSprite;
    }

    private static Sprite CreateSpaceNebulaSprite(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = new Vector2(size * 0.5f, size * 0.5f);

        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                var uv = new Vector2(x / (float)size, y / (float)size);
                var radial = Vector2.Distance(new Vector2(x, y), center) / (size * 0.6f);
                var core = Mathf.Clamp01(1f - radial);
                var noiseA = Mathf.PerlinNoise(uv.x * 3.4f + 0.3f, uv.y * 4.1f + 1.2f);
                var noiseB = Mathf.PerlinNoise(uv.x * 7.1f + 2.4f, uv.y * 6.3f + 3.2f);
                var density = Mathf.Clamp01(core * 0.52f + noiseA * 0.3f + noiseB * 0.18f);
                var color = new Color(0.02f, 0.01f, 0.09f, 1f)
                    + new Color(0.78f, 0.18f, 0.82f, 1f) * (density * 0.42f)
                    + new Color(0.1f, 0.82f, 1f, 1f) * (noiseA * core * 0.28f)
                    + new Color(0.34f, 0.18f, 0.86f, 1f) * (noiseB * 0.18f);
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0u, SpriteMeshType.FullRect);
    }

    private static Sprite CreateStarfieldSprite(int size, int starCount, Color starColor, float minAlpha, int maxRadius)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var clear = new Color(1f, 1f, 1f, 0f);

        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                texture.SetPixel(x, y, clear);
            }
        }

        var previousState = Random.state;
        Random.InitState(size + starCount * 11 + maxRadius * 43);
        for (var i = 0; i < starCount; i++)
        {
            var px = Random.Range(8, size - 8);
            var py = Random.Range(8, size - 8);
            var radius = Random.Range(1, maxRadius + 1);
            var alpha = Random.Range(minAlpha, 1f);

            for (var ox = -radius; ox <= radius; ox++)
            {
                for (var oy = -radius; oy <= radius; oy++)
                {
                    var tx = px + ox;
                    var ty = py + oy;
                    if (tx < 0 || ty < 0 || tx >= size || ty >= size)
                    {
                        continue;
                    }

                    var distance = Mathf.Sqrt((ox * ox) + (oy * oy));
                    if (distance > radius + 0.1f)
                    {
                        continue;
                    }

                    var falloff = 1f - Mathf.Clamp01(distance / Mathf.Max(1f, radius));
                    var color = starColor;
                    color.a = alpha * falloff;
                    var previous = texture.GetPixel(tx, ty);
                    texture.SetPixel(tx, ty, Color.Lerp(previous, color, color.a));
                }
            }
        }

        Random.state = previousState;
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0u, SpriteMeshType.FullRect);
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
        PlayerPrefs.SetInt(SelectedLevelKey, _selectedLevel);
        PlayerPrefs.Save();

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
        Camera.main.backgroundColor = new Color(0.02f, 0.01f, 0.08f, 1f);
    }
}
