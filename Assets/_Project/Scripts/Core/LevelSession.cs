using UnityEngine;
using UnityEngine.SceneManagement;

public static class LevelSession
{
    public const string MenuScene = "MainMenu";
    public const string GameScene = "CityBlock";

    public static int SelectedIndex { get; set; } = -1;

    public static int GetStars(int levelIndex) => PlayerPrefs.GetInt($"CamTuzagi.Stars.{levelIndex}", 0);

    public static bool IsCompleted(int levelIndex) => PlayerPrefs.GetInt($"CamTuzagi.Done.{levelIndex}", 0) > 0;

    public static void SaveStars(int levelIndex, int stars)
    {
        PlayerPrefs.SetInt($"CamTuzagi.Done.{levelIndex}", 1);
        if (stars > GetStars(levelIndex)) PlayerPrefs.SetInt($"CamTuzagi.Stars.{levelIndex}", stars);
        PlayerPrefs.Save();
    }

    public static bool IsUnlocked(int levelIndex) => levelIndex <= 1 || IsCompleted(levelIndex - 1) || GetStars(levelIndex - 1) > 0;

    public static void LoadLevel(int levelIndex)
    {
        SelectedIndex = levelIndex;
        Time.timeScale = 1f;
        SceneManager.LoadScene(GameScene);
    }

    public static void LoadMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(MenuScene);
    }
}
