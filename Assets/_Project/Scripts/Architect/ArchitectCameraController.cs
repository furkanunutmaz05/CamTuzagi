using UnityEngine;
using UnityEngine.InputSystem;

public class ArchitectCameraController : MonoBehaviour
{
    [Header("Odak")]
    [SerializeField, Tooltip("Kameranın etrafında döndüğü başlangıç noktası (camların ortası)")] private Vector3 focus;
    [SerializeField, Tooltip("Odağın başlangıçtan en fazla uzaklaşabileceği yatay mesafe (m)"), Min(0f)] private float maxPanDistance = 60f;
    [SerializeField, Tooltip("Kayma hızı, uzaklığın katı (1/sn). Uzaktayken daha hızlı kayar"), Min(0f)] private float panSpeed = 1f;
    [SerializeField, Tooltip("Yükselme/alçalma hızı, uzaklığın katı (1/sn)"), Min(0f)] private float verticalSpeed = 0.6f;
    [SerializeField, Tooltip("Odağın en düşük yüksekliği (m, dünya)")] private float minFocusHeight = 1f;
    [SerializeField, Tooltip("Odağın başlangıçtan en fazla ne kadar yükselebileceği (m)"), Min(0f)] private float maxRise = 80f;

    [Header("Uzaklık")]
    [SerializeField, Tooltip("Başlangıç uzaklığı (m)"), Min(1f)] private float startDistance = 35f;
    [SerializeField, Min(1f)] private float minDistance = 8f;
    [SerializeField, Min(1f)] private float maxDistance = 120f;
    [SerializeField, Tooltip("Tekerlek bir tıkta uzaklığın ne kadarını değiştirir"), Range(0.01f, 0.5f)] private float zoomStep = 0.12f;

    [Header("Dönüş")]
    [SerializeField, Tooltip("Başlangıç eğimi (derece, yukarıdan bakış)")] private float startPitch = 20f;
    [SerializeField] private float minPitch = 5f;
    [SerializeField] private float maxPitch = 80f;
    [SerializeField, Tooltip("Q/E dönüş hızı (derece/sn)")] private float keyRotateSpeed = 90f;
    [SerializeField, Tooltip("Orta tuşla sürüklerken piksel başına dönüş (derece)")] private float mouseRotateSpeed = 0.25f;
    [SerializeField, Tooltip("Hareketin hedefe yaklaşma katsayısı (1/sn)")] private float smoothing = 10f;

    private InputAction moveAction;
    private Vector3 startFocus, targetFocus, currentFocus;
    private float yaw, pitch, distance, targetYaw, targetPitch, targetDistance;
    private float startDistanceConfigured = -1f, startYawConfigured;

    private void Awake()
    {
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        startFocus = targetFocus = currentFocus = focus;

        Vector3 dir = transform.forward; dir.y = 0f;
        targetYaw = yaw = dir.sqrMagnitude > 0.001f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 0f;
        targetPitch = pitch = startPitch;
        targetDistance = distance = startDistance;
        if (startDistanceConfigured < 0f) { startDistanceConfigured = startDistance; startYawConfigured = yaw; }
        Apply();
    }

    private void OnEnable() => moveAction.Enable();

    public void Configure(Vector3 newFocus, float newDistance, float newYaw)
    {
        focus = newFocus;
        startDistanceConfigured = newDistance;
        startYawConfigured = newYaw;
        startFocus = targetFocus = currentFocus = newFocus;
        startDistance = targetDistance = distance = Mathf.Clamp(newDistance, minDistance, maxDistance);
        targetYaw = yaw = newYaw;
        targetPitch = pitch = startPitch;
        Apply();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        Vector2 move = moveAction.ReadValue<Vector2>();
        Quaternion yawRot = Quaternion.Euler(0f, targetYaw, 0f);
        targetFocus += yawRot * new Vector3(move.x, 0f, move.y) * (panSpeed * targetDistance * dt);
        Vector3 offset = targetFocus - startFocus; offset.y = 0f;
        if (offset.magnitude > maxPanDistance)
        {
            offset = offset.normalized * maxPanDistance;
            targetFocus = new Vector3(startFocus.x + offset.x, targetFocus.y, startFocus.z + offset.z);
        }

        if (kb != null)
        {
            float vertical = 0f;
            if (kb.spaceKey.isPressed || kb.pageUpKey.isPressed) vertical += 1f;
            if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.pageDownKey.isPressed) vertical -= 1f;
            targetFocus.y += vertical * verticalSpeed * targetDistance * dt;
        }
        targetFocus.y = Mathf.Clamp(targetFocus.y, minFocusHeight, startFocus.y + maxRise);

        if (kb != null)
        {
            if (kb.qKey.isPressed) targetYaw += keyRotateSpeed * dt;
            if (kb.eKey.isPressed) targetYaw -= keyRotateSpeed * dt;
        }
        if (mouse != null)
        {
            if (mouse.middleButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue();
                targetYaw += d.x * mouseRotateSpeed;
                targetPitch -= d.y * mouseRotateSpeed;
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                targetDistance *= scroll > 0f ? 1f - zoomStep : 1f / (1f - zoomStep);
        }
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
        targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);

        float k = 1f - Mathf.Exp(-smoothing * dt);
        currentFocus = Vector3.Lerp(currentFocus, targetFocus, k);
        yaw = Mathf.LerpAngle(yaw, targetYaw, k);
        pitch = Mathf.Lerp(pitch, targetPitch, k);
        distance = Mathf.Lerp(distance, targetDistance, k);
        Apply();
    }

    public void ViewFrom(Vector3 eye, Vector3 lookAt)
    {
        Vector3 d = lookAt - eye;
        float dist = Mathf.Clamp(d.magnitude, minDistance, maxDistance);
        if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
        float newYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float newPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, minPitch, maxPitch);

        startFocus = targetFocus = lookAt;
        targetYaw = newYaw;
        targetPitch = newPitch;
        targetDistance = dist;
        currentFocus = lookAt; yaw = newYaw; pitch = newPitch; distance = dist;
        Apply();
    }

    public void ResetView() => Configure(focus, startDistanceConfigured, startYawConfigured);

    private void Apply()
    {
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(currentFocus - rot * Vector3.forward * distance, rot);
    }
}
