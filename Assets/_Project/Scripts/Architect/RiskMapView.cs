using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

public class RiskMapView : MonoBehaviour
{
    private static readonly int RiskColorId = Shader.PropertyToID("_RiskColor");
    private static readonly int RiskWeightId = Shader.PropertyToID("_RiskWeight");

    [SerializeField, Tooltip("Aç/kapa tuşu (HUD düğmesi gelene kadar)")] private Key toggleKey = Key.R;
    [SerializeField, Tooltip("Risk renginin camın görüntüsünü ne kadar örttüğü"), Range(0f, 1f)] private float tintWeight = 0.6f;

    private GlassPanel[] panels;
    private MaterialPropertyBlock block;

    public bool Visible { get; private set; }

    private void OnEnable()
    {
        panels = FindObjectsByType<GlassPanel>();
        block = new MaterialPropertyBlock();
        foreach (var p in panels) p.MitigationsChanged += OnPanelChanged;
    }

    private void OnDisable()
    {
        SetVisible(false);
        foreach (var p in panels)
            if (p != null) p.MitigationsChanged -= OnPanelChanged;
    }

    private void OnPanelChanged(GlassPanel panel)
    {
        if (Visible) Debug.Log($"[Risk] {panel.name}: {panel.Risk:0.00} (desen {panel.PatternProtection:0.00}, eğim {(panel.Tilted ? "var" : "yok")})", this);
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb[toggleKey].wasPressedThisFrame) SetVisible(!Visible);

        if (Visible) ApplyAll();
    }

    public void SetVisible(bool visible)
    {
        Visible = visible;
        if (panels == null) return;
        if (visible)
        {
            ApplyAll();
            LogRisks();
        }
        else
        {
            foreach (var p in panels) Write(p, Color.clear, 0f);
        }
    }

    public static Color RiskToColor(float risk) => Color.HSVToRGB((1f - Mathf.Clamp01(risk)) / 3f, 0.9f, 1f);

    private void ApplyAll()
    {
        foreach (var p in panels)
            if (p != null) Write(p, RiskToColor(p.Risk), tintWeight);
    }

    private void Write(GlassPanel panel, Color color, float weight)
    {
        if (panel == null || !panel.TryGetComponent(out Renderer rend)) return;
        rend.GetPropertyBlock(block);
        block.SetColor(RiskColorId, color);
        block.SetFloat(RiskWeightId, weight);
        rend.SetPropertyBlock(block);
    }

    private void LogRisks()
    {
        var sb = new StringBuilder("[Risk]");
        foreach (var p in panels)
        {
            if (p == null) continue;
            sb.Append($" {p.name}: {p.Risk:0.00} (yansıma {p.Reflection:0.00}, desen {p.PatternProtection:0.00}, eğim {(p.Tilted ? "var" : "yok")}) |");
        }
        Debug.Log(sb.ToString(), this);
    }
}
