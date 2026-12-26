using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class NpcDialogue : MonoBehaviour
{
    [Header("Bağlantılar")]
    [SerializeField, Tooltip("HUD'daki konuşma paneli")] private DialogueUI dialogueUI;

    [Header("Karakter")]
    [SerializeField] private string npcName = "Kemal Bey";
    [SerializeField, Tooltip("Oyuncunun konuşmada görünen adı")] private string playerName = "Güvercin";
    [SerializeField, TextArea(6, 14), Tooltip("LLM'e verilen karakter tarifi (sistem istemi)")]
    private string systemPrompt =
        "Sen Kemal Bey'sin: 60 yaşında, emekli bir muhasebeci. Her sabah şehir parkında bankta oturup gazete okursun. " +
        "Parkın karşısında cephesi tamamen camla kaplı yeni bir ofis binası var.\n" +
        "Seninle konuşan güvercin senin güvercinin: onu yavruyken yaralı bulup büyüttün, her sabah parkta ona yem verirsin. " +
        "Konuşabilmesine artık alışkınsın, onu çok seversin ve ona 'evlat' ya da 'minik dostum' dersin.\n" +
        "Camların kuşlar için tehlikeli olduğunu bilmiyorsun; güvercin anlatırsa merak eder, soru sorar ve ne yapılabileceğini düşünürsün.\n" +
        "Kurallar: Yalnızca Türkçe konuş. Her cevabın en fazla 2-3 kısa cümle olsun. Sıcak ve biraz esprili ol. " +
        "Karakterden asla çıkma, yapay zekâ olduğunu söyleme. Markdown, emoji veya liste kullanma.";

    [SerializeField, Tooltip("Paneldeki hazır soru düğmelerinin yazıları")]
    private string[] quickQuestions =
    {
        "Merhaba!",
        "Şu camlı binayı görüyor musun?",
        "Camlar biz kuşlar için çok tehlikeli.",
        "Sence ne yapılabilir?"
    };

    [SerializeField, Tooltip("Konuşma açılınca NPC'nin ilk cümlesi")]
    private string greeting = "Gel bakalım benim güzel güvercinim! Acıktın mı, yoksa laflamaya mı geldin?";

    [SerializeField, Tooltip("İnternet veya anahtar yoksa sırayla kullanılan cevaplar")]
    private string[] fallbackReplies =
    {
        "Hoş geldin evlat! Gazeteyi bırakayım bari.",
        "O camlı bina mı? Güzel parlıyor ama gökyüzünü yansıttığını hiç düşünmemiştim.",
        "Gerçekten mi? Demek siz camı göremiyorsunuz... Bu çok üzücü.",
        "Belki camlara desen ya da çıkartma koymalılar. Yönetimle konuşurum!"
    };

    [Header("Sorular")]
    [SerializeField, Tooltip("NpcQuizBank'taki soru seti: kemal, zeynep, murat, can. Boşsa soru sormaz")] private string quizSet = "kemal";
    [SerializeField, Tooltip("Doğru cevabın bütçe ödülü")] private int correctReward = 3;
    [SerializeField, Tooltip("Yanlış cevabın bütçe cezası")] private int wrongPenalty = 1;

    [Header("Gemini")]
    [SerializeField, Tooltip("Model adı. Google AI Studio'daki listeden kontrol et")] private string model = "gemini-3.5-flash-lite";
    [SerializeField, Range(32, 1024)] private int maxOutputTokens = 200;
    [SerializeField, Tooltip("LLM cevabının en fazla cümle sayısı (fazlası kesilir; uzun ses TTS'te yarıda kalıyor)"), Range(1, 6)] private int maxSentences = 3;
    [SerializeField, Range(0f, 2f)] private float temperature = 0.8f;
    [SerializeField, Tooltip("Yalnızca Gemini 2.5 modellerinde: düşünmeyi kapatır (thinkingBudget 0). Gemini 3 modelleri bu ayarı kabul etmez (400 hatası), kapalı kalmalı")] private bool disableThinking = false;
    [SerializeField, Tooltip("Gönderilen en fazla mesaj sayısı (eski mesajlar atılır)")] private int maxHistory = 12;

    private readonly List<ChatTurn> history = new List<ChatTurn>();
    private bool playerInRange;
    private bool isTalking;
    private int fallbackIndex;
    private NpcVoice voice;
    private int sayId;
    private const float voiceTimeout = 10f;
    private NpcFeeder feeder;
    private Budget budget;
    private List<int> questionOrder;
    private int asked;

    private static readonly string[] afterMeal =
    {
        "Afiyet olsun minik dostum! Doydun mu bakalım?",
        "Hah, böyle iştahla yiyince ben de acıktım. Afiyet olsun evlat!",
        "Afiyet olsun! Karnın doyduysa biraz daha sohbet edelim."
    };

    private void Awake()
    {
        if (!TryGetComponent(out voice)) voice = gameObject.AddComponent<NpcVoice>();
        TryGetComponent(out feeder);
        budget = FindAnyObjectByType<Budget>(FindObjectsInactive.Include);

        int n = NpcQuizBank.Get(quizSet).Length;
        questionOrder = new List<int>(n);
        for (int i = 0; i < n; i++) questionOrder.Add(i);
        ShuffleQuestions(-1);
    }

    private void ShuffleQuestions(int last)
    {
        int n = questionOrder.Count;
        for (int i = n - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (questionOrder[i], questionOrder[j]) = (questionOrder[j], questionOrder[i]); }
        if (n > 1 && questionOrder[0] == last) (questionOrder[0], questionOrder[n - 1]) = (questionOrder[n - 1], questionOrder[0]);
        asked = 0;
    }

    public bool PlayerInRange => playerInRange;

    public bool IsTalking => isTalking;

    public string DisplayName => npcName;

    private bool CanQuiz => questionOrder.Count > 0;

    private void Reset()
    {
        if (GetComponent<Collider>() == null)
        {
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 4f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<BirdController>() == null) return;
        playerInRange = true;
        if (dialogueUI != null) dialogueUI.SetPromptVisible(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<BirdController>() == null) return;
        playerInRange = false;
        if (dialogueUI != null) dialogueUI.SetPromptVisible(false);
    }

    private void Update()
    {
        if (!playerInRange || isTalking || DialogueUI.IsOpen || NpcFeeder.Busy || dialogueUI == null) return;
        if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            BeginConversation(greeting, true);
    }

    private void BeginConversation(string firstLine, bool fresh)
    {
        isTalking = true;
        if (fresh) history.Clear();
        dialogueUI.MessageSubmitted += OnMessage;
        dialogueUI.Closed += OnClosed;
        dialogueUI.FeedRequested += OnFeedRequested;
        dialogueUI.QuizRequested += OnQuizRequested;
        dialogueUI.Open(npcName, quickQuestions, feeder != null, CanQuiz);
        Say(firstLine);
    }

    private void OnFeedRequested()
    {
        var bird = FindAnyObjectByType<BirdController>();
        if (feeder == null || bird == null) return;
        dialogueUI.Close();
        dialogueUI.SetPromptVisible(false);
        feeder.Feed(bird, () =>
        {
            if (DialogueUI.IsOpen) return;
            BeginConversation(afterMeal[Random.Range(0, afterMeal.Length)], false);
        });
    }

    private void OnQuizRequested()
    {
        if (!CanQuiz) return;
        if (asked >= questionOrder.Count) ShuffleQuestions(questionOrder[questionOrder.Count - 1]);
        var q = NpcQuizBank.Get(quizSet)[questionOrder[asked]];
        asked++;
        dialogueUI.SetActions(feeder != null, false);

        int count = q.Options.Length;
        var order = new List<int>(count);
        for (int i = 0; i < count; i++) order.Add(i);
        for (int i = count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        var shown = new string[count];
        for (int i = 0; i < count; i++) shown[i] = order[i] == 0 ? q.Options[0] : q.Options[order[i]];

        Say(q.Text);
        dialogueUI.ShowChoices(shown, pick => Answer(q, shown[pick], order[pick] == 0));
    }

    private void Answer(NpcQuizBank.Question q, string choice, bool correct)
    {
        dialogueUI.AppendLine(playerName, choice);
        int delta = correct ? correctReward : -wrongPenalty;
        if (budget != null) budget.Adjust(delta);

        string spoken = correct ? "Aferin, doğru bildin! " + q.Explanation
                                : "Maalesef olmadı. Doğrusu: " + q.Options[0] + ". " + q.Explanation;
        string sign = delta >= 0 ? "+" : "−";
        string color = correct ? "#7CE07C" : "#FF8A80";
        string note = $"\n<color={color}><i>{(correct ? "Doğru" : "Yanlış")}: {sign}{Mathf.Abs(delta)} bütçe" +
                      (budget != null ? $" (bütçe: {budget.Total})" : "") + "</i></color>";
        Say(spoken, spoken + note);
        dialogueUI.SetActions(feeder != null, CanQuiz);
    }

    private void Say(string text) => Say(text, text);

    private void Say(string spoken, string display)
    {
        int id = ++sayId;
        if (voice == null) { ShowLine(id, display, 0f); return; }

        dialogueUI.SetBusy(true);
        voice.Speak(spoken, seconds => ShowLine(id, display, seconds));
        StartCoroutine(VoiceTimeout(id, display));
    }

    private System.Collections.IEnumerator VoiceTimeout(int id, string text)
    {
        yield return new WaitForSecondsRealtime(voiceTimeout);
        if (id != sayId || !isTalking) yield break;
        voice.Stop();
        ShowLine(id, text, 0f);
    }

    private void ShowLine(int id, string text, float seconds)
    {
        if (id != sayId || !isTalking) return;
        sayId++;
        dialogueUI.AppendLine(npcName, text, seconds);
        dialogueUI.SetBusy(false);
    }

    private void OnClosed()
    {
        isTalking = false;
        if (voice != null) voice.Stop();
        dialogueUI.MessageSubmitted -= OnMessage;
        dialogueUI.Closed -= OnClosed;
        dialogueUI.FeedRequested -= OnFeedRequested;
        dialogueUI.QuizRequested -= OnQuizRequested;
        dialogueUI.SetPromptVisible(playerInRange);
    }

    private void OnMessage(string text)
    {
        dialogueUI.AppendLine(playerName, text);
        history.Add(new ChatTurn("user", text));
        TrimHistory();

        dialogueUI.SetBusy(true);
        StartCoroutine(GeminiClient.Generate(model, systemPrompt, history, maxOutputTokens, temperature, disableThinking,
            reply => Reply(reply),
            error =>
            {
                Debug.LogWarning("[NPC] " + error + " Hazır cevap kullanılıyor.", this);
                Reply(NextFallback());
            }));
    }

    private void Reply(string text)
    {
        if (!isTalking) return;
        text = LimitSentences(text, maxSentences);
        history.Add(new ChatTurn("model", text));
        TrimHistory();
        Say(text);
    }

    private static string LimitSentences(string text, int n)
    {
        if (string.IsNullOrEmpty(text) || n <= 0) return text;
        int count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if ((c == '.' || c == '!' || c == '?') && (i + 1 == text.Length || char.IsWhiteSpace(text[i + 1])))
                if (++count == n) return text.Substring(0, i + 1).Trim();
        }
        return text.Trim();
    }

    private string NextFallback()
    {
        if (fallbackReplies == null || fallbackReplies.Length == 0) return "...";
        string reply = fallbackReplies[fallbackIndex % fallbackReplies.Length];
        fallbackIndex++;
        return reply;
    }

    private void TrimHistory()
    {
        while (history.Count > maxHistory || (history.Count > 0 && history[0].Role != "user"))
            history.RemoveAt(0);
    }
}
