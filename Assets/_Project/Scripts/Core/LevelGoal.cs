using UnityEngine;

public class LevelGoal : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField, Tooltip("Oyuncu kuşu")] private Transform bird;
    [SerializeField, Min(1f)] private float radius = 8f;
    [SerializeField] private Color color = new Color(1f, 0.85f, 0.25f, 0.55f);
    [SerializeField, Tooltip("Halkanın dönme hızı (derece/sn)")] private float spinSpeed = 30f;

    private LineRenderer ring, beam;
    private Transform ringPivot;

    public float DistanceToBird => bird != null && isActiveAndEnabled ? Vector3.Distance(bird.position, transform.position) : -1f;

    private void Awake() => BuildVisual();

    private void OnEnable()
    {
        if (gameManager != null) gameManager.ModeChanged += OnModeChanged;
    }

    private void OnDisable()
    {
        if (gameManager != null) gameManager.ModeChanged -= OnModeChanged;
    }

    private void OnModeChanged(GameMode mode) => SetVisible(mode == GameMode.Bird);

    public void Place(Vector3 position, float newRadius)
    {
        transform.position = position;
        radius = newRadius;
        BuildVisual();
    }

    private void Update()
    {
        if (ringPivot != null) ringPivot.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        if (gameManager == null || bird == null || gameManager.Mode != GameMode.Bird) return;
        if ((bird.position - transform.position).sqrMagnitude <= radius * radius)
        {
            Debug.Log("[Hedef] Kuş hedef bölgeye ulaştı", this);
            gameManager.EnterArchitect();
        }
    }

    private void SetVisible(bool visible)
    {
        if (ring != null) ring.enabled = visible;
        if (beam != null) beam.enabled = visible;
    }

    private void BuildVisual()
    {
        var mat = new Material(Shader.Find("Sprites/Default"));

        if (ringPivot == null)
        {
            ringPivot = new GameObject("Halka").transform;
            ringPivot.SetParent(transform, false);
            ring = ringPivot.gameObject.AddComponent<LineRenderer>();
            beam = new GameObject("Sutun").AddComponent<LineRenderer>();
            beam.transform.SetParent(transform, false);
        }

        const int segments = 48;
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = segments;
        ring.widthMultiplier = 0.6f;
        ring.sharedMaterial = mat;
        ring.startColor = ring.endColor = color;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }

        beam.useWorldSpace = true;
        beam.positionCount = 2;
        beam.SetPosition(0, new Vector3(transform.position.x, 0f, transform.position.z));
        beam.SetPosition(1, transform.position + Vector3.up * (radius + 40f));
        beam.widthMultiplier = 1.2f;
        beam.sharedMaterial = mat;
        var fade = color; fade.a = 0f;
        beam.startColor = color;
        beam.endColor = fade;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
