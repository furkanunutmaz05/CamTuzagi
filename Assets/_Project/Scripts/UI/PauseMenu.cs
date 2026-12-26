using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField, Tooltip("Açılıp kapanan panel (bu nesnenin çocuğu)")] private GameObject panel;
    [SerializeField] private Button resumeButton;
    [SerializeField, Tooltip("Yalnızca kuş modunda görünür")] private Button skipBirdButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button menuButton;
    [SerializeField] private Button quitButton;

    public static bool IsPaused { get; private set; }

    private float savedTimeScale = 1f;
    private InputActionMap playerMap;

    private void Awake()
    {
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (skipBirdButton != null) skipBirdButton.onClick.AddListener(() => { Resume(); gameManager.EnterArchitect(); });
        if (restartButton != null) restartButton.onClick.AddListener(() => { Resume(); gameManager.RestartLevel(); });
        if (menuButton != null) menuButton.onClick.AddListener(() => { Resume(); LevelSession.LoadMenu(); });
        if (quitButton != null) quitButton.onClick.AddListener(Quit);
        playerMap = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Player") : null;
        if (panel != null) panel.SetActive(false);
        IsPaused = false;
    }

    private void OnDisable()
    {
        if (IsPaused) Resume();
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
        if (DialogueUI.IsOpen || DialogueUI.LastClosedFrame == Time.frameCount || LevelHud.IntroOpen) return;

        if (IsPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        playerMap?.Disable();
        if (skipBirdButton != null)
            skipBirdButton.gameObject.SetActive(gameManager != null && gameManager.Mode == GameMode.Bird);
        if (panel != null) panel.SetActive(true);
        AudioManager.PlayUi();
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = savedTimeScale;
        playerMap?.Enable();
        if (panel != null) panel.SetActive(false);
        AudioManager.PlayUi();
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
