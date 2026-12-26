using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class BirdController : MonoBehaviour
{
    [Header("Dönüş")]
    [SerializeField, Tooltip("Tuş girdisinin tam değere ulaşma hızı (1/sn). Küçük değer daha yumuşak döner")] private float inputResponse = 3f;
    [SerializeField, Tooltip("Burun eğme hızı (derece/sn)")] private float pitchSpeed = 50f;
    [SerializeField, Tooltip("Sağa/sola dönüş hızı (derece/sn)")] private float yawSpeed = 55f;
    [SerializeField, Tooltip("Burnun çıkabileceği en büyük açı (derece)")] private float maxPitch = 60f;
    [SerializeField, Tooltip("Girdi yokken burnun yataya dönme hızı (derece/sn)")] private float pitchAutoLevel = 15f;
    [SerializeField, Tooltip("Dönüşteki en büyük yatış açısı (derece)")] private float maxBank = 35f;
    [SerializeField, Tooltip("Yatış açısının değişme hızı (derece/sn)")] private float bankSpeed = 70f;

    [Header("Hız")]
    [SerializeField, Tooltip("Normal uçuşta hedeflenen hız (m/sn)")] private float cruiseSpeed = 9f;
    [SerializeField, Tooltip("Süzülürken hedeflenen hız (m/sn)")] private float glideSpeed = 6f;
    [SerializeField, Tooltip("En düşük hız (m/sn)")] private float minSpeed = 4f;
    [SerializeField, Tooltip("En yüksek hız (m/sn)")] private float maxSpeed = 20f;
    [SerializeField, Tooltip("Hızın hedef hıza dönme ivmesi (m/sn²)")] private float speedRecovery = 3f;
    [SerializeField, Tooltip("Dalışta hız kazanma, tırmanışta hız kaybetme ivmesi (m/sn²)")] private float slopeAcceleration = 10f;

    [Header("Kanat çırpma ve alçalma")]
    [SerializeField, Tooltip("Kanat çırpmanın eklediği ileri hız (m/sn)")] private float flapSpeedBoost = 3f;
    [SerializeField, Tooltip("Kanat çırpmanın eklediği yukarı hız (m/sn)")] private float flapLift = 4f;
    [SerializeField, Tooltip("İki kanat çırpma arasındaki en kısa süre (sn)")] private float flapCooldown = 0.35f;
    [SerializeField, Tooltip("Normal uçuşta alçalma hızı (m/sn)")] private float sinkSpeed = 1.5f;
    [SerializeField, Tooltip("Süzülürken alçalma hızı (m/sn)")] private float glideSinkSpeed = 0.45f;
    [SerializeField, Tooltip("Dikey hızın alçalma hızına dönme ivmesi (m/sn²)")] private float sinkAcceleration = 6f;

    [Header("Zemin (konma ve yürüme)")]
    [SerializeField, Tooltip("Zemin sayılan yüzeyin en büyük eğimi (derece). Daha dik yüzeye konulmaz")] private float maxGroundAngle = 40f;
    [SerializeField, Tooltip("Kuşun altında zemin aranan mesafe (m)")] private float groundProbeDistance = 0.25f;
    [SerializeField, Tooltip("Yerde ileri yürüme hızı (m/sn)")] private float walkSpeed = 1.2f;
    [SerializeField, Tooltip("Yerde geri yürüme hızı (m/sn)")] private float walkBackSpeed = 0.6f;
    [SerializeField, Tooltip("Yerde dönme hızı (derece/sn)")] private float walkTurnSpeed = 120f;
    [SerializeField, Tooltip("Yürürken çıkılabilen en yüksek basamak (m). Kaldırım 0,15 m")] private float maxStepHeight = 0.2f;
    [SerializeField, Tooltip("Havalanırken eklenen yukarı hız (m/sn)")] private float takeOffLift = 5f;
    [SerializeField, Tooltip("Havalanırken burnun kalktığı açı (derece)")] private float takeOffPitch = 20f;
    [SerializeField, Tooltip("Havalandıktan sonra yeniden konmanın engellendiği süre (sn)")] private float landingLockout = 0.5f;

    [Header("Zıplama (yerde tek Boşluk)")]
    [SerializeField, Tooltip("Zıplamanın yukarı hızı (m/sn). Tepe yüksekliği v²/2g: 4,5 m/sn ≈ 1 m")] private float hopUpSpeed = 4.5f;
    [SerializeField, Tooltip("Zıplarken ileri hız (m/sn)")] private float hopForwardSpeed = 2.2f;
    [SerializeField, Tooltip("Zıplamada yerçekimi ivmesi (m/sn²)")] private float hopGravity = 9.81f;
    [SerializeField, Tooltip("Zıplama bu süreden uzun sürerse (yüksekten düşüş) kuş uçuşa geçer (sn)")] private float hopMaxDuration = 1.2f;

    [Header("Duvardan sekme (cam dışı yüzeyler)")]
    [SerializeField, Tooltip("Geri sekme katsayısı e: 0 = yapışır, 1 = tam esnek. Normal yöndeki hız −e ile çarpılır"), Range(0f, 1f)] private float wallRestitution = 0.2f;
    [SerializeField, Tooltip("Yüzeye paralel hızın korunan oranı (sürtünme)"), Range(0f, 1f)] private float wallFriction = 0.5f;
    [SerializeField, Tooltip("Sekmeden sonra kontrolün geri geldiği süre (sn)")] private float bounceDuration = 0.3f;
    [SerializeField, Tooltip("Bu hızdan (m/sn, duvara dik) yavaş değmelerde sekme olmaz, kuş kayar")] private float minBounceSpeed = 1.5f;

    public event System.Action<Vector3, Vector3> Bounced;

    [Header("Oyun alanı sınırı")]
    [SerializeField, Tooltip("Oyun alanını belirleyen zemin collider'ı. Boşsa sahnedeki \"Ground\" nesnesi kullanılır")] private Collider playArea;
    [SerializeField, Tooltip("Zemin kenarından bu kadar içeride görünmez duvar var (m)")] private float edgeMargin = 8f;
    [SerializeField, Tooltip("Duvara bu mesafede yaklaşınca kuş kendiliğinden içeri döner (m)")] private float turnBackDistance = 25f;
    [SerializeField, Tooltip("Sınırda içeri dönme hızı (derece/sn)")] private float turnBackSpeed = 90f;

    public bool IsGrounded { get; private set; }

    public bool IsHopping { get; private set; }

    public event System.Action Hopped;

    public float GroundMoveAmount { get; private set; }

    public event System.Action<bool> GroundedChanged;

    public float Speed { get; private set; }

    public float NormalizedSpeed => Mathf.InverseLerp(minSpeed, maxSpeed, Speed);

    public float Bank { get; private set; }

    public bool IsGliding { get; private set; }

    public event System.Action Flapped;

    private Rigidbody body;
    private InputAction moveAction;
    private InputAction flapAction;
    private InputAction glideAction;

    private Vector2 moveInput;
    private Vector2 smoothedInput;
    private bool flapRequested;
    private float nextFlapTime;
    private float pitch;
    private float yaw;
    private float verticalVelocity;
    private Collider bodyCollider;
    private float landingAllowedTime;
    private float hopVelocityY, hopStartTime;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];
    private bool hasArea;
    private Vector3 lastFlightVelocity;
    private float bounceTimer;
    private float bounceYaw;
    private Vector2 areaMin, areaMax;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        bodyCollider = GetComponent<Collider>();
        body.useGravity = false;
        body.freezeRotation = true;
        body.linearDamping = 0f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        ResetFlightState(transform.rotation);

        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        flapAction = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: true);
        glideAction = InputSystem.actions.FindAction("Player/Sprint", throwIfNotFound: true);
    }

    private void Start()
    {
        body.linearVelocity = transform.forward * Speed;

        if (playArea == null)
        {
            var ground = GameObject.Find("Ground");
            if (ground != null) playArea = ground.GetComponentInChildren<Collider>();
        }
        if (playArea != null)
        {
            Bounds b = playArea.bounds;
            areaMin = new Vector2(b.min.x + edgeMargin, b.min.z + edgeMargin);
            areaMax = new Vector2(b.max.x - edgeMargin, b.max.z - edgeMargin);
            hasArea = areaMax.x > areaMin.x && areaMax.y > areaMin.y;
        }
    }

    private void KeepInsideArea(float dt, bool steer)
    {
        if (!hasArea) return;
        Vector3 p = body.position;

        if (steer)
        {
            float edge = Mathf.Min(p.x - areaMin.x, areaMax.x - p.x, p.z - areaMin.y, areaMax.y - p.z);
            if (edge < turnBackDistance)
            {
                Vector2 center = (areaMin + areaMax) * 0.5f;
                Vector2 toCenter = new Vector2(center.x - p.x, center.y - p.z);
                float centerYaw = Mathf.Atan2(toCenter.x, toCenter.y) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, centerYaw)) > 60f)
                {
                    float strength = 1f - Mathf.Clamp01(edge / turnBackDistance);
                    yaw = Mathf.MoveTowardsAngle(yaw, centerYaw, turnBackSpeed * (0.3f + strength) * dt);
                }
            }
        }

        Vector3 clamped = new Vector3(Mathf.Clamp(p.x, areaMin.x, areaMax.x), p.y, Mathf.Clamp(p.z, areaMin.y, areaMax.y));
        if (clamped == p) return;
        body.position = clamped;
        transform.position = clamped;
        Vector3 v = body.linearVelocity;
        if ((clamped.x > p.x && v.x < 0f) || (clamped.x < p.x && v.x > 0f)) v.x = 0f;
        if ((clamped.z > p.z && v.z < 0f) || (clamped.z < p.z && v.z > 0f)) v.z = 0f;
        body.linearVelocity = v;
    }

    public void PressJump() => flapRequested = true;

    public bool IsScripted { get; private set; }

    public bool IsPecking { get; private set; }

    public float GroundOffset => bodyCollider != null ? body.position.y - bodyCollider.bounds.min.y + 0.01f : 0.1f;

    public void BeginScripted()
    {
        IsScripted = true;
        enabled = false;
        body.linearVelocity = Vector3.zero;
        body.useGravity = false;
        body.isKinematic = true;
        IsHopping = false;
        bounceTimer = 0f;
        SetGrounded(true);
    }

    public void ScriptedPose(Vector3 position, float yawDegrees, float walkAmount, bool pecking)
    {
        yaw = yawDegrees;
        pitch = 0f;
        Bank = 0f;
        body.MovePosition(position);
        body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
        GroundMoveAmount = Mathf.Clamp01(walkAmount);
        IsPecking = pecking;
    }

    public void EndScripted()
    {
        IsPecking = false;
        GroundMoveAmount = 0f;
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        Speed = 0f;
        verticalVelocity = 0f;
        smoothedInput = Vector2.zero;
        flapRequested = false;
        IsScripted = false;
        enabled = true;
    }

    public void BeginStun()
    {
        enabled = false;
        body.useGravity = true;
    }

    public void Respawn(Vector3 position, Quaternion rotation)
    {
        body.useGravity = false;
        transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;

        ResetFlightState(rotation);
        body.linearVelocity = rotation * Vector3.forward * Speed;
        enabled = true;
    }

    private void ResetFlightState(Quaternion rotation)
    {
        Vector3 angles = rotation.eulerAngles;
        pitch = Mathf.DeltaAngle(0f, angles.x);
        yaw = angles.y;
        Bank = 0f;
        Speed = cruiseSpeed;
        smoothedInput = Vector2.zero;
        verticalVelocity = 0f;
        flapRequested = false;
        IsHopping = false;
        bounceTimer = 0f;
        SetGrounded(false);
    }

    private void SetGrounded(bool grounded)
    {
        if (IsGrounded == grounded) return;
        IsGrounded = grounded;
        GroundMoveAmount = 0f;
        GroundedChanged?.Invoke(grounded);
    }

    private void Update()
    {
        moveInput = moveAction.ReadValue<Vector2>();
        IsGliding = glideAction.IsPressed();
        if (flapAction.WasPressedThisFrame())
            flapRequested = true;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        KeepInsideArea(dt, !IsGrounded && !IsHopping);

        if (IsGrounded)
        {
            GroundedStep(dt);
            return;
        }
        if (IsHopping)
        {
            HopStep(dt);
            return;
        }

        float fallThisStep = Mathf.Max(0f, -body.linearVelocity.y) * dt;
        if (body.linearVelocity.y <= 0.1f && Time.time >= landingAllowedTime && ProbeGround(fallThisStep, out RaycastHit landHit))
        {
            Land(landHit);
            return;
        }

        if (bounceTimer > 0f)
        {
            bounceTimer -= dt;
            yaw = Mathf.MoveTowardsAngle(yaw, bounceYaw, 360f * dt);
            pitch = Mathf.MoveTowards(pitch, 0f, 90f * dt);
            Bank = Mathf.MoveTowards(Bank, 0f, bankSpeed * dt);
            body.MoveRotation(Quaternion.Euler(pitch, yaw, Bank));
            Vector3 bv = body.linearVelocity * (1f - 1.5f * dt);
            bv.y -= sinkSpeed * 2f * dt;
            body.linearVelocity = bv;
            lastFlightVelocity = bv;
            flapRequested = false;
            if (bounceTimer <= 0f) { verticalVelocity = 0f; Speed = minSpeed; }
            return;
        }

        Vector3 flightVelocity = body.linearVelocity - Vector3.up * verticalVelocity;
        float speed = Vector3.Dot(flightVelocity, body.rotation * Vector3.forward);

        Vector3 forward = UpdateRotation(dt) * Vector3.forward;

        speed += -forward.y * slopeAcceleration * dt;
        speed = Mathf.MoveTowards(speed, IsGliding ? glideSpeed : cruiseSpeed, speedRecovery * dt);

        float targetSink = IsGliding ? glideSinkSpeed : sinkSpeed;
        verticalVelocity = Mathf.MoveTowards(verticalVelocity, -targetSink, sinkAcceleration * dt);

        if (flapRequested && Time.time >= nextFlapTime)
        {
            speed += flapSpeedBoost;
            verticalVelocity += flapLift;
            nextFlapTime = Time.time + flapCooldown;
            Flapped?.Invoke();
        }
        flapRequested = false;

        Speed = Mathf.Clamp(speed, minSpeed, maxSpeed);
        body.linearVelocity = forward * Speed + Vector3.up * verticalVelocity;
        lastFlightVelocity = body.linearVelocity;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!enabled || IsGrounded || IsHopping || bounceTimer > 0f) return;
        if (collision.collider.GetComponentInParent<GlassPanel>() != null) return;

        Vector3 n = Vector3.zero, point = Vector3.zero;
        int count = collision.contactCount;
        for (int i = 0; i < count; i++) { var c = collision.GetContact(i); n += c.normal; point += c.point; }
        if (count == 0 || n.sqrMagnitude < 1e-6f) return;
        n.Normalize(); point /= count;
        if (n.y > 0.6f) return;

        Vector3 v = lastFlightVelocity;
        float into = Vector3.Dot(v, n);
        if (-into < minBounceSpeed) return;

        Vector3 vn = into * n, vt = v - vn;
        Vector3 bounced = -wallRestitution * vn + wallFriction * vt;
        body.linearVelocity = bounced;
        lastFlightVelocity = bounced;

        Vector3 flat = new Vector3(bounced.x, 0f, bounced.z);
        if (flat.sqrMagnitude < 0.25f) flat = new Vector3(n.x, 0f, n.z);
        if (flat.sqrMagnitude > 1e-4f) bounceYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        else bounceYaw = yaw;
        bounceTimer = bounceDuration;
        smoothedInput = Vector2.zero;

        Bounced?.Invoke(point, n);
    }

    private bool ProbeGround(float extraDown, out RaycastHit groundHit)
    {
        const float lift = 0.5f;
        groundHit = default;
        Bounds bounds = bodyCollider != null ? bodyCollider.bounds : new Bounds(body.position, Vector3.one * 0.3f);
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z, 0.2f);
        Vector3 origin = bounds.center + Vector3.up * lift;
        float toBottom = lift + bounds.extents.y - radius;
        float distance = toBottom + groundProbeDistance + extraDown;

        int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, groundHits, distance, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.rigidbody == body || hit.distance <= 0f) continue;
            if (hit.collider.GetComponentInParent<GlassPanel>() != null) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxGroundAngle) continue;
            if (hit.distance < best) { best = hit.distance; groundHit = hit; found = true; }
        }
        return found;
    }

    private void Land(RaycastHit hit)
    {
        pitch = 0f;
        Bank = 0f;
        Speed = 0f;
        verticalVelocity = 0f;
        smoothedInput = Vector2.zero;
        flapRequested = false;
        IsHopping = false;
        body.linearVelocity = Vector3.zero;
        SnapToGround(hit);
        body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
        SetGrounded(true);
    }

    private void SnapToGround(RaycastHit hit)
    {
        if (bodyCollider == null) return;
        float bottomOffset = body.position.y - bodyCollider.bounds.min.y;
        Vector3 position = body.position;
        position.y = hit.point.y + bottomOffset + 0.01f;
        body.position = position;
    }

    private void GroundedStep(float dt)
    {
        if (flapRequested)
        {
            flapRequested = false;
            Hop();
            return;
        }

        yaw += moveInput.x * walkTurnSpeed * dt;
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        body.MoveRotation(rotation);

        float walk = moveInput.y > 0f ? moveInput.y * walkSpeed : moveInput.y * walkBackSpeed;
        Speed = Mathf.Abs(walk);
        GroundMoveAmount = Mathf.Clamp01(Mathf.Max(Speed / Mathf.Max(0.01f, walkSpeed), Mathf.Abs(moveInput.x)));
        if (walk > 0f) TryStepUp(rotation * Vector3.forward);
        body.linearVelocity = rotation * Vector3.forward * walk;

        if (ProbeGround(0f, out RaycastHit hit))
            SnapToGround(hit);
        else
            StartFalling();
    }

    private void TryStepUp(Vector3 forward)
    {
        if (bodyCollider == null) return;
        Bounds bounds = bodyCollider.bounds;
        float bottom = bounds.min.y;
        Vector3 ahead = bounds.center + forward * (bounds.extents.z + 0.1f);
        ahead.y = bottom + maxStepHeight + 0.05f;

        if (!Physics.Raycast(ahead, Vector3.down, out RaycastHit hit, maxStepHeight + 0.1f, ~0, QueryTriggerInteraction.Ignore)) return;
        if (hit.rigidbody == body || hit.collider.GetComponentInParent<GlassPanel>() != null) return;
        if (Vector3.Angle(hit.normal, Vector3.up) > maxGroundAngle) return;

        float rise = hit.point.y - bottom;
        if (rise > 0.02f && rise <= maxStepHeight)
            body.position += Vector3.up * (rise + 0.01f);
    }

    private void Hop()
    {
        IsHopping = true;
        hopVelocityY = hopUpSpeed;
        hopStartTime = Time.time;
        Speed = hopForwardSpeed;
        body.position += Vector3.up * 0.02f;
        body.linearVelocity = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * hopForwardSpeed + Vector3.up * hopVelocityY;
        SetGrounded(false);
        Hopped?.Invoke();
    }

    private void HopStep(float dt)
    {
        if (flapRequested)
        {
            flapRequested = false;
            IsHopping = false;
            TakeOff();
            return;
        }

        yaw += moveInput.x * walkTurnSpeed * 0.5f * dt;
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        body.MoveRotation(rotation);

        hopVelocityY = Mathf.Min(hopVelocityY, body.linearVelocity.y) - hopGravity * dt;
        Vector3 horizontal = rotation * Vector3.forward * hopForwardSpeed;
        body.linearVelocity = horizontal + Vector3.up * hopVelocityY;

        float fallThisStep = Mathf.Max(0f, -hopVelocityY) * dt;
        if (hopVelocityY <= 0f && ProbeGround(fallThisStep, out RaycastHit hit))
        {
            Land(hit);
            return;
        }

        if (Time.time - hopStartTime > hopMaxDuration)
        {
            IsHopping = false;
            pitch = 0f;
            StartFalling();
        }
    }

    private void TakeOff()
    {
        pitch = -takeOffPitch;
        Speed = minSpeed;
        verticalVelocity = takeOffLift;
        landingAllowedTime = Time.time + landingLockout;
        nextFlapTime = Time.time + flapCooldown;
        body.linearVelocity = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * Speed + Vector3.up * verticalVelocity;
        SetGrounded(false);
        Flapped?.Invoke();
    }

    private void StartFalling()
    {
        Speed = minSpeed;
        verticalVelocity = 0f;
        landingAllowedTime = Time.time + landingLockout;
        SetGrounded(false);
    }

    private Quaternion UpdateRotation(float dt)
    {
        smoothedInput = Vector2.MoveTowards(smoothedInput, moveInput, inputResponse * dt);

        if (Mathf.Approximately(smoothedInput.y, 0f))
            pitch = Mathf.MoveTowards(pitch, 0f, pitchAutoLevel * dt);
        else
            pitch = Mathf.Clamp(pitch + smoothedInput.y * pitchSpeed * dt, -maxPitch, maxPitch);

        yaw += smoothedInput.x * yawSpeed * dt;

        Bank = Mathf.MoveTowards(Bank, -smoothedInput.x * maxBank, bankSpeed * dt);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, Bank);
        body.MoveRotation(rotation);
        return rotation;
    }
}
