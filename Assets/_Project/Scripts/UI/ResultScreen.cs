using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResultScreen : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField, Tooltip("Harcanan/kalan bütçe için")] private Budget budget;
    [SerializeField, Tooltip("Yıldız kaydı, bölüm bilgileri ve sonraki bölüm için")] private LevelLoader loader;

    [Header("Metinler")]
    [SerializeField] private TMP_Text comparisonText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text factText;

    [Header("Yıldızlar")]
    [SerializeField, Tooltip("Soldan sağa 3 yıldız görseli")] private Image[] stars;
    [SerializeField] private Color starOn = new Color(1f, 0.8f, 0.2f);
    [SerializeField] private Color starOff = new Color(0.25f, 0.25f, 0.25f);

    [Header("Düğmeler")]
    [SerializeField, Tooltip("Mimar moduna döner, önlemler yerinde kalır")] private Button retryButton;
    [SerializeField, Tooltip("Bölümü baştan yükler")] private Button restartButton;
    [SerializeField, Tooltip("Sonraki bölüme geçer (bölüm bitince her zaman açık)")] private Button nextButton;
    [SerializeField, Tooltip("Ana menüye döner")] private Button menuButton;

    [Header("Biliyor muydun?")]
    [SerializeField, TextArea(2, 4)] private string[] facts =
    {
        "Kuşlar camı göremez; camda yansıyan ağacı gerçek sanıp ona doğru uçar.",
        "Desen aralıkları sık olmalı (yaklaşık 5 cm). Tek bir çıkartma yetmez.",
        "Eğimli cam gökyüzü yerine yeri yansıtır; kuş onu açık hava sanmaz.",
        "Dış güneş kırıcı, camdaki parlak yansımayı keserek camı görünür kılar."
    };

    private void Awake()
    {
        if (retryButton != null) retryButton.onClick.AddListener(() => gameManager.EnterArchitect());
        if (restartButton != null) restartButton.onClick.AddListener(() => gameManager.RestartLevel());
        if (nextButton != null) nextButton.onClick.AddListener(() => { AudioManager.PlayUi(); loader.LoadNext(); });
        if (menuButton != null) menuButton.onClick.AddListener(() => { AudioManager.PlayUi(); LevelSession.LoadMenu(); });
    }

    public void Show(SimulationResult result)
    {
        int remaining = budget != null ? budget.Remaining : 0;
        int spent = budget != null ? budget.Total - remaining : 0;
        var s = ScoreCalculator.Calculate(result, spent, remaining);

        if (comparisonText != null)
            comparisonText.text =
                $"Önce: {result.Before.Crashed} / {result.BirdCount} kuş cama çarptı\n" +
                $"Sonra: {result.After.Crashed} / {result.BirdCount} kuş cama çarptı\n" +
                $"Azalma: %{Mathf.RoundToInt(s.Reduction * 100f)}" +
                (s.Stars < 3 && result.After.Crashed > 0
                    ? "\n<size=75%><color=#FFB0B0>İpucu: camlardaki kırmızı izler kuşların hâlâ çarptığı yerler. \"Tekrar dene\" ile o cephelere önlem koy; aynı kuşlar yeniden uçacak.</color></size>"
                    : "");

        if (scoreText != null)
            scoreText.text =
                $"Kurtarılan {s.Saved} × {ScoreCalculator.PointsPerSavedBird}  −  harcanan {s.Spent} × {ScoreCalculator.PenaltyPerSpentPoint}" +
                $"  +  kalan {s.Remaining} × {ScoreCalculator.BonusPerRemainingPoint}\n<size=150%><b>Puan: {s.Score}</b></size>";

        for (int i = 0; i < stars.Length; i++)
            if (stars[i] != null) stars[i].color = i < s.Stars ? starOn : starOff;

        if (factText != null)
        {
            string fact = PickFact();
            factText.text = string.IsNullOrEmpty(fact) ? "" : "<b>Biliyor muydun?</b>\n" + fact;
        }

        if (loader != null && loader.Current != null)
        {
            LevelSession.SaveStars(loader.CurrentIndex, s.Stars);
            if (nextButton != null)
            {
                nextButton.interactable = true;
                var label = nextButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = loader.HasNext ? "Sonraki bölüm" : "Bitir";
            }
        }
        if (s.Stars > 0) AudioManager.PlaySuccess();

        gameObject.SetActive(true);
        Debug.Log($"[Sonuç] Azalma %{Mathf.RoundToInt(s.Reduction * 100f)}, puan {s.Score}, {s.Stars} yıldız", this);
    }

    public void Hide() => gameObject.SetActive(false);

    private string PickFact()
    {
        string[] levelFacts = loader != null && loader.Current != null ? loader.Current.Facts : null;
        if (levelFacts != null && levelFacts.Length > 0 && (facts.Length == 0 || Random.value < 0.7f))
            return levelFacts[Random.Range(0, levelFacts.Length)];
        return facts.Length > 0 ? facts[Random.Range(0, facts.Length)] : null;
    }
}
