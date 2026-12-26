using System;
using UnityEngine;

public class Budget : MonoBehaviour
{
    [SerializeField, Tooltip("Bölümün başlangıç bütçesi (puan)"), Min(0)] private int startingPoints = 10;

    private int remaining;

    public event Action<int, int> Changed;

    public int Total => startingPoints;

    public int Remaining => remaining;

    private void Awake() => remaining = startingPoints;

    public void Initialize(int points)
    {
        startingPoints = Mathf.Max(0, points);
        remaining = startingPoints;
        Changed?.Invoke(remaining, startingPoints);
    }

    public bool TrySpend(int cost)
    {
        if (cost > remaining) return false;
        remaining -= cost;
        Changed?.Invoke(remaining, startingPoints);
        return true;
    }

    public void Adjust(int delta)
    {
        if (delta < 0) delta = -Mathf.Min(-delta, remaining);
        startingPoints = Mathf.Max(0, startingPoints + delta);
        remaining = Mathf.Clamp(remaining + delta, 0, startingPoints);
        Changed?.Invoke(remaining, startingPoints);
    }

    public void Refund(int cost)
    {
        remaining = Mathf.Min(startingPoints, remaining + cost);
        Changed?.Invoke(remaining, startingPoints);
    }
}
