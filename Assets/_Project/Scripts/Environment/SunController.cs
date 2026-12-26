using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(Light))]
public class SunController : MonoBehaviour
{
    [Header("Saat")]
    [SerializeField, Tooltip("Günün saati (0–24)"), Range(0f, 24f)] private float hour = 10f;
    [SerializeField, Tooltip("Gün doğumu saati")] private float sunriseHour = 6f;
    [SerializeField, Tooltip("Gün batımı saati")] private float sunsetHour = 18f;

    [Header("Konum")]
    [SerializeField, Tooltip("Öğlen güneşinin ufuktan yüksekliği (derece)"), Range(5f, 90f)] private float maxElevation = 60f;
    [SerializeField, Tooltip("Güneşin doğduğu yön (derece, y ekseni etrafında). Gün boyunca 180° döner")] private float sunriseAzimuth = 90f;

    [Header("Işık")]
    [SerializeField, Tooltip("Öğlen ışık şiddeti")] private float maxIntensity = 1.5f;
    [SerializeField, Tooltip("Öğlen ışık rengi")] private Color noonColor = new Color(1f, 0.96f, 0.9f);
    [SerializeField, Tooltip("Ufka yakın (sabah/akşam) ışık rengi")] private Color horizonColor = new Color(1f, 0.55f, 0.3f);

    [Header("Yansıma")]
    [SerializeField, Tooltip("Güneş dönünce yeniden çizilecek probe'lar")] private ReflectionProbe[] probes;
    [SerializeField, Tooltip("Probe'ları yeniden çizmek için güneşin dönmesi gereken en küçük açı (derece)")] private float probeRefreshAngle = 2f;
    [SerializeField, Tooltip("Play'de karede en fazla kaç probe çizilsin"), Min(1)] private int probesPerFrame = 1;

    public float Hour
    {
        get => hour;
        set => hour = Mathf.Repeat(value, 24f);
    }

    public Vector3 LightDirection => transform.forward;

    public float Elevation { get; private set; }

    private Light sun;
    private float appliedHour = float.NaN;
    private Quaternion lastProbeRotation;
    private bool probesRendered;
    private int nextProbe;

    private bool ProbesPending => probes != null && nextProbe < probes.Length;

    private void OnEnable()
    {
        sun = GetComponent<Light>();
        RenderSettings.sun = sun;
        appliedHour = float.NaN;
        probesRendered = false;
    }

    private void Update()
    {
        if (!Mathf.Approximately(hour, appliedHour))
            Apply();

        if (!probesRendered || (!ProbesPending && Quaternion.Angle(lastProbeRotation, transform.rotation) >= probeRefreshAngle))
            StartProbeRefresh();

        RenderPendingProbes();
    }

    private void Apply()
    {
        appliedHour = hour;

        float dayFraction = (hour - sunriseHour) / Mathf.Max(0.01f, sunsetHour - sunriseHour);
        Elevation = maxElevation * Mathf.Sin(Mathf.PI * dayFraction);
        float azimuth = sunriseAzimuth + 180f * dayFraction;

        transform.rotation = Quaternion.Euler(Elevation, azimuth, 0f);

        float daylight = Mathf.Clamp01(Mathf.Sin(Elevation * Mathf.Deg2Rad));
        sun.intensity = maxIntensity * daylight;
        sun.color = Color.Lerp(horizonColor, noonColor, Mathf.Clamp01(Elevation / 30f));
        sun.enabled = Elevation > 0f;
    }

    private void StartProbeRefresh()
    {
        lastProbeRotation = transform.rotation;
        probesRendered = true;
        nextProbe = 0;
    }

    private void RenderPendingProbes()
    {
        int budget = Application.isPlaying ? probesPerFrame : int.MaxValue;
        while (ProbesPending && budget > 0)
        {
            ReflectionProbe probe = probes[nextProbe++];
            if (probe == null || !probe.isActiveAndEnabled || probe.mode != ReflectionProbeMode.Realtime)
                continue;
            probe.RenderProbe();
            budget--;
        }
    }

    private void OnValidate() => probesRendered = false;
}
