using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class BirdEyeView : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField, Tooltip("Açıkken gösterilen kısa açıklama (boş bırakılabilir)")] private TMP_Text infoText;
    [SerializeField, Tooltip("Geçiş süresi (sn)"), Min(0.01f)] private float fadeTime = 0.35f;
    [SerializeField] private Color uvTint = new Color(0.88f, 0.8f, 1f);

    [Header("Geniş görüş (kuş modu)")]
    [SerializeField, Tooltip("Kuş gözünde takip kamerasının FOV'una eklenen açı (60 → ~100 derece)")] private float fovBoost = 40f;
    [SerializeField, Tooltip("Balık gözü bükülmesi (URP Lens Distortion, + = fıçı/balık gözü)"), Range(0f, 1f)] private float distortion = 0.4f;
    [SerializeField, Tooltip("Bükülmede köşelerdeki boşluğu gizleyen yakınlaştırma"), Range(1f, 1.5f)] private float distortionScale = 1.1f;

    private static readonly int BirdEyeId = Shader.PropertyToID("_BirdEyeView");

    public bool Active { get; private set; }

    public static float FieldOfViewBoost { get; private set; }

    private float blend;
    private Volume volume;
    private VolumeProfile profile;
    private LensDistortion lens;

    private void Awake()
    {
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var color = profile.Add<ColorAdjustments>(true);
        color.colorFilter.Override(uvTint);
        color.saturation.Override(-15f);
        color.contrast.Override(15f);
        color.postExposure.Override(0.2f);
        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.35f);
        vignette.color.Override(new Color(0.15f, 0f, 0.3f));
        lens = profile.Add<LensDistortion>(true);
        lens.intensity.Override(distortion);
        lens.scale.Override(distortionScale);

        var go = new GameObject("KusGozuVolume");
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 5f;
        volume.sharedProfile = profile;
        volume.weight = 0f;

        Shader.SetGlobalFloat(BirdEyeId, 0f);
        if (infoText != null) infoText.text = "";
    }

    private void OnDestroy()
    {
        Shader.SetGlobalFloat(BirdEyeId, 0f);
        FieldOfViewBoost = 0f;
        if (profile != null) Destroy(profile);
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && !DialogueUI.IsOpen && !PauseMenu.IsPaused && !LevelHud.IntroOpen && gameManager != null)
        {
            bool bird = gameManager.Mode == GameMode.Bird;
            bool other = gameManager.Mode == GameMode.Architect || gameManager.Mode == GameMode.Simulation;
            if ((bird && kb.qKey.wasPressedThisFrame) || (other && kb.vKey.wasPressedThisFrame))
                Toggle();
        }

        float target = Active ? 1f : 0f;
        if (!Mathf.Approximately(blend, target))
        {
            blend = Mathf.MoveTowards(blend, target, Time.unscaledDeltaTime / fadeTime);
            volume.weight = blend;
            Shader.SetGlobalFloat(BirdEyeId, blend);
        }
        bool birdMode = gameManager != null && gameManager.Mode == GameMode.Bird;
        FieldOfViewBoost = birdMode ? fovBoost * blend : 0f;
        if (lens != null) lens.intensity.value = birdMode ? distortion : 0f;
    }

    public void Toggle()
    {
        Active = !Active;
        AudioManager.PlayUi();
        if (infoText != null)
            infoText.text = Active
                ? "<b>Kuş gözü</b>: gözler yanda, görüş geniş ama önde derinlik zayıf. Camın kenarı ve parlaması kaybolur, yansıma gerçek gibi görünür. UV çıkartmalar ise kuşa parlak görünür."
                : "";
    }
}
