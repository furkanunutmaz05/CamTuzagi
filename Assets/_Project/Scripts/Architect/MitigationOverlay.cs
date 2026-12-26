using UnityEngine;

[RequireComponent(typeof(MeshRenderer))]
public class MitigationOverlay : MonoBehaviour
{
    private const float SurfaceOffset = 0.005f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int PatternId = Shader.PropertyToID("_Pattern");
    private static readonly int TilingId = Shader.PropertyToID("_Tiling");
    private static readonly int SizeId = Shader.PropertyToID("_Size");
    private static readonly int UvOnlyId = Shader.PropertyToID("_UvOnly");

    [SerializeField, Tooltip("Bu katmanın önlemi")] private MitigationData data;

    private MaterialPropertyBlock block;

    public MitigationData Data => data;

    public GlassPanel Panel { get; private set; }

    private void OnEnable() => ApplyPattern();

    private void OnValidate() => ApplyPattern();

    public void Attach(GlassPanel panel, MitigationData mitigation, Vector3 worldNormal)
    {
        if (mitigation != null && mitigation.Kind != MitigationKind.Overlay)
            Debug.LogWarning($"{mitigation.name} bir overlay önlemi değil", this);

        data = mitigation;
        Panel = panel;

        Transform p = panel.transform;
        var box = panel.GetComponent<BoxCollider>();
        Vector3 center = box != null ? box.center : Vector3.zero;
        Vector3 size = box != null ? box.size : Vector3.one;

        float side = Vector3.Dot(worldNormal, p.forward) >= 0f ? 1f : -1f;
        float localOffset = SurfaceOffset / Mathf.Max(Mathf.Abs(p.lossyScale.z), 1e-4f);

        transform.SetParent(p, false);
        transform.localPosition = center + new Vector3(0f, 0f, side * (size.z * 0.5f + localOffset));
        transform.localRotation = side > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        transform.localScale = new Vector3(size.x, size.y, 1f);

        ApplyPattern();
    }

    public void ApplyPattern()
    {
        if (data == null) return;
        var rend = GetComponent<MeshRenderer>();
        if (rend == null) return;

        Vector3 s = transform.lossyScale;
        var tiling = new Vector4(Mathf.Abs(s.x) / data.Spacing, Mathf.Abs(s.y) / data.Spacing, 0f, 0f);

        block ??= new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);
        block.SetColor(ColorId, data.Color);
        block.SetFloat(PatternId, (float)data.Pattern);
        block.SetVector(TilingId, tiling);
        block.SetFloat(SizeId, data.PatternSize);
        block.SetFloat(UvOnlyId, data.UvOnly ? 1f : 0f);
        rend.SetPropertyBlock(block);
    }
}
