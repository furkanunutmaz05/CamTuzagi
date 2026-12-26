#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public class MenuVideoRecorder : MonoBehaviour
{
    public const string OutputPath = "Assets/_Project/Video/MenuBackground.mp4";
    private const int Width = 1280, Height = 720, Fps = 30, FadeFrames = 12;

    private struct Shot
    {
        public Vector3 camFrom, camTo, lookFrom, lookTo;
        public float seconds;
        public Vector3 flockLocal, flockDrift;
        public int birds;
        public float spread;
    }

    public static string LastStatus = "";

    public static void Begin()
    {
        var go = new GameObject("MenuVideoRecorder");
        DontDestroyOnLoad(go);
        go.AddComponent<MenuVideoRecorder>();
    }

    private IEnumerator Start()
    {
        LastStatus = "yükleniyor";
        LevelSession.LoadLevel(1);
        for (int i = 0; i < 20; i++) { Time.timeScale = 1f; yield return null; }
        PrepareScene();

        var pigeonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/PigeonVisual.prefab");
        var shots = BuildShots();

        var camGo = new GameObject("MenuVideoCam");
        var cam = camGo.AddComponent<Camera>();
        camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        cam.fieldOfView = 50f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 2000f;
        cam.enabled = false;
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);

        System.IO.Directory.CreateDirectory("Assets/_Project/Video");
        var attrs = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps),
            width = Width,
            height = Height,
            includeAlpha = false,
            bitRateMode = VideoBitrateMode.High
        };

        Time.captureFramerate = Fps;
        int frames = 0;
        using (var encoder = new MediaEncoder(OutputPath, attrs))
        {
            for (int s = 0; s < shots.Count; s++)
            {
                Shot shot = shots[s];
                var flock = SpawnFlock(pigeonPrefab, shot, s);
                int total = Mathf.RoundToInt(shot.seconds * Fps);
                for (int f = 0; f < total; f++)
                {
                    Time.timeScale = 1f;
                    float t = f / (float)(total - 1);
                    float e = t * t * (3f - 2f * t);
                    camGo.transform.position = Vector3.Lerp(shot.camFrom, shot.camTo, e);
                    camGo.transform.LookAt(Vector3.Lerp(shot.lookFrom, shot.lookTo, e));
                    MoveFlock(flock, shot, f / (float)Fps, camGo.transform);

                    yield return null;
                    RenderFrame(cam, rt, tex);
                    if (f == total / 2) SavePreview(tex, s);
                    float fade = Mathf.Min(1f, Mathf.Min(f, total - 1 - f) / (float)FadeFrames);
                    if (fade < 1f) Darken(tex, fade);
                    encoder.AddFrame(tex);
                    frames++;
                }
                foreach (var p in flock) Destroy(p.go);
            }
        }
        Time.captureFramerate = 0;
        Destroy(camGo); rt.Release();
        LastStatus = $"bitti: {frames} kare ({frames / (float)Fps:0.0} sn)";
        Debug.Log("[Menü videosu] " + LastStatus + " → " + OutputPath);
        AssetDatabase.Refresh();
        EditorApplication.ExitPlaymode();
    }

    private static void PrepareScene()
    {
        var bird = FindAnyObjectByType<BirdController>();
        if (bird != null) bird.gameObject.SetActive(false);
        foreach (var goal in FindObjectsByType<LevelGoal>(FindObjectsInactive.Exclude))
            foreach (var r in goal.GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    private static List<Shot> BuildShots() => new List<Shot>
    {
        new Shot { camFrom = new Vector3(97, 7, -56), camTo = new Vector3(97, 11, -36),
                   lookFrom = new Vector3(97, 19, 30), lookTo = new Vector3(97, 22, 30), seconds = 5f,
                   flockLocal = new Vector3(0.4f, -0.3f, 2.4f), flockDrift = new Vector3(0f, 0.15f, 1.2f), birds = 5, spread = 1.6f },
        new Shot { camFrom = new Vector3(25, 50, -48), camTo = new Vector3(48, 47, -53),
                   lookFrom = new Vector3(100, 5, 60), lookTo = new Vector3(110, 5, 60), seconds = 5f,
                   flockLocal = new Vector3(-0.6f, -0.8f, 3f), flockDrift = new Vector3(0.35f, -0.1f, 1.4f), birds = 6, spread = 2f },
        new Shot { camFrom = new Vector3(0, 18, -22), camTo = new Vector3(10, 21, -12),
                   lookFrom = new Vector3(90, 18, 40), lookTo = new Vector3(90, 20, 42), seconds = 5f,
                   flockLocal = new Vector3(0.5f, -0.4f, 2.5f), flockDrift = new Vector3(0.15f, 0.1f, 1.3f), birds = 5, spread = 1.8f },
        new Shot { camFrom = new Vector3(165, 30, -35), camTo = new Vector3(152, 33, -45),
                   lookFrom = new Vector3(95, 22, 50), lookTo = new Vector3(95, 24, 50), seconds = 5f,
                   flockLocal = new Vector3(0f, -0.5f, 2.8f), flockDrift = new Vector3(-0.25f, 0.1f, 1.4f), birds = 4, spread = 1.6f },
    };

    private class FlyingPigeon { public GameObject go; public Vector3 offset; public float phase; public Vector3 lastPos; public bool hasLast; }

    private static List<FlyingPigeon> SpawnFlock(GameObject prefab, Shot shot, int seed)
    {
        var rng = new System.Random(seed * 97 + 13);
        var list = new List<FlyingPigeon>();
        for (int i = 0; i < shot.birds; i++)
        {
            Vector3 off = i == 0 ? Vector3.zero : new Vector3(
                (float)(rng.NextDouble() * 2 - 1) * shot.spread,
                (float)(rng.NextDouble() * 2 - 1) * shot.spread * 0.5f,
                (float)rng.NextDouble() * shot.spread * 1.5f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            list.Add(new FlyingPigeon { go = go, offset = off, phase = (float)rng.NextDouble() * 6.28f });
        }
        return list;
    }

    private static void MoveFlock(List<FlyingPigeon> flock, Shot shot, float time, Transform cam)
    {
        foreach (var p in flock)
        {
            float w = Mathf.Sin(time * 1.7f + p.phase);
            Vector3 wobble = new Vector3(Mathf.Cos(time * 1.3f + p.phase) * 0.12f, w * 0.1f, 0f);
            Vector3 local = shot.flockLocal + p.offset + shot.flockDrift * time + wobble;
            Vector3 pos = cam.TransformPoint(local);
            Vector3 dir = p.hasLast && (pos - p.lastPos).sqrMagnitude > 1e-6f ? pos - p.lastPos : cam.forward;
            p.lastPos = pos; p.hasLast = true;
            p.go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.normalized) * Quaternion.Euler(0, 0, w * 8f));
        }
    }

    private static void RenderFrame(Camera cam, RenderTexture rt, Texture2D tex)
    {
        var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        RenderPipeline.SubmitRenderRequest(cam, req);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
    }

    private static void Darken(Texture2D tex, float k)
    {
        var px = tex.GetPixels32();
        byte K(byte c) => (byte)(c * k);
        for (int i = 0; i < px.Length; i++) { var c = px[i]; px[i] = new Color32(K(c.r), K(c.g), K(c.b), 255); }
        tex.SetPixels32(px);
        tex.Apply();
    }

    private static void SavePreview(Texture2D tex, int index)
    {
        System.IO.File.WriteAllBytes($"../MenuAdaylari/video_onizleme_{index}.png", tex.EncodeToPNG());
    }
}
#endif
