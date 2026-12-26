using UnityEngine;

public enum MitigationKind
{
    Overlay,
    Awning,
    Tilt
}

public enum OverlayPattern
{
    Dots = 0,
    Stripes = 1,
    SingleSticker = 2
}

[CreateAssetMenu(fileName = "Mitigation", menuName = "Cam Tuzağı/Mitigation Data")]
public class MitigationData : ScriptableObject
{
    [Header("Kart")]
    [SerializeField, Tooltip("Mimar modu kartında görünen ad")] private string displayName = "Önlem";
    [SerializeField, TextArea(2, 4), Tooltip("Kartta görünen kısa bilgi")] private string description;
    [SerializeField, Tooltip("Bütçeden düşülecek puan (1–4, bölüm bütçesi 8–15)"), Min(0)] private int cost = 2;

    [Header("Risk")]
    [SerializeField, Tooltip("Desen koruması (0–1). risk = yansıma × (1 − koruma) × (1 − eğim koruması)"), Range(0f, 1f)]
    private float protection = 0.5f;

    [Header("Görünüm")]
    [SerializeField] private MitigationKind kind = MitigationKind.Overlay;
    [SerializeField] private OverlayPattern pattern = OverlayPattern.Dots;
    [SerializeField, Tooltip("Desen hücresinin boyu (metre). Tek çıkartmada çıkartmanın boyu"), Min(0.01f)]
    private float spacing = 0.05f;
    [SerializeField, Tooltip("Nokta çapının / şerit genişliğinin hücreye oranı"), Range(0.02f, 1f)]
    private float patternSize = 0.25f;
    [SerializeField] private Color color = Color.white;
    [SerializeField, Tooltip("UV çıkartma: insana soluk görünür, Kuş gözü modunda belirginleşir")] private bool uvOnly;

    public string DisplayName => displayName;
    public string Description => description;
    public int Cost => cost;
    public float Protection => protection;
    public MitigationKind Kind => kind;
    public OverlayPattern Pattern => pattern;
    public float Spacing => spacing;
    public float PatternSize => patternSize;
    public Color Color => color;
    public bool UvOnly => uvOnly;
}
