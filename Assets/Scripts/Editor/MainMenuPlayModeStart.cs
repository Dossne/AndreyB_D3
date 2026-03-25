#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class MainMenuPlayModeStart
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

    static MainMenuPlayModeStart()
    {
        EditorApplication.delayCall += ConfigurePlayModeStartScene;
    }

    private static void ConfigurePlayModeStartScene()
    {
        var mainMenuScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
        if (mainMenuScene == null)
        {
            return;
        }

        EditorSceneManager.playModeStartScene = mainMenuScene;
    }
}
#endif
