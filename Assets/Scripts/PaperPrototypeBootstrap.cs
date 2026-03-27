using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Networking;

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
        Camera.main.backgroundColor = new Color(0.02f, 0.01f, 0.08f, 1f);
    }
}

[DefaultExecutionOrder(-1100)]
public sealed class PaperPrototypeMusicBootstrap : MonoBehaviour
{
    private const string MusicFileName = "a31df44c3944ea6.mp3";
    private const float DefaultMusicVolume = 0.1f;

    private static bool _isBootstrapped;

    private AudioSource _audioSource;
    private AudioClip _musicClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetBootstrapState()
    {
        _isBootstrapped = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureBootstrap()
    {
        if (FindFirstObjectByType<PaperPrototypeMusicBootstrap>() != null)
        {
            return;
        }

        var musicObject = new GameObject("Paper Prototype Music");
        DontDestroyOnLoad(musicObject);
        musicObject.AddComponent<PaperPrototypeMusicBootstrap>();
    }

    private void Awake()
    {
        if (_isBootstrapped)
        {
            Destroy(gameObject);
            return;
        }

        _isBootstrapped = true;
        DontDestroyOnLoad(gameObject);

        _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = true;
        _audioSource.spatialBlend = 0f;
        _audioSource.volume = DefaultMusicVolume;

        StartCoroutine(LoadMusicCoroutine());
    }

    private IEnumerator LoadMusicCoroutine()
    {
        var musicPath = Path.Combine(Application.dataPath, "Sound", MusicFileName);
        if (!File.Exists(musicPath))
        {
            Debug.LogWarning("Music file not found at path: " + musicPath);
            yield break;
        }

        var musicUri = "file:///" + musicPath.Replace("\\", "/");
        using (var request = UnityWebRequestMultimedia.GetAudioClip(musicUri, AudioType.MPEG))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("Failed to load music track: " + request.error);
                yield break;
            }

            _musicClip = DownloadHandlerAudioClip.GetContent(request);
            if (_musicClip == null)
            {
                Debug.LogWarning("Music clip could not be created.");
                yield break;
            }

            _musicClip.name = MusicFileName;
            _audioSource.clip = _musicClip;
            _audioSource.Play();
        }
    }
}
