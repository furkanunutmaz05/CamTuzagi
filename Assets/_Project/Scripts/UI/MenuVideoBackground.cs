using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

[RequireComponent(typeof(RawImage))]
public class MenuVideoBackground : MonoBehaviour
{
    [SerializeField, Tooltip("Arka plan videosu (Assets/_Project/Video/MenuBackground.mp4)")] private VideoClip clip;
    [SerializeField, Tooltip("Video hazır olana kadar görünen renk")] private Color fallbackColor = new Color(0.36f, 0.6f, 0.8f);

    private RawImage image;
    private VideoPlayer player;
    private RenderTexture target;

    private void Awake()
    {
        image = GetComponent<RawImage>();
        image.color = fallbackColor;
        image.raycastTarget = false;
        if (clip == null) return;

        target = new RenderTexture((int)clip.width, (int)clip.height, 0);
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.VideoClip;
        player.clip = clip;
        player.isLooping = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = target;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.skipOnDrop = true;
        player.prepareCompleted += OnPrepared;
        player.Prepare();
    }

    private void OnPrepared(VideoPlayer vp)
    {
        image.texture = target;
        image.color = Color.white;
        vp.Play();
    }

    private void OnDestroy()
    {
        if (player != null) player.prepareCompleted -= OnPrepared;
        if (target != null) target.Release();
    }
}
