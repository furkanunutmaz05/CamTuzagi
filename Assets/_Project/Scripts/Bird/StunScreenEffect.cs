using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Volume))]
public class StunScreenEffect : MonoBehaviour
{
    [SerializeField, Tooltip("Tam etkide pozlama değişimi (EV). Her -1 EV parlaklığı yarıya indirir")] private float exposure = -5f;
    [SerializeField, Tooltip("Tam etkide kenar kararması (0–1)"), Range(0f, 1f)] private float vignette = 0.5f;
    [SerializeField, Tooltip("Bulanıklığın tam güce ulaştığı uzaklık (m)")] private float blurEndDistance = 8f;

    private Volume volume;
    private VolumeProfile profile;

    private void Awake()
    {
        profile = ScriptableObject.CreateInstance<VolumeProfile>();

        ColorAdjustments colorAdjustments = profile.Add<ColorAdjustments>();
        colorAdjustments.postExposure.Override(exposure);

        Vignette vignetteOverride = profile.Add<Vignette>();
        vignetteOverride.intensity.Override(vignette);

        DepthOfField depthOfField = profile.Add<DepthOfField>();
        depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
        depthOfField.gaussianStart.Override(0f);
        depthOfField.gaussianEnd.Override(blurEndDistance);
        depthOfField.gaussianMaxRadius.Override(1.5f);

        volume = GetComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.weight = 0f;
        volume.sharedProfile = profile;
    }

    private void Start()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null && !mainCamera.GetUniversalAdditionalCameraData().renderPostProcessing)
            Debug.LogWarning("StunScreenEffect: Main Camera'da Post Processing kapalı, sersemleme efekti görünmez.", mainCamera);
    }

    public void SetIntensity(float intensity)
    {
        volume.weight = Mathf.Clamp01(intensity);
    }

    private void OnDestroy()
    {
        Destroy(profile);
    }
}
