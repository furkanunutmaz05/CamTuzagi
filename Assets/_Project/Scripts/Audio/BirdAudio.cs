using UnityEngine;

[RequireComponent(typeof(BirdController))]
public class BirdAudio : MonoBehaviour
{
    private BirdController controller;
    private BirdCollision collision;

    private void Awake()
    {
        controller = GetComponent<BirdController>();
        collision = GetComponent<BirdCollision>();
    }

    private void OnEnable()
    {
        controller.Flapped += OnFlapped;
        if (collision != null) collision.CollisionCountChanged += OnCollision;
    }

    private void OnDisable()
    {
        controller.Flapped -= OnFlapped;
        if (collision != null) collision.CollisionCountChanged -= OnCollision;
    }

    private void OnFlapped() => AudioManager.PlayFlap();

    private void OnCollision(int _) => AudioManager.PlayThud();
}
