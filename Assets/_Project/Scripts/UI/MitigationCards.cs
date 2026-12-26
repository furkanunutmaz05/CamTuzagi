using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MitigationCards : MonoBehaviour
{
    [SerializeField] private MitigationPlacer placer;
    [SerializeField] private Budget budget;
    [SerializeField, Tooltip("Kart şablonu (pasif); kopyalanır")] private Button cardTemplate;
    [SerializeField] private Color normalColor = new Color(0.12f, 0.16f, 0.22f, 0.9f);
    [SerializeField] private Color selectedColor = new Color(0.95f, 0.7f, 0.15f, 0.95f);

    private Button[] cards;
    private MitigationData shownSelection;
    private int shownRemaining = -1;

    private void Start()
    {
        if (placer == null || cardTemplate == null || placer.Catalog == null) return;
        var catalog = placer.Catalog;
        cards = new Button[catalog.Length];
        for (int i = 0; i < catalog.Length; i++)
        {
            MitigationData data = catalog[i];
            if (data == null) continue;
            Button card = Instantiate(cardTemplate, cardTemplate.transform.parent);
            card.gameObject.SetActive(true);
            card.name = $"Kart_{i + 1}";
            var label = card.GetComponentInChildren<TMP_Text>();
            if (label != null)
                label.text = $"<b>{i + 1}. {data.DisplayName}</b>\n<color=#FFD24D>{data.Cost} puan</color>\n<size=75%>{data.Description}</size>";
            card.onClick.AddListener(() => { placer.Select(data); AudioManager.PlayUi(); });
            cards[i] = card;
        }
        Refresh();
    }

    private void Update()
    {
        if (cards == null) return;
        if (placer.Selected != shownSelection || (budget != null && budget.Remaining != shownRemaining)) Refresh();
    }

    private void Refresh()
    {
        shownSelection = placer.Selected;
        shownRemaining = budget != null ? budget.Remaining : int.MaxValue;
        var catalog = placer.Catalog;
        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] == null) continue;
            bool selected = catalog[i] == shownSelection;
            bool affordable = catalog[i].Cost <= shownRemaining;
            var img = cards[i].targetGraphic as Image;
            if (img != null)
            {
                Color c = selected ? selectedColor : normalColor;
                if (!affordable) c.a *= 0.45f;
                img.color = c;
            }
        }
    }
}
