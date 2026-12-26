using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public class PlanarReflectionManager : MonoBehaviour
{
    [Header("Maliyet")]
    [SerializeField, Tooltip("Karede en fazla kaç yansıma çizilsin (= aynı anda planar cephe sayısı)"), Range(1, 8)] private int rendersPerFrame = 3;
    [SerializeField, Tooltip("Yansımada çizilen en uzak mesafe (m)"), Min(20f)] private float reflectionDistance = 250f;
    [SerializeField, Tooltip("Yansımada gölge çizilsin mi? Kapalı olması daha ucuzdur")] private bool renderShadows;
    [SerializeField, Tooltip("Yansımada çizilecek katmanlar")] private LayerMask reflectionMask = ~0;

    [Header("Görünüm")]
    [SerializeField, Tooltip("Planar ile probe arasındaki geçiş süresi (sn)"), Min(0.01f)] private float fadeTime = 0.3f;
    [SerializeField, Tooltip("Ekranın bu oranından küçük görünen cepheler probe'da kalır"), Range(0f, 0.01f)] private float minScreenArea = 0.0002f;
    [SerializeField, Tooltip("Kırpma düzleminin cam yüzeyinden öne kayması (m)")] private float clipPlaneOffset = 0.07f;

    private const float GroupDistance = 30f;
    private const float CropMargin = 0.12f;
    private const float KeepAlive = 0.5f;
    private const int OcclusionInterval = 6;

    private static readonly int TextureId = Shader.PropertyToID("_PlanarReflectionTex");
    private static readonly int MatrixId = Shader.PropertyToID("_PlanarMatrix");
    private static readonly int WeightId = Shader.PropertyToID("_PlanarWeight");

    private class Group
    {
        public Vector3 Normal, Point;
        public Bounds Bounds;
        public readonly List<Renderer> Renderers = new();
        public RenderTexture Texture;
        public Vector4 Crop;
        public float Area;
        public float LastSeen = -99f;
        public int LastRendered = -1;
        public int SampleIndex;
        public float Weight;
        public bool Visible;
    }

    private readonly List<Group> groups = new();
    private readonly List<Group> visible = new();
    private readonly Dictionary<int, Stack<RenderTexture>> pool = new();
    private readonly List<RenderTexture> allTextures = new();
    private readonly Plane[] frustum = new Plane[6];
    private readonly Vector3[] corners = new Vector3[8];
    private Camera reflectionCamera;
    private MaterialPropertyBlock block;
    private int activeCount;
    private int lastTick = -1;

    public string Stats
    {
        get
        {
            int oldest = 0, waiting = 0;
            foreach (Group g in visible)
            {
                if (g.Texture == null) waiting++;
                else if (g.Weight >= 1f) oldest = Mathf.Max(oldest, Time.frameCount - g.LastRendered);
            }
            return $"düzlem {groups.Count}, görünen {visible.Count}, planar {activeCount}, bekleyen {waiting}, en eski görüntü {oldest} kare";
        }
    }

    private void OnEnable()
    {
        block = new MaterialPropertyBlock();
        BuildGroups();
        Application.onBeforeRender += Tick;
        RenderPipelineManager.beginCameraRendering += PlanarCameraGate.OnBeginCamera;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= Tick;
        RenderPipelineManager.beginCameraRendering -= PlanarCameraGate.OnBeginCamera;
        foreach (Group g in groups)
        {
            g.Weight = 0f;
            WriteWeight(g);
        }
        groups.Clear();
        visible.Clear();
        pool.Clear();
        activeCount = 0;
        foreach (RenderTexture t in allTextures) if (t != null) Destroy(t);
        allTextures.Clear();
        if (reflectionCamera != null) Destroy(reflectionCamera.gameObject);
        reflectionCamera = null;
    }

    private void BuildGroups()
    {
        groups.Clear();
        foreach (Facade facade in FindObjectsByType<Facade>())
        {
            Vector3 n = facade.Normal;
            var renderers = new List<Renderer>();
            Bounds bounds = default;
            float outer = 0f;
            foreach (GlassPanel panel in facade.GetComponentsInChildren<GlassPanel>())
            {
                if (!panel.TryGetComponent(out Renderer r)) continue;
                if (renderers.Count == 0) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                outer = Vector3.Dot(panel.transform.position, n) + panel.transform.lossyScale.z * 0.5f;
                renderers.Add(r);
            }
            if (renderers.Count == 0) continue;

            Vector3 point = facade.transform.position;
            point += n * (outer - Vector3.Dot(point, n));

            Group match = null;
            foreach (Group g in groups)
            {
                if (Vector3.Dot(g.Normal, n) < 0.9999f || Mathf.Abs(Vector3.Dot(point - g.Point, g.Normal)) > 0.05f) continue;
                if (g.Bounds.SqrDistance(bounds.center) > GroupDistance * GroupDistance) continue;
                match = g;
                break;
            }
            if (match == null)
            {
                match = new Group { Normal = n, Point = point, Bounds = bounds };
                groups.Add(match);
            }
            else match.Bounds.Encapsulate(bounds);
            match.Renderers.AddRange(renderers);
        }
    }

    private void Tick()
    {
        if (lastTick == Time.frameCount) return;
        lastTick = Time.frameCount;
        Camera source = Camera.main;
        if (source == null || !source.isActiveAndEnabled) return;

        CollectVisible(source);
        visible.Sort((a, b) => Score(b).CompareTo(Score(a)));

        foreach (Group g in groups)
            if (g.Texture != null && !g.Visible) Release(g);

        float step = Time.unscaledDeltaTime / fadeTime;
        int active = Mathf.Min(visible.Count, rendersPerFrame);
        for (int i = 0; i < active; i++)
        {
            Group g = visible[i];
            g.Weight = Mathf.Min(1f, g.Weight + step);
            RenderGroup(g, source);
        }

        for (int i = active; i < visible.Count; i++)
        {
            Group g = visible[i];
            if (g.Texture == null) continue;
            g.Weight -= step * 2f;
            if (g.Weight <= 0f) Release(g);
            else WriteWeight(g);
        }
    }

    private static float Score(Group g) => g.Area * (g.Texture != null ? 1.5f : 1f);

    private void CollectVisible(Camera source)
    {
        visible.Clear();
        GeometryUtility.CalculateFrustumPlanes(source, frustum);
        Vector3 eye = source.transform.position;
        Matrix4x4 viewProjection = source.projectionMatrix * source.worldToCameraMatrix;

        for (int i = 0; i < groups.Count; i++)
        {
            Group g = groups[i];
            bool inView = Vector3.Dot(eye - g.Point, g.Normal) > 0.1f
                          && GeometryUtility.TestPlanesAABB(frustum, g.Bounds)
                          && ProjectBounds(g, viewProjection);
            if (inView && (Time.frameCount + i) % OcclusionInterval == 0 && !IsOccluded(g, eye))
                g.LastSeen = Time.unscaledTime;

            g.Visible = inView && Time.unscaledTime - g.LastSeen < KeepAlive;
            if (g.Visible) visible.Add(g);
        }
    }

    private bool ProjectBounds(Group g, Matrix4x4 viewProjection)
    {
        Vector3 min = g.Bounds.min, max = g.Bounds.max;
        for (int i = 0; i < 8; i++)
            corners[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);

        Vector2 lo = new(float.MaxValue, float.MaxValue), hi = new(float.MinValue, float.MinValue);
        foreach (Vector3 c in corners)
        {
            Vector4 clip = viewProjection * new Vector4(c.x, c.y, c.z, 1f);
            if (clip.w < 0.01f)
            {
                lo = -Vector2.one;
                hi = Vector2.one;
                break;
            }
            var ndc = new Vector2(clip.x / clip.w, clip.y / clip.w);
            lo = Vector2.Min(lo, ndc);
            hi = Vector2.Max(hi, ndc);
        }
        lo = Vector2.Max(lo, -Vector2.one);
        hi = Vector2.Min(hi, Vector2.one);
        Vector2 half = (hi - lo) * 0.5f;
        if (half.x <= 0f || half.y <= 0f) return false;

        g.Area = half.x * half.y;
        Vector2 middle = (lo + hi) * 0.5f;
        g.Crop = new Vector4(middle.x, middle.y, half.x * (1f + CropMargin) + 0.04f, half.y * (1f + CropMargin) + 0.04f);
        return g.Area >= minScreenArea;
    }

    private static bool IsOccluded(Group g, Vector3 eye)
    {
        int samples = Mathf.Min(4, g.Renderers.Count);
        int stride = Mathf.Max(1, g.Renderers.Count / samples);
        for (int i = 0; i < samples; i++)
        {
            Renderer r = g.Renderers[(g.SampleIndex + i * stride) % g.Renderers.Count];
            if (r == null) continue;
            Vector3 toGlass = r.bounds.center - eye;
            float distance = toGlass.magnitude;
            if (!Physics.Raycast(eye, toGlass / distance, out RaycastHit hit, distance - 0.3f) || hit.rigidbody != null)
                return false;
        }
        g.SampleIndex++;
        return true;
    }

    private void RenderGroup(Group g, Camera source)
    {
        EnsureCamera();

        float span = Mathf.Max(g.Crop.z, g.Crop.w);
        int size = span > 0.5f ? 1024 : span > 0.2f ? 512 : 256;
        if (g.Texture != null && g.Texture.width != size)
        {
            pool[g.Texture.width].Push(g.Texture);
            g.Texture = null;
            activeCount--;
        }
        if (g.Texture == null)
        {
            g.Texture = Take(size);
            activeCount++;
        }

        reflectionCamera.clearFlags = source.clearFlags;
        reflectionCamera.backgroundColor = source.backgroundColor;
        reflectionCamera.cullingMask = source.cullingMask & reflectionMask.value;
        reflectionCamera.nearClipPlane = source.nearClipPlane;
        reflectionCamera.farClipPlane = source.farClipPlane;
        Matrix4x4 reflection = PlanarReflection.CalculateReflectionMatrix(g.Normal, -Vector3.Dot(g.Normal, g.Point));
        Matrix4x4 view = source.worldToCameraMatrix * reflection;
        reflectionCamera.transform.position = reflection.MultiplyPoint(source.transform.position);
        reflectionCamera.worldToCameraMatrix = view;

        Vector4 clip = PlanarReflection.CameraSpacePlane(view, g.Point, g.Normal, clipPlaneOffset);
        Matrix4x4 oblique = source.CalculateObliqueMatrix(clip);

        Matrix4x4 crop = Matrix4x4.identity;
        crop.m00 = 1f / g.Crop.z;
        crop.m03 = -g.Crop.x / g.Crop.z;
        crop.m11 = 1f / g.Crop.w;
        crop.m13 = -g.Crop.y / g.Crop.w;

        Matrix4x4 projection = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * crop * oblique;
        reflectionCamera.projectionMatrix = projection;

        RenderPipeline.SubmitRenderRequest(reflectionCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = g.Texture });
        g.LastRendered = Time.frameCount;

        Matrix4x4 worldToTexture = projection * view;
        foreach (Renderer r in g.Renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetTexture(TextureId, g.Texture);
            block.SetMatrix(MatrixId, worldToTexture);
            block.SetFloat(WeightId, g.Weight);
            r.SetPropertyBlock(block);
        }
    }

    private void Release(Group g)
    {
        pool[g.Texture.width].Push(g.Texture);
        g.Texture = null;
        g.LastRendered = -1;
        g.Weight = 0f;
        activeCount--;
        WriteWeight(g);
    }

    private void WriteWeight(Group g)
    {
        foreach (Renderer r in g.Renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetFloat(WeightId, g.Weight);
            r.SetPropertyBlock(block);
        }
    }

    private RenderTexture Take(int size)
    {
        if (!pool.TryGetValue(size, out Stack<RenderTexture> stack))
            pool[size] = stack = new Stack<RenderTexture>();
        if (stack.Count > 0) return stack.Pop();

        var texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf)
        {
            name = "Planar_" + size + "_" + allTextures.Count,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        allTextures.Add(texture);
        return texture;
    }

    private void EnsureCamera()
    {
        if (reflectionCamera != null) return;
        var go = new GameObject("PlanarReflectionCamera") { hideFlags = HideFlags.HideAndDontSave };
        reflectionCamera = go.AddComponent<Camera>();
        reflectionCamera.enabled = false;
        reflectionCamera.allowMSAA = false;
        var distances = new float[32];
        for (int i = 0; i < 32; i++) distances[i] = reflectionDistance;
        reflectionCamera.layerCullDistances = distances;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = renderShadows;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
    }
}

public static class PlanarCameraGate
{
    private static readonly int GateId = Shader.PropertyToID("_PlanarMainCamera");

    public static void OnBeginCamera(ScriptableRenderContext context, Camera camera) =>
        Shader.SetGlobalFloat(GateId, camera == Camera.main ? 1f : 0f);
}
