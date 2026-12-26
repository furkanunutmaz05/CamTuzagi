using UnityEngine;

public class GlassImpactMarks : MonoBehaviour
{
    [SerializeField, Tooltip("Materials/BloodSplat (URP Lit, Transparent)")] private Material markMaterial;
    [SerializeField, Tooltip("İzin kenar uzunluğu (m), en az–en çok")] private Vector2 sizeRange = new(0.45f, 0.65f);
    [SerializeField, Tooltip("Cam yüzeyinden uzaklık (m). Z-fighting olmasın diye")] private float surfaceOffset = 0.015f;
    [SerializeField, Tooltip("Normal etrafında en büyük dönme (derece). Küçük tutulur ki akıntılar aşağı aksın")] private float maxRoll = 15f;

    private static Mesh quadMesh;
    private Transform container;

    public void Clear()
    {
        if (container != null) Destroy(container.gameObject);
        container = null;
    }

    public void Add(Vector3 point, Vector3 normal)
    {
        if (markMaterial == null) return;
        if (container == null)
        {
            container = new GameObject("CamIzleri").transform;
            container.SetParent(transform, false);
        }

        Vector3 up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
        Quaternion rot = Quaternion.LookRotation(-normal, up) * Quaternion.Euler(0f, 0f, Random.Range(-maxRoll, maxRoll));

        var go = new GameObject("KanIzi");
        go.transform.SetParent(container, false);
        go.transform.SetPositionAndRotation(point + normal * surfaceOffset, rot);
        go.transform.localScale = Vector3.one * Random.Range(sizeRange.x, sizeRange.y);

        go.AddComponent<MeshFilter>().sharedMesh = GetQuad();
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = markMaterial;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Mesh GetQuad()
    {
        if (quadMesh != null) return quadMesh;
        quadMesh = new Mesh { name = "MarkQuad" };
        quadMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
        };
        quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quadMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quadMesh.RecalculateNormals();
        quadMesh.RecalculateTangents();
        quadMesh.RecalculateBounds();
        return quadMesh;
    }
}
