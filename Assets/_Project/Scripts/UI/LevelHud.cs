using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class LevelHud : MonoBehaviour
{
    [SerializeField] private LevelLoader loader;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private LevelGoal goal;
    [SerializeField] private SimulationRunner runner;

    [Header("Giriş kartı")]
    [SerializeField] private GameObject introPanel;
    [SerializeField] private TMP_Text introTitle;
    [SerializeField] private TMP_Text introBody;
    [SerializeField] private Button introStartButton;

    [Header("Oyun içi metinler")]
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private TMP_Text goalText;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private TMP_Text controlsText;
    [SerializeField, Tooltip("Bir eğitim ipucunun ekranda kalma süresi (gerçek saniye)")] private float hintDuration = 7f;

    public static bool IntroOpen { get; private set; }

    private const string BirdControls =
        "W/S burun aşağı/yukarı · A/D dön · Space kanat çırp · Shift süzül · yerdeyken W/S/A/D yürü, Space zıpla, art arda 2× Space havalan · Q kuş gözü · T konuş · Esc duraklat";
    private const string ArchitectControls =
        "1–6 önlem seç · Sol tık yerleştir · Sağ tık kaldır · F cephe/tek cam · R risk haritası · W/A/S/D kaydır · Boşluk/Ctrl yüksel/alçal · Q/E döndür · Tekerlek yakınlaş · V kuş gözü · Esc duraklat";
    private const string PreviewControls = "W/A/S/D kaydır · Boşluk/Ctrl yüksel/alçal · Q/E döndür · Tekerlek yakınlaş · V kuş gözü · Esc duraklat";
    private const string SimulationControls = "Simülasyon izleniyor · W/A/S/D kaydır · Boşluk/Ctrl yüksel/alçal · Q/E döndür · Tekerlek yakınlaş · V kuş gözü";

    private string[] hints;
    private int hintIndex;
    private float hintTimer;

    private void Awake()
    {
        if (introStartButton != null) introStartButton.onClick.AddListener(CloseIntro);
    }

    private void OnEnable()
    {
        if (gameManager != null) gameManager.ModeChanged += OnModeChanged;
        if (runner != null) runner.PhaseChanged += OnPhaseChanged;
    }

    private void OnDisable()
    {
        if (gameManager != null) gameManager.ModeChanged -= OnModeChanged;
        if (runner != null) runner.PhaseChanged -= OnPhaseChanged;
        if (IntroOpen) { IntroOpen = false; Time.timeScale = 1f; }
    }

    private void Start()
    {
        LevelData level = loader != null ? loader.Current : null;
        if (level == null) { SetActive(introPanel, false); return; }

        hints = level.TutorialHints;
        if (level.Number == 0 && GetComponent<TutorialNarrator>() == null) gameObject.AddComponent<TutorialNarrator>();
        hintIndex = 0;
        hintTimer = 0f;
        if (phaseText != null) phaseText.text = "";

        if (introTitle != null)
            introTitle.text = level.Number == 0 ? $"Eğitim: {level.Title}" : $"Bölüm {level.Number}: {level.Title}";
        if (introBody != null)
            introBody.text =
                $"{level.Description}\n\n" +
                $"<b>Öğreteceği:</b> {level.Lesson}\n\n" +
                "<b>1. Kuş ol:</b> parlayan halkaya uç. Camlara dikkat!\n" +
                "<b>2. Önlemsiz simülasyon:</b> kuşların camlarla ne yaşadığını izle.\n" +
                $"<b>3. Mimar ol:</b> {level.Budget} puanlık bütçeyle camlara önlem yerleştir.\n" +
                "<b>4. Önlemli simülasyon:</b> kuşlar aynı yollardan yine uçar; kaç kuşu kurtardığını gör.";
        OpenIntro();
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (IntroOpen)
        {
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                CloseIntro();
            return;
        }

        if (gameManager == null) return;

        if (goalText != null)
        {
            float d = gameManager.Mode == GameMode.Bird && goal != null ? goal.DistanceToBird : -1f;
            goalText.text = d >= 0f ? $"Hedefe {Mathf.RoundToInt(d)} m" : "";
        }

        if (hintText != null)
        {
            bool show = gameManager.Mode == GameMode.Bird && hints != null && hintIndex < hints.Length;
            hintText.text = show ? hints[hintIndex] : "";
            if (show && !DialogueUI.IsOpen && !PauseMenu.IsPaused)
            {
                hintTimer += Time.unscaledDeltaTime;
                if (hintTimer >= hintDuration) { hintTimer = 0f; hintIndex++; }
            }
        }
    }

    private void OnModeChanged(GameMode mode)
    {
        if (controlsText != null)
            controlsText.text = mode switch
            {
                GameMode.Bird => BirdControls,
                GameMode.Architect => gameManager.Stage == GameManager.ArchitectStage.Build ? ArchitectControls : PreviewControls,
                GameMode.Simulation => SimulationControls,
                _ => ""
            };
        if (phaseText != null && mode != GameMode.Simulation) phaseText.text = "";
    }

    private void OnPhaseChanged(string phase)
    {
        if (phaseText != null) phaseText.text = phase;
    }

    private void OpenIntro()
    {
        IntroOpen = true;
        SetActive(introPanel, true);
        Time.timeScale = 0f;
    }

    private void CloseIntro()
    {
        if (!IntroOpen) return;
        IntroOpen = false;
        SetActive(introPanel, false);
        Time.timeScale = 1f;
        AudioManager.PlayUi();
    }

    private static void SetActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active) go.SetActive(active);
    }
}
