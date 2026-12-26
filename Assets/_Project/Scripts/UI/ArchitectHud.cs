using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ArchitectHud : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Budget budget;
    [SerializeField] private MitigationPlacer placer;
    [SerializeField] private TMP_Text infoText;
    [SerializeField] private Button startButton;

    private string lastFeedback = "";
    private MitigationData shownSelection;
    private int shownRemaining = -1;
    private GameManager.ArchitectStage shownStage = (GameManager.ArchitectStage)(-1);
    private GameObject cardsRoot;
    private TMP_Text startLabel;

    private void Awake()
    {
        if (startButton != null)
        {
            startButton.onClick.AddListener(() => gameManager.PrimaryAction());
            startLabel = startButton.GetComponentInChildren<TMP_Text>(true);
        }
        var cards = GetComponentInChildren<MitigationCards>(true);
        if (cards != null) cardsRoot = cards.gameObject;
    }

    private void OnEnable()
    {
        if (placer != null) placer.Feedback += OnFeedback;
        Refresh();
    }

    private void OnDisable()
    {
        if (placer != null) placer.Feedback -= OnFeedback;
    }

    private void OnFeedback(string message)
    {
        lastFeedback = message;
        Refresh();
    }

    private void Update()
    {
        if (placer.Selected != shownSelection || budget.Remaining != shownRemaining || gameManager.Stage != shownStage) Refresh();
    }

    private void Refresh()
    {
        if (infoText == null || budget == null || placer == null || gameManager == null) return;
        shownSelection = placer.Selected;
        shownRemaining = budget.Remaining;
        shownStage = gameManager.Stage;

        if (startLabel != null) startLabel.text = gameManager.PrimaryButtonLabel;
        bool build = shownStage == GameManager.ArchitectStage.Build;
        if (cardsRoot != null && cardsRoot.activeSelf != build) cardsRoot.SetActive(build);

        if (shownStage == GameManager.ArchitectStage.WatchBefore)
        {
            infoText.text = "<b>Önce bakalım:</b> camlarda hiçbir önlem yokken kuşlar nasıl uçuyor?\n" +
                            "<size=80%>\"Simülasyonu başlat\" ile önlemsiz hali izle.</size>";
            return;
        }
        if (shownStage == GameManager.ArchitectStage.ReadyToBuild)
        {
            var r = FindAnyObjectByType<SimulationRunner>();
            string crashed = r != null ? $"{r.LastBefore.Crashed} kuş camlara çarptı. " : "";
            infoText.text = $"<b>Önlemsiz sonuç:</b> {crashed}\n" +
                            "<size=80%>Çarpma izleri camlarda duruyor. \"Mimar moduna geç\" ile önlem yerleştir.</size>";
            return;
        }

        string selected = shownSelection != null ? $"{shownSelection.DisplayName} ({shownSelection.Cost} puan)" : "-";
        infoText.text =
            $"<b>Bütçe: {budget.Remaining} / {budget.Total}</b>\n" +
            $"Seçili: {selected}\n" +
            $"Yerleştirme: {(placer.WholeFacade ? "bütün cephe" : "tek cam")} <size=80%>(F ile değiştir)</size>\n" +
            $"<size=80%><i>{lastFeedback}</i></size>";
    }
}
