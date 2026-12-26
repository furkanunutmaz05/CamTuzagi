using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

public static class GeminiModelLister
{
    private static UnityWebRequest request;

    [MenuItem("Cam Tuzağı/Gemini modellerini listele")]
    private static void ListModels()
    {
        string key = GeminiClient.LoadApiKey();
        if (key == null)
        {
            Debug.LogWarning($"[Gemini] Anahtar bulunamadı. {GeminiClient.KeyFileName} dosyası CamTuzagi klasöründe (Assets'in yanında) olmalı.");
            return;
        }

        request = UnityWebRequest.Get("https://generativelanguage.googleapis.com/v1beta/models?pageSize=200");
        request.SetRequestHeader("x-goog-api-key", key);
        request.SendWebRequest();
        EditorApplication.update += Poll;
        Debug.Log("[Gemini] Model listesi isteniyor...");
    }

    private static void Poll()
    {
        if (request == null || !request.isDone) return;
        EditorApplication.update -= Poll;

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"[Gemini] İstek başarısız ({request.responseCode}): {request.downloadHandler.text}");
        }
        else
        {
            var list = JsonUtility.FromJson<ModelList>(request.downloadHandler.text);
            var sb = new System.Text.StringBuilder("[Gemini] Kullanılabilir flash modeller (Model alanına yazılacak ad):\n");
            int count = 0;
            if (list?.models != null)
            {
                foreach (var m in list.models)
                {
                    bool canGenerate = m.supportedGenerationMethods != null && System.Array.IndexOf(m.supportedGenerationMethods, "generateContent") >= 0;
                    if (!canGenerate || m.name == null || !m.name.Contains("flash")) continue;
                    sb.Append("  ").Append(m.name.Replace("models/", "")).Append("   (").Append(m.displayName).Append(")\n");
                    count++;
                }
            }
            Debug.Log(count > 0 ? sb.ToString() : "[Gemini] Flash model bulunamadı: " + request.downloadHandler.text);
        }

        request.Dispose();
        request = null;
    }

    [System.Serializable] private class ModelList { public ModelInfo[] models; }
    [System.Serializable] private class ModelInfo { public string name; public string displayName; public string[] supportedGenerationMethods; }
}
