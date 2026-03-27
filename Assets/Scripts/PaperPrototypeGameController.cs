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

    private sealed class EnemyAiState
    {
        public EnemyAiStyle Style;
        public EnemyAiPhase Phase;
        public Vector2Int TargetCell;
        public Vector2Int ExitCell;
        public Vector2Int SideCell;
        public Vector2Int ForwardCell;
        public Vector2Int ReturnCell;
        public Vector2Int ResourceCell;
        public Vector3 LastWorldPosition;
        public float StuckTimer;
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

    private const float InputDeadZone = 0.2f;
    private const float PointerDeltaThreshold = 4f;
    private const float MouseDirectionSmoothness = 0.2f;
    private const int GrowthCost = 1;
    private const float WinCoverageTarget = 0.5f;
    private const float FrontierAttackDrainPerSecond = 1f;
    private const float FrontierAttackTickInterval = 2f;
    private const string MainMenuSceneName = "MainMenu";
    private const float IntroHoldDuration = 0.45f;
    private const float IntroMoveDuration = 1.15f;
    private const float IntroZoomOutMultiplier = 1.3f;
    private const float CameraFollowLerp = 7.5f;
    private const float EnemyStuckReplanDelay = 0.55f;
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
    private Transform _cameraHudRoot;
    private int? _lastPlayerGrowthRow;
    private readonly Dictionary<PaperFaction, int?> _lastEnemyGrowthRows = new Dictionary<PaperFaction, int?>();
    private Vector2 _lastMouseScreenPosition;
    private Vector2 _smoothedMouseDirection;
    private Camera _mainCamera;
    private Vector3 _introStartCameraPosition;
    private Vector3 _introEndCameraPosition;
    private float _introStartCameraSize;
    private float _introEndCameraSize;
    private float _introTimer;
    private bool _wasMouseDragging;
    private bool _isGameOver;
    private bool _isPaused;
    private bool _isIntroActive;

    public void Initialize(PaperPrototypeBoard board)
    {
        _board = board;
        _mainCamera = Camera.main;
        CreateCameraHudRoot();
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
        UpdateCameraFollow();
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
            if (!IsEnemyActive(enemy))
            {
                continue;
            }

            var aiState = _enemyAiStates[i];
            UpdateEnemyAi(enemy, aiState, deltaTime);

            var direction = (Vector2)(_board.GetWorldPosition(aiState.TargetCell) - enemy.transform.position);
            direction = ApplyEnemyTrailAvoidance(enemy, direction);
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

    private void CreateEnemy(string actorName, PaperFaction faction, Color color, EnemyAiStyle style)
    {
        var enemy = CreateActor(actorName, faction, _board.GetSpawnCell(faction), color);
        _enemies.Add(enemy);
        _enemyAiStates.Add(new EnemyAiState
        {
            Style = style,
            Phase = EnemyAiPhase.ReturnHome,
            TargetCell = enemy.SpawnCell,
            ExitCell = enemy.SpawnCell,
            SideCell = enemy.SpawnCell,
            ForwardCell = enemy.SpawnCell,
            ReturnCell = enemy.SpawnCell,
            ResourceCell = enemy.SpawnCell
        });
        _lastEnemyGrowthRows[faction] = null;
    }

    private void BeginLevelIntro()
    {
        if (_mainCamera == null || _player == null)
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
        var paddedHalfHeight = (playerBounds.size.y * 0.5f) + (_board.CellSize * 1.25f);
        var paddedHalfWidth = (playerBounds.size.x * 0.5f) + (_board.CellSize * 1.25f);
        _introStartCameraSize = Mathf.Max(paddedHalfHeight, paddedHalfWidth / aspect);
        _introEndCameraSize = _introStartCameraSize * IntroZoomOutMultiplier;
        _introStartCameraPosition = new Vector3(playerBounds.center.x, playerBounds.center.y, -10f);
        _introEndCameraPosition = new Vector3(_player.transform.position.x, _player.transform.position.y, -10f);
        _introTimer = 0f;
        _isIntroActive = true;

        _mainCamera.orthographicSize = _introStartCameraSize;
        _mainCamera.transform.position = _introStartCameraPosition;
    }

    private void UpdateLevelIntro()
    {
        if (_mainCamera == null || _player == null)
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
        var liveEndPosition = new Vector3(_player.transform.position.x, _player.transform.position.y, -10f);
        _mainCamera.transform.position = Vector3.Lerp(_introStartCameraPosition, liveEndPosition, easedProgress);
        _mainCamera.orthographicSize = Mathf.Lerp(_introStartCameraSize, _introEndCameraSize, easedProgress);

        if (moveProgress >= 1f)
        {
            _isIntroActive = false;
        }
    }

    private void UpdateCameraFollow()
    {
        if (_mainCamera == null || _player == null)
        {
            return;
        }

        var targetPosition = new Vector3(_player.transform.position.x, _player.transform.position.y, -10f);
        var t = 1f - Mathf.Exp(-CameraFollowLerp * Time.unscaledDeltaTime);
        _mainCamera.transform.position = Vector3.Lerp(_mainCamera.transform.position, targetPosition, t);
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

        CreatePauseOverlayButton(_pauseOverlay.transform, "Resume Button", "Продолжить", new Vector2(0f, 10f), ResumeFromPause);
        CreatePauseOverlayButton(_pauseOverlay.transform, "Menu Button", "В меню", new Vector2(0f, -110f), ReturnToMainMenu);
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

    private void CreateCameraHudRoot()
    {
        var hudRootObject = new GameObject("Camera HUD");
        if (_mainCamera != null)
        {
            hudRootObject.transform.SetParent(_mainCamera.transform, false);
            hudRootObject.transform.localPosition = Vector3.zero;
            hudRootObject.transform.localScale = Vector3.one * 0.35f;
        }
        else
        {
            hudRootObject.transform.SetParent(transform, false);
        }

        _cameraHudRoot = hudRootObject.transform;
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
        textObject.transform.SetParent(_cameraHudRoot != null ? _cameraHudRoot : transform, false);
        textObject.transform.localPosition = new Vector3(0f, 6.9f, 9f);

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
        textObject.transform.SetParent(_cameraHudRoot != null ? _cameraHudRoot : transform, false);
        textObject.transform.localPosition = new Vector3(-6.8f, 6.1f, 9f);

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
        textObject.transform.SetParent(_cameraHudRoot != null ? _cameraHudRoot : transform, false);
        textObject.transform.localPosition = new Vector3(-10.0f, 4.8f - (hudIndex * 0.72f), 9f);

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
        UpdateEnemyStuckState(enemy, aiState, deltaTime);
        if (aiState.StuckTimer >= EnemyStuckReplanDelay)
        {
            RecoverEnemyFromStuck(enemy, aiState);
        }

        if (!enemy.IsOutsideTerritory)
        {
            if (aiState.Phase != EnemyAiPhase.ExitTerritory
                || aiState.TargetCell == enemy.CurrentCell
                || _board.IsBlocked(aiState.TargetCell))
            {
                PlanEnemyRun(enemy, aiState);
            }

            return;
        }

        switch (aiState.Phase)
        {
            case EnemyAiPhase.ExitTerritory:
                if (enemy.TrailLength > 0 || IsNearCell(enemy.CurrentCell, aiState.ExitCell, 1))
                {
                    aiState.Phase = EnemyAiPhase.SweepSide;
                    aiState.TargetCell = aiState.SideCell;
                }
                break;
            case EnemyAiPhase.SweepSide:
                if (IsNearCell(enemy.CurrentCell, aiState.SideCell, 1)
                    || enemy.TrailLength >= Mathf.Max(2, GetPreferredTrailLength(aiState.Style) / 2))
                {
                    aiState.Phase = EnemyAiPhase.SweepForward;
                    aiState.TargetCell = aiState.ForwardCell;
                }
                break;
            case EnemyAiPhase.SweepForward:
                if (IsNearCell(enemy.CurrentCell, aiState.ForwardCell, 1)
                    || enemy.TrailLength >= GetPreferredTrailLength(aiState.Style))
                {
                    aiState.Phase = EnemyAiPhase.ReturnHome;
                    UpdateEnemyReturnTarget(enemy, aiState);
                    break;
                }

                if (!_board.HasResource(aiState.ResourceCell))
                {
                    if (_board.TryGetClosestResourceCell(enemy.CurrentCell, out var replacementResource))
                    {
                        aiState.ResourceCell = replacementResource;
                        RefreshEnemyLoopRectangle(enemy, aiState);
                        aiState.TargetCell = aiState.ForwardCell;
                    }
                    else
                    {
                        aiState.Phase = EnemyAiPhase.ReturnHome;
                        UpdateEnemyReturnTarget(enemy, aiState);
                    }
                }

                break;
            default:
                UpdateEnemyReturnTarget(enemy, aiState);
                break;
        }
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
        aiState.LastWorldPosition = enemy.transform.position;

        if (!enemy.IsOutsideTerritory)
        {
            PlanEnemyRun(enemy, aiState);
            return;
        }

        if (aiState.Phase == EnemyAiPhase.ExitTerritory)
        {
            aiState.Phase = EnemyAiPhase.SweepSide;
            aiState.TargetCell = aiState.SideCell;
            return;
        }

        if (aiState.Phase == EnemyAiPhase.SweepSide)
        {
            aiState.Phase = EnemyAiPhase.SweepForward;
            aiState.TargetCell = aiState.ForwardCell;
            return;
        }

        if (aiState.Phase == EnemyAiPhase.SweepForward)
        {
            aiState.Phase = EnemyAiPhase.ReturnHome;
            UpdateEnemyReturnTarget(enemy, aiState);
            return;
        }

        aiState.Phase = EnemyAiPhase.ReturnHome;
        UpdateEnemyReturnTarget(enemy, aiState);
    }

    private Vector2 ApplyEnemyTrailAvoidance(PaperPrototypeActor enemy, Vector2 targetDirection)
    {
        var avoidance = Vector2.zero;
        var radiusSqr = EnemyTrailAvoidanceRadius * EnemyTrailAvoidanceRadius;

        AccumulateTrailAvoidance(enemy, _player, ref avoidance, radiusSqr);

        for (var i = 0; i < _enemies.Count; i++)
        {
            var otherEnemy = _enemies[i];
            if (!IsEnemyActive(otherEnemy) || otherEnemy == enemy)
            {
                continue;
            }

            AccumulateTrailAvoidance(enemy, otherEnemy, ref avoidance, radiusSqr);
        }

        if (avoidance.sqrMagnitude <= 0.0001f)
        {
            return targetDirection;
        }

        var blendedDirection = targetDirection.normalized + avoidance.normalized * EnemyTrailAvoidanceWeight;
        return blendedDirection.sqrMagnitude > 0.0001f ? blendedDirection.normalized : targetDirection;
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

        var title = CreateOverlayText("Victory Title", _victoryOverlay.transform, new Vector2(0f, 90f), new Vector2(640f, 120f), 56, "Победа!");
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

        var buttonText = CreateOverlayText("Menu Label", buttonObject.transform, Vector2.zero, buttonRect.sizeDelta, 38, "В меню");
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
