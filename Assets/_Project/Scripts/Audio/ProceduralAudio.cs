using UnityEngine;

public static class ProceduralAudio
{
    private const int Rate = 44100;

    public static AudioClip Flap()
    {
        var rng = new System.Random(11);
        float len = 0.32f;
        var d = new float[(int)(Rate * len)];
        float y = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float x = (float)(rng.NextDouble() * 2 - 1);
            y += 0.12f * (x - y);
            float env = Pulse(t, 0.0f, 0.13f) + 0.7f * Pulse(t, 0.15f, 0.13f);
            d[i] = y * env * 2.2f;
        }
        return Make("Flap", d);
    }

    public static AudioClip GlassThud()
    {
        var rng = new System.Random(23);
        float len = 0.6f;
        var d = new float[(int)(Rate * len)];
        float phase = 0f, y = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float f = 55f + 70f * Mathf.Exp(-t / 0.05f);
            phase += 2f * Mathf.PI * f / Rate;
            float body = Mathf.Sin(phase) * Mathf.Exp(-t / 0.09f);
            float glass = 0.25f * (Mathf.Sin(2f * Mathf.PI * 2350f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 3710f * t)) * Mathf.Exp(-t / 0.18f);
            float x = (float)(rng.NextDouble() * 2 - 1);
            y += 0.5f * (x - y);
            float click = y * Mathf.Exp(-t / 0.012f);
            d[i] = 0.9f * body + glass + 0.6f * click;
        }
        return Make("GlassThud", d);
    }

    public static AudioClip UiClick()
    {
        var d = new float[(int)(Rate * 0.07f)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            d[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * 1250f * t) * Mathf.Exp(-t / 0.015f);
        }
        return Make("UiClick", d);
    }

    public static AudioClip Success()
    {
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        float step = 0.11f, len = step * notes.Length + 0.5f;
        var d = new float[(int)(Rate * len)];
        for (int n = 0; n < notes.Length; n++)
        {
            int start = (int)(n * step * Rate);
            for (int i = start; i < d.Length; i++)
            {
                float t = (i - start) / (float)Rate;
                float s = Mathf.Sin(2f * Mathf.PI * notes[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * t);
                d[i] += 0.22f * s * Mathf.Exp(-t / 0.35f) * Mathf.Clamp01(t / 0.005f);
            }
        }
        return Make("Success", d);
    }

    public static AudioClip Ambient()
    {
        var rng = new System.Random(37);
        float len = 12f, fade = 1f;
        int n = (int)(Rate * len), f = (int)(Rate * fade);
        var raw = new float[n + f];
        float y = 0f, y2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)Rate;
            float x = (float)(rng.NextDouble() * 2 - 1);
            y += 0.02f * (x - y);
            y2 += 0.05f * (y - y2);
            float gust = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 6.5f) * Mathf.Sin(2f * Mathf.PI * t / 4.1f);
            raw[i] = y2 * 9f * gust;
        }

        for (int c = 0; c < 9; c++)
        {
            int start = (int)(rng.NextDouble() * (n - Rate));
            int notes = 2 + rng.Next(3);
            float baseF = 2500f + (float)rng.NextDouble() * 2000f;
            float amp = 0.04f + (float)rng.NextDouble() * 0.05f;
            for (int k = 0; k < notes; k++)
            {
                int s0 = start + (int)(k * 0.12f * Rate);
                int len2 = (int)(0.08f * Rate);
                float ph = 0f;
                for (int i = 0; i < len2 && s0 + i < raw.Length; i++)
                {
                    float u = i / (float)len2;
                    ph += 2f * Mathf.PI * baseF * (1f + 0.35f * Mathf.Sin(Mathf.PI * u)) / Rate;
                    raw[s0 + i] += amp * Mathf.Sin(ph) * Mathf.Sin(Mathf.PI * u);
                }
            }
        }

        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            d[i] = raw[i];
            if (i < f)
            {
                float w = i / (float)f;
                d[i] = raw[i] * w + raw[n + i] * (1f - w);
            }
        }
        return Make("Ambient", d);
    }

    private static float Pulse(float t, float start, float dur)
    {
        float u = (t - start) / dur;
        return u < 0f || u > 1f ? 0f : Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * u);
    }

    private static AudioClip Make(string name, float[] data)
    {
        for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
