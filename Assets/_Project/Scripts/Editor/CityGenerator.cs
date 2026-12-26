using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CityGenerator
{
    private const float Tile = 15f;
    private const float SidewalkY = 0.3f;
    private const string Kenney = "Assets/ThirdParty/Kenney/";
    private static readonly string[] RootNames = { "Yollar", "Kaldirimlar", "Binalar", "Agaclar", "Detaylar" };

    private enum BlockKind { Forest, Park, Commercial, Mixed, Skyscraper, Suburban }

    private struct Block
    {
        public int I, J, W, H;
        public BlockKind Kind;
    }

    private static bool[,] road;
    private static int offset, gridSize;
    private static System.Random rng;
    private static readonly Dictionary<string, Bounds> boundsCache = new();
    private static readonly List<Rect> occupied = new();
    private static int buildingCount, panelCount, detailCount, treeCount;

    [MenuItem("Cam Tuzağı/Şehir üret (aktif sahne)")]
    private static void GenerateMenu()
    {
        if (!EditorUtility.DisplayDialog("Şehir üret", "Aktif sahnedeki Yollar/Kaldirimlar/Binalar/Agaclar/Detaylar silinip yeniden üretilecek.", "Üret", "Vazgeç")) return;
        Debug.Log(Generate(25, 11));
    }

    public static string Generate(int size, int seed)
    {
        size = Mathf.Max(9, size);
        var scene = SceneManager.GetActiveScene();
        foreach (var g in scene.GetRootGameObjects())
            if (System.Array.IndexOf(RootNames, g.name) >= 0) Undo.DestroyObjectImmediate(g);

        rng = new System.Random(seed);
        offset = 3;
        gridSize = size + 2 * offset;
        road = new bool[gridSize, gridSize];
        occupied.Clear();
        buildingCount = panelCount = detailCount = treeCount = 0;

        var roads = NewRoot("Yollar");
        var walks = NewRoot("Kaldirimlar");
        var builds = NewRoot("Binalar");
        var trees = NewRoot("Agaclar");
        var details = NewRoot("Detaylar");

        int last = size - 1, mid = size / 2;
        Row(0, 0, last); Row(last, 0, last); Col(0, 0, last); Col(last, 0, last);
        var blocks = new List<Block>();
        Split(1, last - 1, 1, last - 1, blocks);
        Col(mid, -2, -1); Col(mid, size, size + 1); Row(mid, -2, -1); Row(mid, size, size + 1);

        AssignKinds(blocks, size);

        var straights = new List<(Vector3 p, float rot, int i, int j)>();
        int roadCount = PlaceRoads(roads, size, straights);

        var commercial = Names("Commercial/building-", "abcdefghijklmn");
        var sky = Names("Commercial/building-skyscraper-", "abcde");
        var sub = Names("Suburban/building-type-", "abcdefghijklmnopqrstu");
        var mixed = new List<string>(commercial); mixed.AddRange(sky);
        foreach (var b in blocks)
        {
            float x0 = b.I * Tile - 7.5f, z0 = b.J * Tile - 7.5f, w = b.W * Tile, h = b.H * Tile;
            if (b.Kind == BlockKind.Forest || b.Kind == BlockKind.Park)
            {
                PlantTrees(x0, z0, w, h, b.Kind == BlockKind.Forest ? 4.2f : 9f, b.Kind == BlockKind.Park, trees);
                if (b.Kind == BlockKind.Park)
                    for (int n = 0; n < 4; n++)
                        Put("Suburban/planter", new Vector3(x0 + w * 0.5f + (n % 2 == 0 ? -4 : 4), 0, z0 + h * 0.5f + (n < 2 ? -4 : 4)), 0, details);
                continue;
            }
            for (int i = b.I; i < b.I + b.W; i++)
                for (int j = b.J; j < b.J + b.H; j++)
                    Put("Roads/tile-low", new Vector3(i * Tile, 0, j * Tile), 0, walks);

            switch (b.Kind)
            {
                case BlockKind.Skyscraper: FillBlock(b, sky, commercial, builds); break;
                case BlockKind.Mixed: FillBlock(b, mixed, null, builds); break;
                case BlockKind.Suburban: FillBlock(b, sub, null, builds); break;
                default: FillBlock(b, commercial, null, builds); break;
            }
            PlaceDumpster(x0, z0, w, h, details);
        }

        PlaceStreetDetails(roads, straights, details);
        PlaceConstruction(new Vector3(-1 * Tile, 0, mid * Tile), details);
        PlantOutskirts(size, trees);

        float c = last * Tile * 0.5f, l = size * Tile;
        var ground = GameObject.Find("Ground");
        if (ground != null)
        {
            Undo.RecordObject(ground.transform, "Şehir üret");
            ground.transform.position = new Vector3(c, -0.05f, c);
            float s = (l + 300f) / 10f;
            ground.transform.localScale = new Vector3(s, 1, s);
        }
        var cam = GameObject.Find("Main Camera");
        if (cam != null)
        {
            Undo.RecordObject(cam.transform, "Şehir üret");
            cam.transform.position = new Vector3(c - l * 0.75f, l * 0.55f, c - l * 0.75f);
            cam.transform.LookAt(new Vector3(c, 0, c));
            if (cam.TryGetComponent(out Camera camera)) camera.farClipPlane = Mathf.Max(camera.farClipPlane, l * 4f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        return $"Şehir {size}×{size} (seed {seed}): yol {roadCount}, blok {blocks.Count}, bina {buildingCount}, cam paneli {panelCount}, ağaç {treeCount}, detay {detailCount}";
    }

    private static bool IsRoad(int i, int j)
    {
        i += offset; j += offset;
        return i >= 0 && j >= 0 && i < gridSize && j < gridSize && road[i, j];
    }

    private static void SetRoad(int i, int j) => road[i + offset, j + offset] = true;
    private static void Row(int j, int i0, int i1) { for (int i = i0; i <= i1; i++) SetRoad(i, j); }
    private static void Col(int i, int j0, int j1) { for (int j = j0; j <= j1; j++) SetRoad(i, j); }

    private static void Split(int x0, int x1, int z0, int z1, List<Block> blocks)
    {
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        bool canX = w >= 5, canZ = h >= 5;
        bool leaf = !canX && !canZ || (w <= 4 && h <= 6 && rng.Next(4) == 0) || (h <= 4 && w <= 6 && rng.Next(4) == 0);
        if (leaf && w <= 6 && h <= 6)
        {
            blocks.Add(new Block { I = x0, J = z0, W = w, H = h });
            return;
        }
        bool splitX = canX && (!canZ || (w > h ? rng.Next(4) != 0 : rng.Next(4) == 0));
        if (splitX)
        {
            int p = x0 + 2 + rng.Next(w - 4);
            Col(p, z0, z1);
            Split(x0, p - 1, z0, z1, blocks);
            Split(p + 1, x1, z0, z1, blocks);
        }
        else
        {
            int p = z0 + 2 + rng.Next(h - 4);
            Row(p, x0, x1);
            Split(x0, x1, z0, p - 1, blocks);
            Split(x0, x1, p + 1, z1, blocks);
        }
    }

    private static void AssignKinds(List<Block> blocks, int size)
    {
        float c = (size - 1) * 0.5f;
        int forest = -1; float best = float.MaxValue;
        for (int k = 0; k < blocks.Count; k++)
        {
            var b = blocks[k];
            float score = Mathf.Abs(b.W - 3) + Mathf.Abs(b.H - 3) + 0.05f * (b.I + b.J);
            if (score < best) { best = score; forest = k; }
        }
        int parks = 0;
        for (int k = 0; k < blocks.Count; k++)
        {
            var b = blocks[k];
            float d = Mathf.Max(Mathf.Abs(b.I + b.W * 0.5f - c), Mathf.Abs(b.J + b.H * 0.5f - c)) / c;
            if (k == forest) b.Kind = BlockKind.Forest;
            else if (parks < 2 && b.W * b.H <= 6 && d > 0.3f && rng.Next(3) == 0) { b.Kind = BlockKind.Park; parks++; }
            else if (d < 0.3f) b.Kind = BlockKind.Skyscraper;
            else if (d < 0.55f) b.Kind = rng.Next(2) == 0 ? BlockKind.Mixed : BlockKind.Commercial;
            else if (d < 0.8f) b.Kind = BlockKind.Commercial;
            else b.Kind = rng.Next(2) == 0 ? BlockKind.Suburban : BlockKind.Commercial;
            blocks[k] = b;
        }
    }

    private static int PlaceRoads(Transform parent, int size, List<(Vector3, float, int, int)> straights)
    {
        int count = 0;
        int[] di = { 0, 1, 0, -1 }, dj = { 1, 0, -1, 0 };
        for (int i = -offset; i < gridSize - offset; i++)
            for (int j = -offset; j < gridSize - offset; j++)
            {
                if (!IsRoad(i, j)) continue;
                var open = new bool[4];
                int cnt = 0;
                for (int d = 0; d < 4; d++) if (open[d] = IsRoad(i + di[d], j + dj[d])) cnt++;
                bool outside = i < 0 || j < 0 || i >= size || j >= size;
                string piece;
                int k = 0;
                if (cnt == 4) piece = rng.Next(2) == 0 ? "road-crossroad-path" : "road-crossroad-line";
                else if (cnt == 3)
                {
                    int missing = 0;
                    for (int d = 0; d < 4; d++) if (!open[d]) missing = d;
                    piece = rng.Next(2) == 0 ? "road-intersection-path" : "road-intersection-line";
                    k = (missing + 2) % 4;
                }
                else if (cnt == 2 && open[0] == open[2])
                {
                    k = open[1] ? 0 : 1;
                    bool nearJunction = false;
                    for (int d = 0; d < 4; d++)
                        if (open[d] && Degree(i + di[d], j + dj[d]) >= 3) nearJunction = true;
                    piece = outside ? "road-straight-barrier" : nearJunction && rng.Next(3) == 0 ? "road-crossing" : rng.Next(9) == 0 ? "road-driveway-single" : "road-straight";
                    if (piece == "road-straight") straights.Add((new Vector3(i * Tile, 0, j * Tile), k * 90f, i, j));
                }
                else if (cnt == 2)
                {
                    int a = 0;
                    for (int d = 0; d < 4; d++) if (open[d] && open[(d + 1) % 4]) a = d;
                    piece = "road-bend-sidewalk"; k = a;
                }
                else
                {
                    int d0 = 0;
                    for (int d = 0; d < 4; d++) if (open[d]) d0 = d;
                    piece = "road-end-barrier"; k = (d0 + 1) % 4;
                }
                if (Put("Roads/" + piece, new Vector3(i * Tile, 0, j * Tile), k * 90f, parent) != null) count++;
            }
        return count;
    }

    private static int Degree(int i, int j)
    {
        int n = 0;
        if (IsRoad(i, j + 1)) n++;
        if (IsRoad(i + 1, j)) n++;
        if (IsRoad(i, j - 1)) n++;
        if (IsRoad(i - 1, j)) n++;
        return n;
    }

    private static void FillBlock(Block b, List<string> primary, List<string> secondary, Transform parent)
    {
        float xMin = b.I * Tile - 7.1f, xMax = (b.I + b.W) * Tile - 7.9f;
        float zMin = b.J * Tile - 7.1f, zMax = (b.J + b.H) * Tile - 7.9f;
        var edges = new (Vector3 start, Vector3 along, Vector3 inward, float len, Vector3 outN)[]
        {
            (new Vector3(xMin, 0, zMin), Vector3.right, Vector3.forward, xMax - xMin, Vector3.back),
            (new Vector3(xMax, 0, zMax), Vector3.left, Vector3.back, xMax - xMin, Vector3.forward),
            (new Vector3(xMin, 0, zMax), Vector3.back, Vector3.right, zMax - zMin, Vector3.left),
            (new Vector3(xMax, 0, zMin), Vector3.forward, Vector3.left, zMax - zMin, Vector3.right),
        };
        foreach (var e in edges)
        {
            float t = 0f;
            Quaternion rot = Quaternion.LookRotation(-e.outN);
            while (t < e.len - 4f)
            {
                var cands = new List<string>(primary);
                Shuffle(cands);
                if (secondary != null) { var s2 = new List<string>(secondary); Shuffle(s2); cands.AddRange(s2); }
                bool placed = false;
                foreach (var c in cands)
                {
                    Bounds lb = LocalBounds(c);
                    float wid = lb.size.x, dep = lb.size.z;
                    if (wid < 1f || t + wid > e.len) continue;
                    Vector3 center = e.start + e.along * (t + wid * 0.5f) + e.inward * (dep * 0.5f);
                    Vector3 ext = rot * new Vector3(wid, 0, dep);
                    var r = new Rect(center.x - Mathf.Abs(ext.x) * 0.5f, center.z - Mathf.Abs(ext.z) * 0.5f, Mathf.Abs(ext.x), Mathf.Abs(ext.z));
                    if (r.xMin < xMin - 0.01f || r.xMax > xMax + 0.01f || r.yMin < zMin - 0.01f || r.yMax > zMax + 0.01f) continue;
                    if (!Free(new Rect(r.x - 0.5f, r.y - 0.5f, r.width + 1f, r.height + 1f))) continue;
                    Vector3 c3 = lb.center; c3.y = 0;
                    Vector3 pivot = center - rot * c3; pivot.y = SidewalkY;
                    var go = Put(c, pivot, rot.eulerAngles.y, parent);
                    if (go == null) continue;
                    occupied.Add(r);
                    FacadeBuilder.Build(go);
                    panelCount += go.GetComponentsInChildren<GlassPanel>().Length;
                    buildingCount++;
                    t += wid + 1f;
                    placed = true;
                    break;
                }
                if (!placed) t += 2.5f;
            }
        }
    }

    private static void PlantTrees(float x0, float z0, float w, float h, float step, bool sparse, Transform parent)
    {
        for (float x = x0 + 2.5f; x < x0 + w - 2f; x += step)
            for (float z = z0 + 2.5f; z < z0 + h - 2f; z += step)
            {
                if (sparse && rng.Next(3) == 0) continue;
                var p = new Vector3(x + (float)(rng.NextDouble() - 0.5) * step * 0.6f, 0, z + (float)(rng.NextDouble() - 0.5) * step * 0.6f);
                Put(rng.Next(3) == 0 ? "Suburban/tree-small" : "Suburban/tree-large", p, rng.Next(360), parent, 0.8f + (float)rng.NextDouble() * 0.5f);
                treeCount++;
            }
    }

    private static void PlantOutskirts(int size, Transform parent)
    {
        float lo = -Tile, hi = size * Tile;
        for (int n = 0; n < size * 5; n++)
        {
            var p = new Vector3(lo - 90f + (float)rng.NextDouble() * (hi - lo + 180f), 0, lo - 90f + (float)rng.NextDouble() * (hi - lo + 180f));
            if (p.x > lo && p.x < hi && p.z > lo && p.z < hi) continue;
            int gi = Mathf.RoundToInt(p.x / Tile), gj = Mathf.RoundToInt(p.z / Tile);
            if (IsRoad(gi, gj) || Degree(gi, gj) > 0) continue;
            Put(rng.Next(2) == 0 ? "Suburban/tree-large" : "Suburban/tree-small", p, rng.Next(360), parent, 0.8f + (float)rng.NextDouble() * 0.5f);
            treeCount++;
        }
    }

    private static void PlaceDumpster(float x0, float z0, float w, float h, Transform parent)
    {
        for (int tries = 0; tries < 30; tries++)
        {
            var p = new Vector3(x0 + 3 + (float)rng.NextDouble() * (w - 6), SidewalkY, z0 + 3 + (float)rng.NextDouble() * (h - 6));
            var r = new Rect(p.x - 1.5f, p.z - 1.5f, 3, 3);
            if (!Free(r)) continue;
            occupied.Add(r);
            Put("Roads/dumpster", p, rng.Next(4) * 90, parent);
            return;
        }
    }

    private static void PlaceStreetDetails(Transform roads, List<(Vector3 p, float rot, int i, int j)> straights, Transform parent)
    {
        foreach (var s in straights)
        {
            if (((s.i + s.j) & 1) != 0) continue;
            var q = Quaternion.Euler(0, s.rot, 0);
            bool north = ((s.i / 2 + s.j / 2) & 1) == 0;
            Put("Roads/light-square", s.p + q * new Vector3(0, SidewalkY, north ? 6.9f : -6.9f), s.rot + (north ? 0 : 180), parent);
        }
        foreach (Transform r in roads)
        {
            Vector3 p = r.position;
            float ry = r.eulerAngles.y;
            if (r.name.StartsWith("road-crossroad"))
            {
                Put("Roads/traffic-light", p + new Vector3(6.8f, SidewalkY, 6.8f), 180, parent);
                Put("Roads/traffic-light", p + new Vector3(-6.8f, SidewalkY, -6.8f), 0, parent);
            }
            else if (r.name.StartsWith("road-intersection"))
                Put("Roads/road-sign-stop", p + Quaternion.Euler(0, ry, 0) * new Vector3(5.5f, SidewalkY, -6.9f), ry, parent);
        }
    }

    private static void PlaceConstruction(Vector3 p, Transform parent)
    {
        Put("Roads/construction-barrier", p + new Vector3(-3, 0.15f, 0), 90, parent);
        Put("Roads/construction-light", p + new Vector3(-3, 0.15f, 4.5f), 90, parent);
        Put("Roads/construction-fence", p + new Vector3(-6, 0.15f, 0), 90, parent);
        for (int n = 0; n < 6; n++)
            Put("Roads/construction-cone", p + new Vector3(2 - n * 0.9f, 0.15f, -4.5f + n * 1.8f), rng.Next(360), parent);
    }

    private static Transform NewRoot(string name)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Şehir üret");
        return go.transform;
    }

    private static List<string> Names(string prefix, string letters)
    {
        var l = new List<string>();
        foreach (char c in letters) l.Add(prefix + c);
        return l;
    }

    private static GameObject Put(string path, Vector3 pos, float yRot, Transform parent, float scale = 1f)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + path + ".fbx");
        if (asset == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yRot, 0));
        if (!Mathf.Approximately(scale, 1f)) go.transform.localScale = Vector3.one * scale;
        foreach (Transform t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        if (parent.name == "Detaylar") detailCount++;
        if (parent.name == "Agaclar" || parent.name == "Detaylar") AddPropColliders(go);
        return go;
    }

    public static int AddPropColliders(GameObject root)
    {
        int added = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            added++;
        }
        return added;
    }

    private static Bounds LocalBounds(string path)
    {
        if (boundsCache.TryGetValue(path, out var b)) return b;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + path + ".fbx");
        b = new Bounds();
        if (asset != null)
        {
            var go = Object.Instantiate(asset, Vector3.zero, Quaternion.identity);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            Object.DestroyImmediate(go);
        }
        boundsCache[path] = b;
        return b;
    }

    private static bool Free(Rect r)
    {
        foreach (var o in occupied) if (o.Overlaps(r)) return false;
        return true;
    }

    private static void Shuffle(List<string> l)
    {
        for (int k = l.Count - 1; k > 0; k--)
        {
            int m = rng.Next(k + 1);
            (l[k], l[m]) = (l[m], l[k]);
        }
    }
}
