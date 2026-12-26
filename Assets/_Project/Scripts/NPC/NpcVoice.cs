using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class NpcVoice : MonoBehaviour
{
    [SerializeField, Tooltip("Gemini TTS modeli (bütün NPC'lerde aynı)")] private string model = "gemini-3.8-flash-tts";
    [SerializeField, Tooltip("Hazır ses adı (NPC başına sabit). Erkek: Algenib, Charon, Fenrir, Orus. Kadın: Aoede")]
    private string voiceName = "Algenib";

    private const float quotaCooldown = 60f;
    private static float quotaBlockedUntil = -1f;
    [SerializeField, TextArea(2, 4), Tooltip("Konuşma tarzı etiketi (İngilizce, köşeli paranteze konur). Model bunu okumaz, tarz olarak uygular")]
    private string style = "warmly, relaxed and conversational";
    [SerializeField, Range(0f, 1f)] private float volume = 0.9f;

    private AudioSource source;
    private int requestId;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
    }

    public void Speak(string text, System.Action<float> onStarted = null)
    {
        if (string.IsNullOrWhiteSpace(text)) { onStarted?.Invoke(0f); return; }
        Stop();
        int id = requestId;
        bool blocked = Time.realtimeSinceStartup < quotaBlockedUntil;
        StartCoroutine(GeminiTts.Speak(blocked ? null : model, voiceName, style, Clean(text),
            clip => Play(id, clip, onStarted),
            error =>
            {
                if (error.Contains("(429)"))
                {
                    quotaBlockedUntil = Time.realtimeSinceStartup + quotaCooldown;
                    Debug.LogWarning($"[NPC ses] Gemini TTS kotası doldu (429); {quotaCooldown:0} sn yazı sessiz gösterilecek.", this);
                }
                else if (error != GeminiTts.Blocked) Debug.LogWarning("[NPC ses] " + error, this);
                if (id == requestId) onStarted?.Invoke(0f);
            }));
    }

    public void Stop()
    {
        requestId++;
        if (source != null) source.Stop();
    }

    private void Play(int id, AudioClip clip, System.Action<float> onStarted)
    {
        if (id != requestId) { if (clip != null) Destroy(clip); return; }
        if (clip == null) { onStarted?.Invoke(0f); return; }
        if (source.clip != null) Destroy(source.clip);
        source.clip = clip;
        source.volume = volume;
        source.Play();
        onStarted?.Invoke(clip.length);
    }

    private static string Clean(string text) => text.Replace("*", "").Replace("_", " ").Replace("#", "").Trim();
}
