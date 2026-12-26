using UnityEngine;

public class PigeonAnimator : MonoBehaviour
{
    private static readonly int FlapSpeedId = Animator.StringToHash("FlapSpeed");
    private static readonly int FlapStateId = Animator.StringToHash("Flap");
    private static readonly int PerchedId = Animator.StringToHash("Perched");

    [SerializeField, Tooltip("Normal uçuşta kanat çırpma hızı (klip hızı çarpanı)")] private float cruiseFlapSpeed = 1f;
    [SerializeField, Tooltip("Süzülürken kanat çırpma hızı. Küçük değer = kanatlar neredeyse durur")] private float glideFlapSpeed = 0.1f;
    [SerializeField, Tooltip("Kanat çırpma tuşuna basınca ulaşılan hız")] private float flapBurstSpeed = 2.2f;
    [SerializeField, Tooltip("Hızın hedefe yaklaşma katsayısı (1/sn)")] private float smoothing = 6f;
    [SerializeField, Tooltip("Düşerken kanat çırpma hızı (çırpınma)")] private float fallFlapSpeed = 3f;

    [Header("Yerde kanat katlama (modelde kapalı kanat klibi yok)")]
    [SerializeField, Tooltip("Katlanmış 1. kanat kemiğinin yönü, kuşun yerel ekseninde (x: dışa, y: yukarı, z: ileri)")] private Vector3 foldedUpperDir = new Vector3(0.25f, 0.05f, -1f);
    [SerializeField, Tooltip("Katlanmış 2. kanat kemiğinin yönü (uç kısım, kuyruğa doğru)")] private Vector3 foldedLowerDir = new Vector3(0.05f, 0f, -1f);
    [SerializeField, Tooltip("Katlı kanat yüzeyinin dışa eğimi. 0 = sırtta düz yatar"), Range(0f, 2f)] private float foldedOutwardTilt = 0.4f;
    [SerializeField, Tooltip("Katlıyken kanat ucunun (2. kemik) ölçeği"), Range(0.3f, 1f)] private float foldedTipScale = 0.8f;
    [SerializeField, Tooltip("Kanadın açık/kapalı arasında geçiş süresi (sn)")] private float foldDuration = 0.2f;

    [Header("Yerde yürüme (modelde yürüme klibi yok)")]
    [SerializeField, Tooltip("Saniyedeki adım sayısı (tam hızda)")] private float stepsPerSecond = 4f;
    [SerializeField, Tooltip("Bacakların ileri-geri salınım açısı (derece)")] private float legSwing = 30f;
    [SerializeField, Tooltip("Her adımda gövdenin yükselme miktarı (m)")] private float bodyBob = 0.012f;
    [SerializeField, Tooltip("Gövdenin sağa-sola yalpalama açısı (derece)")] private float bodySway = 5f;
    [SerializeField, Tooltip("Güvercin baş hareketi: başın öne itilme miktarı (m)")] private float headThrust = 0.025f;
    [SerializeField, Tooltip("Adım döngüsünde başın öne gittiği kısım (0–1). Kalan sürede baş yerinde durur, gövde yetişir"), Range(0.1f, 0.9f)] private float headThrustPortion = 0.3f;

    [Header("Gagalama (yem yeme; modelde klip yok)")]
    [SerializeField, Tooltip("Saniyedeki gagalama sayısı")] private float pecksPerSecond = 2.6f;
    [SerializeField, Tooltip("Gagalarken gövdenin öne eğilme açısı (derece)")] private float peckTilt = 32f;
    [SerializeField, Tooltip("Gagalarken başın aşağı/ileri inme miktarı (m)")] private float peckReach = 0.03f;

    private Animator animator;
    private BirdController player;
    private Transform leftLeg, rightLeg, neck;
    private Vector3 visualBasePos;
    private Quaternion visualBaseRot;
    private Transform[] posedBones = new Transform[0];
    private Vector3[] savedPos, savedScale;
    private Quaternion[] savedRot;
    private bool poseModified;
    private float walkPhase;
    private float walkWeight;
    private float peckWeight, peckPhase;
    private Transform leftWing1, leftWing2, rightWing1, rightWing2;
    private Vector3 leftNormal1, leftNormal2, rightNormal1, rightNormal2;
    private float foldWeight;
    private AIBird aiBird;
    private float current;
    private float burstTimer;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        player = GetComponentInParent<BirdController>();
        aiBird = GetComponentInParent<AIBird>();
        current = cruiseFlapSpeed;

        if (animator != null && player != null)
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            leftWing1 =FindBone(animator.transform, "left-wing-1");
            leftWing2 = FindBone(animator.transform, "left-wing-2");
            rightWing1 = FindBone(animator.transform, "right-wing-1");
            rightWing2 = FindBone(animator.transform, "right-wing-2");
            leftLeg = FindBone(animator.transform, "left-upper-leg-bone");
            rightLeg = FindBone(animator.transform, "right-upper-leg-bone");
            neck = FindBone(animator.transform, "neck-bone");

            visualBasePos = transform.localPosition;
            visualBaseRot = transform.localRotation;

            var bones = new System.Collections.Generic.List<Transform>();
            foreach (var b in new[] { leftWing1, leftWing2, rightWing1, rightWing2, leftLeg, rightLeg, neck })
                if (b != null) bones.Add(b);
            posedBones = bones.ToArray();
            savedPos = new Vector3[posedBones.Length];
            savedRot = new Quaternion[posedBones.Length];
            savedScale = new Vector3[posedBones.Length];

            Vector3 up = transform.up;
            if (leftWing1 != null) leftNormal1 = leftWing1.InverseTransformDirection(up);
            if (leftWing2 != null) leftNormal2 = leftWing2.InverseTransformDirection(up);
            if (rightWing1 != null) rightNormal1 = rightWing1.InverseTransformDirection(up);
            if (rightWing2 != null) rightNormal2 = rightWing2.InverseTransformDirection(up);
        }
    }

    private static Transform FindBone(Transform root, string boneName)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        return null;
    }

    private void LateUpdate()
    {
        if (player == null) return;
        float target = player.IsGrounded || player.IsHopping ? 1f : 0f;
        foldWeight = Mathf.MoveTowards(foldWeight, target, Time.deltaTime / Mathf.Max(0.01f, foldDuration));
        transform.localPosition = visualBasePos;
        transform.localRotation = visualBaseRot;
        if (foldWeight <= 0f) return;

        for (int i = 0; i < posedBones.Length; i++)
        {
            posedBones[i].GetLocalPositionAndRotation(out savedPos[i], out savedRot[i]);
            savedScale[i] = posedBones[i].localScale;
        }
        poseModified = true;

        Transform body = player.transform;
        FoldWing(leftWing1, leftWing2, body, -1f);
        FoldWing(rightWing1, rightWing2, body, 1f);
        Walk(body);
        Peck(body);
    }

    private void Peck(Transform body)
    {
        peckWeight = Mathf.MoveTowards(peckWeight, player.IsPecking ? 1f : 0f, Time.deltaTime * 5f);
        if (peckWeight <= 0.001f) return;

        peckPhase += Time.deltaTime * pecksPerSecond;
        float s = Mathf.Sin(Mathf.Repeat(peckPhase, 1f) * Mathf.PI);
        s *= s;
        float angle = (0.35f + 0.65f * s) * peckTilt * peckWeight;
        transform.rotation = Quaternion.AngleAxis(angle, body.right) * transform.rotation;
        if (neck != null) neck.position += (body.forward * 0.5f - body.up) * (peckReach * s * peckWeight);
    }

    private void Walk(Transform body)
    {
        float target = player.IsGrounded ? player.GroundMoveAmount : 0f;
        walkWeight = Mathf.MoveTowards(walkWeight, target, Time.deltaTime * 6f);
        if (walkWeight <= 0.001f) return;

        walkPhase = Mathf.Repeat(walkPhase + Time.deltaTime * stepsPerSecond * 0.5f * Mathf.Max(0.5f, target), 1f);
        float angle = walkPhase * Mathf.PI * 2f;
        float swing = Mathf.Sin(angle);

        transform.position += body.up * (Mathf.Abs(swing) * bodyBob * walkWeight);
        transform.rotation = Quaternion.AngleAxis(swing * bodySway * walkWeight, body.forward) * transform.rotation;

        if (leftLeg != null) leftLeg.rotation = Quaternion.AngleAxis(swing * legSwing * walkWeight, body.right) * leftLeg.rotation;
        if (rightLeg != null) rightLeg.rotation = Quaternion.AngleAxis(-swing * legSwing * walkWeight, body.right) * rightLeg.rotation;

        if (neck != null)
        {
            float step = Mathf.Repeat(walkPhase * 2f, 1f);
            float t = step < headThrustPortion
                ? step / headThrustPortion
                : 1f - (step - headThrustPortion) / (1f - headThrustPortion);
            neck.position += body.forward * ((t * 2f - 1f) * headThrust * walkWeight);
        }
    }

    private void FoldWing(Transform upper, Transform lower, Transform body, float side)
    {
        if (upper == null || lower == null) return;

        Vector3 axisLocal = lower.localPosition.normalized;
        Vector3 surfaceNormal = (body.up + body.right * side * foldedOutwardTilt).normalized;

        Vector3 upperTarget = body.TransformDirection(new Vector3(foldedUpperDir.x * side, foldedUpperDir.y, foldedUpperDir.z)).normalized;
        Quaternion upperFolded = FoldedRotation(upperTarget, surfaceNormal,axisLocal, side < 0f ? leftNormal1 : rightNormal1);
        upper.rotation = Quaternion.Slerp(upper.rotation, upperFolded, foldWeight);

        Vector3 lowerTarget = body.TransformDirection(new Vector3(foldedLowerDir.x * side, foldedLowerDir.y, foldedLowerDir.z)).normalized;
        Quaternion lowerFolded = FoldedRotation(lowerTarget, surfaceNormal,axisLocal, side < 0f ? leftNormal2 : rightNormal2);
        lower.rotation = Quaternion.Slerp(lower.rotation, lowerFolded, foldWeight);

        lower.localScale *= Mathf.Lerp(1f, foldedTipScale, foldWeight);
    }

    private static Quaternion FoldedRotation(Vector3 targetAxis, Vector3 targetNormal, Vector3 axisLocal, Vector3 normalLocal)
    {
        return Quaternion.LookRotation(targetAxis, targetNormal) * Quaternion.Inverse(Quaternion.LookRotation(axisLocal, normalLocal));
    }

    private void OnEnable()
    {
        if (player != null)
        {
            player.Flapped += OnFlapped;
            player.GroundedChanged += OnGroundedChanged;
        }
        if (animator != null) animator.Play(FlapStateId, 0, Random.value);
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.Flapped -= OnFlapped;
            player.GroundedChanged -= OnGroundedChanged;
        }
    }

    private void OnFlapped() => burstTimer = 0.35f;

    private void OnGroundedChanged(bool grounded)
    {
        if (animator != null) animator.SetBool(PerchedId, grounded);
    }

    private void Update()
    {
        if (animator == null) return;

        if (poseModified)
        {
            for (int i = 0; i < posedBones.Length; i++)
            {
                posedBones[i].SetLocalPositionAndRotation(savedPos[i], savedRot[i]);
                posedBones[i].localScale = savedScale[i];
            }
            poseModified = false;
        }

        float target = cruiseFlapSpeed;
        if (player != null)
        {
            if (burstTimer > 0f) { burstTimer -= Time.deltaTime; target = flapBurstSpeed; }
            else if (player.IsGliding) target = glideFlapSpeed;
        }
        else if (aiBird != null && aiBird.IsFalling)
        {
            target = fallFlapSpeed;
        }

        current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        animator.SetFloat(FlapSpeedId, current);
    }
}
