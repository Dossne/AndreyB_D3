using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public sealed class MainMenuBootstrap : MonoBehaviour
{
    private enum MenuEventIcon
    {
        Rocket,
        Crown,
        Star,
        Portal
    }

    private sealed class LevelNodeView
    {
        public RectTransform Rect;
        public Image FillImage;
        public Image OutlineImage;
        public Text Label;
        public Vector3 TargetScale;
    }

    private sealed class MenuFlybyShip
    {
        public RectTransform ShipRect;
        public Image ShipImage;
        public RectTransform EngineGlowRect;
        public Image EngineGlowImage;
        public RectTransform TrailGlowRect;
        public Image TrailGlowImage;
        public RectTransform TrailCoreRect;
        public Image TrailCoreImage;
        public float Speed;
        public float DriftAmplitude;
        public float DriftFrequency;
        public float Phase;
        public float StartX;
        public float EndX;
        public float BaseY;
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
    private static Sprite _menuShipSprite;
    private static Sprite _menuGlowSprite;
    private static readonly Dictionary<int, Sprite> _planetSprites = new Dictionary<int, Sprite>();
    private static readonly Dictionary<MenuEventIcon, Sprite> _eventSprites = new Dictionary<MenuEventIcon, Sprite>();
    private readonly Dictionary<int, LevelNodeView> _levelNodeViews = new Dictionary<int, LevelNodeView>();
    private readonly List<MenuFlybyShip> _flybyShips = new List<MenuFlybyShip>();
    private RectTransform _startButtonRect;
    private Text _selectionText;
    private int _selectedLevel = 1;
    private bool _isLoading;
    private const float SelectedNodeScale = 1.32f;
    private const float NodeScaleLerpSpeed = 10f;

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
        UpdateLevelNodeAnimation();
        UpdateFlybyShips();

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
        CreateFlybyLayer(canvasObject.transform);

        var title = CreateText("Title", canvasObject.transform, new Vector2(0f, 350f), new Vector2(900f, 140f), 72, "Terra Adventure");
        title.alignment = TextAnchor.MiddleCenter;
        title.color = new Color(0.98f, 0.98f, 1f, 1f);

        var subtitle = CreateText("Subtitle", canvasObject.transform, new Vector2(0f, 260f), new Vector2(900f, 80f), 28, string.Empty);
        subtitle.alignment = TextAnchor.MiddleCenter;
        subtitle.color = new Color(0.32f, 1f, 0.86f, 1f);

        CreateLevelMap(canvasObject.transform);
        CreateStartButton(canvasObject.transform);
    }

    private void CreateBackground(Transform parent)
    {
        var backplate = CreatePanel("Backplate", parent, Vector2.zero, new Vector2(2200f, 1400f), Color.black);
        backplate.transform.SetAsFirstSibling();

        var gridGlow = CreatePanel("Grid Glow", parent, new Vector2(0f, 20f), new Vector2(1450f, 560f), new Color(0.04f, 0.02f, 0.1f, 1f));
        gridGlow.transform.SetAsFirstSibling();

        var selectionGlow = CreatePanel("Selection Glow", parent, new Vector2(0f, -10f), new Vector2(1520f, 640f), new Color(0.1f, 0.02f, 0.16f, 0.7f));
        selectionGlow.transform.SetAsFirstSibling();
    }

    private void CreateFlybyLayer(Transform parent)
    {
        var layerObject = new GameObject("Flyby Layer");
        layerObject.transform.SetParent(parent, false);

        var layerRect = layerObject.AddComponent<RectTransform>();
        layerRect.anchorMin = Vector2.zero;
        layerRect.anchorMax = Vector2.one;
        layerRect.offsetMin = Vector2.zero;
        layerRect.offsetMax = Vector2.zero;

        CreateFlybyShip(layerRect, new Color(0.18f, 0.92f, 1f, 1f), 0f, -170f, 240f, 34f);
        CreateFlybyShip(layerRect, new Color(1f, 0.16f, 0.72f, 1f), 0.9f, -30f, 300f, 28f);
        CreateFlybyShip(layerRect, new Color(1f, 0.78f, 0.18f, 1f), 1.8f, 140f, 220f, 24f);
    }

    private void CreateFlybyShip(RectTransform parent, Color shipColor, float phase, float baseY, float speed, float driftAmplitude)
    {
        var trailGlowObject = new GameObject("Trail Glow");
        trailGlowObject.transform.SetParent(parent, false);
        var trailGlowRect = trailGlowObject.AddComponent<RectTransform>();
        trailGlowRect.sizeDelta = new Vector2(156f, 18f);
        trailGlowRect.anchoredPosition = new Vector2(-1200f, baseY);
        var trailGlowImage = trailGlowObject.AddComponent<Image>();
        trailGlowImage.sprite = GetMenuGlowSprite();
        trailGlowImage.color = new Color(
            Mathf.Lerp(shipColor.r, 1f, 0.38f),
            Mathf.Lerp(shipColor.g, 1f, 0.38f),
            Mathf.Lerp(shipColor.b, 1f, 0.38f),
            0.34f);
        trailGlowImage.raycastTarget = false;

        var trailCoreObject = new GameObject("Trail Core");
        trailCoreObject.transform.SetParent(parent, false);
        var trailCoreRect = trailCoreObject.AddComponent<RectTransform>();
        trailCoreRect.sizeDelta = new Vector2(90f, 7f);
        trailCoreRect.anchoredPosition = new Vector2(-1200f, baseY);
        var trailCoreImage = trailCoreObject.AddComponent<Image>();
        trailCoreImage.sprite = GetMenuGlowSprite();
        trailCoreImage.color = new Color(
            Mathf.Lerp(shipColor.r, 1f, 0.12f),
            Mathf.Lerp(shipColor.g, 1f, 0.12f),
            Mathf.Lerp(shipColor.b, 1f, 0.12f),
            1f);
        trailCoreImage.raycastTarget = false;

        var engineGlowObject = new GameObject("Engine Glow");
        engineGlowObject.transform.SetParent(parent, false);
        var engineGlowRect = engineGlowObject.AddComponent<RectTransform>();
        engineGlowRect.sizeDelta = new Vector2(28f, 28f);
        engineGlowRect.anchoredPosition = new Vector2(-1200f, baseY);
        var engineGlowImage = engineGlowObject.AddComponent<Image>();
        engineGlowImage.sprite = GetMenuGlowSprite();
        engineGlowImage.color = Color.Lerp(shipColor, Color.white, 0.45f);
        engineGlowImage.raycastTarget = false;

        var shipObject = new GameObject("Flyby Ship");
        shipObject.transform.SetParent(parent, false);
        var shipRect = shipObject.AddComponent<RectTransform>();
        shipRect.sizeDelta = new Vector2(84f, 42f);
        shipRect.anchoredPosition = new Vector2(-1220f - phase * 260f, baseY);

        var shipImage = shipObject.AddComponent<Image>();
        shipImage.sprite = GetMenuShipSprite();
        shipImage.color = shipColor;
        shipImage.raycastTarget = false;

        _flybyShips.Add(new MenuFlybyShip
        {
            ShipRect = shipRect,
            ShipImage = shipImage,
            EngineGlowRect = engineGlowRect,
            EngineGlowImage = engineGlowImage,
            TrailGlowRect = trailGlowRect,
            TrailGlowImage = trailGlowImage,
            TrailCoreRect = trailCoreRect,
            TrailCoreImage = trailCoreImage,
            Speed = speed,
            DriftAmplitude = driftAmplitude,
            DriftFrequency = 0.8f + phase * 0.28f,
            Phase = phase,
            StartX = -1280f,
            EndX = 1280f,
            BaseY = baseY
        });
    }

    private void CreateLevelMap(Transform parent)
    {
        var mapRoot = new GameObject("Level Map");
        mapRoot.transform.SetParent(parent, false);
        var mapRect = mapRoot.AddComponent<RectTransform>();
        mapRect.sizeDelta = new Vector2(1300f, 520f);
        mapRect.anchoredPosition = new Vector2(0f, 20f);

        DrawRoads(mapRect);

        for (var i = 0; i < LevelNodePositions.Length; i++)
        {
            CreateLevelNode(mapRect, i + 1, LevelNodePositions[i]);
        }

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
            CreateRoadSegment(parent, previousPoint, point, new Color(1f, 0.34f, 0.12f, 0.42f), 22f);
            CreateRoadSegment(parent, previousPoint, point, new Color(1f, 0.62f, 0.12f, 0.9f), 12f);
            CreateRoadSegment(parent, previousPoint, point, new Color(1f, 0.94f, 0.72f, 0.98f), 5f);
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
        image.sprite = GetPlanetSprite(levelNumber);
        image.type = Image.Type.Simple;
        image.color = new Color(0.9f, 0.9f, 0.94f, 1f);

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
        outlineImage.color = new Color(0f, 0f, 0f, 0f);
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
        image.color = new Color(0.08f, 0.92f, 0.7f, 1f);

        _startButtonRect = rectTransform;

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(LoadGameplayScene);

        var buttonText = CreateText("Label", buttonObject.transform, Vector2.zero, rectTransform.sizeDelta, 42, "START");
        buttonText.alignment = TextAnchor.MiddleCenter;
        buttonText.color = new Color(0.02f, 0.04f, 0.08f, 1f);

        CreateEventCards(parent);
    }

    private void CreateEventCards(Transform parent)
    {
        CreateEventCard(parent, new Vector2(-430f, -265f), new Color(1f, 0.22f, 0.66f, 1f), new Color(1f, 0.74f, 0.24f, 1f), "Nova\nRush", MenuEventIcon.Rocket);
        CreateEventCard(parent, new Vector2(-620f, -345f), new Color(0.12f, 1f, 0.78f, 1f), new Color(0.2f, 0.88f, 1f, 1f), "Star\nVault", MenuEventIcon.Star);
        CreateEventCard(parent, new Vector2(430f, -265f), new Color(1f, 0.74f, 0.18f, 1f), new Color(1f, 0.46f, 0.12f, 1f), "Orbit\nKing", MenuEventIcon.Crown);
        CreateEventCard(parent, new Vector2(620f, -345f), new Color(0.54f, 0.28f, 1f, 1f), new Color(0.18f, 1f, 0.9f, 1f), "Warp\nGate", MenuEventIcon.Portal);
    }

    private void CreateEventCard(Transform parent, Vector2 anchoredPosition, Color primaryColor, Color accentColor, string title, MenuEventIcon icon)
    {
        var cardObject = new GameObject(title.Replace("\n", " ") + " Event");
        cardObject.transform.SetParent(parent, false);

        var cardRect = cardObject.AddComponent<RectTransform>();
        cardRect.sizeDelta = new Vector2(150f, 186f);
        cardRect.anchoredPosition = anchoredPosition;

        var glow = CreatePanel("Glow", cardObject.transform, Vector2.zero, new Vector2(182f, 214f), new Color(primaryColor.r, primaryColor.g, primaryColor.b, 0.18f));
        glow.transform.SetAsFirstSibling();

        var frame = CreatePanel("Frame", cardObject.transform, Vector2.zero, cardRect.sizeDelta, new Color(0.07f, 0.03f, 0.14f, 0.98f));
        frame.rectTransform.SetAsFirstSibling();

        var innerPanel = CreatePanel("Inner Panel", cardObject.transform, new Vector2(0f, -4f), new Vector2(134f, 158f), new Color(0.12f, 0.05f, 0.2f, 0.94f));
        innerPanel.rectTransform.SetAsLastSibling();

        var stripe = CreatePanel("Stripe", cardObject.transform, new Vector2(0f, 67f), new Vector2(150f, 32f), primaryColor);
        stripe.rectTransform.SetAsLastSibling();

        var stripeGlow = CreatePanel("Stripe Glow", cardObject.transform, new Vector2(0f, 67f), new Vector2(126f, 16f), new Color(accentColor.r, accentColor.g, accentColor.b, 0.34f));
        stripeGlow.rectTransform.SetAsLastSibling();

        var orbGlow = CreatePanel("Orb Glow", cardObject.transform, new Vector2(0f, 14f), new Vector2(86f, 86f), new Color(primaryColor.r, primaryColor.g, primaryColor.b, 0.22f));
        orbGlow.rectTransform.SetAsLastSibling();

        var orb = CreatePanel("Orb", cardObject.transform, new Vector2(0f, 14f), new Vector2(72f, 72f), new Color(0.16f, 0.07f, 0.24f, 1f));
        orb.rectTransform.SetAsLastSibling();

        var iconObject = new GameObject("Icon");
        iconObject.transform.SetParent(cardObject.transform, false);
        var iconRect = iconObject.AddComponent<RectTransform>();
        iconRect.sizeDelta = new Vector2(76f, 76f);
        iconRect.anchoredPosition = new Vector2(0f, 14f);

        var iconImage = iconObject.AddComponent<Image>();
        iconImage.sprite = GetEventIconSprite(icon);
        iconImage.color = Color.white;
        iconImage.raycastTarget = false;

        var titleText = CreateText("Title", cardObject.transform, new Vector2(0f, -56f), new Vector2(132f, 50f), 24, title);
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.color = accentColor;
        titleText.fontStyle = FontStyle.Bold;

        var chip = CreatePanel("Chip", cardObject.transform, new Vector2(0f, 67f), new Vector2(122f, 18f), new Color(1f, 1f, 1f, 0.14f));
        chip.rectTransform.SetAsLastSibling();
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
                nodeView.TargetScale = isSelected ? Vector3.one * SelectedNodeScale : Vector3.one;
            }

            if (nodeView.FillImage != null)
            {
                nodeView.FillImage.color = isSelected
                    ? Color.white
                    : new Color(0.9f, 0.9f, 0.94f, 1f);
            }

            if (nodeView.OutlineImage != null)
            {
                nodeView.OutlineImage.color = new Color(0f, 0f, 0f, 0f);
            }

            if (nodeView.Label != null)
            {
                nodeView.Label.fontSize = isSelected ? 40 : 34;
                nodeView.Label.color = isSelected ? new Color(0.04f, 0.02f, 0.08f, 1f) : new Color(0.98f, 0.98f, 1f, 1f);
            }
        }
    }

    private void UpdateLevelNodeAnimation()
    {
        var blend = Mathf.Clamp01(Time.unscaledDeltaTime * NodeScaleLerpSpeed);
        foreach (var entry in _levelNodeViews)
        {
            var nodeView = entry.Value;
            if (nodeView == null || nodeView.Rect == null)
            {
                continue;
            }

            if (nodeView.TargetScale == Vector3.zero)
            {
                nodeView.TargetScale = Vector3.one;
            }

            nodeView.Rect.localScale = Vector3.Lerp(nodeView.Rect.localScale, nodeView.TargetScale, blend);
        }
    }

    private void UpdateFlybyShips()
    {
        if (_flybyShips.Count == 0)
        {
            return;
        }

        var time = Time.unscaledTime;
        var deltaTime = Time.unscaledDeltaTime;
        foreach (var ship in _flybyShips)
        {
            if (ship == null || ship.ShipRect == null)
            {
                continue;
            }

            var position = ship.ShipRect.anchoredPosition;
            position.x += ship.Speed * deltaTime;
            position.y = ship.BaseY + Mathf.Sin(time * ship.DriftFrequency + ship.Phase) * ship.DriftAmplitude;

            if (position.x > ship.EndX)
            {
                position.x = ship.StartX;
            }

            ship.ShipRect.anchoredPosition = position;

            var glowWidth = 148f + Mathf.Sin(time * 4.2f + ship.Phase) * 14f;
            ship.TrailGlowRect.sizeDelta = new Vector2(glowWidth, 14f);
            ship.TrailGlowRect.anchoredPosition = position + new Vector2(-glowWidth * 0.5f, 0f);

            var coreWidth = 88f + Mathf.Sin(time * 5.1f + ship.Phase) * 8f;
            ship.TrailCoreRect.sizeDelta = new Vector2(coreWidth, 5f);
            ship.TrailCoreRect.anchoredPosition = position + new Vector2(-coreWidth * 0.52f, 0f);

            var pulse = 0.94f + Mathf.Sin(time * 5.6f + ship.Phase) * 0.06f;
            ship.ShipRect.localScale = Vector3.one * pulse;

            if (ship.EngineGlowRect != null)
            {
                ship.EngineGlowRect.anchoredPosition = position + new Vector2(-34f, 0f);
                var enginePulse = 0.82f + Mathf.Sin(time * 8f + ship.Phase) * 0.1f;
                ship.EngineGlowRect.localScale = Vector3.one * enginePulse;
            }
        }
    }

    private static Color GetNodeColor(int levelNumber)
    {
        switch (levelNumber)
        {
            case 1:
                return new Color(0.18f, 0.92f, 1f, 1f);
            case 2:
                return new Color(1f, 0.14f, 0.72f, 1f);
            case 3:
                return new Color(1f, 0.78f, 0.12f, 1f);
            case 4:
                return new Color(0.56f, 0.24f, 1f, 1f);
            default:
                return new Color(0.12f, 1f, 0.72f, 1f);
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

    private static Sprite GetPlanetSprite(int levelNumber)
    {
        if (_planetSprites.TryGetValue(levelNumber, out var cachedSprite) && cachedSprite != null)
        {
            return cachedSprite;
        }

        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        var radius = size * 0.44f;
        var clear = new Color(1f, 1f, 1f, 0f);
        var baseColor = GetNodeColor(levelNumber);
        var darkColor = Color.Lerp(baseColor, Color.black, 0.55f);
        var accentColor = Color.Lerp(baseColor, Color.white, 0.42f);
        var glowColor = Color.Lerp(baseColor, Color.white, 0.2f);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var pixel = new Vector2(x, y);
                var offset = pixel - center;
                var distance = offset.magnitude;
                if (distance > radius)
                {
                    texture.SetPixel(x, y, clear);
                    continue;
                }

                var normalized = distance / radius;
                var light = Mathf.Clamp01(1.08f - normalized * 0.95f);
                var shade = Vector2.Dot(offset.normalized, new Vector2(-0.55f, 0.8f));
                var color = Color.Lerp(darkColor, baseColor, light);
                color = Color.Lerp(color, accentColor, Mathf.Clamp01((shade + 1f) * 0.34f));

                var bandA = Mathf.Sin((y + levelNumber * 9f) * 0.14f) * 0.5f + 0.5f;
                var bandB = Mathf.Sin((x * 0.11f) + (y * 0.07f) + levelNumber) * 0.5f + 0.5f;
                if (bandA > 0.76f)
                {
                    color = Color.Lerp(color, accentColor, 0.28f);
                }

                if (bandB > 0.84f && normalized < 0.72f)
                {
                    color = Color.Lerp(color, glowColor, 0.36f);
                }

                if (normalized > 0.9f)
                {
                    color = Color.Lerp(color, Color.black, 0.32f);
                }

                if (offset.x < -radius * 0.18f && offset.y > radius * 0.12f && normalized < 0.68f)
                {
                    color = Color.Lerp(color, Color.white, 0.18f);
                }

                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        _planetSprites[levelNumber] = sprite;
        return sprite;
    }

    private static Sprite GetMenuShipSprite()
    {
        if (_menuShipSprite != null)
        {
            return _menuShipSprite;
        }

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var clear = new Color(1f, 1f, 1f, 0f);
        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                texture.SetPixel(x, y, clear);
            }
        }

        var white = Color.white;
        for (var x = 18; x <= 57; x++)
        {
            var progress = (x - 18f) / 39f;
            var width = Mathf.RoundToInt(Mathf.Lerp(2f, 14f, progress));
            if (x > 46)
            {
                width = Mathf.RoundToInt(Mathf.Lerp(14f, 2f, (x - 46f) / 11f));
            }

            for (var y = 24 - width; y <= 24 + width; y++)
            {
                texture.SetPixel(x, y + 8, white);
            }
        }

        for (var x = 6; x <= 24; x++)
        {
            var wingHeight = Mathf.Max(2, 10 - Mathf.Abs(x - 16));
            for (var y = 32 - wingHeight; y <= 32 + wingHeight; y++)
            {
                texture.SetPixel(x, y, white);
            }
        }

        for (var x = 10; x <= 24; x++)
        {
            var offset = Mathf.RoundToInt((x - 10) * 0.65f);
            texture.SetPixel(x, 16 + offset, clear);
            texture.SetPixel(x, 48 - offset, clear);
        }

        for (var x = 0; x <= 12; x++)
        {
            var finHeight = Mathf.Max(1, 6 - Mathf.Abs(x - 8));
            for (var y = 32 - finHeight; y <= 32 + finHeight; y++)
            {
                texture.SetPixel(x, y, white);
            }
        }

        for (var x = 12; x <= 26; x++)
        {
            texture.SetPixel(x, 27, clear);
            texture.SetPixel(x, 37, clear);
        }

        for (var x = 24; x <= 42; x++)
        {
            var canopyWidth = Mathf.Max(1, 4 - Mathf.Abs(x - 33) / 3);
            for (var y = 32 - canopyWidth; y <= 32 + canopyWidth; y++)
            {
                texture.SetPixel(x, y, clear);
            }
        }

        for (var x = 46; x <= 60; x++)
        {
            texture.SetPixel(x, 32, clear);
        }

        for (var x = 48; x <= 57; x++)
        {
            texture.SetPixel(x, 25, clear);
            texture.SetPixel(x, 39, clear);
        }

        for (var y = 28; y <= 36; y++)
        {
            texture.SetPixel(14, y, clear);
            texture.SetPixel(16, y, clear);
        }

        texture.Apply();
        _menuShipSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size,
            0u,
            SpriteMeshType.FullRect);
        return _menuShipSprite;
    }

    private static Sprite GetMenuGlowSprite()
    {
        if (_menuGlowSprite != null)
        {
            return _menuGlowSprite;
        }

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = (size - 1) * 0.5f;
        var radius = size * 0.44f;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        var clear = new Color(1f, 1f, 1f, 0f);
        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                var alpha = Mathf.Clamp01(1f - (distance / radius));
                texture.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
            }
        }

        texture.Apply();
        _menuGlowSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size,
            0u,
            SpriteMeshType.FullRect);
        return _menuGlowSprite;
    }

    private static Sprite GetEventIconSprite(MenuEventIcon icon)
    {
        if (_eventSprites.TryGetValue(icon, out var cachedSprite) && cachedSprite != null)
        {
            return cachedSprite;
        }

        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        var clear = new Color(1f, 1f, 1f, 0f);
        var outline = new Color(1f, 0.96f, 0.82f, 1f);
        var fill = new Color(1f, 0.66f, 0.22f, 1f);
        var glow = new Color(1f, 0.14f, 0.72f, 1f);
        var cyan = new Color(0.18f, 1f, 0.92f, 1f);
        var gold = new Color(1f, 0.84f, 0.26f, 1f);
        var deep = new Color(0.18f, 0.06f, 0.28f, 1f);
        var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                texture.SetPixel(x, y, clear);
            }
        }

        switch (icon)
        {
            case MenuEventIcon.Rocket:
                DrawDiamond(texture, center + new Vector2(0f, 8f), 20f, outline, fill);
                FillRect(texture, center + new Vector2(0f, 8f), 8f, 20f, deep);
                DrawTriangle(texture, center + new Vector2(0f, -20f), 20f, 28f, glow);
                DrawTriangle(texture, center + new Vector2(-17f, 2f), 10f, 18f, cyan);
                DrawTriangle(texture, center + new Vector2(17f, 2f), 10f, 18f, cyan);
                break;
            case MenuEventIcon.Crown:
                DrawCrown(texture, center + new Vector2(0f, 2f), outline, gold, glow);
                DrawDiamond(texture, center + new Vector2(0f, 8f), 8f, outline, cyan);
                break;
            case MenuEventIcon.Star:
                DrawStar(texture, center, 26f, 12f, outline, cyan);
                DrawDiamond(texture, center, 8f, outline, fill);
                break;
            default:
                DrawRing(texture, center, 24f, 12f, glow, cyan);
                DrawRing(texture, center, 14f, 9f, new Color(1f, 0.62f, 0.2f, 1f), new Color(1f, 0.9f, 0.7f, 1f));
                DrawDiamond(texture, center, 10f, outline, fill);
                break;
        }

        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        _eventSprites[icon] = sprite;
        return sprite;
    }

    private static void DrawDiamond(Texture2D texture, Vector2 center, float radius, Color outline, Color fill)
    {
        for (var y = 0; y < texture.height; y++)
        {
            for (var x = 0; x < texture.width; x++)
            {
                var offset = new Vector2(x, y) - center;
                var manhattan = Mathf.Abs(offset.x) + Mathf.Abs(offset.y);
                if (manhattan <= radius)
                {
                    var t = Mathf.InverseLerp(radius, 0f, manhattan);
                    texture.SetPixel(x, y, Color.Lerp(outline, fill, t));
                }
            }
        }
    }

    private static void DrawTriangle(Texture2D texture, Vector2 center, float halfWidth, float height, Color color)
    {
        var top = center + new Vector2(0f, height * 0.5f);
        var left = center + new Vector2(-halfWidth, -height * 0.5f);
        var right = center + new Vector2(halfWidth, -height * 0.5f);

        for (var y = 0; y < texture.height; y++)
        {
            for (var x = 0; x < texture.width; x++)
            {
                var p = new Vector2(x, y);
                if (PointInTriangle(p, top, left, right))
                {
                    texture.SetPixel(x, y, color);
                }
            }
        }
    }

    private static void DrawStar(Texture2D texture, Vector2 center, float outerRadius, float innerRadius, Color outline, Color fill)
    {
        var points = new Vector2[10];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = Mathf.Deg2Rad * (-90f + i * 36f);
            var radius = (i & 1) == 0 ? outerRadius : innerRadius;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        FillPolygon(texture, points, outline, fill, center);
    }

    private static void DrawCrown(Texture2D texture, Vector2 center, Color outline, Color fill, Color glow)
    {
        DrawTriangle(texture, center + new Vector2(-18f, 8f), 10f, 24f, outline);
        DrawTriangle(texture, center + new Vector2(0f, 14f), 12f, 30f, glow);
        DrawTriangle(texture, center + new Vector2(18f, 8f), 10f, 24f, outline);
        FillRect(texture, center + new Vector2(0f, -12f), 34f, 12f, fill);
    }

    private static void DrawRing(Texture2D texture, Vector2 center, float outerRadius, float innerRadius, Color outerColor, Color innerColor)
    {
        for (var y = 0; y < texture.height; y++)
        {
            for (var x = 0; x < texture.width; x++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), center);
                if (distance <= outerRadius && distance >= innerRadius)
                {
                    var t = Mathf.InverseLerp(outerRadius, innerRadius, distance);
                    texture.SetPixel(x, y, Color.Lerp(outerColor, innerColor, t));
                }
            }
        }
    }

    private static void FillRect(Texture2D texture, Vector2 center, float width, float height, Color color)
    {
        var minX = Mathf.RoundToInt(center.x - width * 0.5f);
        var maxX = Mathf.RoundToInt(center.x + width * 0.5f);
        var minY = Mathf.RoundToInt(center.y - height * 0.5f);
        var maxY = Mathf.RoundToInt(center.y + height * 0.5f);

        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                if (x >= 0 && x < texture.width && y >= 0 && y < texture.height)
                {
                    texture.SetPixel(x, y, color);
                }
            }
        }
    }

    private static void FillPolygon(Texture2D texture, Vector2[] points, Color edgeColor, Color fillColor, Vector2 center)
    {
        for (var y = 0; y < texture.height; y++)
        {
            for (var x = 0; x < texture.width; x++)
            {
                var p = new Vector2(x, y);
                if (!PointInPolygon(points, p))
                {
                    continue;
                }

                var distance = Vector2.Distance(p, center);
                var t = Mathf.Clamp01(distance / 28f);
                texture.SetPixel(x, y, Color.Lerp(fillColor, edgeColor, t));
            }
        }
    }

    private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        var s1 = c.y - a.y;
        var s2 = c.x - a.x;
        var s3 = b.y - a.y;
        var s4 = p.y - a.y;

        var w1 = (a.x * s1 + s4 * s2 - p.x * s1) / (s3 * s2 - (b.x - a.x) * s1);
        var w2 = (s4 - w1 * s3) / s1;
        return w1 >= 0f && w2 >= 0f && (w1 + w2) <= 1f;
    }

    private static bool PointInPolygon(IReadOnlyList<Vector2> polygon, Vector2 point)
    {
        var isInside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var pi = polygon[i];
            var pj = polygon[j];
            if (((pi.y > point.y) != (pj.y > point.y)) &&
                point.x < (pj.x - pi.x) * (point.y - pi.y) / (pj.y - pi.y) + pi.x)
            {
                isInside = !isInside;
            }
        }

        return isInside;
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
        Camera.main.backgroundColor = Color.black;
    }
}
