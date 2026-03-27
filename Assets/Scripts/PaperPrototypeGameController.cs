using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class PaperPrototypeGameController : MonoBehaviour
{
    private enum EnemyAiPhase
    {
        ExitTerritory,
        SweepSide,
        SweepForward,
        ReturnHome
    }

    private enum EnemyAiStyle
    {
        Cautious,
        Balanced,
        Aggressive,
        Opportunist
    }

    private enum EnemyBrainState
    {
        SpawnRecovery,
        SafeExpand,
        GreedyExpand,
        InterceptEnemyTrail,
        EscapeReturnHome,
        BorderPatrol,
        OpportunisticSteal,
        PanicEvasion
    }

    private enum ExpansionPattern
    {
        MicroLoop,
        MediumHook,
        WideSweep
    }

    private struct EnemyPerception
    {
        public bool IsOutside;
        public bool ImminentDanger;
        public bool HasSafeReturn;
        public bool HasInterceptWindow;
        public float DistanceToHome;
        public float DistanceToNearestEnemy;
        public float DistanceToEnemyTrail;
        public int NearbyEnemyCount;
        public float RiskScore;
        public float ExpandScore;
        public float AttackScore;
        public Vector2Int HomeCell;
        public Vector2Int PatrolCell;
        public Vector2Int ResourceCell;
        public Vector2Int EnemyTrailCell;
        public PaperFaction FocusEnemyFaction;
    }

    private sealed class EnemyAiState
    {
        public EnemyAiStyle Style;
        public EnemyBrainState BrainState;
        public EnemyAiPhase Phase;
        public Vector2Int TargetCell;
        public Vector2Int ExitCell;
        public Vector2Int SideCell;
        public Vector2Int ForwardCell;
        public Vector2Int ReturnCell;
        public Vector2Int ResourceCell;
        public Vector3 LastWorldPosition;
        public float StuckTimer;
        public float StateTimer;
        public float DecisionTimer;
        public float ReactionDelay;
        public float MinStateDuration;
        public float Aggression;
        public float Bravery;
        public float TerritoryGreed;
        public float Unpredictability;
        public float PlayerBias;
        public float RiskScore;
        public float AttackScore;
        public float OpportunityScore;
        public int PlannedTrailLength;
        public int LoopSign;
        public PaperFaction FocusEnemyFaction;
        public string LastMoveCandidate;
        public Vector2 SmoothedDirection;
        public float OutsideTimer;
        public float TargetLockTimer;
        public ExpansionPattern Pattern;
        public Vector2Int LastObservedCell;
        public float SameCellTimer;
        public TextMesh DebugText;
    }

    private sealed class FrontierBattleState
    {
        public PaperFaction FirstFaction;
        public PaperFaction SecondFaction;
        public float TickTimer;
        public TextMesh CounterText;
    }

    private struct FrontierPairInfo
    {
        public PaperFaction FirstFaction;
        public PaperFaction SecondFaction;
        public Vector3 Center;
    }

    private struct EnemyMoveCandidate
    {
        public string Name;
        public Vector2 Direction;
        public float Score;
    }

    private const float InputDeadZone = 0.2f;
    private const float PointerDeltaThreshold = 4f;
    private const float MouseDirectionSmoothness = 0.2f;
    private const int GrowthCost = 1;
    private const float WinCoverageTarget = 0.5f;
    private const float FrontierAttackDrainPerSecond = 1f;
    private const float FrontierAttackTickInterval = 2f;
    private const string MainMenuSceneName = "MainMenu";
    private const float IntroHoldDuration = 1.5f;
    private const float IntroMoveDuration = 1.2f;
    private const float DefaultCameraSize = 6.5f;
    private static readonly Vector3 DefaultCameraPosition = new Vector3(0f, 0f, -10f);
    private const float EnemyStuckReplanDelay = 0.55f;
    private const float EnemySameCellReplanDelay = 0.35f;
    private const float EnemyUnstuckTargetLockDuration = 0.4f;
    private const float EnemyTrailAvoidanceRadius = 2.1f;
    private const float EnemyTrailAvoidanceWeight = 1.35f;
    private const int EnemyLoopSideDistance = 3;
    private const int EnemyLoopForwardPadding = 1;

    private PaperPrototypeBoard _board;
    private PaperPrototypeActor _player;
    private readonly List<PaperPrototypeActor> _enemies = new List<PaperPrototypeActor>();
    private TextMesh _status;
    private TextMesh _resourceCounter;
    private PaperPrototypeVirtualJoystick _virtualJoystick;
    private GameObject _victoryOverlay;
    private GameObject _pauseOverlay;
    private Text _pauseButtonIcon;
    private readonly Dictionary<PaperFaction, TextMesh> _territoryPercentLabels = new Dictionary<PaperFaction, TextMesh>();
    private readonly List<EnemyAiState> _enemyAiStates = new List<EnemyAiState>();
    private readonly List<LineRenderer> _frontierRenderers = new List<LineRenderer>();
    private readonly Dictionary<string, FrontierBattleState> _frontierBattles = new Dictionary<string, FrontierBattleState>();
    private readonly Dictionary<string, Texture2D> _frontierStripeTextures = new Dictionary<string, Texture2D>();
    private readonly HashSet<PaperFaction> _eliminatedFactions = new HashSet<PaperFaction>();
    private Transform _frontierRoot;
    private int? _lastPlayerGrowthRow;
    private readonly Dictionary<PaperFaction, int?> _lastEnemyGrowthRows = new Dictionary<PaperFaction, int?>();
    private Camera _mainCamera;
    private Vector2 _lastMouseScreenPosition;
    private Vector2 _smoothedMouseDirection;
    private Vector3 _introStartCameraPosition;
    private float _introStartCameraSize;
    private float _introTimer;
    private bool _wasMouseDragging;
    private bool _isGameOver;
    private bool _isPaused;
    private bool _isIntroActive;

    public void Initialize(PaperPrototypeBoard board)
    {
        _board = board;
        _mainCamera = Camera.main;
        _player = CreateActor("Player", PaperFaction.Player, board.GetSpawnCell(PaperFaction.Player), new Color(1f, 1f, 1f, 1f));
        CreateEnemyIfActive("Enemy", PaperFaction.Enemy, new Color(1f, 0.34f, 0.78f, 1f), EnemyAiStyle.Cautious);
        CreateEnemyIfActive("Enemy Two", PaperFaction.EnemyTwo, new Color(1f, 0.68f, 0.16f, 1f), EnemyAiStyle.Balanced);
        CreateEnemyIfActive("Enemy Three", PaperFaction.EnemyThree, new Color(0.7f, 0.45f, 1f, 1f), EnemyAiStyle.Aggressive);
        CreateEnemyIfActive("Enemy Four", PaperFaction.EnemyFour, new Color(0.18f, 1f, 0.68f, 1f), EnemyAiStyle.Opportunist);
        CreateFrontierRoot();
        CreateRuntimeUi();
        CreateStatus();
        CreateResourceCounter();
        CreateTerritoryPercentLabels();
        BeginLevelIntro();
    }

    private void Update()
    {
        if (_isGameOver)
        {
            return;
        }

        if (_isIntroActive)
        {
            UpdateLevelIntro();
            UpdateStatus();
            UpdateResourceCounter();
            UpdateTerritoryPercentLabels();
            return;
        }

        if (_isPaused)
        {
            return;
        }

        UpdateEliminations();
        HandlePlayerInput();
        UpdateEnemyDirections(Time.deltaTime);

        _player.Tick(Time.deltaTime);
        for (var i = 0; i < _enemies.Count; i++)
        {
            if (!IsEnemyActive(_enemies[i]))
            {
                continue;
            }

            _enemies[i].Tick(Time.deltaTime);
        }

        var frontierSegments = _board.GetFrontierSegments();
        UpdateFrontierBattles(Time.deltaTime, frontierSegments);
        RefreshFrontiers(frontierSegments);
        UpdateStatus();
        UpdateResourceCounter();
        UpdateTerritoryPercentLabels();
        CheckWinState();
    }

    private void BeginLevelIntro()
    {
        if (_mainCamera == null)
        {
            _isIntroActive = false;
            return;
        }

        if (!_board.TryGetFactionWorldBounds(PaperFaction.Player, out var playerBounds))
        {
            _isIntroActive = false;
            return;
        }

        var aspect = Mathf.Max(0.01f, _mainCamera.aspect);
        var paddedHalfHeight = (playerBounds.size.y * 0.5f) + (_board.CellSize * 1.1f);
        var paddedHalfWidth = (playerBounds.size.x * 0.5f) + (_board.CellSize * 1.1f);
        _introStartCameraSize = Mathf.Max(paddedHalfHeight, paddedHalfWidth / aspect);
        _introStartCameraPosition = new Vector3(playerBounds.center.x, playerBounds.center.y, DefaultCameraPosition.z);
        _introTimer = 0f;
        _isIntroActive = true;

        _mainCamera.orthographicSize = _introStartCameraSize;
        _mainCamera.transform.position = _introStartCameraPosition;
    }

    private void UpdateLevelIntro()
    {
        if (_mainCamera == null)
        {
            _isIntroActive = false;
            return;
        }

        _introTimer += Time.unscaledDeltaTime;
        if (_introTimer <= IntroHoldDuration)
        {
            _mainCamera.transform.position = _introStartCameraPosition;
            _mainCamera.orthographicSize = _introStartCameraSize;
            return;
        }

        var moveProgress = Mathf.Clamp01((_introTimer - IntroHoldDuration) / IntroMoveDuration);
        var easedProgress = Mathf.SmoothStep(0f, 1f, moveProgress);
        _mainCamera.transform.position = Vector3.Lerp(_introStartCameraPosition, DefaultCameraPosition, easedProgress);
        _mainCamera.orthographicSize = Mathf.Lerp(_introStartCameraSize, DefaultCameraSize, easedProgress);

        if (moveProgress >= 1f)
        {
            _isIntroActive = false;
        }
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
            if (!IsEnemyActive(enemy) || enemy == actor)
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
        TryGrowTerritory(actor);
        if (actor != _player)
        {
            var aiState = GetEnemyAiState(actor);
            if (aiState != null)
            {
                SetEnemyBrainState(aiState, EnemyBrainState.SpawnRecovery);
                aiState.TargetCell = actor.SpawnCell;
                aiState.ReturnCell = actor.SpawnCell;
                aiState.ResourceCell = actor.SpawnCell;
                aiState.PlannedTrailLength = 0;
                aiState.OutsideTimer = 0f;
                aiState.TargetLockTimer = 0f;
                aiState.LastObservedCell = actor.CurrentCell;
                aiState.SameCellTimer = 0f;
            }
        }
    }

    public void OnActorRespawned(PaperPrototypeActor actor)
    {
        if (actor == null || actor == _player)
        {
            return;
        }

        var aiState = GetEnemyAiState(actor);
        if (aiState == null)
        {
            return;
        }

        aiState.TargetCell = actor.SpawnCell;
        aiState.ReturnCell = actor.SpawnCell;
        aiState.ResourceCell = actor.SpawnCell;
        aiState.PlannedTrailLength = 0;
        aiState.LastWorldPosition = actor.transform.position;
        aiState.StuckTimer = 0f;
        aiState.DecisionTimer = 0f;
        aiState.SmoothedDirection = Vector2.left;
        aiState.OutsideTimer = 0f;
        aiState.TargetLockTimer = 0f;
        aiState.LastObservedCell = actor.CurrentCell;
        aiState.SameCellTimer = 0f;
        SetEnemyBrainState(aiState, EnemyBrainState.SpawnRecovery);
    }

    private void HandlePlayerInput()
    {
        var direction = _virtualJoystick != null ? _virtualJoystick.Value : Vector2.zero;
        if (direction.magnitude >= InputDeadZone)
        {
            _player.SetMoveDirection(direction);
            return;
        }

        if (TryGetPointerDragDirection(out direction))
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

    private bool TryGetPointerDragDirection(out Vector2 direction)
    {
        direction = Vector2.zero;

        if (Input.touchCount > 0)
        {
            for (var i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    continue;
                }

                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                {
                    continue;
                }

                if (touch.deltaPosition.sqrMagnitude < PointerDeltaThreshold * PointerDeltaThreshold)
                {
                    continue;
                }

                direction = Vector2.ClampMagnitude(touch.deltaPosition / PointerDeltaThreshold, 1f);
                return true;
            }
        }

        if (!Input.GetMouseButton(0))
        {
            _wasMouseDragging = false;
            _smoothedMouseDirection = Vector2.zero;
            return false;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return false;
        }

        var currentMousePosition = (Vector2)Input.mousePosition;
        if (!_wasMouseDragging)
        {
            _wasMouseDragging = true;
            _lastMouseScreenPosition = currentMousePosition;
            _smoothedMouseDirection = Vector2.zero;
            return false;
        }

        var mouseDelta = currentMousePosition - _lastMouseScreenPosition;
        _lastMouseScreenPosition = currentMousePosition;
        if (mouseDelta.sqrMagnitude < PointerDeltaThreshold * PointerDeltaThreshold)
        {
            return false;
        }

        var targetDirection = Vector2.ClampMagnitude(mouseDelta / PointerDeltaThreshold, 1f);
        _smoothedMouseDirection = Vector2.Lerp(_smoothedMouseDirection, targetDirection, MouseDirectionSmoothness);
        direction = Vector2.ClampMagnitude(_smoothedMouseDirection, 1f);
        return true;
    }

    private void UpdateEnemyDirections(float deltaTime)
    {
        for (var i = 0; i < _enemies.Count; i++)
        {
            var enemy = _enemies[i];
            if (!IsEnemyActive(enemy) || enemy.IsRespawning)
            {
                continue;
            }

            var aiState = _enemyAiStates[i];
            UpdateEnemyAi(enemy, aiState, deltaTime);
            if (_board.IsBlocked(aiState.TargetCell))
            {
                aiState.TargetCell = enemy.SpawnCell;
            }

            var perception = BuildEnemyPerception(enemy, aiState);
            var desiredDirection = SelectEnemyMoveDirection(enemy, aiState, perception);
            if (desiredDirection.sqrMagnitude > 0.01f)
            {
                var steeringBlend = 1f - Mathf.Exp(-(5f + aiState.Bravery * 2.5f) * deltaTime);
                aiState.SmoothedDirection = Vector2.Lerp(aiState.SmoothedDirection, desiredDirection.normalized, steeringBlend);
                if (aiState.SmoothedDirection.sqrMagnitude > 0.0001f)
                {
                    enemy.SetMoveDirection(aiState.SmoothedDirection.normalized);
                }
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

    private void CreateEnemy(string actorName, PaperFaction faction, Color color, EnemyAiStyle style)
    {
        var enemy = CreateActor(actorName, faction, _board.GetSpawnCell(faction), color);
        _enemies.Add(enemy);
        var aiState = CreateEnemyAiState(enemy, style);
        _enemyAiStates.Add(aiState);
        _lastEnemyGrowthRows[faction] = null;
    }

    private EnemyAiState CreateEnemyAiState(PaperPrototypeActor enemy, EnemyAiStyle style)
    {
        var aiState = new EnemyAiState
        {
            Style = style,
            BrainState = EnemyBrainState.SpawnRecovery,
            Phase = EnemyAiPhase.ReturnHome,
            TargetCell = enemy.SpawnCell,
            ExitCell = enemy.SpawnCell,
            SideCell = enemy.SpawnCell,
            ForwardCell = enemy.SpawnCell,
            ReturnCell = enemy.SpawnCell,
            ResourceCell = enemy.SpawnCell,
            LastWorldPosition = enemy.transform.position,
            LoopSign = Random.value < 0.5f ? -1 : 1,
            SmoothedDirection = Vector2.left,
            Pattern = ExpansionPattern.MicroLoop,
            LastObservedCell = enemy.CurrentCell
        };

        ApplyEnemyProfile(style, ref aiState);
        aiState.DebugText = CreateEnemyDebugText(enemy);
        return aiState;
    }

    private static void ApplyEnemyProfile(EnemyAiStyle style, ref EnemyAiState aiState)
    {
        switch (style)
        {
            case EnemyAiStyle.Cautious:
                aiState.ReactionDelay = 0.28f;
                aiState.MinStateDuration = 0.6f;
                aiState.Aggression = 0.22f;
                aiState.Bravery = 0.28f;
                aiState.TerritoryGreed = 0.35f;
                aiState.Unpredictability = 0.12f;
                aiState.PlayerBias = 0.18f;
                break;
            case EnemyAiStyle.Aggressive:
                aiState.ReactionDelay = 0.18f;
                aiState.MinStateDuration = 0.5f;
                aiState.Aggression = 0.8f;
                aiState.Bravery = 0.72f;
                aiState.TerritoryGreed = 0.48f;
                aiState.Unpredictability = 0.2f;
                aiState.PlayerBias = 0.42f;
                break;
            case EnemyAiStyle.Opportunist:
                aiState.ReactionDelay = 0.22f;
                aiState.MinStateDuration = 0.48f;
                aiState.Aggression = 0.54f;
                aiState.Bravery = 0.5f;
                aiState.TerritoryGreed = 0.44f;
                aiState.Unpredictability = 0.34f;
                aiState.PlayerBias = 0.28f;
                break;
            default:
                aiState.ReactionDelay = 0.24f;
                aiState.MinStateDuration = 0.54f;
                aiState.Aggression = 0.46f;
                aiState.Bravery = 0.46f;
                aiState.TerritoryGreed = 0.46f;
                aiState.Unpredictability = 0.18f;
                aiState.PlayerBias = 0.24f;
                break;
        }
    }

    private TextMesh CreateEnemyDebugText(PaperPrototypeActor enemy)
    {
        var debugObject = new GameObject(enemy.name + " AI Debug");
        debugObject.transform.SetParent(enemy.transform, false);
        debugObject.transform.localPosition = new Vector3(0f, 0.55f, -0.15f);

        var debugText = debugObject.AddComponent<TextMesh>();
        debugText.fontSize = 22;
        debugText.characterSize = 0.045f;
        debugText.anchor = TextAnchor.LowerCenter;
        debugText.alignment = TextAlignment.Center;
        debugText.color = new Color(0.96f, 0.96f, 1f, 0.88f);
        debugText.gameObject.SetActive(false);
        return debugText;
    }

    private void CreateEnemyIfActive(string actorName, PaperFaction faction, Color color, EnemyAiStyle style)
    {
        if (!_board.IsFactionActive(faction))
        {
            return;
        }

        CreateEnemy(actorName, faction, color, style);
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
        CreatePauseButton(canvasObject.transform);
        CreatePauseOverlay(canvasObject.transform);
        CreateVictoryOverlay(canvasObject.transform);
    }

    private void CreatePauseButton(Transform parent)
    {
        var buttonObject = new GameObject("Pause Button");
        buttonObject.transform.SetParent(parent, false);

        var rectTransform = buttonObject.AddComponent<RectTransform>();
        rectTransform.anchorMin = new Vector2(1f, 1f);
        rectTransform.anchorMax = new Vector2(1f, 1f);
        rectTransform.pivot = new Vector2(1f, 1f);
        rectTransform.sizeDelta = new Vector2(96f, 96f);
        rectTransform.anchoredPosition = new Vector2(-36f, -36f);

        var image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.06f, 0.02f, 0.16f, 0.88f);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(TogglePause);

        _pauseButtonIcon = CreateOverlayText("Pause Icon", buttonObject.transform, Vector2.zero, rectTransform.sizeDelta, 44, "II");
        _pauseButtonIcon.color = new Color(0.95f, 0.94f, 1f, 0.98f);
    }

    private void CreatePauseOverlay(Transform parent)
    {
        _pauseOverlay = new GameObject("Pause Overlay");
        _pauseOverlay.transform.SetParent(parent, false);

        var overlayRect = _pauseOverlay.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        var overlayImage = _pauseOverlay.AddComponent<Image>();
        overlayImage.color = new Color(0.01f, 0.01f, 0.07f, 0.82f);

        var title = CreateOverlayText("Pause Title", _pauseOverlay.transform, new Vector2(0f, 120f), new Vector2(640f, 120f), 56, "Pause");
        title.color = new Color(0.98f, 0.96f, 1f, 1f);

        CreatePauseOverlayButton(_pauseOverlay.transform, "Resume Button", "Resume", new Vector2(0f, 10f), ResumeFromPause);
        CreatePauseOverlayButton(_pauseOverlay.transform, "Menu Button", "Main Menu", new Vector2(0f, -110f), ReturnToMainMenu);
        _pauseOverlay.SetActive(false);
    }

    private void CreatePauseOverlayButton(Transform parent, string objectName, string label, Vector2 anchoredPosition, UnityEngine.Events.UnityAction onClick)
    {
        var buttonObject = new GameObject(objectName);
        buttonObject.transform.SetParent(parent, false);

        var buttonRect = buttonObject.AddComponent<RectTransform>();
        buttonRect.sizeDelta = new Vector2(320f, 96f);
        buttonRect.anchoredPosition = anchoredPosition;

        var buttonImage = buttonObject.AddComponent<Image>();
        buttonImage.color = new Color(0.1f, 0.88f, 0.74f, 1f);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(onClick);

        var buttonText = CreateOverlayText(objectName + " Label", buttonObject.transform, Vector2.zero, buttonRect.sizeDelta, 38, label);
        buttonText.color = new Color(0.98f, 0.96f, 1f, 1f);
    }

    private void CreateFrontierRoot()
    {
        var frontierObject = new GameObject("Frontiers");
        frontierObject.transform.SetParent(transform, false);
        _frontierRoot = frontierObject.transform;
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
        _status.color = new Color(0.95f, 0.92f, 1f, 1f);
    }

    private void CreateResourceCounter()
    {
        var textObject = new GameObject("Resource Counter");
        textObject.transform.SetParent(transform, false);
        textObject.transform.position = new Vector3(-6.8f, 6.1f, -1f);

        _resourceCounter = textObject.AddComponent<TextMesh>();
        _resourceCounter.fontSize = 42;
        _resourceCounter.characterSize = 0.08f;
        _resourceCounter.anchor = TextAnchor.UpperLeft;
        _resourceCounter.alignment = TextAlignment.Left;
        _resourceCounter.color = new Color(0.16f, 1f, 0.8f, 1f);
    }

    private void CreateTerritoryPercentLabels()
    {
        var hudIndex = 0;
        CreateTerritoryPercentLabel(PaperFaction.Player, "Player %", new Color(1f, 1f, 1f, 1f), hudIndex++);
        CreateTerritoryPercentLabelIfActive(PaperFaction.Enemy, "Bot A %", new Color(1f, 0.34f, 0.78f, 1f), hudIndex++);
        CreateTerritoryPercentLabelIfActive(PaperFaction.EnemyTwo, "Bot B %", new Color(1f, 0.68f, 0.16f, 1f), hudIndex++);
        CreateTerritoryPercentLabelIfActive(PaperFaction.EnemyThree, "Bot C %", new Color(0.7f, 0.45f, 1f, 1f), hudIndex++);
        CreateTerritoryPercentLabelIfActive(PaperFaction.EnemyFour, "Bot D %", new Color(0.18f, 1f, 0.68f, 1f), hudIndex++);
    }

    private void CreateTerritoryPercentLabelIfActive(PaperFaction faction, string objectName, Color color, int hudIndex)
    {
        if (!_board.IsFactionActive(faction))
        {
            return;
        }

        CreateTerritoryPercentLabel(faction, objectName, color, hudIndex);
    }

    private void CreateTerritoryPercentLabel(PaperFaction faction, string objectName, Color color, int hudIndex)
    {
        var textObject = new GameObject(objectName);
        textObject.transform.SetParent(transform, false);
        textObject.transform.position = new Vector3(-10.0f, 4.8f - (hudIndex * 0.72f), -1f);

        var text = textObject.AddComponent<TextMesh>();
        text.fontSize = 34;
        text.characterSize = 0.08f;
        text.anchor = TextAnchor.UpperLeft;
        text.alignment = TextAlignment.Left;
        text.color = color;
        _territoryPercentLabels[faction] = text;
    }

    private void UpdateStatus()
    {
        var playerCells = _board.CountOwnedCells(PaperFaction.Player);
        var enemyCells = 0;
        for (var i = 0; i < _enemies.Count; i++)
        {
            if (!IsEnemyActive(_enemies[i]))
            {
                continue;
            }

            enemyCells += _board.CountOwnedCells(_enemies[i].Faction);
        }

        var totalCells = _board.CountPlayableCells();

        _status.text =
            "Move: Stick / WASD / Arrows\n" +
            "Player: " + playerCells + " (" + Mathf.RoundToInt((playerCells / (float)totalCells) * 100f) + "%)" +
            "   Enemy: " + enemyCells + " (" + Mathf.RoundToInt((enemyCells / (float)totalCells) * 100f) + "%)";
    }

    private void UpdateTerritoryPercentLabels()
    {
        var totalCells = _board.CountPlayableCells();
        foreach (var entry in _territoryPercentLabels)
        {
            var faction = entry.Key;
            var label = entry.Value;
            if (label == null)
            {
                continue;
            }

            if (faction != PaperFaction.Player && GetActor(faction) == null)
            {
                label.gameObject.SetActive(false);
                continue;
            }

            var ownedCells = _board.CountOwnedCells(faction);
            var percent = Mathf.RoundToInt((ownedCells / (float)totalCells) * 100f);
            label.gameObject.SetActive(true);
            label.text = GetFactionHudLabel(faction) + ": " + percent + "%";
        }
    }

    private void UpdateResourceCounter()
    {
        if (_resourceCounter == null)
        {
            return;
        }

        var text = "You: " + _board.CountOwnedCells(PaperFaction.Player) + " | ATK " + _player.AttackResources;
        for (var i = 0; i < _enemies.Count; i++)
        {
            text += "   Bot " + (char)('A' + i) + ": " + GetEnemyTerritoryLine(i);
        }

        _resourceCounter.text = text;
    }

    private void Kill(PaperPrototypeActor actor)
    {
        if (actor == null || actor.IsRespawning)
        {
            return;
        }

        actor.BeginRespawnWithExplosion();
    }

    private void TryGrowTerritory(PaperPrototypeActor actor)
    {
        while (actor.TrySpendGrowthCost(GrowthCost))
        {
            var lastGrowthRow = actor == _player
                ? _lastPlayerGrowthRow
                : (_lastEnemyGrowthRows.ContainsKey(actor.Faction) ? _lastEnemyGrowthRows[actor.Faction] : null);
            if (_board.TryGetGrowthCellToward(actor.Faction, lastGrowthRow, out var growthCell, out var selectedRow))
            {
                _board.SetOwner(growthCell, actor.Faction);
                actor.AddAttackResources(1);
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

    private void UpdateEnemyAi(PaperPrototypeActor enemy, EnemyAiState aiState, float deltaTime)
    {
        aiState.StateTimer += deltaTime;
        aiState.DecisionTimer += deltaTime;
        aiState.TargetLockTimer = Mathf.Max(0f, aiState.TargetLockTimer - deltaTime);
        aiState.OutsideTimer = enemy.IsOutsideTerritory ? aiState.OutsideTimer + deltaTime : 0f;
        UpdateEnemyStuckState(enemy, aiState, deltaTime);
        var perception = BuildEnemyPerception(enemy, aiState);
        aiState.RiskScore = perception.RiskScore;
        aiState.AttackScore = perception.AttackScore;
        aiState.OpportunityScore = perception.ExpandScore;

        if (perception.ImminentDanger)
        {
            SetEnemyBrainState(aiState, EnemyBrainState.PanicEvasion);
        }
        else if (enemy.IsOutsideTerritory && MustReturnHome(enemy, aiState, perception))
        {
            SetEnemyBrainState(aiState, EnemyBrainState.EscapeReturnHome);
        }
        else if (aiState.DecisionTimer >= aiState.ReactionDelay && aiState.TargetLockTimer <= 0f)
        {
            DecideEnemyBrainState(enemy, aiState, perception);
            aiState.DecisionTimer = 0f;
        }

        PlanEnemyTarget(enemy, aiState, perception);
        if (aiState.StuckTimer >= EnemyStuckReplanDelay || aiState.SameCellTimer >= EnemySameCellReplanDelay)
        {
            RecoverEnemyFromStuck(enemy, aiState);
            PlanEnemyTarget(enemy, aiState, BuildEnemyPerception(enemy, aiState));
        }

        UpdateEnemyDebugText(aiState);
    }

    private EnemyPerception BuildEnemyPerception(PaperPrototypeActor enemy, EnemyAiState aiState)
    {
        var perception = new EnemyPerception
        {
            IsOutside = enemy.IsOutsideTerritory,
            DistanceToHome = 0f,
            DistanceToNearestEnemy = 99f,
            DistanceToEnemyTrail = 99f,
            ResourceCell = enemy.CurrentCell,
            PatrolCell = enemy.SpawnCell,
            HomeCell = enemy.SpawnCell,
            FocusEnemyFaction = PaperFaction.Neutral
        };

        if (_board.TryGetClosestTerritoryEdgeCell(enemy.Faction, enemy.CurrentCell, out var homeCell))
        {
            perception.HomeCell = homeCell;
            perception.HasSafeReturn = true;
            perception.DistanceToHome = ManhattanDistance(enemy.CurrentCell, homeCell);
        }

        var nearestEnemy = GetNearestRelevantEnemy(enemy, aiState.PlayerBias, out var nearestEnemyDistance);
        if (nearestEnemy != null)
        {
            perception.DistanceToNearestEnemy = nearestEnemyDistance;
            perception.FocusEnemyFaction = nearestEnemy.Faction;
        }

        if (TryFindEnemyTrailWindow(enemy, out var trailCell, out var trailOwner, out var trailDistance, out var enemyHomeDistance))
        {
            perception.HasInterceptWindow = trailDistance + GetProfileNoise(aiState) < enemyHomeDistance + aiState.Aggression * 1.5f;
            perception.EnemyTrailCell = trailCell;
            perception.DistanceToEnemyTrail = trailDistance;
            perception.FocusEnemyFaction = trailOwner;
            perception.AttackScore =
                Mathf.Clamp01((enemyHomeDistance - trailDistance + 4f) / 8f) * (0.8f + aiState.Aggression) -
                enemy.TrailLength * 0.08f;
        }

        if (enemy.IsOutsideTerritory)
        {
            perception.ResourceCell = aiState.ResourceCell == Vector2Int.zero ? enemy.CurrentCell : aiState.ResourceCell;
        }
        else if (_board.TryGetWeightedResourceCell(enemy.CurrentCell, _player.CurrentCell, 0.1f + aiState.PlayerBias * 0.35f, out var resourceCell))
        {
            perception.ResourceCell = resourceCell;
        }
        else
        {
            perception.ResourceCell = FindNeutralCellNearPlayer(enemy);
        }

        if (!_board.TryGetClosestTerritoryEdgeCell(enemy.Faction, perception.ResourceCell, out var patrolCell))
        {
            patrolCell = enemy.SpawnCell;
        }

        perception.PatrolCell = patrolCell;
        perception.NearbyEnemyCount = CountEnemiesNear(enemy, 6f);
        perception.ExpandScore =
            Mathf.Clamp01((8f - perception.DistanceToNearestEnemy) * -0.08f + 0.7f) * (0.6f + aiState.TerritoryGreed) +
            Mathf.Clamp01((4f - enemy.TrailLength) * 0.16f);

        var enemyTrailPressure = Mathf.Clamp01((6f - perception.DistanceToEnemyTrail) / 6f);
        var homeDistanceRisk = enemy.IsOutsideTerritory ? perception.DistanceToHome * 0.18f : perception.DistanceToHome * 0.08f;
        var densityRisk = perception.NearbyEnemyCount * 0.55f;
        var trailRisk = enemy.TrailLength * 0.28f;
        perception.RiskScore = enemyTrailPressure * 2.4f + densityRisk + trailRisk + homeDistanceRisk - aiState.Bravery * 0.65f;
        perception.ImminentDanger =
            enemy.IsOutsideTerritory &&
            (perception.DistanceToEnemyTrail <= 2f || (perception.DistanceToNearestEnemy <= 2.35f && enemy.TrailLength >= 2));
        return perception;
    }

    private void DecideEnemyBrainState(PaperPrototypeActor enemy, EnemyAiState aiState, EnemyPerception perception)
    {
        if (aiState.StateTimer < aiState.MinStateDuration &&
            aiState.BrainState != EnemyBrainState.PanicEvasion &&
            aiState.BrainState != EnemyBrainState.EscapeReturnHome)
        {
            return;
        }

        if (aiState.BrainState == EnemyBrainState.SpawnRecovery && aiState.StateTimer < 0.9f)
        {
            return;
        }

        if (perception.ImminentDanger)
        {
            SetEnemyBrainState(aiState, EnemyBrainState.PanicEvasion);
            return;
        }

        if (enemy.IsOutsideTerritory)
        {
            if (MustReturnHome(enemy, aiState, perception))
            {
                SetEnemyBrainState(aiState, EnemyBrainState.EscapeReturnHome);
            }

            return;
        }

        if (perception.RiskScore > GetEscapeThreshold(aiState))
        {
            SetEnemyBrainState(aiState, EnemyBrainState.EscapeReturnHome);
            return;
        }

        if (perception.HasInterceptWindow && perception.AttackScore > perception.ExpandScore + 0.15f)
        {
            SetEnemyBrainState(aiState, EnemyBrainState.InterceptEnemyTrail);
            return;
        }

        var safeExpandUtility = 0.55f + aiState.TerritoryGreed * 0.4f - perception.RiskScore * 0.28f;
        var greedyExpandUtility = 0.32f + aiState.TerritoryGreed * 0.72f + aiState.Bravery * 0.28f - perception.RiskScore * 0.42f;
        var stealUtility = 0.18f + aiState.Unpredictability * 0.48f + aiState.PlayerBias * 0.22f - perception.RiskScore * 0.22f;
        var patrolUtility = 0.24f + (perception.DistanceToNearestEnemy < 7f ? 0.22f : 0f) - enemy.TrailLength * 0.04f;

        var bestState = EnemyBrainState.BorderPatrol;
        var bestScore = patrolUtility;

        if (safeExpandUtility > bestScore)
        {
            bestState = EnemyBrainState.SafeExpand;
            bestScore = safeExpandUtility;
        }

        if (greedyExpandUtility > bestScore && perception.NearbyEnemyCount <= 1)
        {
            bestState = EnemyBrainState.GreedyExpand;
            bestScore = greedyExpandUtility;
        }

        if (stealUtility > bestScore && perception.DistanceToNearestEnemy <= 8f)
        {
            bestState = EnemyBrainState.OpportunisticSteal;
        }

        SetEnemyBrainState(aiState, bestState);
    }

    private void PlanEnemyTarget(PaperPrototypeActor enemy, EnemyAiState aiState, EnemyPerception perception)
    {
        switch (aiState.BrainState)
        {
            case EnemyBrainState.SpawnRecovery:
                aiState.TargetCell = perception.PatrolCell;
                return;
            case EnemyBrainState.PanicEvasion:
            case EnemyBrainState.EscapeReturnHome:
                aiState.TargetCell = perception.HomeCell;
                aiState.ReturnCell = perception.HomeCell;
                return;
            case EnemyBrainState.InterceptEnemyTrail:
                aiState.TargetCell = perception.HasInterceptWindow ? perception.EnemyTrailCell : perception.HomeCell;
                aiState.ReturnCell = perception.HomeCell;
                aiState.FocusEnemyFaction = perception.FocusEnemyFaction;
                return;
            case EnemyBrainState.BorderPatrol:
                aiState.TargetCell = perception.PatrolCell;
                aiState.ReturnCell = perception.PatrolCell;
                return;
        }

        if (!enemy.IsOutsideTerritory)
        {
            PlanExpansionRun(enemy, aiState, perception);
            return;
        }

        if (enemy.TrailLength >= aiState.PlannedTrailLength
            || aiState.RiskScore > GetEscapeThreshold(aiState) - 0.25f
            || IsNearCell(enemy.CurrentCell, aiState.ForwardCell, 1))
        {
            SetEnemyBrainState(aiState, EnemyBrainState.EscapeReturnHome);
            aiState.TargetCell = perception.HomeCell;
            aiState.ReturnCell = perception.HomeCell;
            return;
        }

        aiState.TargetCell = aiState.ForwardCell;
        aiState.ReturnCell = perception.HomeCell;
    }

    private void PlanExpansionRun(PaperPrototypeActor enemy, EnemyAiState aiState, EnemyPerception perception)
    {
        var resourceCell = perception.ResourceCell;
        if (!_board.TryGetClosestTerritoryEdgeCell(enemy.Faction, resourceCell, out var edgeCell))
        {
            edgeCell = enemy.SpawnCell;
        }

        var outsideExitCell = edgeCell;
        if (_board.TryGetAdjacentOpenCellToward(edgeCell, enemy.Faction, resourceCell, out var adjacentOpenCell))
        {
            outsideExitCell = adjacentOpenCell;
        }

        aiState.ExitCell = outsideExitCell;
        aiState.ReturnCell = edgeCell;
        aiState.ResourceCell = resourceCell;
        aiState.TargetCell = outsideExitCell;
        aiState.LoopSign = Random.value < (0.5f + aiState.Unpredictability * 0.2f) ? 1 : -1;
        aiState.Pattern = ChooseExpansionPattern(aiState, perception);
        aiState.PlannedTrailLength = GetPlannedTrailLength(aiState, perception);
        aiState.ForwardCell = BuildExpansionTarget(enemy, outsideExitCell, resourceCell, aiState);
        aiState.TargetLockTimer = 1.0f;
    }

    private Vector2Int BuildExpansionTarget(PaperPrototypeActor enemy, Vector2Int exitCell, Vector2Int resourceCell, EnemyAiState aiState)
    {
        var travel = resourceCell - exitCell;
        var side = Mathf.Abs(travel.x) >= Mathf.Abs(travel.y)
            ? new Vector2Int(0, aiState.LoopSign)
            : new Vector2Int(aiState.LoopSign, 0);
        var forward = new Vector2Int(
            travel.x == 0 ? 0 : (travel.x > 0 ? 1 : -1),
            travel.y == 0 ? 0 : (travel.y > 0 ? 1 : -1));

        var sideDistance = 1;
        var forwardDistance = 2;
        switch (aiState.Pattern)
        {
            case ExpansionPattern.WideSweep:
                sideDistance = 3;
                forwardDistance = Mathf.Max(4, aiState.PlannedTrailLength);
                break;
            case ExpansionPattern.MediumHook:
                sideDistance = 2;
                forwardDistance = Mathf.Max(3, aiState.PlannedTrailLength - 1);
                break;
            default:
                sideDistance = 1;
                forwardDistance = Mathf.Max(2, aiState.PlannedTrailLength - 2);
                break;
        }

        var preferred = exitCell + side * sideDistance + forward * forwardDistance;
        return FindEnemyRunCell(enemy, preferred, resourceCell);
    }

    private static ExpansionPattern ChooseExpansionPattern(EnemyAiState aiState, EnemyPerception perception)
    {
        if (perception.NearbyEnemyCount >= 2 || perception.DistanceToNearestEnemy < 5f)
        {
            return ExpansionPattern.MicroLoop;
        }

        if (aiState.BrainState == EnemyBrainState.GreedyExpand && aiState.Bravery > 0.55f && perception.DistanceToNearestEnemy > 8f)
        {
            return ExpansionPattern.WideSweep;
        }

        return ExpansionPattern.MediumHook;
    }

    private static int GetPlannedTrailLength(EnemyAiState aiState, EnemyPerception perception)
    {
        var baseLength = 3 + Mathf.RoundToInt(aiState.TerritoryGreed * 2.5f + aiState.Bravery * 1.2f);
        if (aiState.BrainState == EnemyBrainState.GreedyExpand)
        {
            baseLength += 1;
        }

        if (aiState.BrainState == EnemyBrainState.OpportunisticSteal)
        {
            baseLength = Mathf.Max(3, baseLength - 1);
        }

        if (perception.NearbyEnemyCount >= 2)
        {
            baseLength = Mathf.Max(3, baseLength - 2);
        }

        return Mathf.Clamp(baseLength, 3, 6);
    }

    private static float GetEscapeThreshold(EnemyAiState aiState)
    {
        return 2.2f - aiState.Bravery * 0.4f;
    }

    private static float GetMaxOutsideTime(EnemyAiState aiState)
    {
        switch (aiState.Style)
        {
            case EnemyAiStyle.Cautious:
                return 1.4f;
            case EnemyAiStyle.Aggressive:
                return 2f;
            case EnemyAiStyle.Opportunist:
                return 1.8f;
            default:
                return 1.6f;
        }
    }

    private static int GetMaxTrailLength(EnemyAiState aiState)
    {
        switch (aiState.Style)
        {
            case EnemyAiStyle.Cautious:
                return 4;
            case EnemyAiStyle.Aggressive:
                return 6;
            case EnemyAiStyle.Opportunist:
                return 5;
            default:
                return 5;
        }
    }

    private static bool MustReturnHome(PaperPrototypeActor enemy, EnemyAiState aiState, EnemyPerception perception)
    {
        return perception.RiskScore > GetEscapeThreshold(aiState)
            || enemy.TrailLength >= GetMaxTrailLength(aiState)
            || aiState.OutsideTimer >= GetMaxOutsideTime(aiState)
            || perception.DistanceToHome >= 6f
            || perception.DistanceToNearestEnemy <= 3.2f;
    }

    private void SetEnemyBrainState(EnemyAiState aiState, EnemyBrainState state)
    {
        if (aiState.BrainState == state)
        {
            return;
        }

        aiState.BrainState = state;
        aiState.StateTimer = 0f;
    }

    private void UpdateEnemyDebugText(EnemyAiState aiState)
    {
        if (aiState.DebugText == null)
        {
            return;
        }

        aiState.DebugText.text =
            aiState.BrainState + "\nR " + aiState.RiskScore.ToString("0.0") +
            " A " + aiState.AttackScore.ToString("0.0") +
            "\nT " + aiState.TargetCell.x + "," + aiState.TargetCell.y +
            "\nM " + aiState.LastMoveCandidate +
            "\nO " + aiState.OutsideTimer.ToString("0.0") + " L " + aiState.PlannedTrailLength;
    }

    private Vector2 SelectEnemyMoveDirection(PaperPrototypeActor enemy, EnemyAiState aiState, EnemyPerception perception)
    {
        var targetDirection = ((Vector2)_board.GetWorldPosition(aiState.TargetCell) - (Vector2)enemy.transform.position).normalized;
        if (targetDirection.sqrMagnitude <= 0.0001f)
        {
            targetDirection = ((Vector2)_board.GetWorldPosition(perception.HomeCell) - (Vector2)enemy.transform.position).normalized;
        }

        var currentDirection = (Vector2)enemy.transform.right;
        if (currentDirection.sqrMagnitude <= 0.0001f)
        {
            currentDirection = targetDirection;
        }

        var leftDirection = Rotate(currentDirection, 42f);
        var rightDirection = Rotate(currentDirection, -42f);
        var homeDirection = ((Vector2)_board.GetWorldPosition(perception.HomeCell) - (Vector2)enemy.transform.position).normalized;
        var interceptDirection = perception.HasInterceptWindow
            ? ((Vector2)_board.GetWorldPosition(perception.EnemyTrailCell) - (Vector2)enemy.transform.position).normalized
            : targetDirection;

        var bestCandidate = EvaluateEnemyMoveCandidate(enemy, aiState, perception, "Target", targetDirection, 0.44f, 0.12f, 0.08f);
        var leftCandidate = EvaluateEnemyMoveCandidate(enemy, aiState, perception, "Left", leftDirection, 0.26f, 0.18f, 0.12f);
        var rightCandidate = EvaluateEnemyMoveCandidate(enemy, aiState, perception, "Right", rightDirection, 0.26f, 0.18f, 0.12f);
        var homeCandidate = EvaluateEnemyMoveCandidate(enemy, aiState, perception, "Home", homeDirection, 0.32f, 0.35f, 0.1f);
        var interceptCandidate = EvaluateEnemyMoveCandidate(enemy, aiState, perception, "Intercept", interceptDirection, 0.3f, 0.14f, 0.38f);

        if (leftCandidate.Score > bestCandidate.Score)
        {
            bestCandidate = leftCandidate;
        }

        if (rightCandidate.Score > bestCandidate.Score)
        {
            bestCandidate = rightCandidate;
        }

        if (homeCandidate.Score > bestCandidate.Score)
        {
            bestCandidate = homeCandidate;
        }

        if (interceptCandidate.Score > bestCandidate.Score)
        {
            bestCandidate = interceptCandidate;
        }

        aiState.LastMoveCandidate = bestCandidate.Name;
        return ApplyEnemyTrailAvoidance(enemy, bestCandidate.Direction);
    }

    private EnemyMoveCandidate EvaluateEnemyMoveCandidate(
        PaperPrototypeActor enemy,
        EnemyAiState aiState,
        EnemyPerception perception,
        string name,
        Vector2 direction,
        float targetBias,
        float homeBias,
        float attackBias)
    {
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return new EnemyMoveCandidate { Name = name, Direction = Vector2.zero, Score = float.MinValue };
        }

        var previewWorld = _board.ClampWorld((Vector2)enemy.transform.position + direction.normalized * _board.CellSize * 1.3f);
        var previewCell = _board.GetCellFromWorld(previewWorld);
        var score = 0f;

        if (_board.IsBlocked(previewCell))
        {
            score -= 50f;
        }

        if (enemy.IsOutsideTerritory && enemy.HasTrailAt(previewCell))
        {
            score -= 24f;
        }

        if (AnyHostileTrailAt(enemy, previewCell))
        {
            score -= 18f;
        }

        var distanceToTarget = ManhattanDistance(previewCell, aiState.TargetCell);
        var distanceToHome = ManhattanDistance(previewCell, perception.HomeCell);
        score -= distanceToTarget * targetBias;
        score -= distanceToHome * (enemy.IsOutsideTerritory ? homeBias : homeBias * 0.35f);

        if (perception.HasInterceptWindow)
        {
            score -= ManhattanDistance(previewCell, perception.EnemyTrailCell) * attackBias;
        }

        if (_board.GetOwner(previewCell) == enemy.Faction && aiState.BrainState == EnemyBrainState.BorderPatrol)
        {
            score += 1.2f;
        }

        if (_board.GetOwner(previewCell) == PaperFaction.Neutral &&
            (aiState.BrainState == EnemyBrainState.SafeExpand || aiState.BrainState == EnemyBrainState.GreedyExpand || aiState.BrainState == EnemyBrainState.OpportunisticSteal))
        {
            score += 1.4f;
        }

        if (aiState.BrainState == EnemyBrainState.InterceptEnemyTrail && previewCell == perception.EnemyTrailCell)
        {
            score += 4f;
        }

        score -= GetCandidateDangerScore(enemy, previewCell) * (0.8f + aiState.RiskScore * 0.18f);
        score += Random.Range(-aiState.Unpredictability, aiState.Unpredictability);
        return new EnemyMoveCandidate { Name = name, Direction = direction.normalized, Score = score };
    }

    private float GetCandidateDangerScore(PaperPrototypeActor enemy, Vector2Int previewCell)
    {
        var danger = 0f;
        if (_player != null && _player != enemy)
        {
            danger += EvaluateActorThreatAtCell(_player, previewCell);
        }

        for (var i = 0; i < _enemies.Count; i++)
        {
            var other = _enemies[i];
            if (!IsEnemyActive(other) || other == enemy)
            {
                continue;
            }

            danger += EvaluateActorThreatAtCell(other, previewCell);
        }

        return danger;
    }

    private float EvaluateActorThreatAtCell(PaperPrototypeActor actor, Vector2Int previewCell)
    {
        var danger = 0f;
        var bodyDistance = ManhattanDistance(actor.CurrentCell, previewCell);
        if (bodyDistance <= 2f)
        {
            danger += 1.6f - bodyDistance * 0.45f;
        }

        var trailCells = actor.TrailCells;
        for (var i = 0; i < trailCells.Count; i++)
        {
            var trailDistance = ManhattanDistance(trailCells[i], previewCell);
            if (trailDistance > 2f)
            {
                continue;
            }

            danger += 1.4f - trailDistance * 0.48f;
        }

        return danger;
    }

    private bool AnyHostileTrailAt(PaperPrototypeActor enemy, Vector2Int cell)
    {
        if (_player != null && _player != enemy && _player.HasTrailAt(cell))
        {
            return true;
        }

        for (var i = 0; i < _enemies.Count; i++)
        {
            var other = _enemies[i];
            if (!IsEnemyActive(other) || other == enemy)
            {
                continue;
            }

            if (other.HasTrailAt(cell))
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2 Rotate(Vector2 direction, float degrees)
    {
        var radians = degrees * Mathf.Deg2Rad;
        var sin = Mathf.Sin(radians);
        var cos = Mathf.Cos(radians);
        return new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos).normalized;
    }

    private PaperPrototypeActor GetNearestRelevantEnemy(PaperPrototypeActor enemy, float playerBias, out float nearestDistance)
    {
        PaperPrototypeActor bestActor = null;
        var bestScore = float.MaxValue;
        nearestDistance = 99f;

        if (_player != null && _player != enemy)
        {
            var playerDistance = ManhattanDistance(enemy.CurrentCell, _player.CurrentCell) - playerBias * 2f;
            if (playerDistance < bestScore)
            {
                bestScore = playerDistance;
                nearestDistance = ManhattanDistance(enemy.CurrentCell, _player.CurrentCell);
                bestActor = _player;
            }
        }

        for (var i = 0; i < _enemies.Count; i++)
        {
            var other = _enemies[i];
            if (!IsEnemyActive(other) || other == enemy)
            {
                continue;
            }

            var distance = ManhattanDistance(enemy.CurrentCell, other.CurrentCell);
            if (distance >= bestScore)
            {
                continue;
            }

            bestScore = distance;
            nearestDistance = distance;
            bestActor = other;
        }

        return bestActor;
    }

    private bool TryFindEnemyTrailWindow(PaperPrototypeActor enemy, out Vector2Int trailCell, out PaperFaction trailOwner, out float trailDistance, out float enemyHomeDistance)
    {
        trailCell = enemy.CurrentCell;
        trailOwner = PaperFaction.Neutral;
        trailDistance = float.MaxValue;
        enemyHomeDistance = 0f;
        var found = false;

        ScanTrailWindow(enemy, _player, ref found, ref trailCell, ref trailOwner, ref trailDistance, ref enemyHomeDistance);
        for (var i = 0; i < _enemies.Count; i++)
        {
            var other = _enemies[i];
            if (!IsEnemyActive(other) || other == enemy)
            {
                continue;
            }

            ScanTrailWindow(enemy, other, ref found, ref trailCell, ref trailOwner, ref trailDistance, ref enemyHomeDistance);
        }

        return found;
    }

    private void ScanTrailWindow(PaperPrototypeActor enemy, PaperPrototypeActor target, ref bool found, ref Vector2Int trailCell, ref PaperFaction trailOwner, ref float trailDistance, ref float enemyHomeDistance)
    {
        if (target == null || target.TrailCells.Count == 0)
        {
            return;
        }

        var targetReturnDistance = 6f;
        if (_board.TryGetClosestTerritoryEdgeCell(target.Faction, target.CurrentCell, out var targetHome))
        {
            targetReturnDistance = ManhattanDistance(target.CurrentCell, targetHome);
        }

        var trailCells = target.TrailCells;
        for (var i = 0; i < trailCells.Count; i++)
        {
            var cell = trailCells[i];
            var distance = ManhattanDistance(enemy.CurrentCell, cell);
            if (distance >= trailDistance || distance > 10f)
            {
                continue;
            }

            found = true;
            trailCell = cell;
            trailOwner = target.Faction;
            trailDistance = distance;
            enemyHomeDistance = targetReturnDistance;
        }
    }

    private int CountEnemiesNear(PaperPrototypeActor enemy, float radius)
    {
        var count = 0;
        var radiusSqr = radius * radius;
        if (_player != null && _player != enemy && (_player.transform.position - enemy.transform.position).sqrMagnitude <= radiusSqr)
        {
            count++;
        }

        for (var i = 0; i < _enemies.Count; i++)
        {
            var other = _enemies[i];
            if (!IsEnemyActive(other) || other == enemy)
            {
                continue;
            }

            if ((other.transform.position - enemy.transform.position).sqrMagnitude <= radiusSqr)
            {
                count++;
            }
        }

        return count;
    }

    private static float ManhattanDistance(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private static float GetProfileNoise(EnemyAiState aiState)
    {
        return Random.Range(-aiState.Unpredictability, aiState.Unpredictability);
    }

    private void PlanEnemyRun(PaperPrototypeActor enemy, EnemyAiState aiState)
    {
        var resourceCell = enemy.SpawnCell;
        if (!_board.TryGetWeightedResourceCell(enemy.CurrentCell, _player.CurrentCell, GetPressureWeight(aiState.Style), out resourceCell))
        {
            resourceCell = FindNeutralCellNearPlayer(enemy);
        }

        var exitCell = enemy.SpawnCell;
        if (!_board.TryGetClosestTerritoryEdgeCell(enemy.Faction, resourceCell, out exitCell))
        {
            exitCell = enemy.SpawnCell;
        }

        var outsideExitCell = exitCell;
        if (_board.TryGetAdjacentOpenCellToward(exitCell, enemy.Faction, resourceCell, out var adjacentOpenCell))
        {
            outsideExitCell = adjacentOpenCell;
        }

        aiState.Phase = EnemyAiPhase.ExitTerritory;
        aiState.ExitCell = outsideExitCell;
        aiState.ResourceCell = resourceCell;
        aiState.ReturnCell = exitCell;
        RefreshEnemyLoopRectangle(enemy, aiState);
        aiState.TargetCell = outsideExitCell;
        aiState.LastWorldPosition = enemy.transform.position;
        aiState.StuckTimer = 0f;
    }

    private void RefreshEnemyLoopRectangle(PaperPrototypeActor enemy, EnemyAiState aiState)
    {
        var exitCell = aiState.ExitCell;
        var resourceCell = aiState.ResourceCell;
        var style = aiState.Style;
        var travel = resourceCell - exitCell;
        if (travel == Vector2Int.zero)
        {
            aiState.SideCell = resourceCell;
            aiState.ForwardCell = resourceCell;
            return;
        }

        var primaryStep = new Vector2Int(
            travel.x == 0 ? 0 : (travel.x > 0 ? 1 : -1),
            travel.y == 0 ? 0 : (travel.y > 0 ? 1 : -1));

        var preferHorizontal = Mathf.Abs(travel.x) >= Mathf.Abs(travel.y);
        Vector2Int sideDirection;
        Vector2Int forwardDirection;

        if (preferHorizontal)
        {
            forwardDirection = new Vector2Int(primaryStep.x == 0 ? 1 : primaryStep.x, 0);
            sideDirection = new Vector2Int(0, style == EnemyAiStyle.Cautious || style == EnemyAiStyle.Opportunist ? 1 : -1);
        }
        else
        {
            forwardDirection = new Vector2Int(0, primaryStep.y == 0 ? 1 : primaryStep.y);
            sideDirection = new Vector2Int(style == EnemyAiStyle.Cautious || style == EnemyAiStyle.Opportunist ? -1 : 1, 0);
        }

        var sidePreferred = exitCell + (sideDirection * EnemyLoopSideDistance);
        var forwardPreferred = resourceCell + (sideDirection * EnemyLoopSideDistance) + (forwardDirection * EnemyLoopForwardPadding);

        aiState.SideCell = FindEnemyRunCell(enemy, sidePreferred, resourceCell);
        aiState.ForwardCell = FindEnemyRunCell(enemy, forwardPreferred, resourceCell);
    }

    private Vector2Int FindEnemyRunCell(PaperPrototypeActor enemy, Vector2Int preferredCell, Vector2Int fallbackCell)
    {
        var bestCell = fallbackCell;
        var foundCell = false;
        var bestScore = float.MaxValue;

        for (var x = Mathf.Max(0, preferredCell.x - 3); x <= Mathf.Min(_board.Width - 1, preferredCell.x + 3); x++)
        {
            for (var y = Mathf.Max(0, preferredCell.y - 3); y <= Mathf.Min(_board.Height - 1, preferredCell.y + 3); y++)
            {
                var candidate = new Vector2Int(x, y);
                if (_board.IsBlocked(candidate) || _board.GetOwner(candidate) == enemy.Faction)
                {
                    continue;
                }

                var score =
                    Mathf.Abs(candidate.x - preferredCell.x) +
                    Mathf.Abs(candidate.y - preferredCell.y) +
                    Mathf.Abs(candidate.x - fallbackCell.x) * 0.2f +
                    Mathf.Abs(candidate.y - fallbackCell.y) * 0.2f;

                if (foundCell && score >= bestScore)
                {
                    continue;
                }

                foundCell = true;
                bestScore = score;
                bestCell = candidate;
            }
        }

        return foundCell ? bestCell : fallbackCell;
    }

    private static bool IsNearCell(Vector2Int currentCell, Vector2Int targetCell, int tolerance)
    {
        return Mathf.Abs(currentCell.x - targetCell.x) <= tolerance
            && Mathf.Abs(currentCell.y - targetCell.y) <= tolerance;
    }

    private static int GetPreferredTrailLength(EnemyAiStyle style)
    {
        switch (style)
        {
            case EnemyAiStyle.Cautious:
                return 4;
            case EnemyAiStyle.Aggressive:
                return 8;
            case EnemyAiStyle.Opportunist:
                return 7;
            default:
                return 6;
        }
    }

    private static float GetPressureWeight(EnemyAiStyle style)
    {
        switch (style)
        {
            case EnemyAiStyle.Cautious:
                return 0.15f;
            case EnemyAiStyle.Aggressive:
                return 0.7f;
            case EnemyAiStyle.Opportunist:
                return 0.45f;
            default:
                return 0.3f;
        }
    }

    private void UpdateEnemyReturnTarget(PaperPrototypeActor enemy, EnemyAiState aiState)
    {
        if (!_board.TryGetClosestTerritoryEdgeCell(enemy.Faction, enemy.CurrentCell, out var returnCell))
        {
            returnCell = enemy.SpawnCell;
        }

        aiState.ReturnCell = returnCell;
        if (aiState.Phase == EnemyAiPhase.ReturnHome)
        {
            aiState.TargetCell = returnCell;
        }
    }

    private void UpdateEnemyStuckState(PaperPrototypeActor enemy, EnemyAiState aiState, float deltaTime)
    {
        if (enemy.CurrentCell == aiState.LastObservedCell)
        {
            aiState.SameCellTimer += deltaTime;
        }
        else
        {
            aiState.LastObservedCell = enemy.CurrentCell;
            aiState.SameCellTimer = 0f;
        }

        var movedDistance = Vector3.Distance(enemy.transform.position, aiState.LastWorldPosition);
        if (movedDistance <= _board.CellSize * 0.05f)
        {
            aiState.StuckTimer += deltaTime;
            return;
        }

        aiState.LastWorldPosition = enemy.transform.position;
        aiState.StuckTimer = 0f;
    }

    private void RecoverEnemyFromStuck(PaperPrototypeActor enemy, EnemyAiState aiState)
    {
        aiState.StuckTimer = 0f;
        aiState.SameCellTimer = 0f;
        aiState.LastObservedCell = enemy.CurrentCell;
        aiState.LastWorldPosition = enemy.transform.position;
        aiState.DecisionTimer = aiState.ReactionDelay;
        aiState.LoopSign *= -1;
        SetEnemyBrainState(aiState, enemy.IsOutsideTerritory ? EnemyBrainState.EscapeReturnHome : EnemyBrainState.BorderPatrol);
        if (TryFindUnstuckCell(enemy, aiState, out var unstuckCell))
        {
            aiState.TargetCell = unstuckCell;
            aiState.TargetLockTimer = EnemyUnstuckTargetLockDuration;
        }
    }

    private bool TryFindUnstuckCell(PaperPrototypeActor enemy, EnemyAiState aiState, out Vector2Int unstuckCell)
    {
        var currentCell = enemy.CurrentCell;
        var currentDirection = (Vector2)enemy.transform.right;
        if (currentDirection.sqrMagnitude <= 0.0001f)
        {
            currentDirection = Vector2.right;
        }

        var forward = DirectionToStep(currentDirection);
        var left = DirectionToStep(Rotate(currentDirection, 90f));
        var right = DirectionToStep(Rotate(currentDirection, -90f));
        var back = -forward;
        var candidateOffsets = new[] { forward, left, right, back };
        var bestScore = float.MinValue;
        unstuckCell = currentCell;

        for (var i = 0; i < candidateOffsets.Length; i++)
        {
            var candidateCell = currentCell + candidateOffsets[i];
            if (!IsInsideBoard(candidateCell) || _board.IsBlocked(candidateCell))
            {
                continue;
            }

            var score = -GetCandidateDangerScore(enemy, candidateCell) * 2.2f;
            if (enemy.IsOutsideTerritory)
            {
                var homeCell = aiState.ReturnCell == Vector2Int.zero ? enemy.SpawnCell : aiState.ReturnCell;
                score -= ManhattanDistance(candidateCell, homeCell) * 0.65f;
                if (enemy.HasTrailAt(candidateCell))
                {
                    score -= 8f;
                }
            }
            else
            {
                score -= ManhattanDistance(candidateCell, aiState.TargetCell) * 0.35f;
                if (_board.GetOwner(candidateCell) == PaperFaction.Neutral)
                {
                    score += 2f;
                }
            }

            if (AnyHostileTrailAt(enemy, candidateCell))
            {
                score -= 5f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                unstuckCell = candidateCell;
            }
        }

        return bestScore > float.MinValue;
    }

    private Vector2Int DirectionToStep(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
        {
            return new Vector2Int(direction.x >= 0f ? 1 : -1, 0);
        }

        return new Vector2Int(0, direction.y >= 0f ? 1 : -1);
    }

    private bool IsInsideBoard(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < _board.Width && cell.y >= 0 && cell.y < _board.Height;
    }

    private Vector2 ApplyEnemyTrailAvoidance(PaperPrototypeActor enemy, Vector2 targetDirection)
    {
        return targetDirection;
    }

    private void AccumulateTrailAvoidance(PaperPrototypeActor enemy, PaperPrototypeActor threatActor, ref Vector2 avoidance, float radiusSqr)
    {
        var trailCells = threatActor.TrailCells;
        for (var i = 0; i < trailCells.Count; i++)
        {
            var trailWorld = _board.GetWorldPosition(trailCells[i]);
            var offset = (Vector2)(enemy.transform.position - trailWorld);
            var distanceSqr = offset.sqrMagnitude;
            if (distanceSqr <= 0.0001f || distanceSqr > radiusSqr)
            {
                continue;
            }

            var falloff = 1f - Mathf.Clamp01(Mathf.Sqrt(distanceSqr) / EnemyTrailAvoidanceRadius);
            avoidance += offset.normalized * falloff;
        }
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
                if (_board.IsBlocked(cell) || _board.GetOwner(cell) != PaperFaction.Neutral)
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
        var activeEnemyCount = 0;
        var totalCells = _board.CountPlayableCells();
        var winCellTarget = Mathf.CeilToInt(totalCells * WinCoverageTarget);
        for (var i = 0; i < _enemies.Count; i++)
        {
            if (!IsEnemyActive(_enemies[i]))
            {
                continue;
            }

            activeEnemyCount++;
            enemyCells += _board.CountOwnedCells(_enemies[i].Faction);
        }

        if (playerCells <= 0)
        {
            _isGameOver = true;
            _status.text = "Player Lost\nNo Cells Remaining";
            return;
        }

        if (playerCells < winCellTarget && enemyCells < winCellTarget)
        {
            if (activeEnemyCount <= 0)
            {
                _isGameOver = true;
                _status.text = "Player Wins\nAll Enemies Eliminated";
                ShowVictoryOverlay();
            }

            return;
        }

        _isGameOver = true;
        if (playerCells >= winCellTarget)
        {
            ShowVictoryOverlay();
        }

        _status.text =
            (playerCells >= winCellTarget ? "Player Wins\n50% Captured\n" : "Enemy Wins\n50% Captured\n") +
            "Final Score " + playerCells + " : " + enemyCells;
    }

    private void CreateVictoryOverlay(Transform parent)
    {
        _victoryOverlay = new GameObject("Victory Overlay");
        _victoryOverlay.transform.SetParent(parent, false);

        var overlayRect = _victoryOverlay.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        var overlayImage = _victoryOverlay.AddComponent<Image>();
        overlayImage.color = new Color(0.01f, 0.01f, 0.07f, 0.82f);

        var title = CreateOverlayText("Victory Title", _victoryOverlay.transform, new Vector2(0f, 90f), new Vector2(640f, 120f), 56, "Victory!");
        title.color = new Color(0.98f, 0.96f, 1f, 1f);

        var buttonObject = new GameObject("Menu Button");
        buttonObject.transform.SetParent(_victoryOverlay.transform, false);

        var buttonRect = buttonObject.AddComponent<RectTransform>();
        buttonRect.sizeDelta = new Vector2(280f, 96f);
        buttonRect.anchoredPosition = new Vector2(0f, -20f);

        var buttonImage = buttonObject.AddComponent<Image>();
        buttonImage.color = new Color(0.12f, 0.95f, 0.78f, 1f);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(ReturnToMainMenu);

        var buttonText = CreateOverlayText("Menu Label", buttonObject.transform, Vector2.zero, buttonRect.sizeDelta, 38, "Main Menu");
        buttonText.color = new Color(0.98f, 0.96f, 1f, 1f);

        _victoryOverlay.SetActive(false);
    }

    private static Text CreateOverlayText(string objectName, Transform parent, Vector2 anchoredPosition, Vector2 size, int fontSize, string content)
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
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private void ShowVictoryOverlay()
    {
        if (_victoryOverlay == null)
        {
            return;
        }

        _victoryOverlay.SetActive(true);
    }

    private void TogglePause()
    {
        _isPaused = !_isPaused;
        Time.timeScale = _isPaused ? 0f : 1f;

        if (_pauseOverlay != null)
        {
            _pauseOverlay.SetActive(_isPaused);
        }

        if (_pauseButtonIcon != null)
        {
            _pauseButtonIcon.text = _isPaused ? ">" : "II";
        }
    }

    private void ResumeFromPause()
    {
        if (!_isPaused)
        {
            return;
        }

        TogglePause();
    }

    private void ReturnToMainMenu()
    {
        _isPaused = false;
        Time.timeScale = 1f;

        if (_pauseOverlay != null)
        {
            _pauseOverlay.SetActive(false);
        }

        SceneManager.LoadScene(MainMenuSceneName);
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
    }

    private void RefreshFrontiers(List<PaperPrototypeBoard.FrontierSegment> segments)
    {
        if (_frontierRoot == null)
        {
            return;
        }

        EnsureFrontierRendererCount(segments.Count);

        for (var i = 0; i < _frontierRenderers.Count; i++)
        {
            var renderer = _frontierRenderers[i];
            if (i >= segments.Count)
            {
                renderer.enabled = false;
                continue;
            }

            var segment = segments[i];
            renderer.enabled = true;
            var startPosition = segment.Start + new Vector3(0f, 0f, -0.2f);
            var endPosition = segment.End + new Vector3(0f, 0f, -0.2f);
            renderer.startColor = Color.white;
            renderer.endColor = Color.white;
            renderer.SetPosition(0, startPosition);
            renderer.SetPosition(1, endPosition);

            var stripeTexture = GetFrontierStripeTexture(segment.FirstFaction, segment.SecondFaction);
            renderer.material.mainTexture = stripeTexture;
            renderer.material.mainTextureScale = new Vector2(
                Mathf.Max(1f, Vector3.Distance(startPosition, endPosition) / Mathf.Max(0.0001f, _board.CellSize * 0.36f)),
                1f);
        }
    }

    private void UpdateFrontierBattles(float deltaTime, List<PaperPrototypeBoard.FrontierSegment> segments)
    {
        var activePairs = BuildActiveFrontierPairs(segments);
        SyncFrontierBattleStates(activePairs);

        foreach (var activePair in activePairs)
        {
            var battleKey = GetBattleKey(activePair.FirstFaction, activePair.SecondFaction);
            var battle = _frontierBattles[battleKey];
            battle.TickTimer += deltaTime;
            while (battle.TickTimer >= FrontierAttackTickInterval)
            {
                battle.TickTimer -= FrontierAttackTickInterval;
                ResolveFrontierAttackTick(battle);
            }

            if (battle.CounterText != null)
            {
                var firstActor = GetActor(battle.FirstFaction);
                var secondActor = GetActor(battle.SecondFaction);
                if (firstActor == null || secondActor == null)
                {
                    battle.CounterText.gameObject.SetActive(false);
                    continue;
                }

                battle.CounterText.gameObject.SetActive(true);
                battle.CounterText.transform.position = activePair.Center + new Vector3(0f, 0.45f, -0.35f);
                battle.CounterText.text = GetFactionLabel(battle.FirstFaction) + " " + firstActor.AttackResources +
                    " / " + secondActor.AttackResources + " " + GetFactionLabel(battle.SecondFaction);
            }
        }
    }

    private void ResolveFrontierAttackTick(FrontierBattleState battle)
    {
        var firstActor = GetActor(battle.FirstFaction);
        var secondActor = GetActor(battle.SecondFaction);
        if (firstActor == null || secondActor == null)
        {
            return;
        }

        var firstDrain = CalculateFrontierDrain(battle.SecondFaction, battle.FirstFaction);
        var secondDrain = CalculateFrontierDrain(battle.FirstFaction, battle.SecondFaction);

        firstActor.DrainAttackResources(firstDrain);
        secondActor.DrainAttackResources(secondDrain);

        if (firstActor.AttackCharge <= 0f)
        {
            _board.TryRemoveFrontierCell(battle.FirstFaction, battle.SecondFaction);
        }

        if (secondActor.AttackCharge <= 0f)
        {
            _board.TryRemoveFrontierCell(battle.SecondFaction, battle.FirstFaction);
        }
    }

    private float CalculateFrontierDrain(PaperFaction attackerFaction, PaperFaction defenderFaction)
    {
        var attackerCells = _board.CountOwnedCells(attackerFaction);
        var defenderCells = _board.CountOwnedCells(defenderFaction);
        var territoryAdvantage = Mathf.Max(0, attackerCells - defenderCells);
        return Mathf.Ceil(FrontierAttackDrainPerSecond + (territoryAdvantage * 0.1f));
    }

    private List<FrontierPairInfo> BuildActiveFrontierPairs(List<PaperPrototypeBoard.FrontierSegment> segments)
    {
        var pairCenters = new Dictionary<string, Vector3>();
        var pairCounts = new Dictionary<string, int>();
        var pairFactions = new Dictionary<string, FrontierPairInfo>();

        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            var key = GetBattleKey(segment.FirstFaction, segment.SecondFaction);
            var midpoint = (segment.Start + segment.End) * 0.5f;
            if (!pairCenters.ContainsKey(key))
            {
                pairCenters[key] = midpoint;
                pairCounts[key] = 1;
                var factions = SortPair(segment.FirstFaction, segment.SecondFaction);
                pairFactions[key] = new FrontierPairInfo
                {
                    FirstFaction = factions.FirstFaction,
                    SecondFaction = factions.SecondFaction
                };
                continue;
            }

            pairCenters[key] += midpoint;
            pairCounts[key]++;
        }

        var result = new List<FrontierPairInfo>();
        foreach (var entry in pairCenters)
        {
            var pairInfo = pairFactions[entry.Key];
            pairInfo.Center = entry.Value / pairCounts[entry.Key];
            result.Add(pairInfo);
        }

        return result;
    }

    private void SyncFrontierBattleStates(List<FrontierPairInfo> activePairs)
    {
        var activeKeys = new HashSet<string>();
        for (var i = 0; i < activePairs.Count; i++)
        {
            var activePair = activePairs[i];
            var key = GetBattleKey(activePair.FirstFaction, activePair.SecondFaction);
            activeKeys.Add(key);
            if (_frontierBattles.ContainsKey(key))
            {
                continue;
            }

            var battle = new FrontierBattleState
            {
                FirstFaction = activePair.FirstFaction,
                SecondFaction = activePair.SecondFaction,
                TickTimer = 0f,
                CounterText = CreateFrontierCounterText(key)
            };

            _frontierBattles[key] = battle;
        }

        foreach (var entry in _frontierBattles)
        {
            if (entry.Value.CounterText != null)
            {
                entry.Value.CounterText.gameObject.SetActive(activeKeys.Contains(entry.Key));
            }
        }
    }

    private TextMesh CreateFrontierCounterText(string key)
    {
        var textObject = new GameObject("FrontierCounter_" + key);
        textObject.transform.SetParent(_frontierRoot, false);
        var text = textObject.AddComponent<TextMesh>();
        text.fontSize = 34;
        text.characterSize = 0.07f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = new Color(0.98f, 0.96f, 1f, 1f);
        var renderer = text.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sortingOrder = 1000;
        }

        return text;
    }

    private void EnsureFrontierRendererCount(int requiredCount)
    {
        while (_frontierRenderers.Count < requiredCount)
        {
            var frontierSegmentObject = new GameObject("Frontier_" + _frontierRenderers.Count);
            frontierSegmentObject.transform.SetParent(_frontierRoot, false);

            var renderer = frontierSegmentObject.AddComponent<LineRenderer>();
            renderer.material = new Material(Shader.Find("Sprites/Default"));
            renderer.textureMode = LineTextureMode.Tile;
            renderer.alignment = LineAlignment.TransformZ;
            renderer.startWidth = _board.CellSize * 0.22f;
            renderer.endWidth = _board.CellSize * 0.22f;
            renderer.numCapVertices = 4;
            renderer.sortingOrder = 18;
            renderer.positionCount = 2;
            renderer.enabled = false;
            _frontierRenderers.Add(renderer);
        }
    }

    private Texture2D GetFrontierStripeTexture(PaperFaction firstFaction, PaperFaction secondFaction)
    {
        var pair = SortPair(firstFaction, secondFaction);
        var key = GetBattleKey(pair.FirstFaction, pair.SecondFaction);
        if (_frontierStripeTextures.TryGetValue(key, out var texture))
        {
            return texture;
        }

        texture = CreateFrontierStripeTexture(GetFactionNeonColor(pair.FirstFaction), GetFactionNeonColor(pair.SecondFaction));
        _frontierStripeTextures[key] = texture;
        return texture;
    }

    private static Texture2D CreateFrontierStripeTexture(Color firstColor, Color secondColor)
    {
        const int width = 24;
        const int height = 4;
        const int stripeCount = 6;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Point;

        var stripeWidth = width / stripeCount;
        for (var x = 0; x < width; x++)
        {
            var stripeIndex = Mathf.Min(stripeCount - 1, x / stripeWidth);
            var color = (stripeIndex & 1) == 0 ? firstColor : secondColor;
            for (var y = 0; y < height; y++)
            {
                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();
        return texture;
    }

    private static Color GetFactionNeonColor(PaperFaction faction)
    {
        switch (faction)
        {
            case PaperFaction.Player:
                return new Color(1f, 1f, 1f, 1f);
            case PaperFaction.Enemy:
                return new Color(1f, 0.24f, 0.78f, 1f);
            case PaperFaction.EnemyTwo:
                return new Color(1f, 0.68f, 0.18f, 1f);
            case PaperFaction.EnemyThree:
                return new Color(0.76f, 0.42f, 1f, 1f);
            case PaperFaction.EnemyFour:
                return new Color(0.18f, 1f, 0.66f, 1f);
            default:
                return Color.white;
        }
    }

    private void UpdateEliminations()
    {
        for (var i = 0; i < _enemies.Count; i++)
        {
            var enemy = _enemies[i];
            if (_eliminatedFactions.Contains(enemy.Faction))
            {
                continue;
            }

            if (_board.CountOwnedCells(enemy.Faction) > 0)
            {
                continue;
            }

            _eliminatedFactions.Add(enemy.Faction);
            _board.SetBaseMarkerVisible(enemy.Faction, false);
            enemy.Respawn();
            enemy.gameObject.SetActive(false);
        }
    }

    private string GetEnemyTerritoryLine(int index)
    {
        if (index >= _enemies.Count)
        {
            return "0";
        }

        var enemy = _enemies[index];
        if (!IsEnemyActive(enemy))
        {
            return "OUT";
        }

        return _board.CountOwnedCells(enemy.Faction) + " | ATK " + enemy.AttackResources;
    }

    private PaperPrototypeActor GetActor(PaperFaction faction)
    {
        if (_eliminatedFactions.Contains(faction))
        {
            return null;
        }

        if (_player.Faction == faction)
        {
            return _player;
        }

        for (var i = 0; i < _enemies.Count; i++)
        {
            if (IsEnemyActive(_enemies[i]) && _enemies[i].Faction == faction)
            {
                return _enemies[i];
            }
        }

        return null;
    }

    private EnemyAiState GetEnemyAiState(PaperPrototypeActor actor)
    {
        for (var i = 0; i < _enemies.Count; i++)
        {
            if (_enemies[i] == actor)
            {
                return _enemyAiStates[i];
            }
        }

        return null;
    }

    private bool IsEnemyActive(PaperPrototypeActor enemy)
    {
        return enemy != null
            && enemy.gameObject.activeInHierarchy
            && !_eliminatedFactions.Contains(enemy.Faction);
    }

    private static string GetBattleKey(PaperFaction firstFaction, PaperFaction secondFaction)
    {
        var pair = SortPair(firstFaction, secondFaction);
        return ((int)pair.FirstFaction) + "_" + ((int)pair.SecondFaction);
    }

    private static FrontierPairInfo SortPair(PaperFaction firstFaction, PaperFaction secondFaction)
    {
        return (int)firstFaction < (int)secondFaction
            ? new FrontierPairInfo { FirstFaction = firstFaction, SecondFaction = secondFaction }
            : new FrontierPairInfo { FirstFaction = secondFaction, SecondFaction = firstFaction };
    }

    private static string GetFactionLabel(PaperFaction faction)
    {
        switch (faction)
        {
            case PaperFaction.Player:
                return "P";
            case PaperFaction.Enemy:
                return "A";
            case PaperFaction.EnemyTwo:
                return "B";
            case PaperFaction.EnemyThree:
                return "C";
            case PaperFaction.EnemyFour:
                return "D";
            default:
                return "?";
        }
    }

    private static string GetFactionHudLabel(PaperFaction faction)
    {
        switch (faction)
        {
            case PaperFaction.Player:
                return "Player";
            case PaperFaction.Enemy:
                return "Bot A";
            case PaperFaction.EnemyTwo:
                return "Bot B";
            case PaperFaction.EnemyThree:
                return "Bot C";
            case PaperFaction.EnemyFour:
                return "Bot D";
            default:
                return "?";
        }
    }
}
