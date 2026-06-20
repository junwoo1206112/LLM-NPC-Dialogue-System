using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// OpenAI 호환 API 클라이언트.
    /// v2: Newtonsoft.Json 사용, SSE 스트리밍 개선, 구조화 출력 지원.
    /// </summary>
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

            /// <summary>
            /// Structured Output을 위한 response_format 설정 (JSON Schema).
            /// </summary>
            [NonSerialized]
            public Dictionary<string, object> responseFormat;
        }

        private RequestSettings settings;
        private CancellationTokenSource cts;
        private UnityWebRequest currentRequest;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            ContractResolver = new CamelCaseContractResolver()
        };

        private class CamelCaseContractResolver : DefaultContractResolver
        {
            protected override string ResolvePropertyName(string propertyName)
            {
                return char.ToLowerInvariant(propertyName[0]) + propertyName.Substring(1);
            }
        }

        // Events
        /// <summary>스트리밍 응답 수신 시 (변경된 부분만)</summary>
        public event Action<string> OnStreamChunk;
        /// <summary>스트리밍 완료 시 (전체 텍스트)</summary>
        public event Action<string> OnStreamComplete;
        /// <summary>에러 발생 시</summary>
        public event Action<string> OnError;

        public bool IsBusy => cts != null && !cts.IsCancellationRequested;

        public LLMClient(RequestSettings settings = null)
        {
            this.settings = settings ?? new RequestSettings();
        }

        public void Configure(RequestSettings s) => settings = s;
        public RequestSettings GetSettings() => settings;
        public void SetApiKey(string k) => settings.apiKey = k;

        // ======================================================================
        // Streaming Request (Coroutine 기반 — MonoBehaviour에서 호출)
        // ======================================================================

        /// <summary>
        /// 스트리밍 요청을 시작합니다.
        /// 이 메서드는 메인 스레드에서 호출되어야 합니다.
        /// </summary>
        public void SendChatStreaming(List<DialogueMessage> messages)
        {
            if (IsBusy)
            {
                OnError?.Invoke("Already busy with a previous request.");
                return;
            }
            if (string.IsNullOrEmpty(settings.apiKey))
            {
                OnError?.Invoke("API key is not set.");
                return;
            }

            cts = new CancellationTokenSource();
            StartStreamingCoroutine(messages);
        }

        private async void StartStreamingCoroutine(List<DialogueMessage> messages)
        {
            try
            {
                string jsonBody = BuildRequestBody(messages, stream: true);
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

                using (var request = new UnityWebRequest(settings.apiUrl, "POST"))
                {
                    currentRequest = request;
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new StreamingDownloadHandler(OnSseData);
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Authorization", $"Bearer {settings.apiKey}");
                    request.timeout = settings.timeoutSeconds;

                    var operation = request.SendWebRequest();
                    string fullResponse = "";

                    while (!operation.isDone)
                    {
                        if (cts != null && cts.IsCancellationRequested)
                        {
                            request.Abort();
                            return;
                        }
                        await System.Threading.Tasks.Task.Yield();
                    }

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        OnStreamComplete?.Invoke(fullResponse);
                    }
                    else
                    {
                        string error = $"API Error ({request.responseCode}): {request.error}";
                        try
                        {
                            var errObj = JsonConvert.DeserializeObject<Dictionary<string, object>>(request.downloadHandler.text);
                            if (errObj != null && errObj.ContainsKey("error"))
                            {
                                var err = JsonConvert.DeserializeObject<Dictionary<string, object>>(errObj["error"].ToString());
                                if (err != null && err.ContainsKey("message"))
                                    error = $"API Error: {err["message"]}";
                            }
                        }
                        catch { }
                        OnError?.Invoke(error);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!(cts?.IsCancellationRequested ?? false))
                    OnError?.Invoke($"Exception: {ex.Message}");
            }
            finally
            {
                currentRequest = null;
                if (cts != null) { cts.Dispose(); cts = null; }
            }
        }

        // ======================================================================
        // Non-Streaming Request
        // ======================================================================

        public void SendChat(List<DialogueMessage> messages, Action<string> onComplete)
        {
            if (string.IsNullOrEmpty(settings.apiKey))
            {
                OnError?.Invoke("API key is not set.");
                return;
            }

            StartNonStreamingCoroutine(messages, onComplete);
        }

        private async void StartNonStreamingCoroutine(List<DialogueMessage> messages, Action<string> onComplete)
        {
            try
            {
                string jsonBody = BuildRequestBody(messages, stream: false);
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

                using (var request = new UnityWebRequest(settings.apiUrl, "POST"))
                {
                    currentRequest = request;
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Authorization", $"Bearer {settings.apiKey}");
                    request.timeout = settings.timeoutSeconds;

                    await request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        string content = ParseNonStreamingResponse(request.downloadHandler.text);
                        onComplete?.Invoke(content);
                    }
                    else
                    {
                        OnError?.Invoke($"API Error ({request.responseCode}): {request.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                OnError?.Invoke($"Exception: {ex.Message}");
            }
            finally
            {
                currentRequest = null;
            }
        }

        public void Cancel()
        {
            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
                cts = null;
            }
            if (currentRequest != null)
            {
                currentRequest.Abort();
                currentRequest = null;
            }
        }

        // ======================================================================
        // JSON Building (Newtonsoft.Json)
        // ======================================================================

        private string BuildRequestBody(List<DialogueMessage> messages, bool stream)
        {
            var body = new Dictionary<string, object>
            {
                ["model"] = settings.model,
                ["temperature"] = settings.temperature,
                ["max_tokens"] = settings.maxTokens,
                ["stream"] = stream,
                ["messages"] = BuildMessagesList(messages)
            };

            // Structured Output 설정
            if (settings.useStructuredOutput && settings.responseFormat != null)
            {
                body["response_format"] = settings.responseFormat;
            }

            return JsonConvert.SerializeObject(body, JsonSettings);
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
                // 다중 NPC: 화자 정보를 content 앞에 추가
                if (!string.IsNullOrEmpty(msg.speaker) && msg.role != "system")
                {
                    entry["content"] = $"[{msg.speaker}]: {msg.content}";
                }
                list.Add(entry);
            }
            return list;
        }

        // ======================================================================
        // SSE Streaming Download Handler
        // ======================================================================

        private class StreamingDownloadHandler : DownloadHandlerScript
        {
            private readonly Action<string> onData;
            private readonly StringBuilder buffer = new StringBuilder();

            public StreamingDownloadHandler(Action<string> onData) : base()
            {
                this.onData = onData;
            }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (data == null || dataLength == 0) return false;

                string chunk = Encoding.UTF8.GetString(data, 0, dataLength);
                buffer.Append(chunk);

                // SSE 데이터 라인 단위로 처리
                string current = buffer.ToString();
                int newlineIdx;

                while ((newlineIdx = current.IndexOf('\n')) >= 0)
                {
                    string line = current.Substring(0, newlineIdx).Trim();
                    current = current.Substring(newlineIdx + 1);

                    if (line.StartsWith("data: "))
                    {
                        string jsonData = line.Substring(6).Trim();
                        if (jsonData == "[DONE]") continue;

                        try
                        {
                            var delta = ParseStreamDelta(jsonData);
                            if (!string.IsNullOrEmpty(delta))
                            {
                                onData?.Invoke(delta);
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

        // ======================================================================
        // SSE Event Handler
        // ======================================================================

        private string fullStreamBuffer = "";

        private void OnSseData(string delta)
        {
            fullStreamBuffer += delta;
            OnStreamChunk?.Invoke(delta);
        }

        private static string ParseStreamDelta(string json)
        {
            // Newtonsoft.Json으로 파싱
            try
            {
                var obj = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
                if (obj == null) return null;

                if (obj.TryGetValue("choices", out var choicesObj))
                {
                    var choices = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(choicesObj.ToString());
                    if (choices != null && choices.Count > 0)
                    {
                        var choice = choices[0];
                        if (choice.TryGetValue("delta", out var deltaObj))
                        {
                            var delta = JsonConvert.DeserializeObject<Dictionary<string, object>>(deltaObj.ToString());
                            if (delta != null && delta.TryGetValue("content", out var content))
                            {
                                return content?.ToString();
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        // ======================================================================
        // Non-Streaming Response Parser
        // ======================================================================

        private string ParseNonStreamingResponse(string json)
        {
            try
            {
                var obj = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
                if (obj == null) return "[Parse Error]";

                if (obj.TryGetValue("choices", out var choicesObj))
                {
                    var choices = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(choicesObj.ToString());
                    if (choices != null && choices.Count > 0)
                    {
                        var choice = choices[0];
                        if (choice.TryGetValue("message", out var msgObj))
                        {
                            var msg = JsonConvert.DeserializeObject<Dictionary<string, object>>(msgObj.ToString());
                            if (msg != null && msg.TryGetValue("content", out var content))
                            {
                                return content?.ToString() ?? "[Empty Response]";
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                return $"[Parse Error: {ex.Message}]";
            }
            return "[Parse Error]";
        }
    }
}
