using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class Facade : MonoBehaviour
{
    private readonly List<GlassPanel> panels = new();
    private float cachedSunFactor;
    private int cachedFrame = -1;

    public Vector3 Normal => transform.forward;

    public IReadOnlyList<GlassPanel> Panels => panels;

    private void Awake()
    {
        GetComponentsInChildren(true, panels);
    }

    public float SunFactor()
    {
        if (cachedFrame != Time.frameCount)
        {
            cachedSunFactor = GlassPanel.SunFactorFor(Normal);
            cachedFrame = Time.frameCount;
        }
        return cachedSunFactor;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, transform.forward * 3f);
    }
}
