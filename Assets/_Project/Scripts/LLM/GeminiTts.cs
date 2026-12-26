using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public static class GeminiTts
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";

    public const string Blocked = "kota beklemesi";

    public static IEnumerator Speak(string model, string voiceName, string styleInstruction, string text,
        Action<AudioClip> onSuccess, Action<string> onError)
    {
        string cachePath = CachePath(voiceName, styleInstruction, text);
        if (File.Exists(cachePath))
        {
            AudioClip cached = null;
            try { cached = Decode(File.ReadAllBytes(cachePath), null); } catch {  }
            if (cached != null) { onSuccess?.Invoke(cached); yield break; }
        }

        if (model == null) { onError?.Invoke(Blocked); yield break; }

        string key = GeminiClient.LoadApiKey();
        if (key == null) { onError?.Invoke("API anahtarı yok."); yield break; }

        string prompt = string.IsNullOrWhiteSpace(styleInstruction) ? text : "[" + styleInstruction.Trim().Trim('[', ']') + "] " + text;
        string body =
            "{\"contents\":[{\"parts\":[{\"text\":" + Quote(prompt) + "}]}]," +
            "\"generationConfig\":{\"responseModalities\":[\"AUDIO\"]," +
            "\"speechConfig\":{\"voiceConfig\":{\"prebuiltVoiceConfig\":{\"voiceName\":" + Quote(voiceName) + "}}}}}";

        using var request = new UnityWebRequest(string.Format(Endpoint, model), UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("x-goog-api-key", key);
        request.timeout = 30;

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke($"TTS hatası ({request.responseCode}): {request.error}");
            yield break;
        }

        TtsResponse response = null;
        try { response = JsonUtility.FromJson<TtsResponse>(request.downloadHandler.text); } catch {  }
        InlineData data = null;
        if (response?.candidates != null && response.candidates.Length > 0 && response.candidates[0].content?.parts != null)
            foreach (var p in response.candidates[0].content.parts)
                if (p.inlineData != null && !string.IsNullOrEmpty(p.inlineData.data)) { data = p.inlineData; break; }

        if (data == null) { onError?.Invoke("TTS ses döndürmedi."); yield break; }

        AudioClip clip;
        byte[] bytes;
        try { bytes = Convert.FromBase64String(data.data); clip = Decode(bytes, data.mimeType); }
        catch (Exception e) { onError?.Invoke("TTS sesi çözülemedi: " + e.Message); yield break; }

        if (clip == null) { onError?.Invoke("TTS sesi çözülemedi."); yield break; }

        float expected = text.Length / 15f;
        if (expected > 2f && clip.length < expected * 0.5f)
            Debug.LogWarning($"[NPC ses] Ses kısa geldi ({clip.length:0.0} sn, beklenen ~{expected:0} sn); önbelleğe alınmadı.");
        else
            SaveCache(cachePath, bytes, clip);
        onSuccess?.Invoke(clip);
    }

    private static string CachePath(string voiceName, string style, string text)
    {
        ulong h = 14695981039346656037UL;
        foreach (byte b in Encoding.UTF8.GetBytes(voiceName + "|" + style + "|" + text)) { h ^= b; h *= 1099511628211UL; }
        return Path.Combine(Application.persistentDataPath, "TtsCache", h.ToString("x16") + ".wav");
    }

    private static void SaveCache(string path, byte[] bytes, AudioClip clip)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool isWav = bytes.Length > 4 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F';
            if (isWav) { File.WriteAllBytes(path, bytes); return; }

            int ch = clip.channels, rate = clip.frequency, dataLen = bytes.Length - (bytes.Length & 1);
            using var fs = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(fs);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + dataLen); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)ch);
            w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(dataLen); w.Write(bytes, 0, dataLen);
        }
        catch (Exception e) { Debug.LogWarning("[NPC ses] Önbelleğe yazılamadı: " + e.Message); }
    }

    private static AudioClip Decode(byte[] bytes, string mimeType)
    {
        int channels = 1, rate = 24000, offset = 0, length = bytes.Length;

        if (bytes.Length > 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F')
        {
            int pos = 12;
            offset = -1;
            while (pos + 8 <= bytes.Length)
            {
                string id = Encoding.ASCII.GetString(bytes, pos, 4);
                int size = BitConverter.ToInt32(bytes, pos + 4);
                if (id == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, pos + 10);
                    rate = BitConverter.ToInt32(bytes, pos + 12);
                }
                else if (id == "data")
                {
                    offset = pos + 8;
                    length = size > 0 && offset + size <= bytes.Length ? size : bytes.Length - offset;
                    break;
                }
                pos += 8 + Math.Max(0, size) + (size & 1);
            }
            if (offset < 0) return null;
        }
        else if (!string.IsNullOrEmpty(mimeType))
        {
            int i = mimeType.IndexOf("rate=", StringComparison.OrdinalIgnoreCase);
            if (i >= 0)
            {
                int end = i + 5;
                while (end < mimeType.Length && char.IsDigit(mimeType[end])) end++;
                int.TryParse(mimeType.Substring(i + 5, end - i - 5), out rate);
            }
        }

        int samples = length / 2;
        if (samples < channels || rate <= 0) return null;
        var data = new float[samples];
        for (int s = 0; s < samples; s++)
            data[s] = BitConverter.ToInt16(bytes, offset + s * 2) / 32768f;

        var clip = AudioClip.Create("NpcSesi", samples / channels, channels, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s ?? "")
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    [Serializable] private class TtsResponse { public Candidate[] candidates; }
    [Serializable] private class Candidate { public Content content; }
    [Serializable] private class Content { public Part[] parts; }
    [Serializable] private class Part { public InlineData inlineData; }
    [Serializable] private class InlineData { public string mimeType; public string data; }
}
