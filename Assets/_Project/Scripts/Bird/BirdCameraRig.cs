using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(CinemachineCamera))]
public class BirdCameraRig : MonoBehaviour
{
    [SerializeField, Tooltip("Takip edilecek kuş")] private BirdController bird;

    [Header("Görüş açısı")]
    [SerializeField, Tooltip("En düşük hızdaki FOV (derece)")] private float baseFieldOfView = 60f;
    [SerializeField, Tooltip("En yüksek hızda FOV'a eklenen açı (derece)")] private float maxFieldOfViewBoost = 10f;
    [SerializeField, Tooltip("FOV'un hedefe yaklaşma katsayısı (1/sn)")] private float fieldOfViewSmoothing = 3f;

    [Header("Dönüşte eğilme")]
    [SerializeField, Tooltip("Kuşun yatış açısının kameraya aktarılan oranı"), Range(0f, 1f)] private float bankToDutch = 0.25f;
    [SerializeField, Tooltip("Eğilmenin hedefe yaklaşma katsayısı (1/sn)")] private float dutchSmoothing = 4f;

    private CinemachineCamera cinemachineCamera;
    private BirdCollision birdCollision;

    private void Awake()
    {
        cinemachineCamera = GetComponent<CinemachineCamera>();

        if (bird == null)
        {
            Debug.LogError("BirdCameraRig: Bird alanı boş. Bu bileşen CinemachineCamera nesnesinde olmalı ve Bird alanına kuş sürüklenmeli.", this);
            enabled = false;
            return;
        }

        cinemachineCamera.Target.TrackingTarget = bird.transform;
        birdCollision = bird.GetComponent<BirdCollision>();
    }

    private void OnEnable()
    {
        if (birdCollision != null)
            birdCollision.Respawned += SnapToBird;
    }

    private void OnDisable()
    {
        if (birdCollision != null)
            birdCollision.Respawned -= SnapToBird;
    }

    private void SnapToBird()
    {
        cinemachineCamera.PreviousStateIsValid = false;
    }

    private void Update()
    {
        float targetFieldOfView = baseFieldOfView + maxFieldOfViewBoost * bird.NormalizedSpeed + BirdEyeView.FieldOfViewBoost;
        float targetDutch = bird.Bank * bankToDutch;

        ref LensSettings lens = ref cinemachineCamera.Lens;
        lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, targetFieldOfView, 1f - Mathf.Exp(-fieldOfViewSmoothing * Time.deltaTime));
        lens.Dutch = Mathf.Lerp(lens.Dutch, targetDutch, 1f - Mathf.Exp(-dutchSmoothing * Time.deltaTime));
    }
}
