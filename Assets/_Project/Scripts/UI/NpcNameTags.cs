using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class NpcNameTags : MonoBehaviour
{
    [SerializeField, Tooltip("Etiketlerin çizildiği Canvas")] private Canvas canvas;
    [SerializeField, Tooltip("Oyun modunu okumak için")] private GameManager gameManager;
    [SerializeField, Tooltip("Etiket yazı boyutu")] private float fontSize = 20f;
    [SerializeField, Tooltip("Etiketin başın ne kadar üstünde duracağı (m)")] private float headHeight = 3.3f;
    [SerializeField, Tooltip("Ekran kenarı boşluğu (piksel)")] private float edgeMargin = 40f;
    [SerializeField] private Color tagColor = new Color(1f, 0.95f, 0.75f);

    private sealed class Tag { public NpcDialogue npc; public TextMeshProUGUI text; }
    private readonly List<Tag> tags = new List<Tag>();
    private RectTransform canvasRect;

    private void Start()
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        canvasRect = canvas.GetComponent<RectTransform>();
        foreach (var npc in FindObjectsByType<NpcDialogue>())
        {
            var go = new GameObject("Tag_" + npc.name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = fontSize;
            t.color = tagColor;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.outlineWidth = 0.2f;
            t.outlineColor = new Color32(0, 0, 0, 200);
            ((RectTransform)go.transform).sizeDelta = new Vector2(320f, 40f);
            tags.Add(new Tag { npc = npc, text = t });
        }
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        bool show = cam != null && !DialogueUI.IsOpen && (gameManager == null || gameManager.Mode == GameMode.Bird);
        Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        foreach (var tag in tags)
        {
            if (tag.npc == null) { tag.text.enabled = false; continue; }
            tag.text.enabled = show;
            if (!show) continue;

            Vector3 head = tag.npc.transform.position + Vector3.up * headHeight;
            int meters = Mathf.RoundToInt(Vector3.Distance(eye, head));
            Vector3 sp = cam.WorldToScreenPoint(head);
            bool behind = sp.z < 0f;
            if (behind) sp = new Vector3(Screen.width - sp.x, Screen.height - sp.y, 0f);

            bool inside = !behind && sp.x > edgeMargin && sp.x < Screen.width - edgeMargin &&
                          sp.y > edgeMargin && sp.y < Screen.height - edgeMargin;
            string label = $"{tag.npc.DisplayName} · {meters} m";

            if (!inside)
            {
                Vector2 c = new Vector2(Screen.width, Screen.height) * 0.5f;
                Vector2 d = (Vector2)sp - c;
                if (d.sqrMagnitude < 1f) d = Vector2.down;
                float sx = (c.x - edgeMargin) / Mathf.Max(1e-3f, Mathf.Abs(d.x));
                float sy = (c.y - edgeMargin) / Mathf.Max(1e-3f, Mathf.Abs(d.y));
                Vector2 edge = c + d * Mathf.Min(sx, sy);
                sp = new Vector3(edge.x, edge.y, 0f);

                string arrow = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x > 0 ? "→" : "←") : (d.y > 0 ? "↑" : "↓");
                label = arrow == "←" || arrow == "↓" ? $"{arrow} {label}" : $"{label} {arrow}";
                tag.text.alpha = 0.85f;
            }
            else tag.text.alpha = 1f;

            tag.text.text = label;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, uiCam, out Vector2 local);
            ((RectTransform)tag.text.transform).anchoredPosition = local;
        }
    }
}
