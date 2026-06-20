using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Junwoo.LLMNPCDialogue
{
    // ─────────────────────────────────────────────────────────────
    // Internal Coroutine Runner — async void 없이 코루틴 사용
    // ─────────────────────────────────────────────────────────────
    internal class LLMCoroutineRunner : MonoBehaviour
    {
        private static LLMCoroutineRunner _instance;
        private static readonly object Lock = new object();

        internal static LLMCoroutineRunner Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (Lock)
                    {
                        if (_instance == null)
                        {
                            var go = new GameObject("[LLMNPCDialogueRunner]");
                            _instance = go.AddComponent<LLMCoroutineRunner>();
                            DontDestroyOnLoad(go);
                        }
                    }
                }
                return _instance;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    // Main LLM Client
    // ─────────────────────────────────────────────────────────────
    public class LLMClient
    {
        [Serializable]
        public class RequestSettings
        {
            public string apiUrl = "https://api.openai.com/v1/chat/completions";
            public string apiKey;
            public string model = "gpt-4o-mini";
            public float temperature = 0.7f;
            public float topP = 0.9f;
            public int maxTokens = 300;
            public int timeoutSeconds = 30;
            public bool useStructuredOutput = false;

            [NonSerialized]
            public Dictionary<string, object> responseFormat;
        }

        private RequestSettings settings;
        private UnityWebRequest currentRequest;
        private bool isBusy;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            ContractResolver = new CamelCaseContractResolver()
        };

        private class CamelCaseContractResolver : DefaultContractResolver
        {
            protected override string ResolvePropertyName(string propertyName)
                => char.ToLowerInvariant(propertyName[0]) + propertyName.Substring(1);
        }

        // Events
        public event Action<string> OnStreamChunk;
        public event Action<string> OnStreamComplete;
        public event Action<string> OnError;

        public bool IsBusy => isBusy;

        public LLMClient(RequestSettings settings = null)
        {
            this.settings = settings ?? new RequestSettings();
        }

        public void Configure(RequestSettings s) => settings = s;
        public RequestSettings GetSettings() => settings;
        public void SetApiKey(string k) => settings.apiKey = k;

        // ======================================================================
        // Streaming Request (Coroutine 기반)
        // ======================================================================

        public void SendChatStreaming(List<DialogueMessage> messages)
        {
            if (isBusy) { OnError?.Invoke("Already busy."); return; }
            if (string.IsNullOrEmpty(settings.apiKey)) { OnError?.Invoke("API key not set."); return; }

            isBusy = true;
            LLMCoroutineRunner.Instance.StartCoroutine(StreamingCoroutine(messages));
        }

        private IEnumerator StreamingCoroutine(List<DialogueMessage> messages)
        {
            string accumulatedResponse = "";

            using (var request = BuildRequest(messages, stream: true))
            {
                currentRequest = request;

                // 커스텀 DownloadHandler로 SSE 데이터 수집 + fullResponse 축적
                var handler = new StreamingDownloadHandler(delta =>
                {
                    accumulatedResponse += delta; // ← BUG #1 FIX: fullResponse 축적!
                    OnStreamChunk?.Invoke(delta);
                });
                request.downloadHandler = handler;

                yield return request.SendWebRequest();

                // ▼ BUG #4 FIX: accumulatedResponse = request 종료 시점의 전체 텍스트
                // (StreamingDownloadHandler가 모든 데이터를 이미 처리함)

                if (request.result == UnityWebRequest.Result.Success)
                {
                    OnStreamComplete?.Invoke(accumulatedResponse);
                }
                else
                {
                    string error = ExtractErrorMessage(request);
                    OnError?.Invoke(error);
                }

                currentRequest = null;
                isBusy = false;
            }
        }

        // ======================================================================
        // Non-Streaming Request (Coroutine 기반)
        // ======================================================================

        public void SendChat(List<DialogueMessage> messages, Action<string> onComplete)
        {
            if (string.IsNullOrEmpty(settings.apiKey)) { OnError?.Invoke("API key not set."); return; }

            isBusy = true;
            LLMCoroutineRunner.Instance.StartCoroutine(NonStreamingCoroutine(messages, onComplete));
        }

        private IEnumerator NonStreamingCoroutine(List<DialogueMessage> messages, Action<string> onComplete)
        {
            using (var request = BuildRequest(messages, stream: false))
            {
                currentRequest = request;
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    string content = ParseNonStreamingResponse(request.downloadHandler.text);
                    onComplete?.Invoke(content);
                }
                else
                {
                    OnError?.Invoke(ExtractErrorMessage(request));
                }

                currentRequest = null;
                isBusy = false;
            }
        }

        public void Cancel()
        {
            if (currentRequest != null)
            {
                currentRequest.Abort();
                currentRequest = null;
            }
            isBusy = false;
        }

        // ======================================================================
        // Request Building (Newtonsoft.Json)
        // ======================================================================

        private UnityWebRequest BuildRequest(List<DialogueMessage> messages, bool stream)
        {
            var body = new Dictionary<string, object>
            {
                ["model"] = settings.model,
                ["temperature"] = settings.temperature,
                ["top_p"] = settings.topP,
                ["max_tokens"] = settings.maxTokens,
                ["stream"] = stream,
                ["messages"] = BuildMessagesList(messages)
            };

            if (settings.useStructuredOutput && settings.responseFormat != null)
            {
                body["response_format"] = settings.responseFormat;
            }

            string json = JsonConvert.SerializeObject(body, JsonSettings);
            byte[] raw = Encoding.UTF8.GetBytes(json);

            var req = new UnityWebRequest(settings.apiUrl, "POST");
            req.uploadHandler = new UploadHandlerRaw(raw);
            req.downloadHandler = new DownloadHandlerBuffer(); // 기본 — streaming은 교체됨
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Authorization", $"Bearer {settings.apiKey}");
            req.timeout = settings.timeoutSeconds;
            return req;
        }

        private List<Dictionary<string, object>> BuildMessagesList(List<DialogueMessage> messages)
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var msg in messages)
            {
                var entry = new Dictionary<string, object>
                {
                    ["role"] = msg.role,
                    ["content"] = msg.content
                };
                if (!string.IsNullOrEmpty(msg.speaker) && msg.role != "system")
                {
                    entry["content"] = $"[{msg.speaker}]: {msg.content}";
                }
                list.Add(entry);
            }
            return list;
        }

        // ======================================================================
        // SSE Streaming Download Handler (진짜 SSE)
        // ======================================================================

        private class StreamingDownloadHandler : DownloadHandlerScript
        {
            private readonly Action<string> onDelta;
            private readonly StringBuilder buffer = new StringBuilder();

            public StreamingDownloadHandler(Action<string> onDelta) : base()
            {
                this.onDelta = onDelta;
            }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (data == null || dataLength == 0) return false;

                string chunk = Encoding.UTF8.GetString(data, 0, dataLength);
                buffer.Append(chunk);

                string current = buffer.ToString();
                int nlIdx;

                while ((nlIdx = current.IndexOf('\n')) >= 0)
                {
                    string line = current.Substring(0, nlIdx).Trim();
                    current = current.Substring(nlIdx + 1);

                    if (line.StartsWith("data: "))
                    {
                        string jsonData = line.Substring(6).Trim();
                        if (jsonData == "[DONE]") continue;

                        try
                        {
                            string delta = ParseDelta(jsonData);
                            if (!string.IsNullOrEmpty(delta))
                            {
                                onDelta?.Invoke(delta);
                            }
                        }
                        catch { /* skip malformed chunks */ }
                    }
                }

                buffer.Clear();
                buffer.Append(current);
                return true;
            }
        }

        private static string ParseDelta(string json)
        {
            var obj = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
            if (obj == null || !obj.TryGetValue("choices", out var c)) return null;

            var choices = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(c.ToString());
            if (choices == null || choices.Count == 0) return null;

            if (!choices[0].TryGetValue("delta", out var d)) return null;
            var delta = JsonConvert.DeserializeObject<Dictionary<string, object>>(d.ToString());
            return delta != null && delta.TryGetValue("content", out var content) ? content?.ToString() : null;
        }

        // ======================================================================
        // Response Parsing
        // ======================================================================

        private string ParseNonStreamingResponse(string json)
        {
            try
            {
                var obj = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
                if (obj == null) return "[Parse Error]";
                if (!obj.TryGetValue("choices", out var c)) return "[Parse Error]";

                var choices = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(c.ToString());
                if (choices == null || choices.Count == 0) return "[Parse Error]";

                if (!choices[0].TryGetValue("message", out var m)) return "[Parse Error]";
                var msg = JsonConvert.DeserializeObject<Dictionary<string, object>>(m.ToString());
                return msg != null && msg.TryGetValue("content", out var content)
                    ? content?.ToString() ?? "[Empty]"
                    : "[Parse Error]";
            }
            catch (Exception ex) { return $"[Parse Error: {ex.Message}]"; }
        }

        private string ExtractErrorMessage(UnityWebRequest request)
        {
            try
            {
                var errObj = JsonConvert.DeserializeObject<Dictionary<string, object>>(request.downloadHandler.text);
                if (errObj != null && errObj.TryGetValue("error", out var e))
                {
                    var err = JsonConvert.DeserializeObject<Dictionary<string, object>>(e.ToString());
                    if (err != null && err.TryGetValue("message", out var m))
                        return $"API Error: {m}";
                }
            }
            catch { }
            return $"API Error ({request.responseCode}): {request.error}";
        }
    }
}
