using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public struct ChatTurn
{
    public string Role;
    public string Text;
    public ChatTurn(string role, string text) { Role = role; Text = text; }
}

public static class GeminiClient
{
    public const string KeyFileName = "gemini_api_key.txt";
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";

    private static string cachedKey;

    public static string LoadApiKey()
    {
        if (!string.IsNullOrEmpty(cachedKey)) return cachedKey;

        string env = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (!string.IsNullOrWhiteSpace(env)) return cachedKey = env.Trim();

        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", KeyFileName);
        if (File.Exists(path))
        {
            string key = File.ReadAllText(path).Trim();
            if (key.Length > 0) return cachedKey = key;
        }
        return null;
    }

    public static IEnumerator Generate(string model, string systemPrompt, IReadOnlyList<ChatTurn> history,
        int maxOutputTokens, float temperature, bool disableThinking,
        Action<string> onSuccess, Action<string> onError)
    {
        string key = LoadApiKey();
        if (key == null)
        {
            onError?.Invoke($"API anahtarı bulunamadı ({KeyFileName} veya GEMINI_API_KEY).");
            yield break;
        }

        string body = BuildBody(systemPrompt, history, maxOutputTokens, temperature, disableThinking);
        using var request = new UnityWebRequest(string.Format(Endpoint, model), UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("x-goog-api-key", key);
        request.timeout = 20;

        yield return request.SendWebRequest();

        string json = request.downloadHandler.text;
        GeminiResponse response = null;
        try { response = JsonUtility.FromJson<GeminiResponse>(json); } catch {  }

        if (request.result != UnityWebRequest.Result.Success)
        {
            string detail = response?.error != null && !string.IsNullOrEmpty(response.error.message)
                ? response.error.message : request.error;
            onError?.Invoke($"Gemini hatası ({request.responseCode}): {detail}");
            yield break;
        }

        string text = ExtractText(response);
        if (string.IsNullOrWhiteSpace(text))
            onError?.Invoke("Gemini boş cevap döndü: " + (response?.candidates?.Length > 0 ? response.candidates[0].finishReason : "aday yok"));
        else
            onSuccess?.Invoke(text.Trim());
    }

    private static string ExtractText(GeminiResponse response)
    {
        if (response?.candidates == null || response.candidates.Length == 0) return null;
        var parts = response.candidates[0].content?.parts;
        if (parts == null) return null;
        var sb = new StringBuilder();
        foreach (var p in parts) sb.Append(p.text);
        return sb.ToString();
    }

    private static string BuildBody(string systemPrompt, IReadOnlyList<ChatTurn> history,
        int maxOutputTokens, float temperature, bool disableThinking)
    {
        var sb = new StringBuilder();
        sb.Append("{\"systemInstruction\":{\"parts\":[{\"text\":").Append(Quote(systemPrompt)).Append("}]},");
        sb.Append("\"contents\":[");
        for (int i = 0; i < history.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append("{\"role\":").Append(Quote(history[i].Role))
              .Append(",\"parts\":[{\"text\":").Append(Quote(history[i].Text)).Append("}]}");
        }
        sb.Append("],\"generationConfig\":{");
        sb.Append("\"maxOutputTokens\":").Append(maxOutputTokens);
        sb.Append(",\"temperature\":").Append(temperature.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (disableThinking) sb.Append(",\"thinkingConfig\":{\"thinkingBudget\":0}");
        sb.Append("}}");
        return sb.ToString();
    }

    private static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s ?? string.Empty)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    [Serializable] private class GeminiResponse { public Candidate[] candidates; public ErrorInfo error; }
    [Serializable] private class Candidate { public Content content; public string finishReason; }
    [Serializable] private class Content { public Part[] parts; }
    [Serializable] private class Part { public string text; }
    [Serializable] private class ErrorInfo { public int code; public string message; }
}
