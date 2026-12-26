using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum GameMode
{
    Bird,
    Architect,
    Simulation,
    Result
}

public class GameManager : MonoBehaviour
{
    [Header("Kuş modu")]
    [SerializeField, Tooltip("Oyuncu kuşu (Bird)")] private GameObject playerBird;
    [SerializeField, Tooltip("Kuşu takip eden CinemachineCamera")] private CinemachineCamera birdCamera;
    [SerializeField, Tooltip("Kuş modu HUD'u (çarpma sayacı)")] private GameObject birdHud;

    [Header("Mimar ve simülasyon")]
    [SerializeField, Tooltip("Binaya bakan sabit CinemachineCamera (mimar + simülasyon)")] private CinemachineCamera overviewCamera;
    [SerializeField] private MitigationPlacer placer;
    [SerializeField] private RiskMapView riskMap;
    [SerializeField, Tooltip("Mimar modu HUD'u (bütçe, Simülasyonu başlat düğmesi)")] private GameObject architectHud;
    [SerializeField] private SimulationRunner runner;

    [Header("Sonuç")]
    [SerializeField] private ResultScreen resultScreen;

    [Header("Başlangıç")]
    [SerializeField] private GameMode startMode = GameMode.Bird;
    [SerializeField, Tooltip("Geçici: Kuş modunda Enter mimar moduna geçirir (hedef bölgesi gelene kadar)")] private bool debugSkipKey = false;

    public GameMode Mode { get; private set; }

    public event Action<GameMode> ModeChanged;

    private void OnEnable()
    {
        if (runner != null) { runner.Completed += OnSimulationCompleted; runner.BeforeCompleted += OnBeforeCompleted; }
    }

    private void OnDisable()
    {
        if (runner != null) { runner.Completed -= OnSimulationCompleted; runner.BeforeCompleted -= OnBeforeCompleted; }
    }

    private void Start() => SetMode(startMode);

    private void Update()
    {
        var kb = Keyboard.current;
        if (debugSkipKey && Mode == GameMode.Bird && !DialogueUI.IsOpen && kb != null && kb.enterKey.wasPressedThisFrame)
            EnterArchitect();
    }

    public void EnterArchitect()
    {
        if (Mode == GameMode.Bird) AudioManager.PlaySuccess();
        SetMode(GameMode.Architect);
    }

    public enum ArchitectStage { WatchBefore, ReadyToBuild, Build }

    public ArchitectStage Stage => runner == null || !runner.HasBefore ? ArchitectStage.WatchBefore
                                 : buildUnlocked ? ArchitectStage.Build : ArchitectStage.ReadyToBuild;

    private bool buildUnlocked;

    public string PrimaryButtonLabel => Stage switch
    {
        ArchitectStage.WatchBefore => "Simülasyonu başlat\n<size=70%>(önlemsiz)</size>",
        ArchitectStage.ReadyToBuild => "Mimar moduna geç",
        _ => "Simülasyonu başlat\n<size=70%>(önlemli)</size>"
    };

    public void PrimaryAction()
    {
        if (Mode != GameMode.Architect || runner == null || runner.IsRunning) return;
        switch (Stage)
        {
            case ArchitectStage.WatchBefore:
                SetMode(GameMode.Simulation);
                ViewFromBirdStart();
                runner.RunBefore();
                break;
            case ArchitectStage.ReadyToBuild:
                buildUnlocked = true;
                AudioManager.PlayUi();
                SetMode(GameMode.Architect);
                break;
            default:
                StartSimulation();
                break;
        }
    }

    public void StartSimulation()
    {
        if (Mode != GameMode.Architect || runner == null || runner.IsRunning) return;
        SetMode(GameMode.Simulation);
        ViewFromBirdStart();
        runner.RunAfter();
    }

    private void OnBeforeCompleted(SimulationRunStats before) => SetMode(GameMode.Architect);

    private void ViewFromBirdStart()
    {
        var cam = overviewCamera != null ? overviewCamera.GetComponent<ArchitectCameraController>() : null;
        var loader = FindAnyObjectByType<LevelLoader>();
        if (cam == null || loader == null || loader.Current == null) return;

        LevelData level = loader.Current;
        Vector3 start = level.StartZoneCenter;
        Vector3 toTarget = level.TargetZoneCenter - start; toTarget.y = 0f;
        Vector3 dir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : Vector3.forward;
        Vector3 eye = start - dir * 12f + Vector3.up * 4f;
        cam.ViewFrom(eye, level.ArchitectFocus);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnSimulationCompleted(SimulationResult result)
    {
        SetMode(GameMode.Result);
        if (resultScreen != null) resultScreen.Show(result);
    }

    private void SetMode(GameMode mode)
    {
        if (mode == GameMode.Architect && Mode != GameMode.Architect) ViewFromBirdStart();
        Mode = mode;
        bool bird = mode == GameMode.Bird;
        bool architect = mode == GameMode.Architect && Stage == ArchitectStage.Build;

        SetActive(playerBird, bird);
        SetActive(birdHud, bird);
        if (birdCamera != null) birdCamera.gameObject.SetActive(bird);
        if (overviewCamera != null) overviewCamera.gameObject.SetActive(!bird);

        if (placer != null) placer.enabled = architect;
        if (riskMap != null) riskMap.enabled = architect;
        SetActive(architectHud, mode == GameMode.Architect);

        if (resultScreen != null && mode != GameMode.Result) resultScreen.Hide();

        Debug.Log($"[Oyun] Mod: {mode}", this);
        ModeChanged?.Invoke(mode);
    }

    private static void SetActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active) go.SetActive(active);
    }
}
