using System;
using System.Collections.Generic;
using UnityEngine;

public enum AIBirdOutcome
{
    Reached,
    Crashed,
    TimedOut
}

public class AIBird : MonoBehaviour
{
    private enum State { Idle, Flying, CrashCourse, Falling, Done }

    [Header("Ölçek")]
    [SerializeField, Tooltip("Kuşun boyu (m). Aşağıdaki mesafeler bunun katıdır"), Min(0.01f)] private float bodyLength = 0.5f;

    [Header("Uçuş (kuş boyu cinsinden)")]
    [SerializeField, Tooltip("Hız (kuş boyu/sn)"), Min(0.1f)] private float speed = 18f;
    [SerializeField, Tooltip("Kuştan kuşa hız farkı (± oran)"), Range(0f, 0.5f)] private float speedJitter = 0.1f;
    [SerializeField, Tooltip("En büyük dönüş hızı (derece/sn)"), Min(1f)] private float maxTurnRate = 150f;
    [SerializeField, Tooltip("Hedefe bu kadar yaklaşınca ulaşmış sayılır (kuş boyu)"), Min(0.1f)] private float arriveDistance = 4f;
    [SerializeField, Tooltip("Rotadan salınım gücü (0 = dümdüz). Aynı koridordaki kuşlar farklı yollar izler"), Range(0f, 1.5f)] private float wanderStrength = 0.6f;
    [SerializeField, Tooltip("Salınımın değişme sıklığı (1/sn). Küçük değer = geniş, yumuşak kıvrımlar"), Min(0.01f)] private float wanderFrequency = 0.2f;
    [SerializeField, Tooltip("Bu yüksekliğin altında yukarı yönelir (kuş boyu, dünya y=0'a göre)"), Min(0f)] private float minAltitude = 4f;
    [SerializeField, Tooltip("Bu süre dolunca zaman aşımı (sn)"), Min(1f)] private float maxFlightTime = 60f;

    [Header("Sensörler (kuş boyu cinsinden)")]
    [SerializeField, Tooltip("İleri sensörün menzili. Cam kararları bu sensörle verilir"), Min(0.5f)] private float lookAhead = 16f;
    [SerializeField, Tooltip("Yan sensörlerin menzili"), Min(0.5f)] private float sideSensorLength = 6f;
    [SerializeField, Tooltip("Yan sensörlerin ileriyle açısı (derece)"), Range(5f, 80f)] private float sideSensorAngle = 30f;
    [SerializeField, Tooltip("Sensör küresinin yarıçapı = gövde yarıçapı"), Min(0.05f)] private float bodyRadius = 0.5f;
    [SerializeField, Tooltip("Engel ve cam katmanları")] private LayerMask obstacleMask = ~0;

    [Header("Görsel")]
    [SerializeField, Tooltip("Dönüşteki en büyük yatış (derece)")] private float maxBank = 45f;
    [SerializeField, Tooltip("Çarpınca düşme süresi (sn)"), Min(0f)] private float fallDuration = 0.8f;

    public event Action<AIBird, AIBirdOutcome> Finished;

    public event Action<AIBird, GlassPanel> CrashedInto;

    public int Index { get; private set; }

    public AIBirdOutcome? Outcome { get; private set; }

    public GlassPanel CrashPanel { get; private set; }

    public Vector3 CrashPoint => crashPoint;

    public Vector3 CrashNormal { get; private set; }

    private readonly Dictionary<GlassPanel, bool> decisions = new();

    private State state = State.Idle;

    public bool IsFalling => state == State.Falling;
    private int birdSeed;
    private bool useMitigations;
    private Vector3 target;
    private Vector3 position, previousPosition;
    private Vector3 direction;
    private Quaternion rotation, previousRotation;
    private Vector3 fallVelocity;
    private float metersPerSecond;
    private Vector2 wanderOffset;
    private float bank;
    private float flightTime;
    private float fallTime;
    private Vector3 crashPoint;
    private GlassPanel lockedPanel;

    private float Radius => bodyRadius * bodyLength;
    private float LookAheadMeters => lookAhead * bodyLength;

    public void Init(int index, int seed, Vector3 start, Vector3 targetPoint, bool withMitigations)
    {
        Index = index;
        birdSeed = seed;
        useMitigations = withMitigations;
        target = targetPoint;

        var rng = new System.Random(SeedHash.Combine(seed, 1));
        float jitter = 1f + speedJitter * (float)(2.0 * rng.NextDouble() - 1.0);
        metersPerSecond = speed * bodyLength * jitter;
        wanderOffset = new Vector2((float)rng.NextDouble() * 1000f, (float)rng.NextDouble() * 1000f);

        position = previousPosition = start;
        direction = (target - start).sqrMagnitude > 1e-6f ? (target - start).normalized : Vector3.forward;
        rotation = previousRotation = Quaternion.LookRotation(direction);
        transform.SetPositionAndRotation(position, rotation);

        decisions.Clear();
        Outcome = null;
        CrashPanel = null;
        flightTime = 0f;
        bank = 0f;
        state = State.Flying;
    }

    private void FixedUpdate()
    {
        if (state == State.Idle || state == State.Done) return;

        float dt = Time.fixedDeltaTime;
        previousPosition = position;
        previousRotation = rotation;

        switch (state)
        {
            case State.Flying: StepFlying(dt); break;
            case State.CrashCourse: StepCrashCourse(dt); break;
            case State.Falling: StepFalling(dt); break;
        }
    }

    private void Update()
    {
        if (state == State.Idle || state == State.Done) return;
        float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        transform.SetPositionAndRotation(
            Vector3.Lerp(previousPosition, position, t),
            Quaternion.Slerp(previousRotation, rotation, t));
    }

    private void StepFlying(float dt)
    {
        flightTime += dt;
        if (flightTime > maxFlightTime)
        {
            Finish(AIBirdOutcome.TimedOut);
            return;
        }

        Vector3 toTarget = target - position;
        if (toTarget.magnitude < arriveDistance * bodyLength)
        {
            Finish(AIBirdOutcome.Reached);
            return;
        }

        Vector3 desired = toTarget.normalized;

        if (wanderStrength > 0f)
        {
            float t = flightTime * wanderFrequency;
            float side = (Mathf.PerlinNoise(wanderOffset.x + t, wanderOffset.y) * 2f - 1f) * 1.5f;
            float up = (Mathf.PerlinNoise(wanderOffset.y, wanderOffset.x + t) * 2f - 1f) * 0.5f;
            Vector3 right = Vector3.Cross(Vector3.up, desired).normalized;
            float fade = Mathf.Clamp01(toTarget.magnitude / (arriveDistance * 5f * bodyLength) - 1f);
            desired = (desired + (right * side + Vector3.up * up) * (wanderStrength * fade)).normalized;
        }

        if (Physics.SphereCast(position, Radius, direction, out RaycastHit hit, LookAheadMeters,
                obstacleMask, QueryTriggerInteraction.Ignore))
        {
            var panel = hit.collider.GetComponentInParent<GlassPanel>();
            if (panel != null && Decide(panel))
            {
                lockedPanel = panel;
                crashPoint = hit.point;
                CrashNormal = hit.normal;
                state = State.CrashCourse;
                StepCrashCourse(dt);
                return;
            }

            float w = 1f - hit.distance / LookAheadMeters;
            desired = Vector3.Lerp(desired, AvoidDirection(hit.normal), w).normalized;
        }

        float sideLength = sideSensorLength * bodyLength;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 sideDir = Quaternion.AngleAxis(s * sideSensorAngle, Vector3.up) * direction;
            if (!Physics.SphereCast(position, Radius, sideDir, out RaycastHit sideHit, sideLength,
                    obstacleMask, QueryTriggerInteraction.Ignore))
                continue;

            var sidePanel = sideHit.collider.GetComponentInParent<GlassPanel>();
            if (sidePanel != null && !(decisions.TryGetValue(sidePanel, out bool fooled) && !fooled))
                continue;

            float w = 1f - sideHit.distance / sideLength;
            desired = (desired + sideHit.normal * w).normalized;
        }

        float minY = minAltitude * bodyLength;
        if (position.y < minY)
            desired = (desired + Vector3.up * ((minY - position.y) / minY)).normalized;

        Vector3 oldDirection = direction;
        direction = Vector3.RotateTowards(direction, desired, maxTurnRate * Mathf.Deg2Rad * dt, 0f).normalized;
        if (MoveWithCollision(metersPerSecond * dt)) return;
        UpdateRotation(oldDirection, dt);
    }

    private bool MoveWithCollision(float distance)
    {
        const float skin = 0.02f;
        PushOutOfColliders();
        for (int pass = 0; pass < 2 && distance > 1e-5f; pass++)
        {
            if (!Physics.SphereCast(position, Radius, direction, out RaycastHit hit, distance + skin,
                    obstacleMask, QueryTriggerInteraction.Ignore))
            {
                position += direction * distance;
                return false;
            }

            var panel = hit.collider.GetComponentInParent<GlassPanel>();
            if (panel != null && Decide(panel))
            {
                lockedPanel = panel;
                crashPoint = hit.point;
                CrashNormal = hit.normal;
                position += direction * Mathf.Max(0f, hit.distance - skin);
                Crash();
                return true;
            }

            float travel = Mathf.Max(0f, hit.distance - skin);
            position += direction * travel;
            distance -= travel;
            direction = AvoidDirection(hit.normal);
        }
        return false;
    }

    private readonly Collider[] overlapBuffer = new Collider[8];
    private SphereCollider probe;
    private void PushOutOfColliders()
    {
        int n = Physics.OverlapSphereNonAlloc(position, Radius, overlapBuffer, obstacleMask, QueryTriggerInteraction.Ignore);
        if (n == 0) return;
        if (probe == null)
        {
            probe = gameObject.AddComponent<SphereCollider>();
            probe.isTrigger = true;
        }
        probe.radius = Radius / Mathf.Max(1e-4f, transform.lossyScale.x);
        for (int i = 0; i < n; i++)
        {
            var other = overlapBuffer[i];
            if (other == probe || other.transform.IsChildOf(transform)) continue;
            if (Physics.ComputePenetration(probe, position, Quaternion.identity,
                    other, other.transform.position, other.transform.rotation, out Vector3 dir, out float dist))
                position += dir * (dist + 0.01f);
        }
    }

    private void StepCrashCourse(float dt)
    {
        Vector3 toPoint = crashPoint - position;
        float step = metersPerSecond * dt;
        if (toPoint.magnitude <= Radius + step)
        {
            position = crashPoint - direction * Radius;
            Crash();
            return;
        }

        Vector3 oldDirection = direction;
        direction = toPoint.normalized;
        position += direction * step;
        UpdateRotation(oldDirection, dt);
    }

    private void StepFalling(float dt)
    {
        fallTime += dt;
        fallVelocity += Physics.gravity * dt;
        position += fallVelocity * dt;
        rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(Vector3.down, -direction), 4f * dt);
        if (fallTime >= fallDuration)
        {
            state = State.Done;
            gameObject.SetActive(false);
        }
    }

    private bool Decide(GlassPanel panel)
    {
        if (decisions.TryGetValue(panel, out bool fooled)) return fooled;

        double roll = new System.Random(SeedHash.Combine(birdSeed, panel.StableId)).NextDouble();
        float risk = useMitigations ? panel.Risk : panel.RiskWithoutMitigations;
        fooled = roll < risk;
        decisions[panel] = fooled;
        return fooled;
    }

    private Vector3 AvoidDirection(Vector3 normal)
    {
        Vector3 slide = Vector3.ProjectOnPlane(direction, normal);
        if (slide.sqrMagnitude < 0.01f)
        {
            slide = Vector3.Cross(normal, Vector3.up);
            if (slide.sqrMagnitude < 0.01f) slide = Vector3.Cross(normal, Vector3.right);
        }
        return (slide.normalized + normal * 0.5f).normalized;
    }

    private void UpdateRotation(Vector3 oldDirection, float dt)
    {
        float yawRate = Vector3.SignedAngle(oldDirection, direction, Vector3.up) / dt;
        float targetBank = -Mathf.Clamp(yawRate / maxTurnRate, -1f, 1f) * maxBank;
        bank = Mathf.MoveTowards(bank, targetBank, 180f * dt);
        rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, bank);
    }

    private void Crash()
    {
        CrashPanel = lockedPanel;
        fallVelocity = -direction * (metersPerSecond * 0.15f);
        fallTime = 0f;
        state = State.Falling;
        CrashedInto?.Invoke(this, lockedPanel);
        Finish(AIBirdOutcome.Crashed);
    }

    private void Finish(AIBirdOutcome outcome)
    {
        if (Outcome.HasValue) return;
        Outcome = outcome;
        if (outcome != AIBirdOutcome.Crashed)
        {
            state = State.Done;
            gameObject.SetActive(false);
        }
        Finished?.Invoke(this, outcome);
    }

    private void OnDrawGizmosSelected()
    {
        foreach (var pair in decisions)
        {
            if (pair.Key == null) continue;
            Gizmos.color = pair.Value ? Color.red : Color.green;
            Gizmos.DrawLine(transform.position, pair.Key.transform.position);
        }
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(target, arriveDistance * bodyLength);
    }
}
