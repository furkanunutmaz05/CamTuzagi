using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class PlayFromMainMenu
{
    private const string MenuPath = "Cam Tuzağı/Play: Ana Menüden Başla";
    private const string PrefKey = "CamTuzagi.PlayFromMainMenu";
    private const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";

    static PlayFromMainMenu() => EditorApplication.delayCall += Apply;

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        Apply();
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    private static void Apply()
    {
        SceneAsset scene = null;
        if (Enabled)
        {
            scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath);
            if (scene == null)
            {
                foreach (string guid in AssetDatabase.FindAssets("MainMenu t:SceneAsset"))
                {
                    scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(AssetDatabase.GUIDToAssetPath(guid));
                    if (scene != null) break;
                }
            }
        }
        EditorSceneManager.playModeStartScene = scene;
    }
}
