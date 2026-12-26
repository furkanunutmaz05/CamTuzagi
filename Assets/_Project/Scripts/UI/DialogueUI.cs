using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DialogueUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    public static int LastClosedFrame { get; private set; } = -1;

    [Header("Panel")]
    [SerializeField, Tooltip("Konuşma kutusunun kök nesnesi (kapalı başlar)")] private GameObject panel;
    [SerializeField, Tooltip("Konuşulan kişinin adı")] private TMP_Text nameText;
    [SerializeField, Tooltip("Konuşma geçmişi metni")] private TMP_Text conversationText;
    [SerializeField, Tooltip("İsteğe bağlı: geçmiş uzayınca en alta kaydırmak için")] private ScrollRect scrollRect;

    [Header("Girdi")]
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private Button sendButton;
    [SerializeField] private Button closeButton;
    [SerializeField, Tooltip("Hazır soru düğmeleri (her birinin altında bir TMP metni)")] private Button[] quickButtons;

    [Header("Eylemler")]
    [SerializeField, Tooltip("\"Yem iste\" düğmesi (yalnızca NpcFeeder'ı olan NPC'de görünür)")] private Button feedButton;
    [SerializeField, Tooltip("\"Soru sor\" düğmesi (NPC'nin sorusu kaldıysa görünür)")] private Button quizButton;

    [Header("Bütçe")]
    [SerializeField, Tooltip("Konuşma sırasında güncel bütçeyi gösteren yazı (sorulara göre anında değişir)")] private TMP_Text budgetText;
    [SerializeField, Tooltip("Değişimde yazının renkli parlama süresi (sn)")] private float budgetFlashDuration = 1.2f;

    [Header("Yaklaşma ipucu")]
    [SerializeField, Tooltip("NPC yakındayken görünen \"T: Konuş\" yazısı")] private GameObject talkPrompt;

    public event Action<string> MessageSubmitted;

    public event Action Closed;

    public event Action FeedRequested;

    public event Action QuizRequested;

    private string[] currentQuick;
    private bool choosing;
    private bool feedAvailable, quizAvailable;
    private Budget budget;
    private int shownBudget = -1;
    private int lastDelta;
    private float flashTime = -1f;
    private static readonly Color BudgetNormal = new Color(1f, 0.86f, 0.35f);
    private static readonly Color BudgetUp = new Color(0.49f, 0.88f, 0.49f);
    private static readonly Color BudgetDown = new Color(1f, 0.45f, 0.42f);

    private float savedTimeScale = 1f;
    private InputActionMap playerMap;
    private bool busy;
    private bool revealing;
    private int revealFrom, revealTo;
    private float revealTime, revealDuration;

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (talkPrompt != null) talkPrompt.SetActive(false);

        if (sendButton != null) sendButton.onClick.AddListener(SubmitInput);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (inputField != null) inputField.onSubmit.AddListener(_ => SubmitInput());
        if (feedButton != null) feedButton.onClick.AddListener(() => { if (!busy && !choosing) FeedRequested?.Invoke(); });
        if (quizButton != null) quizButton.onClick.AddListener(() => { if (!busy && !choosing) QuizRequested?.Invoke(); });

        playerMap = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Player") : null;

        budget = FindAnyObjectByType<Budget>(FindObjectsInactive.Include);
        if (budget != null) budget.Changed += OnBudgetChanged;
    }

    private void OnDestroy()
    {
        if (budget != null) budget.Changed -= OnBudgetChanged;
    }

    private void OnBudgetChanged(int remaining, int total)
    {
        if (shownBudget >= 0 && remaining != shownBudget)
        {
            lastDelta = remaining - shownBudget;
            flashTime = Time.unscaledTime;
        }
        shownBudget = remaining;
        RefreshBudget();
    }

    private void RefreshBudget()
    {
        if (budgetText == null) return;
        budgetText.gameObject.SetActive(budget != null);
        if (budget == null) return;
        if (shownBudget < 0) shownBudget = budget.Remaining;

        float k = flashTime < 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - flashTime) / budgetFlashDuration);
        string delta = k < 1f ? $"  <size=80%>({(lastDelta > 0 ? "+" : "−")}{Mathf.Abs(lastDelta)})</size>" : "";
        budgetText.text = $"Bütçe: <b>{shownBudget}</b>{delta}";
        budgetText.color = Color.Lerp(lastDelta > 0 ? BudgetUp : BudgetDown, BudgetNormal, k);
        budgetText.transform.localScale = Vector3.one * (1f + 0.25f * (1f - k));
    }

    private void OnDisable()
    {
        if (IsOpen) Close();
    }

    private void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();

        if (IsOpen && flashTime >= 0f && Time.unscaledTime - flashTime <= budgetFlashDuration + 0.1f) RefreshBudget();

        if (revealing && conversationText != null)
        {
            revealTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(revealTime / revealDuration);
            conversationText.maxVisibleCharacters = Mathf.RoundToInt(Mathf.Lerp(revealFrom, revealTo, t));
            if (t >= 1f) FinishReveal();
        }
    }

    public void FinishReveal()
    {
        revealing = false;
        if (conversationText != null) conversationText.maxVisibleCharacters = 99999;
    }

    public void SetPromptVisible(bool visible)
    {
        if (talkPrompt != null) talkPrompt.SetActive(visible && !IsOpen);
    }

    public void Open(string speakerName, string[] quickQuestions) => Open(speakerName, quickQuestions, false, false);

    public void Open(string speakerName, string[] quickQuestions, bool canFeed, bool canQuiz)
    {
        if (IsOpen) return;
        feedAvailable = canFeed;
        quizAvailable = canQuiz;
        choosing = false;
        IsOpen = true;

        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        playerMap?.Disable();

        if (talkPrompt != null) talkPrompt.SetActive(false);
        if (nameText != null) nameText.text = speakerName;
        FinishReveal();
        if (conversationText != null) conversationText.text = string.Empty;

        currentQuick = quickQuestions;
        FillQuickButtons(quickQuestions, i => Submit(quickQuestions[i]));

        SetBusy(false);
        flashTime = -1f;
        if (budget != null) shownBudget = budget.Remaining;
        RefreshBudget();
        if (panel != null) panel.SetActive(true);
        FocusInput();
    }

    private void FillQuickButtons(string[] texts, Action<int> onClick)
    {
        for (int i = 0; i < quickButtons.Length; i++)
        {
            Button button = quickButtons[i];
            if (button == null) continue;
            bool has = texts != null && i < texts.Length && !string.IsNullOrEmpty(texts[i]);
            button.gameObject.SetActive(has);
            if (!has) continue;

            int index = i;
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = texts[i];
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick(index));
        }
    }

    public void ShowChoices(string[] options, Action<int> onPick)
    {
        choosing = true;
        FillQuickButtons(options, i =>
        {
            if (busy || !choosing) return;
            choosing = false;
            FillQuickButtons(currentQuick, j => Submit(currentQuick[j]));
            onPick?.Invoke(i);
        });
        SetBusy(busy);
    }

    public void SetActions(bool canFeed, bool canQuiz)
    {
        feedAvailable = canFeed;
        quizAvailable = canQuiz;
        SetBusy(busy);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        LastClosedFrame = Time.frameCount;

        if (panel != null) panel.SetActive(false);
        Time.timeScale = savedTimeScale;
        playerMap?.Enable();
        Closed?.Invoke();
    }

    public void AppendLine(string speaker, string text) => AppendLine(speaker, text, 0f);

    public void AppendLine(string speaker, string text, float revealSeconds)
    {
        if (conversationText == null) return;
        FinishReveal();
        conversationText.ForceMeshUpdate();
        int shownBefore = conversationText.textInfo.characterCount;

        if (conversationText.text.Length > 0) conversationText.text += "\n\n";
        conversationText.text += $"<b>{speaker}:</b> {text}";

        if (revealSeconds > 0f)
        {
            conversationText.ForceMeshUpdate();
            revealFrom = shownBefore;
            revealTo = conversationText.textInfo.characterCount;
            revealDuration = revealSeconds;
            revealTime = 0f;
            revealing = true;
            conversationText.maxVisibleCharacters = revealFrom;
        }

        if (scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }

    public void SetBusy(bool value)
    {
        busy = value;
        if (inputField != null) inputField.interactable = !value && !choosing;
        if (sendButton != null) sendButton.interactable = !value && !choosing;
        foreach (var b in quickButtons) if (b != null) b.interactable = !value;
        if (feedButton != null) { feedButton.gameObject.SetActive(feedAvailable); feedButton.interactable = !value && !choosing; }
        if (quizButton != null) { quizButton.gameObject.SetActive(quizAvailable); quizButton.interactable = !value && !choosing; }
        if (!value && !choosing) FocusInput();
    }

    private void SubmitInput()
    {
        if (inputField == null) return;
        string text = inputField.text;
        inputField.text = string.Empty;
        Submit(text);
    }

    private void Submit(string text)
    {
        if (busy || choosing || string.IsNullOrWhiteSpace(text)) return;
        MessageSubmitted?.Invoke(text.Trim());
    }

    private void FocusInput()
    {
        if (inputField == null || !IsOpen) return;
        inputField.Select();
        inputField.ActivateInputField();
    }
}
