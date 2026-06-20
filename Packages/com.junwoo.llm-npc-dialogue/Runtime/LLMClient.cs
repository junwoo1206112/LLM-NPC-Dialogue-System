using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// OpenAI 호환 API 클라이언트.
    /// 스트리밍(SSE)과 비스트리밍 방식을 모두 지원합니다.
    /// </summary>
    public class LLMClient
    {
        /// <summary>API 요청 설정</summary>
        [Serializable]
        public class RequestSettings
        {
            [Tooltip("API 엔드포인트 URL")]
            public string apiUrl = "https://api.openai.com/v1/chat/completions";

            [Tooltip("API 키 (런타임에 설정)")]
            public string apiKey;

            [Tooltip("모델 이름")]
            public string model = "gpt-4o-mini";

            [Range(0f, 2f)]
            public float temperature = 0.7f;

            [Range(0f, 1f)]
            public float topP = 0.9f;

            public int maxTokens = 300;
            public int timeoutSeconds = 30;
        }

        private RequestSettings settings;
        private CancellationTokenSource cts;

        /// <summary>스트리밍 응답 수신 시 호출되는 콜백 (partial text)</summary>
        public event Action<string> OnStreamChunk;

        /// <summary>스트리밍 완료 시 호출되는 콜백 (full text)</summary>
        public event Action<string> OnStreamComplete;

        /// <summary>에러 발생 시 호출되는 콜백</summary>
        public event Action<string> OnError;

        /// <summary>요청이 진행 중인지 여부</summary>
        public bool IsBusy => cts != null && !cts.IsCancellationRequested;

        public LLMClient(RequestSettings settings = null)
        {
            this.settings = settings ?? new RequestSettings();
        }

        /// <summary>
        /// API 설정을 업데이트합니다.
        /// </summary>
        public void Configure(RequestSettings settings)
        {
            this.settings = settings;
        }

        /// <summary>
        /// 현재 API 설정을 반환합니다.
        /// </summary>
        public RequestSettings GetSettings() => settings;

        /// <summary>
        /// API 키를 설정합니다 (PlayerPrefs 또는 런타임 입력).
        /// </summary>
        public void SetApiKey(string apiKey)
        {
            settings.apiKey = apiKey;
        }

        /// <summary>
        /// 스트리밍 방식으로 채팅 완료를 요청합니다.
        /// </summary>
        public void SendChatStreaming(List<DialogueMessage> messages)
        {
            if (IsBusy)
            {
                OnError?.Invoke("이미 요청이 진행 중입니다.");
                return;
            }

            if (string.IsNullOrEmpty(settings.apiKey))
            {
                OnError?.Invoke("API 키가 설정되지 않았습니다.");
                return;
            }

            cts = new CancellationTokenSource();
            UnityMainThreadDispatcher.RunOnMainThread(() =>
                StartStreamingRequest(messages));
        }

        /// <summary>
        /// 비스트리밍 방식으로 채팅 완료를 요청합니다.
        /// </summary>
        public void SendChat(List<DialogueMessage> messages, Action<string> onComplete)
        {
            if (string.IsNullOrEmpty(settings.apiKey))
            {
                OnError?.Invoke("API 키가 설정되지 않았습니다.");
                return;
            }

            UnityMainThreadDispatcher.RunOnMainThread(() =>
                StartNonStreamingRequest(messages, onComplete));
        }

        /// <summary>
        /// 진행 중인 요청을 취소합니다.
        /// </summary>
        public void Cancel()
        {
            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
                cts = null;
            }
        }

        // ---- Streaming Request ----

        private async void StartStreamingRequest(List<DialogueMessage> messages)
        {
            try
            {
                string jsonBody = BuildRequestBody(messages, stream: true);
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

                using (UnityWebRequest request = new UnityWebRequest(settings.apiUrl, "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Authorization", $"Bearer {settings.apiKey}");
                    request.timeout = settings.timeoutSeconds;

                    var operation = request.SendWebRequest();
                    string fullResponse = "";
                    string buffer = "";

                    while (!operation.isDone)
                    {
                        if (cts != null && cts.IsCancellationRequested)
                        {
                            request.Abort();
                            return;
                        }

                        // 스트리밍 데이터 수집 (DownloadHandler의 텍스트 변화 감지)
                        string currentText = request.downloadHandler.text;
                        if (currentText.Length > buffer.Length)
                        {
                            string newData = currentText.Substring(buffer.Length);
                            buffer = currentText;
                            ProcessStreamData(newData, ref fullResponse);
                        }

                        await System.Threading.Tasks.Task.Yield();
                    }

                    // 마지막 남은 데이터 처리
                    string finalText = request.downloadHandler.text;
                    if (finalText.Length > buffer.Length)
                    {
                        string newData = finalText.Substring(buffer.Length);
                        ProcessStreamData(newData, ref fullResponse);
                    }

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        OnStreamComplete?.Invoke(fullResponse);
                    }
                    else
                    {
                        string error = $"API Error: {request.responseCode} - {request.error}";
                        if (!string.IsNullOrEmpty(request.downloadHandler.text))
                            error += $"\n{request.downloadHandler.text}";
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
                if (cts != null)
                {
                    cts.Dispose();
                    cts = null;
                }
            }
        }

        // ---- Non-Streaming Request ----

        private async void StartNonStreamingRequest(List<DialogueMessage> messages, Action<string> onComplete)
        {
            try
            {
                string jsonBody = BuildRequestBody(messages, stream: false);
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

                using (UnityWebRequest request = new UnityWebRequest(settings.apiUrl, "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Authorization", $"Bearer {settings.apiKey}");
                    request.timeout = settings.timeoutSeconds;

                    await request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        string responseText = request.downloadHandler.text;
                        string content = ParseNonStreamingResponse(responseText);
                        onComplete?.Invoke(content);
                    }
                    else
                    {
                        string error = $"API Error: {request.responseCode} - {request.error}";
                        if (!string.IsNullOrEmpty(request.downloadHandler.text))
                            error += $"\n{request.downloadHandler.text}";
                        OnError?.Invoke(error);
                    }
                }
            }
            catch (Exception ex)
            {
                OnError?.Invoke($"Exception: {ex.Message}");
            }
        }

        // ---- Helpers ----

        private string BuildRequestBody(List<DialogueMessage> messages, bool stream)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"model\": \"{settings.model}\",\n");
            sb.Append($"  \"temperature\": {settings.temperature.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)},\n");
            sb.Append($"  \"top_p\": {settings.topP.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)},\n");
            sb.Append($"  \"max_tokens\": {settings.maxTokens},\n");
            sb.Append($"  \"stream\": {stream.ToString().ToLower()},\n");
            sb.Append("  \"messages\": [\n");

            for (int i = 0; i < messages.Count; i++)
            {
                var msg = messages[i];
                sb.Append("    {\n");
                sb.Append($"      \"role\": \"{EscapeJson(msg.role)}\",\n");
                sb.Append($"      \"content\": \"{EscapeJson(msg.content)}\"\n");
                sb.Append("    }");
                if (i < messages.Count - 1) sb.Append(",");
                sb.Append("\n");
            }

            sb.Append("  ]\n}");
            return sb.ToString();
        }

        private void ProcessStreamData(string data, ref string fullResponse)
        {
            // SSE 형식: "data: {...}\n\n"
            string[] lines = data.Split('\n');
            foreach (string line in lines)
            {
                if (line.StartsWith("data: "))
                {
                    string jsonData = line.Substring(6).Trim();

                    // [DONE] 신호
                    if (jsonData == "[DONE]") continue;

                    try
                    {
                        // 간단한 JSON 파싱 (Newtonsoft 없이)
                        string content = ExtractStreamContent(jsonData);
                        if (!string.IsNullOrEmpty(content))
                        {
                            fullResponse += content;
                            OnStreamChunk?.Invoke(content);
                        }
                    }
                    catch
                    {
                        // 파싱 에러 무시 (마지막 청크 등)
                    }
                }
            }
        }

        private string ExtractStreamContent(string json)
        {
            // "choices":[{"delta":{"content":"Hello"}}] 패턴 추출
            int choicesIdx = json.IndexOf("\"choices\"");
            if (choicesIdx < 0) return null;

            int deltaIdx = json.IndexOf("\"delta\"", choicesIdx);
            if (deltaIdx < 0) return null;

            int contentIdx = json.IndexOf("\"content\"", deltaIdx);
            if (contentIdx < 0) return null;

            int colonIdx = json.IndexOf(':', contentIdx + 9);
            if (colonIdx < 0) return null;

            int startQuote = json.IndexOf('"', colonIdx + 1);
            if (startQuote < 0) return null;

            int endQuote = startQuote + 1;
            while (endQuote < json.Length)
            {
                if (json[endQuote] == '"' && (endQuote == 0 || json[endQuote - 1] != '\\'))
                    break;
                endQuote++;
            }

            if (endQuote >= json.Length) return null;

            string content = json.Substring(startQuote + 1, endQuote - startQuote - 1);
            // 이스케이프 문자 처리
            content = content.Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\\"", "\"").Replace("\\\\", "\\");
            return content;
        }

        private string ParseNonStreamingResponse(string json)
        {
            // "choices":[{"message":{"content":"Hello"}}] 패턴 추출
            try
            {
                int choicesIdx = json.IndexOf("\"choices\"");
                if (choicesIdx < 0) return "[Parse Error]";

                int messageIdx = json.IndexOf("\"message\"", choicesIdx);
                if (messageIdx < 0) return "[Parse Error]";

                int contentIdx = json.IndexOf("\"content\"", messageIdx);
                if (contentIdx < 0) return "[Parse Error]";

                int colonIdx = json.IndexOf(':', contentIdx + 9);
                int startQuote = json.IndexOf('"', colonIdx + 1);
                int endQuote = startQuote + 1;

                while (endQuote < json.Length)
                {
                    if (json[endQuote] == '"' && (endQuote == 0 || json[endQuote - 1] != '\\'))
                        break;
                    endQuote++;
                }

                if (endQuote >= json.Length) return "[Parse Error]";

                string content = json.Substring(startQuote + 1, endQuote - startQuote - 1);
                return content.Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\\"", "\"").Replace("\\\\", "\\");
            }
            catch
            {
                return "[Parse Error]";
            }
        }

        private string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\")
                    .Replace("\"", "\\\"")
                    .Replace("\n", "\\n")
                    .Replace("\r", "\\r")
                    .Replace("\t", "\\t");
        }
    }
}
