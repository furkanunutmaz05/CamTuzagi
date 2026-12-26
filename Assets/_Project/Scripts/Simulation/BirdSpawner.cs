using System.Collections.Generic;
using UnityEngine;

public class BirdSpawner : MonoBehaviour
{
    [SerializeField, Tooltip("Prefabs/AIBird")] private AIBird birdPrefab;
    [SerializeField, Tooltip("Bir koşudaki kuş sayısı (bölüm başına 20–30)"), Min(1)] private int birdCount = 25;
    [SerializeField, Tooltip("Başlangıç bölgeleri (ölçek = kutu boyutu)")] private Transform[] startZones;
    [SerializeField, Tooltip("Hedef bölgeleri (ölçek = kutu boyutu)")] private Transform[] targetZones;
    [SerializeField, Tooltip("Kuşların yarısı ters yönde (hedeften başlangıca) uçsun mu?")] private bool bothDirections = true;

    public int BirdCount => birdCount;

    public void Configure(int count, Vector3 startCenter, Vector3 startSize, Vector3 targetCenter, Vector3 targetSize)
    {
        birdCount = Mathf.Max(1, count);
        SetZone(startZones, startCenter, startSize);
        SetZone(targetZones, targetCenter, targetSize);
    }

    private static void SetZone(Transform[] zones, Vector3 center, Vector3 size)
    {
        if (zones == null || zones.Length == 0 || zones[0] == null) return;
        zones[0].SetPositionAndRotation(center, Quaternion.identity);
        zones[0].localScale = size;
    }

    public List<AIBird> Spawn(int levelSeed, bool useMitigations, Transform parent) =>
        Spawn(levelSeed, useMitigations, parent, 0, birdCount);

    public List<AIBird> Spawn(int levelSeed, bool useMitigations, Transform parent, int first, int count)
    {
        var birds = new List<AIBird>(count);
        if (birdPrefab == null || startZones == null || startZones.Length == 0 || targetZones == null || targetZones.Length == 0)
        {
            Debug.LogError("BirdSpawner: prefab veya bölgeler atanmamış.", this);
            return birds;
        }

        for (int i = first; i < first + count; i++)
        {
            int birdSeed = SeedHash.Combine(levelSeed, i);
            var rng = new System.Random(birdSeed);

            Vector3 start = RandomPoint(startZones[rng.Next(startZones.Length)], rng);
            Vector3 target = RandomPoint(targetZones[rng.Next(targetZones.Length)], rng);
            if (bothDirections && rng.NextDouble() < 0.5)
                (start, target) = (target, start);

            AIBird bird = Instantiate(birdPrefab, start, Quaternion.identity, parent);
            bird.name = $"AIBird_{i:00}";
            bird.Init(i, birdSeed, start, target, useMitigations);
            birds.Add(bird);
        }
        return birds;
    }

    private static Vector3 RandomPoint(Transform zone, System.Random rng)
    {
        var local = new Vector3(
            (float)rng.NextDouble() - 0.5f,
            (float)rng.NextDouble() - 0.5f,
            (float)rng.NextDouble() - 0.5f);
        return zone.TransformPoint(local);
    }

    private void OnDrawGizmos()
    {
        DrawZones(startZones, new Color(1f, 0.85f, 0.1f, 0.8f));
        DrawZones(targetZones, new Color(0.2f, 0.6f, 1f, 0.8f));
    }

    private static void DrawZones(Transform[] zones, Color color)
    {
        if (zones == null) return;
        Gizmos.color = color;
        foreach (var zone in zones)
        {
            if (zone == null) continue;
            Gizmos.matrix = zone.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        }
        Gizmos.matrix = Matrix4x4.identity;
    }
}
