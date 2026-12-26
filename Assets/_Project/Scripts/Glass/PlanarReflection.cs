using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public class PlanarReflection : MonoBehaviour
{
    [SerializeField, Tooltip("Bu düzlemde yansıma gösterecek cam renderer'ları")] private Renderer[] targets;
    [SerializeField, Tooltip("Yansıma dokusunun yüksekliği (piksel). Genişlik ekran oranına göre hesaplanır")] private int textureHeight = 512;
    [SerializeField, Tooltip("Kırpma düzleminin cam yüzeyinden öne kayması (m). Camın kendisi yansımaya girmesin")] private float clipPlaneOffset = 0.07f;
    [SerializeField, Tooltip("Yansımada çizilecek katmanlar")] private LayerMask reflectionMask = ~0;
    [SerializeField, Tooltip("Yansımada gölge çizilsin mi? Kapalı olması daha ucuzdur")] private bool renderShadows;

    private static readonly int TextureId = Shader.PropertyToID("_PlanarReflectionTex");
    private static readonly int MatrixId = Shader.PropertyToID("_PlanarMatrix");
    private static readonly int WeightId = Shader.PropertyToID("_PlanarWeight");

    private Camera reflectionCamera;
    private RenderTexture reflectionTexture;
    private MaterialPropertyBlock propertyBlock;

    public void SetTargets(Renderer[] renderers)
    {
        if (propertyBlock != null) ApplyToTargets(null, 0f);
        targets = renderers;
    }

    public int TextureHeight
    {
        get => textureHeight;
        set => textureHeight = Mathf.Max(16, value);
    }

    private void OnEnable()
    {
        propertyBlock = new MaterialPropertyBlock();
        Application.onBeforeRender += RenderReflection;
        RenderPipelineManager.beginCameraRendering += PlanarCameraGate.OnBeginCamera;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= RenderReflection;
        RenderPipelineManager.beginCameraRendering -= PlanarCameraGate.OnBeginCamera;
        ApplyToTargets(null, 0f);

        if (reflectionCamera != null)
            Destroy(reflectionCamera.gameObject);
        if (reflectionTexture != null)
            Destroy(reflectionTexture);
        reflectionCamera = null;
        reflectionTexture = null;
    }

    private void RenderReflection()
    {
        Camera source = Camera.main;
        if (source == null)
            return;

        EnsureResources(source);

        Vector3 normal = transform.forward;
        Vector3 point = transform.position;
        float d = -Vector3.Dot(normal, point);
        Matrix4x4 reflection = CalculateReflectionMatrix(normal, d);

        reflectionCamera.fieldOfView = source.fieldOfView;
        reflectionCamera.aspect = source.aspect;
        reflectionCamera.nearClipPlane = source.nearClipPlane;
        reflectionCamera.farClipPlane = source.farClipPlane;
        reflectionCamera.clearFlags = source.clearFlags;
        reflectionCamera.backgroundColor = source.backgroundColor;
        reflectionCamera.cullingMask = source.cullingMask & reflectionMask.value;

        reflectionCamera.transform.position = reflection.MultiplyPoint(source.transform.position);
        reflectionCamera.worldToCameraMatrix = source.worldToCameraMatrix * reflection;

        Vector4 clipPlane = CameraSpacePlane(reflectionCamera.worldToCameraMatrix, point, normal, clipPlaneOffset);
        Matrix4x4 oblique = source.CalculateObliqueMatrix(clipPlane);

        reflectionCamera.projectionMatrix = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * oblique;

        RenderPipeline.SubmitRenderRequest(reflectionCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = reflectionTexture });

        ApplyToTargets(reflectionTexture, 1f);
    }

    private void EnsureResources(Camera source)
    {
        int height = Mathf.Max(16, textureHeight);
        int width = Mathf.Max(16, Mathf.RoundToInt(height * source.aspect));
        if (reflectionTexture == null || reflectionTexture.width != width || reflectionTexture.height != height)
        {
            if (reflectionTexture != null)
                Destroy(reflectionTexture);
            reflectionTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf)
            {
                name = "PlanarReflection_" + name,
                hideFlags = HideFlags.DontSave
            };
        }

        if (reflectionCamera == null)
        {
            var cameraObject = new GameObject("PlanarReflectionCamera_" + name) { hideFlags = HideFlags.HideAndDontSave };
            reflectionCamera = cameraObject.AddComponent<Camera>();
            reflectionCamera.enabled = false;
            reflectionCamera.allowMSAA = false;
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = renderShadows;
            cameraData.requiresColorOption = CameraOverrideOption.Off;
            cameraData.requiresDepthOption = CameraOverrideOption.Off;
        }
    }

    private void ApplyToTargets(Texture texture, float weight)
    {
        if (targets == null)
            return;
        foreach (Renderer target in targets)
        {
            if (target == null)
                continue;
            target.GetPropertyBlock(propertyBlock);
            if (texture != null)
            {
                propertyBlock.SetTexture(TextureId, texture);
                propertyBlock.SetMatrix(MatrixId, reflectionCamera.projectionMatrix * reflectionCamera.worldToCameraMatrix);
            }
            propertyBlock.SetFloat(WeightId, weight);
            target.SetPropertyBlock(propertyBlock);
        }
    }

    public static Matrix4x4 CalculateReflectionMatrix(Vector3 n, float d)
    {
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = 1f - 2f * n.x * n.x;
        m.m01 = -2f * n.x * n.y;
        m.m02 = -2f * n.x * n.z;
        m.m03 = -2f * d * n.x;

        m.m10 = -2f * n.y * n.x;
        m.m11 = 1f - 2f * n.y * n.y;
        m.m12 = -2f * n.y * n.z;
        m.m13 = -2f * d * n.y;

        m.m20 = -2f * n.z * n.x;
        m.m21 = -2f * n.z * n.y;
        m.m22 = 1f - 2f * n.z * n.z;
        m.m23 = -2f * d * n.z;
        return m;
    }

    public static Vector4 CameraSpacePlane(Matrix4x4 worldToCamera, Vector3 point, Vector3 normal, float clipPlaneOffset)
    {
        Vector3 offsetPoint = point + normal * clipPlaneOffset;
        Vector3 cameraPoint = worldToCamera.MultiplyPoint(offsetPoint);
        Vector3 cameraNormal = worldToCamera.MultiplyVector(normal).normalized;
        return new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z, -Vector3.Dot(cameraPoint, cameraNormal));
    }
}
