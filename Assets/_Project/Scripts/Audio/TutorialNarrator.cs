using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class TutorialNarrator : MonoBehaviour
{
    private static readonly string[] Segments =
    {
        "Bir kuş için gökyüzü sonsuzdur. Ama şehirlerde bu gökyüzünün bir kısmı aslında sahtedir. Binaların camlarında yansıyan bir hayaldir.",
        "Kuşlar camı göremez. Camda yansıyan ağaçları ve bulutları gerçek sanır, oraya doğru uçarlar. Ya da saydam camın arkasındaki yeşilliği görüp doğrudan içinden geçmeye çalışırlar.",
        "Bu küçük bir sorun değil. Yalnızca Amerika Birleşik Devletleri'nde her yıl yüz milyonlarca kuş cama çarparak ölüyor. Çoğu, ölümüne yol açan şeyin ne olduğunu hiç anlamıyor.",
        "Bu oyunda önce bir kuş olacaksın. Şehrin üzerinde uçarken camın seni nasıl kandırdığını kendi gözünle göreceksin. Sonra bir mimar olarak camlara önlem yerleştirip kuşların yolunu açacaksın.",
        "Çözüm aslında basit. Camın üzerine aralıklı desenler eklemek, yansımayı azaltmak, kuşa orada bir engel olduğunu göstermek yetiyor. Tasarladığımız her bina bir seçim. Bu seçimle bir kuşun hayatını kurtarabiliriz. Şimdi kanatlarını aç ve uçmayı öğren."
    };

    private const string Model = "gemini-3.8-flash-tts";
    private const string VoiceName = "Iapetus";
    private const string Style = "calm, warm documentary narrator, unhurried and clear";
    private const string ResourcePrefix = "Narration/anlatim_";

    private const float StartDelay = 2f;
    private const float Gap = 1.5f;
    private const float Volume = 1f;
    private const float AmbientDuck = 0.35f;

    private AudioSource source;
    private readonly AudioClip[] clips = new AudioClip[Segments.Length];
    private readonly bool[] done = new bool[Segments.Length];

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = false;
        source.volume = Volume;
    }

    private void Start()
    {
        StartCoroutine(Prepare());
        StartCoroutine(Narrate());
    }

    private void OnDestroy() => AudioManager.SetAmbientDuck(1f);

    private IEnumerator Prepare()
    {
        bool quotaHit = false;
        for (int i = 0; i < Segments.Length; i++)
        {
            clips[i] = Resources.Load<AudioClip>(ResourcePrefix + (i + 1));
            if (clips[i] != null) { done[i] = true; continue; }

            int index = i;
            yield return GeminiTts.Speak(quotaHit ? null : Model, VoiceName, Style, Segments[i],
                clip => { clips[index] = clip; done[index] = true; },
                error =>
                {
                    if (error.Contains("(429)")) quotaHit = true;
                    if (error != GeminiTts.Blocked) Debug.LogWarning($"[Anlatıcı] {index + 1}. parça üretilemedi: {error}");
                    done[index] = true;
                });
        }
    }

    private IEnumerator Narrate()
    {
        while (LevelHud.IntroOpen) yield return null;
        yield return new WaitForSecondsRealtime(StartDelay);

        for (int i = 0; i < Segments.Length; i++)
        {
            while (!done[i]) yield return null;
            if (clips[i] == null) continue;

            while (Blocked) yield return null;

            AudioManager.SetAmbientDuck(AmbientDuck);
            source.clip = clips[i];
            source.Play();

            while (source.isPlaying || source.time > 0f && source.time < source.clip.length - 0.05f)
            {
                if (Blocked && source.isPlaying) source.Pause();
                else if (!Blocked && !source.isPlaying) source.UnPause();
                yield return null;
            }

            if (i < Segments.Length - 1) yield return new WaitForSecondsRealtime(Gap);
        }

        AudioManager.SetAmbientDuck(1f);
    }

    private static bool Blocked => PauseMenu.IsPaused || DialogueUI.IsOpen;
}
