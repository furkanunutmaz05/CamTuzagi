using UnityEngine;

public class AudioManager : MonoBehaviour
{
    private static AudioManager instance;

    private AudioSource uiSource, ambientSource;
    private AudioClip flap, thud, ui, success, ambient;

    private const float AmbientVolume = 0.08f;
    private float ambientDuck = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        flap = ProceduralAudio.Flap();
        thud = ProceduralAudio.GlassThud();
        ui = ProceduralAudio.UiClick();
        success = ProceduralAudio.Success();
        ambient = ProceduralAudio.Ambient();

        uiSource = gameObject.AddComponent<AudioSource>();
        uiSource.playOnAwake = false;
        uiSource.ignoreListenerPause = true;

        ambientSource = gameObject.AddComponent<AudioSource>();
        ambientSource.clip = ambient;
        ambientSource.loop = true;
        ambientSource.volume = AmbientVolume;
        ambientSource.Play();
    }

    private void Update()
    {
        float target = AmbientVolume * ambientDuck;
        ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, target, AmbientVolume * 2f * Time.unscaledDeltaTime);
    }

    public static void SetAmbientDuck(float factor)
    {
        if (instance != null) instance.ambientDuck = Mathf.Clamp01(factor);
    }

    public static void PlayFlap()
    {
        if (instance == null) return;
        instance.uiSource.pitch = Random.Range(0.9f, 1.12f);
        instance.uiSource.PlayOneShot(instance.flap, 0.18f);
        instance.uiSource.pitch = 1f;
    }

    public static void PlayThud(Vector3? position = null, float volume = 1f)
    {
        if (instance == null) return;
        if (position.HasValue)
            PlayAt(instance.thud, position.Value, volume);
        else
            instance.uiSource.PlayOneShot(instance.thud, volume);
    }

    public static void PlayUi()
    {
        if (instance != null) instance.uiSource.PlayOneShot(instance.ui, 0.5f);
    }

    public static void PlaySuccess()
    {
        if (instance != null) instance.uiSource.PlayOneShot(instance.success, 0.6f);
    }

    private static void PlayAt(AudioClip clip, Vector3 position, float volume)
    {
        var go = new GameObject("Ses");
        go.transform.position = position;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.spatialBlend = 1f;
        src.minDistance = 8f;
        src.maxDistance = 250f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.pitch = Random.Range(0.9f, 1.1f);
        src.Play();
        Destroy(go, clip.length / src.pitch + 0.1f);
    }
}
