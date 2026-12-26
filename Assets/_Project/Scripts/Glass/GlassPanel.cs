using System;
using System.Collections.Generic;
using UnityEngine;

public enum GlassFacing
{
    BothSides,
    PositiveZ,
    NegativeZ
}

[RequireComponent(typeof(Collider))]
public class GlassPanel : MonoBehaviour
{
    public const float SunFactorBase = 0.3f;

    public const float TiltProtection = 0.6f;

    [SerializeField, Tooltip("Camın ne kadar yansıtıcı olduğu (0–1)"), Range(0f, 1f)] private float reflectivity = 0.8f;
    [SerializeField, Tooltip("Cam baştan eğimli mi? (Eğimli cam önlemi de bunu açar)")] private bool tilted;
    [SerializeField, Tooltip("Dış yüz. Cephe camında binadan uzağa bakan eksen seçilir")] private GlassFacing facing = GlassFacing.BothSides;

    private static SunController sunController;

    private readonly List<MitigationData> mitigations = new();

    public event Action<GlassPanel> MitigationsChanged;

    public float Reflectivity => reflectivity;

    public bool Tilted => tilted || HasKind(MitigationKind.Tilt);

    public IReadOnlyList<MitigationData> Mitigations => mitigations;

    public bool HasMitigation(MitigationData data) => mitigations.Contains(data);

    public bool HasKind(MitigationKind kind)
    {
        foreach (var m in mitigations)
            if (m != null && m.Kind == kind) return true;
        return false;
    }

    public void AddMitigation(MitigationData data)
    {
        mitigations.Add(data);
        MitigationsChanged?.Invoke(this);
    }

    public void RemoveMitigation(MitigationData data)
    {
        if (mitigations.Remove(data)) MitigationsChanged?.Invoke(this);
    }

    public float Risk => Reflection * (1f - PatternProtection) * (1f - (Tilted ? TiltProtection : 0f));

    public float RiskWithoutMitigations => Reflection * (1f - (tilted ? TiltProtection : 0f));

    private int stableId;
    private bool stableIdReady;

    public int StableId
    {
        get
        {
            if (!stableIdReady)
            {
                stableId = Fnv1a(GetHierarchyPath(transform));
                stableIdReady = true;
            }
            return stableId;
        }
    }

    private static string GetHierarchyPath(Transform t)
    {
        string path = t.name + "#" + t.GetSiblingIndex();
        for (Transform p = t.parent; p != null; p = p.parent)
            path = p.name + "#" + p.GetSiblingIndex() + "/" + path;
        return t.gameObject.scene.name + ":" + path;
    }

    private static int Fnv1a(string s)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in s)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return (int)hash;
        }
    }

    public float Reflection => reflectivity * SunFactor();

    public float PatternProtection
    {
        get
        {
            float best = 0f;
            foreach (var m in mitigations)
                if (m != null && m.Kind != MitigationKind.Tilt) best = Mathf.Max(best, m.Protection);
            return best;
        }
    }

    public float SunFactor()
    {
        if (!facadeSearched)
        {
            facade = GetComponentInParent<Facade>();
            facadeSearched = true;
        }
        if (facade != null) return facade.SunFactor();

        return facing switch
        {
            GlassFacing.PositiveZ => SunFactorFor(transform.forward),
            GlassFacing.NegativeZ => SunFactorFor(-transform.forward),
            _ => Mathf.Max(SunFactorFor(transform.forward), SunFactorFor(-transform.forward))
        };
    }

    private Facade facade;
    private bool facadeSearched;

    public static float SunFactorFor(Vector3 outwardNormal)
    {
        if (!TryGetSun(out Vector3 lightDir, out bool aboveHorizon) || !aboveHorizon) return SunFactorBase;
        return SunFactorBase + (1f - SunFactorBase) * Mathf.Clamp01(Vector3.Dot(-lightDir, outwardNormal));
    }

    private static bool TryGetSun(out Vector3 lightDir, out bool aboveHorizon)
    {
        if (sunController == null) sunController = FindAnyObjectByType<SunController>();
        if (sunController != null)
        {
            lightDir = sunController.LightDirection;
            aboveHorizon = sunController.Elevation > 0f;
            return true;
        }
        var sun = RenderSettings.sun;
        lightDir = sun != null ? sun.transform.forward : Vector3.down;
        aboveHorizon = lightDir.y < 0f;
        return sun != null;
    }
}
