using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class StreetProbeBuilder
{
    private const string RootName = "SokakProbelari";
    private const string FallbackName = "FacadeProbe";

    private const float TileSize = 15f;
    private const int TargetCount = 60;
    private const int MinRun = 3;
    private const int MaxRun = 8;
    private const float MaxSideDistance = 40f;
    private const float DefaultSideDistance = 15f;
    private const float SideSpread = 6f;
    private const float WallPadding = 2f;
    private const float BlendDistance = 1f;
    private const float MinHeight = 12f;

    private class Segment
    {
        public readonly List<Vector2Int> Tiles = new();
        public bool AlongX;
        public bool Junction;
    }

    [MenuItem("Cam Tuzağı/Sokak probe'larını kur")]
    private static void BuildMenu() => Debug.Log("StreetProbeBuilder: " + Build(SceneManager.GetActiveScene()));

    [MenuItem("Cam Tuzağı/Sokak probe'larını kaldır")]
    private static void RemoveMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        Remove(scene);
        ConnectToSun(scene, new List<ReflectionProbe>());
        EditorSceneManager.MarkSceneDirty(scene);
    }

    [MenuItem("Cam Tuzağı/Sokak probe'larını kur", true)]
    [MenuItem("Cam Tuzağı/Sokak probe'larını kaldır", true)]
    private static bool NotPlaying() => !Application.isPlaying;

    public static string Build(Scene scene)
    {
        GameObject roads = FindRoot(scene, "Yollar"), buildings = FindRoot(scene, "Binalar");
        if (roads == null || buildings == null) return scene.name + ": Yollar veya Binalar kökü yok";

        Remove(scene);
        Physics.SyncTransforms();

        List<Segment> segments = null;
        for (int run = MinRun; run <= MaxRun; run++)
        {
            segments = Split(CollectTiles(roads), run);
            if (segments.Count <= TargetCount) break;
        }

        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Sokak probe'larını kur");

        float roadY = roads.transform.position.y;
        var probes = new List<ReflectionProbe>();
        int blocked = 0;
        foreach (Segment s in segments)
        {
            ReflectionProbe p = CreateProbe(s, root.transform, buildings.transform, roadY, probes.Count);
            if (IsInsideBuilding(p.transform.position, buildings.transform)) blocked++;
            probes.Add(p);
        }

        int removed = RemoveLeastUseful(scene, probes);

        ReflectionProbe fallback = FindFallback(scene);
        if (fallback != null)
        {
            Undo.RecordObject(fallback, "Sokak probe'larını kur");
            fallback.importance = 0;
            fallback.boxProjection = false;
        }

        bool sunFound = ConnectToSun(scene, probes);
        EditorSceneManager.MarkSceneDirty(scene);

        return probes.Count + " probe (az cam kapsayan " + removed + " tanesi elendi), bina içinde " + blocked +
               ", sokak kutusundaki cam " + CountCovered(scene, probes) + ", güneşe bağlı: " + (sunFound ? "evet" : "HAYIR");
    }

    private static int RemoveLeastUseful(Scene scene, List<ReflectionProbe> probes)
    {
        List<Vector3> glass = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GlassPanel>(true))
            .Select(p => p.transform.position).ToList();
        var ranked = probes.Select(p => (probe: p, count: glass.Count(p.bounds.Contains))).OrderByDescending(r => r.count).ToList();

        int removed = 0;
        for (int i = 0; i < ranked.Count; i++)
        {
            if (i < TargetCount && ranked[i].count > 0) continue;
            probes.Remove(ranked[i].probe);
            Object.DestroyImmediate(ranked[i].probe.gameObject);
            removed++;
        }
        return removed;
    }

    private static void Remove(Scene scene)
    {
        GameObject old = FindRoot(scene, RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
    }

    private static GameObject FindRoot(Scene scene, string name) =>
        scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);

    private static ReflectionProbe FindFallback(Scene scene)
    {
        GameObject go = FindRoot(scene, FallbackName);
        return go != null ? go.GetComponent<ReflectionProbe>() : null;
    }

    private static HashSet<Vector2Int> CollectTiles(GameObject roads)
    {
        var tiles = new HashSet<Vector2Int>();
        foreach (Transform t in roads.transform)
            tiles.Add(new Vector2Int(Mathf.RoundToInt(t.position.x / TileSize), Mathf.RoundToInt(t.position.z / TileSize)));
        return tiles;
    }

    private static List<Segment> Split(HashSet<Vector2Int> tiles, int maxRun)
    {
        bool Has(Vector2Int t, int dx, int dz) => tiles.Contains(new Vector2Int(t.x + dx, t.y + dz));
        bool EastWest(Vector2Int t) => Has(t, 1, 0) || Has(t, -1, 0);
        bool NorthSouth(Vector2Int t) => Has(t, 0, 1) || Has(t, 0, -1);

        var result = new List<Segment>();
        var xTiles = new HashSet<Vector2Int>();
        var zTiles = new HashSet<Vector2Int>();
        foreach (Vector2Int t in tiles)
        {
            if (EastWest(t) && NorthSouth(t))
            {
                var junction = new Segment { Junction = true, AlongX = true };
                junction.Tiles.Add(t);
                result.Add(junction);
            }
            else if (EastWest(t)) xTiles.Add(t);
            else zTiles.Add(t);
        }

        AddRuns(xTiles, new Vector2Int(1, 0), true, maxRun, result);
        AddRuns(zTiles, new Vector2Int(0, 1), false, maxRun, result);
        return result;
    }

    private static void AddRuns(HashSet<Vector2Int> tiles, Vector2Int step, bool alongX, int maxRun, List<Segment> result)
    {
        foreach (Vector2Int start in tiles)
        {
            if (tiles.Contains(start - step)) continue;
            var run = new List<Vector2Int>();
            for (Vector2Int t = start; tiles.Contains(t); t += step) run.Add(t);

            int parts = Mathf.CeilToInt(run.Count / (float)maxRun);
            for (int i = 0; i < parts; i++)
            {
                int from = run.Count * i / parts, to = run.Count * (i + 1) / parts;
                var s = new Segment { AlongX = alongX };
                s.Tiles.AddRange(run.GetRange(from, to - from));
                result.Add(s);
            }
        }
    }

    private static ReflectionProbe CreateProbe(Segment s, Transform root, Transform buildings, float roadY, int index)
    {
        Vector3 first = ToWorld(s.Tiles[0], roadY), last = ToWorld(s.Tiles[^1], roadY);
        Vector3 middle = (first + last) * 0.5f;
        float top = roadY + MinHeight;

        float halfX = Mathf.Abs(last.x - first.x) * 0.5f + TileSize * 0.5f + BlendDistance;
        float halfZ = Mathf.Abs(last.z - first.z) * 0.5f + TileSize * 0.5f + BlendDistance;
        float xMin = middle.x - halfX, xMax = middle.x + halfX, zMin = middle.z - halfZ, zMax = middle.z + halfZ;

        if (s.Junction || !s.AlongX)
        {
            xMax = middle.x + SideDistance(s, Vector3.right, buildings, roadY, ref top) + WallPadding;
            xMin = middle.x - SideDistance(s, Vector3.left, buildings, roadY, ref top) - WallPadding;
        }
        if (s.Junction || s.AlongX)
        {
            zMax = middle.z + SideDistance(s, Vector3.forward, buildings, roadY, ref top) + WallPadding;
            zMin = middle.z - SideDistance(s, Vector3.back, buildings, roadY, ref top) - WallPadding;
        }

        float bottom = roadY - 0.5f;
        top += WallPadding;
        var boxCenter = new Vector3((xMin + xMax) * 0.5f, (bottom + top) * 0.5f, (zMin + zMax) * 0.5f);
        var position = new Vector3(middle.x, roadY + Mathf.Clamp((top - roadY) * 0.35f, 5f, 25f), middle.z);

        var go = new GameObject((s.Junction ? "Kavsak_" : s.AlongX ? "SokakX_" : "SokakZ_") + index);
        go.transform.SetParent(root, false);
        go.transform.position = position;

        var probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.boxProjection = true;
        probe.center = boxCenter - position;
        probe.size = new Vector3(xMax - xMin, top - bottom, zMax - zMin);
        probe.blendDistance = BlendDistance;
        probe.importance = s.Junction ? 1 : 2;
        probe.resolution = 128;
        probe.hdr = true;
        probe.nearClipPlane = 0.3f;
        probe.farClipPlane = 400f;
        return probe;
    }

    private static float SideDistance(Segment s, Vector3 direction, Transform buildings, float roadY, ref float top)
    {
        var hits = new List<float>();
        Vector3 along = Vector3.Cross(Vector3.up, direction);
        foreach (Vector2Int tile in s.Tiles)
        {
            for (int k = -1; k <= 1; k++)
            {
                foreach (float h in new[] { 2f, 6f, 12f })
                {
                    Vector3 origin = ToWorld(tile, roadY) + along * (k * TileSize * 0.3f) + Vector3.up * h;
                    float best = float.MaxValue;
                    Collider bestCollider = null;
                    foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, MaxSideDistance))
                    {
                        if (hit.distance >= best || !hit.collider.transform.IsChildOf(buildings)) continue;
                        best = hit.distance;
                        bestCollider = hit.collider;
                    }
                    if (bestCollider == null) continue;
                    hits.Add(best);
                    top = Mathf.Max(top, bestCollider.bounds.max.y);
                }
            }
        }
        if (hits.Count == 0) return DefaultSideDistance;
        hits.Sort();
        float median = hits[hits.Count / 2];
        return hits.Last(d => d <= median + SideSpread);
    }

    private static bool IsInsideBuilding(Vector3 p, Transform buildings) =>
        Physics.OverlapSphere(p, 0.5f).Any(c => c.transform.IsChildOf(buildings)) ||
        Physics.RaycastAll(p + Vector3.up * 200f, Vector3.down, 200f).Any(h => h.collider.transform.IsChildOf(buildings));

    private static string CountCovered(Scene scene, List<ReflectionProbe> probes)
    {
        int total = 0, covered = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (GlassPanel panel in root.GetComponentsInChildren<GlassPanel>(true))
            {
                total++;
                if (probes.Any(p => p.bounds.Contains(panel.transform.position))) covered++;
            }
        return covered + "/" + total;
    }

    private static bool ConnectToSun(Scene scene, List<ReflectionProbe> streetProbes)
    {
        SunController sun = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<SunController>(true)).FirstOrDefault(c => c != null);
        if (sun == null) return false;

        var all = new List<ReflectionProbe>();
        ReflectionProbe fallback = FindFallback(scene);
        if (fallback != null) all.Add(fallback);
        all.AddRange(streetProbes);

        var so = new SerializedObject(sun);
        SerializedProperty list = so.FindProperty("probes");
        list.arraySize = all.Count;
        for (int i = 0; i < all.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
        so.ApplyModifiedProperties();
        return true;
    }

    private static Vector3 ToWorld(Vector2Int tile, float y) => new(tile.x * TileSize, y, tile.y * TileSize);
}
