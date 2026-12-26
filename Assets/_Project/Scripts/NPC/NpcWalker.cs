using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class NpcWalker : MonoBehaviour
{
    [Header("Yürüyüş")]
    [SerializeField, Tooltip("Yürüme hızı (m/sn)")] private float walkSpeed = 2.0f;
    [SerializeField, Tooltip("Hedefte bekleme süresi aralığı (sn)")] private Vector2 idleTime = new Vector2(1.5f, 5f);
    [SerializeField, Tooltip("Sonraki hedefin en fazla uzaklığı (m)")] private float wanderRadius = 40f;

    [Header("Doğma")]
    [SerializeField, Tooltip("Bölüm başında rastgele bir kaldırımda doğsun")] private bool randomSpawn = true;
    [SerializeField, Tooltip("Kuşun başlangıcına uzaklık aralığı (m): bulunabilir ama hemen yanında değil")] private Vector2 spawnDistance = new Vector2(25f, 80f);
    [SerializeField, Tooltip("NPC'lerin birbirine en az uzaklığı (m)")] private float spawnSeparation = 20f;

    [Header("Kaldırım yüksekliği (m)")]
    [SerializeField] private float sidewalkMinY = 0.22f;
    [SerializeField] private float sidewalkMaxY = 0.45f;

    [Header("Bina dışı kontrolü")]
    [SerializeField, Tooltip("Bina sınırlarına (AABB) en az uzaklık (m); köşelere de yaklaşmaz")] private float buildingMargin = 1.5f;
    [SerializeField, Tooltip("Noktanın üstünde bu yükseklikte bina collider'ı olmamalı (m)")] private float roofCheckHeight = 6f;
    [SerializeField, Tooltip("NavMesh kenarına (bordür, duvar) en az uzaklık (m)")] private float edgeMargin = 0.5f;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int WalkRateId = Animator.StringToHash("WalkRate");
    private static readonly List<NpcWalker> all = new List<NpcWalker>();
    private static readonly List<Bounds> buildingBounds = new List<Bounds>();
    private static Transform buildingRoot;

    private NavMeshAgent agent;
    private Animator animator;
    private NpcDialogue dialogue;
    private NpcFeeder feeder;
    private Transform bird;
    private float waitUntil;
    private float naturalWalkSpeed = 1f;
    private bool ready;
    private NavMeshPath path;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        dialogue = GetComponent<NpcDialogue>();
        feeder = GetComponent<NpcFeeder>();
        path = new NavMeshPath();
        agent.speed = walkSpeed;
        agent.enabled = false;
        if (animator != null) animator.applyRootMotion = false;
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private IEnumerator Start()
    {
        yield return null;
        var b = FindAnyObjectByType<BirdController>();
        bird = b != null ? b.transform : null;

        Vector3 start = transform.position;
        if (randomSpawn && bird != null && TrySpawnPoint(bird.position, out Vector3 p)) start = p;
        if (!NavMesh.SamplePosition(start, out NavMeshHit hit, 3f, NavMesh.AllAreas))
        {
            Debug.LogWarning($"[NPC] {name}: NavMesh bulunamadı, yerinde duracak.", this);
            yield break;
        }
        transform.position = hit.position;
        agent.enabled = true;
        agent.Warp(hit.position);
        FitFeetToGround(hit.position);
        MeasureWalkClip();
        ready = true;
        waitUntil = Time.time + Random.Range(0f, idleTime.y);
    }

    private bool TrySpawnPoint(Vector3 center, out Vector3 point)
    {
        for (int i = 0; i < 60; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float r = Random.Range(spawnDistance.x, spawnDistance.y);
            if (!TrySidewalk(center + new Vector3(dir.x, 0f, dir.y) * r, out point)) continue;
            bool clear = true;
            foreach (var other in all)
                if (other != this && other.ready && Vector3.Distance(other.transform.position, point) < spawnSeparation) { clear = false; break; }
            if (clear) return true;
        }
        point = default;
        return false;
    }

    private bool TrySidewalk(Vector3 around, out Vector3 point)
    {
        point = default;
        around.y = (sidewalkMinY + sidewalkMaxY) * 0.5f;
        if (!NavMesh.SamplePosition(around, out NavMeshHit hit, 4f, NavMesh.AllAreas)) return false;
        if (hit.position.y < sidewalkMinY || hit.position.y > sidewalkMaxY) return false;
        if (!OutsideBuildings(hit.position)) return false;
        if (NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance < edgeMargin) return false;
        point = hit.position;
        return true;
    }

    public bool OutsideBuildings(Vector3 p)
    {
        CacheBuildings();
        foreach (var b in buildingBounds)
            if (p.x > b.min.x - buildingMargin && p.x < b.max.x + buildingMargin &&
                p.z > b.min.z - buildingMargin && p.z < b.max.z + buildingMargin) return false;
        foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.3f, Vector3.up, roofCheckHeight, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(transform) && h.collider.GetComponentInParent<BirdController>() == null &&
                h.collider.GetComponentInParent<NpcWalker>() == null) return false;
        return true;
    }

    private static void CacheBuildings()
    {
        if (buildingRoot != null) return;
        buildingBounds.Clear();
        var root = GameObject.Find("Binalar");
        if (root == null) return;
        buildingRoot = root.transform;
        foreach (Transform b in buildingRoot)
        {
            bool any = false; Bounds box = default;
            foreach (var c in b.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (!any) { box = c.bounds; any = true; } else box.Encapsulate(c.bounds);
            }
            if (any) buildingBounds.Add(box);
        }
    }

    private void FitFeetToGround(Vector3 navPoint)
    {
        float best = float.MaxValue, groundY = navPoint.y;
        foreach (var h in Physics.RaycastAll(navPoint + Vector3.up, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<BirdController>() != null) continue;
            if (h.distance < best) { best = h.distance; groundY = h.point.y; }
        }
        float gap = groundY - navPoint.y;
        if (gap < 0f && gap > -0.3f) agent.baseOffset = gap;
    }

    private void MeasureWalkClip()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name.ToLowerInvariant().Contains("walk"))
            {
                float v = clip.averageSpeed.magnitude * animator.humanScale * transform.lossyScale.y;
                if (v > 0.1f) naturalWalkSpeed = v;
                return;
            }
    }

    private void Update()
    {
        if (!ready) return;

        bool hold = dialogue != null && (dialogue.PlayerInRange || dialogue.IsTalking);
        bool feeding = feeder != null && NpcFeeder.Busy;
        agent.isStopped = hold || feeding;
        agent.updateRotation = !(hold || feeding);

        if (hold && !feeding && bird != null)
        {
            Vector3 to = bird.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 240f * Time.unscaledDeltaTime);
        }

        if (!hold && !feeding && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f)
        {
            if (waitUntil < 0f) waitUntil = Time.time + Random.Range(idleTime.x, idleTime.y);
            else if (Time.time >= waitUntil) { PickDestination(); waitUntil = -1f; }
        }

        if (animator != null)
        {
            float speed = agent.isStopped ? 0f : agent.velocity.magnitude;
            animator.SetFloat(SpeedId, speed);
            animator.SetFloat(WalkRateId, Mathf.Clamp(speed / naturalWalkSpeed, 0.5f, 2f));
        }
    }

    private void PickDestination()
    {
        for (int i = 0; i < 20; i++)
        {
            Vector2 d = Random.insideUnitCircle * wanderRadius;
            if (d.magnitude < 8f) continue;
            if (!TrySidewalk(transform.position + new Vector3(d.x, 0f, d.y), out Vector3 p)) continue;
            if (!agent.CalculatePath(p, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            agent.SetPath(path);
            return;
        }
    }
}
