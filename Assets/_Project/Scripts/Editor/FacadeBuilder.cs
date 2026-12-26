using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class FacadeBuilder
{
    private const string GlassPanelPrefabPath = "Assets/_Project/Prefabs/GlassPanel.prefab";

    private const float PanelGap = 0.04f;
    private const float PanelThickness = 0.05f;
    private const float SurfaceGap = 0.01f;
    private const float PlaneTolerance = 0.1f;
    private const float NormalTolerance = 5f;

    private class GlassQuad
    {
        public Vector3 Normal;
        public readonly List<Vector3> Points = new();
    }

    private class Plane
    {
        public Vector3 Normal;
        public float Distance;
        public readonly List<GlassQuad> Quads = new();
    }

    [MenuItem("Cam Tuzağı/Cephe kur (seçili binalar)")]
    private static void BuildSelected()
    {
        foreach (var go in Selection.gameObjects)
            Debug.Log("FacadeBuilder: " + Build(go));
    }

    [MenuItem("Cam Tuzağı/Cepheyi kaldır (seçili binalar)")]
    private static void RemoveSelected()
    {
        foreach (var go in Selection.gameObjects)
            Remove(go);
    }

    [MenuItem("Cam Tuzağı/Cephe kur (seçili binalar)", true)]
    [MenuItem("Cam Tuzağı/Cepheyi kaldır (seçili binalar)", true)]
    private static bool HasSelection() => Selection.gameObjects.Length > 0 && !Application.isPlaying;

    public static void Remove(GameObject building)
    {
        foreach (var f in building.GetComponentsInChildren<Facade>(true))
            Undo.DestroyObjectImmediate(f.gameObject);
    }

    public static string Build(GameObject building)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlassPanelPrefabPath);
        if (prefab == null) return building.name + ": GlassPanel prefabı bulunamadı (" + GlassPanelPrefabPath + ")";

        Remove(building);

        var quads = new List<GlassQuad>();
        var textures = new Dictionary<string, Texture2D>();
        var allVerts = new List<Vector3>();
        try
        {
            foreach (var mf in building.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null || mr.sharedMaterial == null) continue;
                foreach (var v in mf.sharedMesh.vertices) allVerts.Add(mf.transform.TransformPoint(v));
                var colormap = ReadTexture(mr.sharedMaterial.mainTexture, textures);
                if (colormap == null) continue;

                CollectGlassQuads(mf, colormap, quads);

                if (mf.GetComponent<Collider>() == null)
                    Undo.AddComponent<MeshCollider>(mf.gameObject).sharedMesh = mf.sharedMesh;
            }
        }
        finally
        {
            foreach (var t in textures.Values) Object.DestroyImmediate(t);
        }

        var planes = GroupIntoPlanes(quads);
        int panelCount = 0;
        for (int i = 0; i < planes.Count; i++)
            panelCount += CreateFacade(building, planes[i], i, prefab, allVerts);

        return building.name + ": " + planes.Count + " cephe, " + panelCount + " panel";
    }

    private static Texture2D ReadTexture(Texture texture, Dictionary<string, Texture2D> cache)
    {
        if (texture == null) return null;
        string path = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        if (cache.TryGetValue(path, out var cached)) return cached;
        var copy = new Texture2D(2, 2);
        if (!ImageConversion.LoadImage(copy, File.ReadAllBytes(path)))
        {
            Object.DestroyImmediate(copy);
            return null;
        }
        cache[path] = copy;
        return copy;
    }

    private static bool IsGlassColor(Color c) => c.b - c.r > 0.25f && c.b > 0.7f;

    private static void CollectGlassQuads(MeshFilter mf, Texture2D colormap, List<GlassQuad> quads)
    {
        var mesh = mf.sharedMesh;
        var uv = mesh.uv;
        var localVerts = mesh.vertices;
        var tris = mesh.triangles;
        if (uv.Length != localVerts.Length) return;

        Matrix4x4 toWorld = mf.transform.localToWorldMatrix;
        var verts = new Vector3[localVerts.Length];
        for (int i = 0; i < verts.Length; i++) verts[i] = toWorld.MultiplyPoint3x4(localVerts[i]);

        var glass = new List<int>();
        var normals = new List<Vector3>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector2 c = (uv[tris[i]] + uv[tris[i + 1]] + uv[tris[i + 2]]) / 3f;
            if (!IsGlassColor(colormap.GetPixelBilinear(c.x, c.y))) continue;
            Vector3 n = Vector3.Cross(verts[tris[i + 1]] - verts[tris[i]], verts[tris[i + 2]] - verts[tris[i]]);
            if (n.sqrMagnitude < 1e-10f) continue;
            n.Normalize();
            if (Mathf.Abs(n.y) > 0.7f) continue;
            glass.Add(i);
            normals.Add(n);
        }

        var parent = new int[glass.Count];
        for (int k = 0; k < parent.Length; k++) parent[k] = k;
        int Find(int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }

        var firstAtKey = new Dictionary<(int, int, int, int, int, int), int>();
        for (int k = 0; k < glass.Count; k++)
        {
            Vector3 n = normals[k];
            for (int j = 0; j < 3; j++)
            {
                Vector3 p = verts[tris[glass[k] + j]];
                var key = (Mathf.RoundToInt(p.x * 100f), Mathf.RoundToInt(p.y * 100f), Mathf.RoundToInt(p.z * 100f),
                           Mathf.RoundToInt(n.x * 10f), Mathf.RoundToInt(n.y * 10f), Mathf.RoundToInt(n.z * 10f));
                if (firstAtKey.TryGetValue(key, out int other))
                {
                    int a = Find(k), b = Find(other);
                    if (a != b) parent[a] = b;
                }
                else firstAtKey[key] = k;
            }
        }

        var byRoot = new Dictionary<int, GlassQuad>();
        for (int k = 0; k < glass.Count; k++)
        {
            int root = Find(k);
            if (!byRoot.TryGetValue(root, out var q))
            {
                q = new GlassQuad();
                byRoot[root] = q;
                quads.Add(q);
            }
            q.Normal += normals[k];
            for (int j = 0; j < 3; j++) q.Points.Add(verts[tris[glass[k] + j]]);
        }
        foreach (var q in byRoot.Values) q.Normal.Normalize();
    }

    private static List<Plane> GroupIntoPlanes(List<GlassQuad> quads)
    {
        var planes = new List<Plane>();
        float cosTol = Mathf.Cos(NormalTolerance * Mathf.Deg2Rad);
        foreach (var q in quads)
        {
            float d = Vector3.Dot(q.Points[0], q.Normal);
            Plane match = null;
            foreach (var p in planes)
            {
                if (Vector3.Dot(p.Normal, q.Normal) >= cosTol && Mathf.Abs(Vector3.Dot(q.Points[0], p.Normal) - p.Distance) <= PlaneTolerance)
                {
                    match = p;
                    break;
                }
            }
            if (match == null)
            {
                match = new Plane { Normal = q.Normal, Distance = d };
                planes.Add(match);
            }
            match.Quads.Add(q);
        }
        return planes;
    }

    private static int CreateFacade(GameObject building, Plane plane, int index, GameObject prefab, List<Vector3> allVerts)
    {
        Vector3 n = plane.Normal;
        Vector3 right = Vector3.Cross(Vector3.up, n).normalized;
        Vector3 up = Vector3.Cross(n, right);

        Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
        foreach (var q in plane.Quads)
            foreach (var p in q.Points)
            {
                var c = new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up));
                min = Vector2.Min(min, c);
                max = Vector2.Max(max, c);
            }
        Vector2 mid = (min + max) * 0.5f;
        Vector3 surfaceCenter = right * mid.x + up * mid.y + n * plane.Distance;

        var facadeGo = new GameObject("Facade_" + DirectionName(n) + "_" + index);
        Undo.RegisterCreatedObjectUndo(facadeGo, "Cephe kur");
        facadeGo.transform.SetPositionAndRotation(surfaceCenter, Quaternion.LookRotation(n, Vector3.up));
        Undo.SetTransformParent(facadeGo.transform, building.transform, "Cephe kur");
        facadeGo.AddComponent<Facade>();

        int count = 0;
        foreach (var q in plane.Quads)
        {
            Vector2 qMin = new(float.MaxValue, float.MaxValue), qMax = new(float.MinValue, float.MinValue);
            foreach (var p in q.Points)
            {
                var c = new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up));
                qMin = Vector2.Min(qMin, c);
                qMax = Vector2.Max(qMax, c);
            }
            foreach (var (yMin, yMax) in SplitByFloorBars(qMin, qMax, right, up, n, plane.Distance, allVerts))
            {
                var size = new Vector2(qMax.x - qMin.x, yMax - yMin);
                var center = new Vector2((qMin.x + qMax.x) * 0.5f, (yMin + yMax) * 0.5f);
                Vector3 world = right * center.x + up * center.y + n * (plane.Distance + SurfaceGap + PanelThickness * 0.5f);

                var panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, facadeGo.transform);
                Undo.RegisterCreatedObjectUndo(panel, "Cephe kur");
                panel.name = "Pencere_" + count;
                panel.transform.SetPositionAndRotation(world, facadeGo.transform.rotation);
                panel.transform.localScale = new Vector3(
                    Mathf.Max(0.05f, size.x - PanelGap), Mathf.Max(0.05f, size.y - PanelGap), PanelThickness);

                var so = new SerializedObject(panel.GetComponent<GlassPanel>());
                so.FindProperty("facing").enumValueIndex = (int)GlassFacing.PositiveZ;
                so.ApplyModifiedPropertiesWithoutUndo();
                count++;
            }
        }
        return count;
    }

    private const float MinSplitHeight = 8f;
    private const float BarSearchMargin = 1.5f;
    private const float BarMaxDepth = 2f;
    private const float BarClusterGap = 1.5f;
    private const float EdgeIgnore = 0.3f;
    private const float FallbackFloorHeight = 5.5f;

    private static List<(float, float)> SplitByFloorBars(Vector2 qMin, Vector2 qMax, Vector3 right, Vector3 up, Vector3 n,
                                                         float planeDistance, List<Vector3> allVerts)
    {
        var result = new List<(float, float)>();
        if (qMax.y - qMin.y < MinSplitHeight)
        {
            result.Add((qMin.y, qMax.y));
            return result;
        }

        var ys = new List<float>();
        foreach (var p in allVerts)
        {
            float depth = Vector3.Dot(p, n) - planeDistance;
            if (depth < 0.02f || depth > BarMaxDepth) continue;
            float x = Vector3.Dot(p, right), y = Vector3.Dot(p, up);
            if (x < qMin.x - BarSearchMargin || x > qMax.x + BarSearchMargin) continue;
            if (y < qMin.y + EdgeIgnore || y > qMax.y - EdgeIgnore) continue;
            ys.Add(y);
        }
        ys.Sort();

        float bottom = qMin.y;
        int i = 0;
        while (i < ys.Count)
        {
            float barMin = ys[i], barMax = ys[i];
            while (i + 1 < ys.Count && ys[i + 1] - barMax < BarClusterGap) barMax = ys[++i];
            i++;
            if (barMin - bottom > 0.5f) result.Add((bottom, barMin));
            bottom = barMax;
        }
        if (qMax.y - bottom > 0.5f) result.Add((bottom, qMax.y));

        if (result.Count <= 1)
        {
            result.Clear();
            int floors = Mathf.Max(1, Mathf.RoundToInt((qMax.y - qMin.y) / FallbackFloorHeight));
            float h = (qMax.y - qMin.y) / floors;
            for (int f = 0; f < floors; f++) result.Add((qMin.y + f * h, qMin.y + (f + 1) * h));
        }
        return result;
    }

    private static string DirectionName(Vector3 n)
    {
        if (Mathf.Abs(n.x) > Mathf.Abs(n.z)) return n.x > 0 ? "X+" : "X-";
        return n.z > 0 ? "Z+" : "Z-";
    }
}
