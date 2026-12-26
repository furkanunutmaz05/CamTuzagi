using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NpcFeeder : MonoBehaviour
{
    [Header("Yem")]
    [SerializeField, Tooltip("Tohum görünümü (küçük küre mesh'i)")] private Mesh seedMesh;
    [SerializeField, Tooltip("Tohum malzemesi")] private Material seedMaterial;
    [SerializeField, Tooltip("Yemin düştüğü alanın NPC'den uzaklığı (m)")] private float spotDistance = 2.2f;
    [SerializeField, Tooltip("Yem alanının yarıçapı (m)")] private float spotRadius = 0.3f;
    [SerializeField, Tooltip("Her avuçta atılan tohum sayısı")] private int seedsPerThrow = 14;
    [SerializeField, Tooltip("Tohum boyutu (m)")] private float seedSize = 0.035f;

    [Header("Zamanlama (sn)")]
    [SerializeField, Tooltip("Kolun kalkma süresi")] private float armRaise = 0.3f;
    [SerializeField, Tooltip("Serpme hareketi sayısı")] private int throws = 3;
    [SerializeField, Tooltip("Bir serpme hareketinin süresi")] private float throwDuration = 0.4f;
    [SerializeField, Tooltip("Kuşun yeme gelme süresi")] private float birdApproach = 0.8f;
    [SerializeField, Tooltip("Kuşun yem yeme süresi (en fazla 2,5 sn istendi)")] private float eatDuration = 2.5f;

    public static bool Busy { get; private set; }

    private Animator animator;
    private Transform upperArm, lowerArm, hand;
    private float armWeight, sweep;
    private float spotDistanceUsed;
    private Vector3 throwDir = Vector3.forward;
    private readonly List<Transform> seeds = new List<Transform>();

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
    }

    private void OnDisable() => Busy = false;

    private Vector3 Forward
    {
        get
        {
            if (animator != null && animator.isHuman)
            {
                Transform l = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                Transform r = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (l != null && r != null)
                {
                    Vector3 right = r.position - l.position;
                    right.y = 0f;
                    if (right.sqrMagnitude > 1e-4f) return Vector3.Cross(right.normalized, Vector3.up);
                }
            }
            Vector3 f = transform.forward; f.y = 0f;
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }
    }

    public void Feed(BirdController bird, Action onDone)
    {
        if (Busy || bird == null) { onDone?.Invoke(); return; }
        StartCoroutine(FeedRoutine(bird, onDone));
    }

    private IEnumerator FeedRoutine(BirdController bird, Action onDone)
    {
        Busy = true;
        Vector3 forward = FreeDirection(Forward);
        throwDir = forward;
        Vector3 spot = GroundPoint(transform.position + forward * spotDistanceUsed);

        Coroutine birdRoutine = null;
        float t = 0f;
        float total = armRaise * 2f + throws * throwDuration;
        int thrown = 0;
        while (t < total)
        {
            t += Time.deltaTime;
            float throwT = (t - armRaise) / throwDuration;
            armWeight = Mathf.Clamp01(Mathf.Min(t / armRaise, (total - t) / armRaise));
            sweep = throwT > 0f && throwT < throws ? Mathf.Sin(throwT * Mathf.PI * 2f) : 0f;

            if (thrown < throws && throwT >= thrown + 0.5f)
            {
                ThrowHandful(spot, forward);
                thrown++;
            }
            if (birdRoutine == null && thrown >= throws)
                birdRoutine = StartCoroutine(BirdRoutine(bird, spot, forward));
            yield return null;
        }
        armWeight = 0f;
        if (birdRoutine == null) birdRoutine = StartCoroutine(BirdRoutine(bird, spot, forward));
        yield return birdRoutine;

        ClearSeeds();
        Busy = false;
        onDone?.Invoke();
    }

    private IEnumerator BirdRoutine(BirdController bird, Vector3 spot, Vector3 npcForward)
    {
        bird.BeginScripted();
        float offset = bird.GroundOffset;
        Vector3 from = bird.transform.position;
        Vector3 to = spot + npcForward * 0.18f + Vector3.up * offset;
        Vector3 face = -npcForward;
        float endYaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
        Vector3 travel = to - from; travel.y = 0f;
        float startYaw = travel.sqrMagnitude > 0.01f ? Mathf.Atan2(travel.x, travel.z) * Mathf.Rad2Deg : endYaw;
        bool airborne = from.y - to.y > 0.3f;

        for (float t = 0f; t < birdApproach; t += Time.fixedDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / birdApproach);
            Vector3 p = Vector3.Lerp(from, to, k);
            if (!airborne) p.y += Mathf.Sin(k * Mathf.PI) * 0.05f;
            float yawNow = Mathf.LerpAngle(startYaw, endYaw, Mathf.Clamp01((k - 0.6f) / 0.4f));
            bird.ScriptedPose(p, yawNow, airborne ? 0f : 1f, false);
            yield return new WaitForFixedUpdate();
        }

        int count = seeds.Count;
        for (float t = 0f; t < eatDuration; t += Time.fixedDeltaTime)
        {
            bird.ScriptedPose(to, endYaw, 0f, true);
            int eaten = Mathf.FloorToInt(count * (t / eatDuration));
            for (int i = 0; i < eaten && i < seeds.Count; i++)
                if (seeds[i] != null && seeds[i].gameObject.activeSelf)
                    seeds[i].gameObject.SetActive(false);
            yield return new WaitForFixedUpdate();
        }
        bird.ScriptedPose(to, endYaw, 0f, false);
        yield return new WaitForFixedUpdate();
        bird.EndScripted();
    }

    private void ThrowHandful(Vector3 spot, Vector3 forward)
    {
        Vector3 start = hand != null ? hand.position : transform.position + Vector3.up * 1.2f + forward * 0.4f;
        for (int i = 0; i < seedsPerThrow; i++)
        {
            Vector2 r = UnityEngine.Random.insideUnitCircle * spotRadius;
            Vector3 target = GroundPoint(spot + new Vector3(r.x, 0f, r.y)) + Vector3.up * seedSize * 0.3f;
            StartCoroutine(SeedFlight(CreateSeed(start), start, target, UnityEngine.Random.Range(0.45f, 0.7f), i * 0.012f));
        }
    }

    private Transform CreateSeed(Vector3 at)
    {
        var go = new GameObject("Seed");
        go.transform.SetPositionAndRotation(at, UnityEngine.Random.rotation);
        go.transform.localScale = new Vector3(seedSize * 0.7f, seedSize * 0.55f, seedSize);
        go.AddComponent<MeshFilter>().sharedMesh = seedMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = seedMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        seeds.Add(go.transform);
        return go.transform;
    }

    private static IEnumerator SeedFlight(Transform seed, Vector3 a, Vector3 b, float duration, float delay)
    {
        seed.gameObject.SetActive(false);
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (seed == null) yield break;
        seed.gameObject.SetActive(true);
        Quaternion spin = UnityEngine.Random.rotation;
        const float h = 0.35f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (seed == null) yield break;
            float k = t / duration;
            seed.position = Vector3.Lerp(a, b, k) + Vector3.up * (4f * h * k * (1f - k));
            seed.rotation = Quaternion.Slerp(seed.rotation, spin * seed.rotation, Time.deltaTime * 4f);
            yield return null;
        }
        if (seed != null) seed.position = b;
    }

    private void ClearSeeds()
    {
        foreach (var s in seeds) if (s != null) Destroy(s.gameObject);
        seeds.Clear();
    }

    private Vector3 FreeDirection(Vector3 forward)
    {
        foreach (float distance in new[] { spotDistance, spotDistance * 1.5f })
            for (int i = 0; i < 9; i++)
            {
                float angle = (i % 2 == 1 ? 1 : -1) * ((i + 1) / 2) * 25f;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                Vector3 ground = GroundPoint(transform.position + dir * distance);
                if (Mathf.Abs(ground.y - transform.position.y) > 0.6f) continue;
                if (Blocked(ground) || Blocked(ground + dir * 0.25f)) continue;
                spotDistanceUsed = distance;
                return dir;
            }
        spotDistanceUsed = spotDistance;
        return forward;
    }

    private bool Blocked(Vector3 ground)
    {
        foreach (var c in Physics.OverlapSphere(ground + Vector3.up * 0.55f, 0.45f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(transform) && c.GetComponentInParent<BirdController>() == null) return true;
        return false;
    }

    private Vector3 GroundPoint(Vector3 p)
    {
        var hits = Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 result = new Vector3(p.x, transform.position.y, p.z);
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<BirdController>() != null) continue;
            if (h.distance < best) { best = h.distance; result = h.point; }
        }
        return result;
    }

    private void LateUpdate()
    {
        if (armWeight <= 0f || upperArm == null || lowerArm == null || hand == null) return;
        Vector3 f = throwDir;
        Vector3 right = Vector3.Cross(Vector3.up, f);

        Vector3 upperTarget = Quaternion.AngleAxis(sweep * 30f, Vector3.up) * (f * 0.8f + right * 0.3f - Vector3.up * 0.35f).normalized;
        AimBone(upperArm, lowerArm.position - upperArm.position, upperTarget, armWeight);

        Vector3 lowerTarget = Quaternion.AngleAxis(sweep * 45f, Vector3.up) * (f + Vector3.up * (0.15f + 0.25f * Mathf.Abs(sweep))).normalized;
        AimBone(lowerArm, hand.position - lowerArm.position, lowerTarget, armWeight);
    }

    private static void AimBone(Transform bone, Vector3 current, Vector3 target, float weight)
    {
        current.Normalize();
        bone.rotation = Quaternion.FromToRotation(current, Vector3.Slerp(current, target, weight)) * bone.rotation;
    }
}
