using System;
using System.Collections;
using UnityEngine;

[Serializable]
public struct SimulationRunStats
{
    public int Crashed;
    public int Reached;
    public int TimedOut;
}

[Serializable]
public struct SimulationResult
{
    public int BirdCount;
    public int Seed;
    public SimulationRunStats Before;
    public SimulationRunStats After;
}

public class SimulationRunner : MonoBehaviour
{
    [SerializeField] private BirdSpawner spawner;
    [SerializeField, Tooltip("Çarpma izleri (boşsa aynı GameObject'te aranır)")] private GlassImpactMarks impactMarks;
    [SerializeField, Tooltip("Her simülasyonda yeni seed çekilsin mi? Kapalıysa hep Fixed Seed kullanılır (hata ayıklama, tekrar üretme)")] private bool randomizeSeed = true;
    [SerializeField, Tooltip("randomizeSeed kapalıyken kullanılan seed. Aynı seed = aynı kuşlar, aynı zarlar")] private int fixedSeed = 12345;
    [SerializeField, Tooltip("Simülasyon sırasında zaman hızı. Oyuncu kuşu bu sırada kapalı; kamera gerçek zamanla döner"), Range(1f, 10f)] private float timeScale = 2.5f;
    [SerializeField, Tooltip("Saatler arası güneşi değiştirmek için (boşsa sahnede aranır)")] private SunController sun;
    [SerializeField, Tooltip("Simülasyonun koşulduğu saatler; kuşlar saatlere eşit bölünür. Boşsa güneşe dokunulmaz")] private float[] hours;

    public event Action<string> PhaseChanged;

    public event Action<SimulationResult> Completed;

    public bool IsRunning { get; private set; }

    public SimulationResult LastResult { get; private set; }

    public void SetHours(float[] newHours) => hours = newHours;

    public void SetFixedSeed(int seed)
    {
        randomizeSeed = false;
        fixedSeed = seed;
    }

    public event Action<SimulationRunStats> BeforeCompleted;

    public bool HasBefore { get; private set; }

    public SimulationRunStats LastBefore => pendingBefore;

    private int pendingSeed;
    private SimulationRunStats pendingBefore;

    public void RunBefore()
    {
        if (IsRunning || spawner == null) return;
        StartCoroutine(BeforeRoutine());
    }

    public void RunAfter()
    {
        if (IsRunning || spawner == null) return;
        if (!HasBefore) { RunBefore(); return; }
        StartCoroutine(AfterRoutine());
    }

    private IEnumerator BeforeRoutine()
    {
        IsRunning = true;
        Time.timeScale = timeScale;

        pendingSeed = randomizeSeed ? new System.Random().Next() : fixedSeed;
        yield return RunPhase(pendingSeed, false, s => pendingBefore = s);
        EndRun();
        HasBefore = true;

        Debug.Log($"Simülasyon (önlemsiz): {pendingBefore.Crashed}/{spawner.BirdCount} çarpma; seed {pendingSeed}");
        BeforeCompleted?.Invoke(pendingBefore);
    }

    private IEnumerator AfterRoutine()
    {
        IsRunning = true;
        Time.timeScale = timeScale;

        var result = new SimulationResult { BirdCount = spawner.BirdCount, Seed = pendingSeed, Before = pendingBefore };
        yield return RunPhase(pendingSeed, true, s => result.After = s);
        EndRun();
        LastResult = result;

        Debug.Log($"Simülasyon: önce {result.Before.Crashed} çarpma → sonra {result.After.Crashed} çarpma " +
                  $"({result.BirdCount} kuş; ulaşan {result.Before.Reached}/{result.After.Reached}, " +
                  $"zaman aşımı {result.Before.TimedOut}/{result.After.TimedOut}; seed {pendingSeed})");
        Completed?.Invoke(result);
    }

    private void EndRun()
    {
        if (hours != null && hours.Length > 0 && sun != null) sun.Hour = hours[0];
        PhaseChanged?.Invoke("");
        Time.timeScale = 1f;
        IsRunning = false;
    }

    private IEnumerator RunPhase(int seed, bool useMitigations, Action<SimulationRunStats> done)
    {
        if (sun == null) sun = FindAnyObjectByType<SunController>();
        int n = hours != null && hours.Length > 0 && sun != null ? hours.Length : 1;
        int total = spawner.BirdCount;
        var sum = new SimulationRunStats();
        string label = useMitigations ? "Sonra (önlemli)" : "Önce (önlemsiz)";

        for (int h = 0; h < n; h++)
        {
            int first = total * h / n, count = total * (h + 1) / n - first;
            if (n > 1 || (hours != null && hours.Length > 0 && sun != null))
            {
                sun.Hour = hours[h];
                yield return null;
                yield return null;
                PhaseChanged?.Invoke($"{label} — saat {FormatHour(hours[h])}");
            }
            else PhaseChanged?.Invoke(label);

            yield return RunOnce(seed, useMitigations, first, count, s =>
            {
                sum.Crashed += s.Crashed;
                sum.Reached += s.Reached;
                sum.TimedOut += s.TimedOut;
            });
        }
        done(sum);
    }

    private static string FormatHour(float hour)
    {
        int m = Mathf.RoundToInt(hour * 60f);
        return $"{m / 60:00}:{m % 60:00}";
    }

    private IEnumerator RunOnce(int seed, bool useMitigations, int first, int count, Action<SimulationRunStats> done)
    {
        var root = new GameObject(useMitigations ? "Sim_Sonra" : "Sim_Once").transform;
        root.SetParent(transform, false);

        if (impactMarks == null) impactMarks = GetComponent<GlassImpactMarks>();
        if (impactMarks != null) impactMarks.Clear();

        var birds = spawner.Spawn(seed, useMitigations, root, first, count);
        var stats = new SimulationRunStats();
        int remaining = birds.Count;

        foreach (var bird in birds)
        {
            if (impactMarks != null)
                bird.CrashedInto += (b, _) => impactMarks.Add(b.CrashPoint, b.CrashNormal);

            bird.CrashedInto += (b, _) => AudioManager.PlayThud(b.CrashPoint, 0.7f);

            bird.Finished += (_, outcome) =>
            {
                switch (outcome)
                {
                    case AIBirdOutcome.Crashed: stats.Crashed++; break;
                    case AIBirdOutcome.Reached: stats.Reached++; break;
                    case AIBirdOutcome.TimedOut: stats.TimedOut++; break;
                }
                remaining--;
            };
        }

        while (remaining > 0) yield return null;
        yield return new WaitForSeconds(1f);

        Destroy(root.gameObject);
        done(stats);
    }

    private void OnDisable()
    {
        if (IsRunning) Time.timeScale = 1f;
        IsRunning = false;
    }
}
