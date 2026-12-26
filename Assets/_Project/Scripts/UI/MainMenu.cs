using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private LevelCatalog catalog;
    [SerializeField, Tooltip("Ana sayfa (Oyna, Nasıl oynanır, Çık)")] private GameObject homePanel;
    [SerializeField, Tooltip("Bölüm seçimi sayfası")] private GameObject levelPanel;
    [SerializeField, Tooltip("Nasıl oynanır sayfası")] private GameObject helpPanel;
    [SerializeField, Tooltip("Bölüm düğmelerinin dizildiği kap (VerticalLayoutGroup)")] private Transform levelList;
    [SerializeField, Tooltip("Bir bölüm düğmesi şablonu (pasif); kopyalanır")] private Button levelButtonTemplate;

    [Header("Ana sayfa düğmeleri")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button helpButton;
    [SerializeField] private Button quitButton;
    [SerializeField, Tooltip("Bölüm ve yardım sayfalarındaki Geri düğmeleri")] private Button[] backButtons;
    [SerializeField, Tooltip("Kayıtlı yıldızları siler")] private Button resetProgressButton;

    private void Awake()
    {
        Time.timeScale = 1f;
        if (playButton != null) playButton.onClick.AddListener(() => Show(levelPanel));
        if (helpButton != null) helpButton.onClick.AddListener(() => Show(helpPanel));
        if (quitButton != null) quitButton.onClick.AddListener(Quit);
        if (backButtons != null)
            foreach (var b in backButtons)
                if (b != null) b.onClick.AddListener(() => Show(homePanel));
        if (resetProgressButton != null)
            resetProgressButton.onClick.AddListener(() =>
            {
                for (int i = 0; i < (catalog != null ? catalog.Count : 0); i++) { PlayerPrefs.DeleteKey($"CamTuzagi.Stars.{i}"); PlayerPrefs.DeleteKey($"CamTuzagi.Done.{i}"); }
                PlayerPrefs.Save();
                BuildLevelButtons();
                AudioManager.PlayUi();
            });
        BuildLevelButtons();
        Show(homePanel);
    }

    private void Show(GameObject page)
    {
        SetActive(homePanel, page == homePanel);
        SetActive(levelPanel, page == levelPanel);
        SetActive(helpPanel, page == helpPanel);
        if (page == levelPanel) BuildLevelButtons();
        AudioManager.PlayUi();
    }

    private void BuildLevelButtons()
    {
        if (catalog == null || levelList == null || levelButtonTemplate == null) return;

        for (int i = levelList.childCount - 1; i >= 0; i--)
        {
            var child = levelList.GetChild(i);
            if (child != levelButtonTemplate.transform) Destroy(child.gameObject);
        }

        for (int i = 0; i < catalog.Count; i++)
        {
            LevelData level = catalog.Get(i);
            if (level == null) continue;
            int index = i;
            bool unlocked = LevelSession.IsUnlocked(i);
            int stars = LevelSession.GetStars(i);

            Button b = Instantiate(levelButtonTemplate, levelList);
            b.gameObject.SetActive(true);
            b.name = $"Bolum_{i}";
            b.interactable = unlocked;
            string head = level.Number == 0 ? $"Eğitim: {level.Title}" : $"Bölüm {level.Number}: {level.Title}";
            string starText = new string('●', stars) + new string('○', 3 - stars);
            var label = b.GetComponentInChildren<TMP_Text>();
            if (label != null)
                label.text = unlocked
                    ? $"<b>{head}</b>   <color=#FFD24D>{starText}</color>\n<size=70%>{level.Description}</size>"
                    : $"<b>{head}</b>   <color=#888888>(kilitli)</color>\n<size=70%>Önce bir önceki bölümü bitir.</size>";
            b.onClick.AddListener(() =>
            {
                AudioManager.PlayUi();
                LevelSession.LoadLevel(index);
            });
        }
    }

    private static void SetActive(GameObject go, bool active)
    {
        if (go != null) go.SetActive(active);
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
