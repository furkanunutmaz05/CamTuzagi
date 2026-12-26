using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class CollisionCounterUI : MonoBehaviour
{
    [SerializeField, Tooltip("Çarpmaları sayılacak kuş")] private BirdCollision bird;
    [SerializeField, Tooltip("Metin biçimi. {0} çarpma sayısıyla değiştirilir")] private string format = "Çarpma: {0}";

    private TMP_Text label;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();

        if (bird == null)
        {
            Debug.LogError("CollisionCounterUI: Bird alanı boş. Bird nesnesini bu alana sürükleyin.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        bird.CollisionCountChanged += ShowCount;
        ShowCount(bird.CollisionCount);
    }

    private void OnDisable()
    {
        bird.CollisionCountChanged -= ShowCount;
    }

    private void ShowCount(int count)
    {
        label.text = string.Format(format, count);
    }
}
