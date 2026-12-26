using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class MitigationPlacer : MonoBehaviour
{
    [Header("Bağlantılar")]
    [SerializeField, Tooltip("Önlem maliyetlerinin düşüldüğü bütçe")] private Budget budget;
    [SerializeField, Tooltip("Desen katmanı prefabı (Prefabs/MitigationOverlay)")] private MitigationOverlay overlayPrefab;
    [SerializeField, Tooltip("Seçilebilir önlemler. 1–6 tuşları bu sırayla seçer (kartlar gelene kadar)")] private MitigationData[] catalog;
    [SerializeField, Tooltip("Boşsa Camera.main kullanılır")] private Camera viewCamera;

    [Header("Işın")]
    [SerializeField, Tooltip("Camların bulunduğu katmanlar")] private LayerMask glassMask = ~0;
    [SerializeField, Min(1f)] private float maxDistance = 500f;

    [Header("Tente (geçici görünüm)")]
    [SerializeField, Tooltip("Tentenin camdan dışarı taşma boyu (m)"), Min(0.1f)] private float awningDepth = 1.5f;
    [SerializeField, Min(0.01f)] private float awningThickness = 0.15f;
    [SerializeField, Tooltip("Boşsa küpün varsayılan materyali kalır")] private Material awningMaterial;

    private sealed class Placement
    {
        public GlassPanel Panel;
        public MitigationData Data;
        public GameObject Visual;
        public int Group;
        public int Cost;
    }

    [Header("Cephe modu")]
    [SerializeField, Tooltip("Açıkken tıklanan camın bütün cephesine önlem konur (F ile değişir)")] private bool wholeFacade = true;
    [SerializeField, Tooltip("Cephe maliyeti = önlem maliyeti × ⌈cam sayısı / bu değer⌉"), Min(1)] private int panelsPerCostUnit = 20;

    private int nextGroup;

    public bool WholeFacade => wholeFacade;

    private readonly List<Placement> placements = new();
    private InputAction pointAction;
    private InputAction clickAction;
    private InputAction rightClickAction;

    public MitigationData[] Catalog => catalog;

    public MitigationData Selected { get; private set; }

    public event Action<string> Feedback;

    private void Awake()
    {
        pointAction = InputSystem.actions.FindAction("UI/Point", throwIfNotFound: true);
        clickAction = InputSystem.actions.FindAction("UI/Click", throwIfNotFound: true);
        rightClickAction = InputSystem.actions.FindAction("UI/RightClick", throwIfNotFound: true);
        if (catalog != null && catalog.Length > 0) Selected = catalog[0];
    }

    private void Update()
    {
        HandleHotkeys();
        if (IsPointerOverUI()) return;

        if (clickAction.WasPressedThisFrame())
        {
            if (RaycastPanel(out var panel, out var hit)) TryPlace(panel, Selected, hit.normal);
        }
        else if (rightClickAction.WasPressedThisFrame())
        {
            if (RaycastPanel(out var panel, out _)) RemoveLast(panel);
        }
    }

    public void Select(MitigationData data)
    {
        Selected = data;
        if (data != null) Report($"Seçili: {data.DisplayName} ({data.Cost} puan)");
    }

    public bool TryPlace(GlassPanel panel, MitigationData data, Vector3 normal)
    {
        if (panel == null) return false;
        if (data == null) { Report("Önce bir önlem seç"); return false; }
        var facade = wholeFacade ? panel.GetComponentInParent<Facade>() : null;
        if (facade != null && facade.Panels.Count > 1) return TryPlaceFacade(facade, data, normal);
        if (panel.HasMitigation(data)) { Report($"{panel.name}: {data.DisplayName} zaten var"); return false; }
        if (data.Kind == MitigationKind.Overlay && panel.HasKind(MitigationKind.Overlay))
        {
            Report($"{panel.name}: bu camda zaten bir desen var");
            return false;
        }
        if (budget != null && !budget.TrySpend(data.Cost))
        {
            Report($"Bütçe yetersiz ({data.Cost} gerekli, {budget.Remaining} kaldı)");
            return false;
        }

        var visual = CreateVisual(panel, data, normal);
        panel.AddMitigation(data);
        placements.Add(new Placement { Panel = panel, Data = data, Visual = visual, Group = nextGroup++, Cost = data.Cost });
        Report($"{panel.name}: {data.DisplayName} eklendi" + (budget != null ? $" (kalan {budget.Remaining})" : ""));
        return true;
    }

    public int FacadeCost(Facade facade, MitigationData data) =>
        data.Cost * Mathf.Max(1, Mathf.CeilToInt(facade.Panels.Count / (float)panelsPerCostUnit));

    private bool TryPlaceFacade(Facade facade, MitigationData data, Vector3 normal)
    {
        var targets = new List<GlassPanel>();
        foreach (var p in facade.Panels)
        {
            if (p == null || p.HasMitigation(data)) continue;
            if (data.Kind == MitigationKind.Overlay && p.HasKind(MitigationKind.Overlay)) continue;
            targets.Add(p);
        }
        if (targets.Count == 0) { Report($"Bu cephede zaten {data.DisplayName} (veya başka bir desen) var"); return false; }

        int cost = FacadeCost(facade, data);
        if (budget != null && !budget.TrySpend(cost))
        {
            Report($"Bütçe yetersiz: cephe {cost} puan ({facade.Panels.Count} cam), {budget.Remaining} kaldı. Tek cam için F");
            return false;
        }

        int group = nextGroup++;
        for (int i = 0; i < targets.Count; i++)
        {
            var visual = CreateVisual(targets[i], data, normal);
            targets[i].AddMitigation(data);
            placements.Add(new Placement { Panel = targets[i], Data = data, Visual = visual, Group = group, Cost = i == 0 ? cost : 0 });
        }
        Report($"Cepheye {data.DisplayName}: {targets.Count} cam, {cost} puan" + (budget != null ? $" (kalan {budget.Remaining})" : ""));
        return true;
    }

    public bool RemoveLast(GlassPanel panel)
    {
        for (int i = placements.Count - 1; i >= 0; i--)
        {
            var p = placements[i];
            if (p.Panel != panel) continue;
            int group = p.Group, removed = 0;
            for (int j = placements.Count - 1; j >= 0; j--)
                if (placements[j].Group == group) { Remove(j); removed++; }
            Report((removed > 1 ? $"Cepheden {p.Data.DisplayName} kaldırıldı ({removed} cam)" : $"{panel.name}: {p.Data.DisplayName} kaldırıldı") +
                   (budget != null ? $" (kalan {budget.Remaining})" : ""));
            return true;
        }
        return false;
    }

    public void ClearAll()
    {
        for (int i = placements.Count - 1; i >= 0; i--) Remove(i);
    }

    private void Remove(int index)
    {
        var p = placements[index];
        placements.RemoveAt(index);
        if (p.Visual != null) Destroy(p.Visual);
        p.Panel.RemoveMitigation(p.Data);
        if (budget != null && p.Cost > 0) budget.Refund(p.Cost);
    }

    private GameObject CreateVisual(GlassPanel panel, MitigationData data, Vector3 normal)
    {
        switch (data.Kind)
        {
            case MitigationKind.Overlay:
                var overlay = Instantiate(overlayPrefab);
                overlay.name = $"Overlay_{data.name}";
                overlay.Attach(panel, data, normal);
                return overlay.gameObject;
            case MitigationKind.Awning:
                return CreateAwning(panel, normal);
            default:
                return null;
        }
    }

    private GameObject CreateAwning(GlassPanel panel, Vector3 normal)
    {
        Transform t = panel.transform;
        var box = panel.GetComponent<BoxCollider>();
        Vector3 center = box != null ? box.center : Vector3.zero;
        Vector3 size = box != null ? box.size : Vector3.one;
        float side = Vector3.Dot(normal, t.forward) >= 0f ? 1f : -1f;

        Vector3 outward = t.forward * side;
        Vector3 topEdge = t.TransformPoint(center + new Vector3(0f, size.y * 0.5f, side * size.z * 0.5f));
        float width = Mathf.Abs(t.lossyScale.x * size.x);

        var awning = GameObject.CreatePrimitive(PrimitiveType.Cube);
        awning.name = "Awning";
        Destroy(awning.GetComponent<Collider>());
        if (awningMaterial != null) awning.GetComponent<MeshRenderer>().sharedMaterial = awningMaterial;
        awning.transform.SetPositionAndRotation(
            topEdge + outward * (awningDepth * 0.5f) + t.up * (awningThickness * 0.5f),
            Quaternion.LookRotation(outward, t.up));
        awning.transform.localScale = new Vector3(width, awningThickness, awningDepth);
        awning.transform.SetParent(t, worldPositionStays: true);
        return awning;
    }

    private bool RaycastPanel(out GlassPanel panel, out RaycastHit hit)
    {
        panel = null;
        var cam = viewCamera != null ? viewCamera : Camera.main;
        if (cam == null) { hit = default; return false; }

        Ray ray = cam.ScreenPointToRay(pointAction.ReadValue<Vector2>());
        if (!Physics.Raycast(ray, out hit, maxDistance, glassMask, QueryTriggerInteraction.Ignore)) return false;
        panel = hit.collider.GetComponentInParent<GlassPanel>();
        return panel != null;
    }

    private void HandleHotkeys()
    {
        var kb = Keyboard.current;
        if (kb == null || catalog == null) return;
        if (kb.fKey.wasPressedThisFrame)
        {
            wholeFacade = !wholeFacade;
            Report(wholeFacade ? "Cephe modu: tıklanan camın bütün cephesi" : "Tek cam modu");
        }
        int count = Mathf.Min(catalog.Length, 9);
        for (int i = 0; i < count; i++)
        {
            if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Select(catalog[i]);
        }
    }

    private static bool IsPointerOverUI() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private void Report(string message)
    {
        Debug.Log($"[Mimar] {message}", this);
        Feedback?.Invoke(message);
    }
}
