using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(BirdController), typeof(StunScreenEffect))]
public class BirdCollision : MonoBehaviour
{
    [SerializeField, Tooltip("Çarpmadan sonra dönülecek nokta. Boşsa kuşun başlangıç noktası kullanılır")] private Transform checkpoint;
    [SerializeField, Tooltip("Ekranın kararma süresi (sn)")] private float fadeInDuration = 0.25f;
    [SerializeField, Tooltip("Kuşun karanlıkta beklediği süre (sn)")] private float stunDuration = 1.5f;
    [SerializeField, Tooltip("Ekranın yeniden açılma süresi (sn)")] private float fadeOutDuration = 0.6f;

    public event Action<int> CollisionCountChanged;

    public event Action Respawned;

    public int CollisionCount { get; private set; }

    private BirdController controller;
    private StunScreenEffect stunEffect;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private bool isStunned;

    private void Awake()
    {
        controller = GetComponent<BirdController>();
        stunEffect = GetComponent<StunScreenEffect>();
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    public void SetStart(Vector3 position, Quaternion rotation)
    {
        startPosition = position;
        startRotation = rotation;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isStunned || collision.collider.GetComponentInParent<GlassPanel>() == null)
            return;

        StartCoroutine(StunRoutine());
    }

    private IEnumerator StunRoutine()
    {
        isStunned = true;
        CollisionCount++;
        CollisionCountChanged?.Invoke(CollisionCount);
        controller.BeginStun();

        yield return FadeEffect(0f, 1f, fadeInDuration);
        yield return new WaitForSeconds(stunDuration);

        if (checkpoint != null)
            controller.Respawn(checkpoint.position, checkpoint.rotation);
        else
            controller.Respawn(startPosition, startRotation);
        Respawned?.Invoke();

        yield return FadeEffect(1f, 0f, fadeOutDuration);
        isStunned = false;
    }

    private IEnumerator FadeEffect(float from, float to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            stunEffect.SetIntensity(Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
        }
        stunEffect.SetIntensity(to);
    }
}
