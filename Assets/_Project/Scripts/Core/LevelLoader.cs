using UnityEngine;

[DefaultExecutionOrder(-50)]
public class LevelLoader : MonoBehaviour
{
    [SerializeField] private LevelCatalog catalog;
    [SerializeField, Tooltip("Sahne menüden açılmadıysa (Editor'de doğrudan Play) yüklenecek bölüm")] private int defaultLevelIndex = 1;

    [Header("Sahne bağlantıları")]
    [SerializeField] private BirdController bird;
    [SerializeField] private BirdCollision birdCollision;
    [SerializeField] private LevelGoal goal;
    [SerializeField] private SunController sun;
    [SerializeField] private Budget budget;
    [SerializeField] private ArchitectCameraController architectCamera;
    [SerializeField] private BirdSpawner spawner;
    [SerializeField] private SimulationRunner runner;

    public LevelData Current { get; private set; }

    public int CurrentIndex { get; private set; }

    public LevelCatalog Catalog => catalog;

    public bool HasNext => catalog != null && CurrentIndex + 1 < catalog.Count;

    private void Awake()
    {
        if (catalog == null || catalog.Count == 0)
        {
            Debug.LogError("LevelLoader: bölüm kataloğu atanmamış.", this);
            return;
        }

        CurrentIndex = Mathf.Clamp(LevelSession.SelectedIndex >= 0 ? LevelSession.SelectedIndex : defaultLevelIndex, 0, catalog.Count - 1);
        LevelSession.SelectedIndex = CurrentIndex;
        Current = catalog.Get(CurrentIndex);
        Apply(Current);
    }

    private void Apply(LevelData level)
    {
        if (bird != null)
        {
            bird.transform.SetPositionAndRotation(level.PlayerStart, level.PlayerRotation);
            if (bird.TryGetComponent(out Rigidbody body))
            {
                body.position = level.PlayerStart;
                body.rotation = level.PlayerRotation;
            }
        }
        if (birdCollision != null) birdCollision.SetStart(level.PlayerStart, level.PlayerRotation);
        if (goal != null)
        {
            goal.Place(level.GoalPosition, level.GoalRadius);
            Vector3 dir = level.GoalPosition - level.PlayerStart; dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) goal.transform.rotation = Quaternion.LookRotation(dir);
        }
        if (sun != null) sun.Hour = level.StartHour;
        if (budget != null) budget.Initialize(level.Budget);
        if (architectCamera != null) architectCamera.Configure(level.ArchitectFocus, level.ArchitectDistance, level.ArchitectYaw);
        if (spawner != null)
            spawner.Configure(level.BirdCount, level.StartZoneCenter, level.StartZoneSize, level.TargetZoneCenter, level.TargetZoneSize);
        if (runner != null)
        {
            runner.SetHours(level.Hours);
            runner.SetFixedSeed(level.SimulationSeed);
        }

        Debug.Log($"[Bölüm] {level.Number}: {level.Title} (bütçe {level.Budget}, {level.BirdCount} kuş)", this);
    }

    public void LoadNext()
    {
        if (HasNext) LevelSession.LoadLevel(CurrentIndex + 1);
        else LevelSession.LoadMenu();
    }
}
