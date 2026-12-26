using UnityEngine;

[CreateAssetMenu(fileName = "Level", menuName = "Cam Tuzağı/Level Data")]
public class LevelData : ScriptableObject
{
    [Header("Kimlik")]
    [SerializeField, Tooltip("0 eğitim, 1–3 asıl bölümler")] private int number;
    [SerializeField] private string title = "Bölüm";
    [SerializeField, TextArea(2, 4), Tooltip("Bölüm seçiminde ve giriş kartında görünen kısa açıklama")] private string description;
    [SerializeField, Tooltip("Bölümün öğrettiği şey (giriş kartının başlığı)")] private string lesson;

    [Header("Kuş modu")]
    [SerializeField] private Vector3 playerStart = new Vector3(25f, 12f, 25f);
    [SerializeField, Tooltip("Başlangıç yönü (derece, y ekseni)")] private float playerYaw = 90f;
    [SerializeField, Tooltip("Hedef bölgenin merkezi")] private Vector3 goalPosition = new Vector3(100f, 15f, 60f);
    [SerializeField, Min(1f)] private float goalRadius = 8f;
    [SerializeField, TextArea(1, 3), Tooltip("Eğitim ipuçları; sırayla gösterilir (boşsa gösterilmez)")] private string[] tutorialHints;

    [Header("Güneş")]
    [SerializeField, Tooltip("Simülasyonun koşulduğu saatler. İlki kuş ve mimar modunun saatidir. Birden çok saat varsa kuşlar saatlere bölünür"), Range(0f, 24f)]
    private float[] hours = { 10f };

    [Header("Mimar modu")]
    [SerializeField, Min(0)] private int budget = 10;
    [SerializeField, Tooltip("Mimar kamerasının baktığı nokta (ilgili binanın ortası)")] private Vector3 architectFocus = new Vector3(84f, 12f, 18f);
    [SerializeField, Min(5f)] private float architectDistance = 45f;
    [SerializeField, Tooltip("Mimar kamerasının başlangıç yönü (derece)")] private float architectYaw = 0f;

    [Header("Simülasyon")]
    [SerializeField, Min(1)] private int birdCount = 25;
    [SerializeField, Tooltip("Sabit simülasyon seed'i: her denemede aynı kuşlar uçar, oyuncu çarpma izlerinden öğrenir")] private int simulationSeed = 1;
    [SerializeField] private Vector3 startZoneCenter = new Vector3(30f, 15f, 30f);
    [SerializeField] private Vector3 startZoneSize = new Vector3(30f, 10f, 30f);
    [SerializeField] private Vector3 targetZoneCenter = new Vector3(130f, 20f, 30f);
    [SerializeField] private Vector3 targetZoneSize = new Vector3(30f, 15f, 30f);

    [Header("Biliyor muydun?")]
    [SerializeField, TextArea(2, 4)] private string[] facts;

    public int Number => number;
    public string Title => title;
    public string Description => description;
    public string Lesson => lesson;
    public Vector3 PlayerStart => playerStart;
    public Quaternion PlayerRotation => Quaternion.Euler(0f, playerYaw, 0f);
    public Vector3 GoalPosition => goalPosition;
    public float GoalRadius => goalRadius;
    public string[] TutorialHints => tutorialHints;
    public float[] Hours => hours;
    public float StartHour => hours != null && hours.Length > 0 ? hours[0] : 10f;
    public int Budget => budget;
    public Vector3 ArchitectFocus => architectFocus;
    public float ArchitectDistance => architectDistance;
    public float ArchitectYaw => architectYaw;
    public int BirdCount => birdCount;
    public int SimulationSeed => simulationSeed;
    public Vector3 StartZoneCenter => startZoneCenter;
    public Vector3 StartZoneSize => startZoneSize;
    public Vector3 TargetZoneCenter => targetZoneCenter;
    public Vector3 TargetZoneSize => targetZoneSize;
    public string[] Facts => facts;
}
