using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// NPC 음성 컨트롤러.
    /// OpenAI TTS API를 사용하여 NPC 대화를 음성으로 출력합니다.
    /// 
    /// 사용법:
    /// 1. NPC GameObject에 NPCVoiceController 추가
    /// 2. AudioSource 할당
    /// 3. NPCDialogueManager.voiceController에 연결
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class NPCVoiceController : MonoBehaviour
    {
        [Header("API 설정")]
        [Tooltip("OpenAI API 키 (NPCDialogueManager와 공유)")]
        public string apiKey;

        [Header("TTS 기본값")]
        [Tooltip("TTS 모델")]
        public string ttsModel = "tts-1";

        [Tooltip("음색 (alloy, echo, fable, onyx, nova, shimmer)")]
        public string voice = "alloy";

        [Tooltip("재생 속도")]
        [Range(0.25f, 4.0f)]
        public float speed = 1.0f;

        [Header("오디오")]
        public AudioSource audioSource;

        [Header("디버그")]
        public bool debugLogging = false;

        // 대기열
        private System.Collections.Generic.Queue<string> speakQueue =
            new System.Collections.Generic.Queue<string>();
        private bool isSpeaking = false;
        // ▼ ISSUE #8 FIX: 마지막 재생된 AudioClip 참조 (재생 완료 후 Destroy)
        private AudioClip _lastPlayedClip;

        // ======================================================================
        // Unity Messages
        // ======================================================================

        private void Awake()
        {
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
        }

        private void Update()
        {
            // ▼ ISSUE #11 FIX: null AudioSource 체크
            if (isSpeaking && audioSource != null && !audioSource.isPlaying)
            {
                isSpeaking = false;
                // 재생이 끝난 clip 언로드 (ISSUE #8)
                if (_lastPlayedClip != null)
                {
                    Destroy(_lastPlayedClip);
                    _lastPlayedClip = null;
                }
                PlayNextInQueue();
            }
        }

        // ======================================================================
        // Public API
        // ======================================================================

        /// <summary>
        /// 텍스트를 음성으로 재생합니다 (대기열에 추가).
        /// </summary>
        public void Speak(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            speakQueue.Enqueue(text);
            if (!isSpeaking)
            {
                PlayNextInQueue();
            }
        }

        /// <summary>
        /// 현재 재생 중인 음성을 중단하고 대기열을 비웁니다.
        /// </summary>
        public void StopSpeaking()
        {
            speakQueue.Clear();
            isSpeaking = false;
            if (audioSource != null)
                audioSource.Stop();
        }

        /// <summary>
        /// 음성 프로필을 설정합니다.
        /// </summary>
        public void SetVoiceProfile(string voiceName, float speedValue)
        {
            if (!string.IsNullOrEmpty(voiceName))
                voice = voiceName;
            speed = Mathf.Clamp(speedValue, 0.25f, 4.0f);
        }

        /// <summary>
        /// API 키를 설정합니다.
        /// </summary>
        public void SetApiKey(string key)
        {
            apiKey = key;
        }

        /// <summary>
        /// 현재 음성 재생 중인지 여부.
        /// </summary>
        public bool IsSpeaking => isSpeaking || speakQueue.Count > 0;

        // ======================================================================
        // Private
        // ======================================================================

        private void PlayNextInQueue()
        {
            if (speakQueue.Count == 0) return;
            if (string.IsNullOrEmpty(apiKey))
            {
                Debug.LogWarning("[NPCVoiceController] API Key not set. Skipping TTS.");
                speakQueue.Clear();
                return;
            }

            string text = speakQueue.Dequeue();
            StartCoroutine(RequestTTS(text));
        }

        private System.Collections.IEnumerator RequestTTS(string text)
        {
            isSpeaking = true;

            // 텍스트가 너무 길면 분할
            if (text.Length > 200)
            {
                // 문장 단위로 분할하여 재귀적으로 대기열에 추가
                int splitIdx = text.LastIndexOfAny(
                    new[] { '.', '!', '?', '\n' },
                    Mathf.Min(text.Length - 1, 150));

                if (splitIdx > 0 && splitIdx < text.Length - 1)
                {
                    string part1 = text.Substring(0, splitIdx + 1);
                    string part2 = text.Substring(splitIdx + 1).Trim();

                    // part2를 대기열 앞에 추가
                    var tempQueue = new System.Collections.Generic.Queue<string>();
                    tempQueue.Enqueue(part2);
                    while (speakQueue.Count > 0)
                        tempQueue.Enqueue(speakQueue.Dequeue());
                    speakQueue = tempQueue;

                    text = part1;
                }
            }

            string url = "https://api.openai.com/v1/audio/speech";

            var requestBody = new System.Collections.Generic.Dictionary<string, object>
            {
                ["model"] = ttsModel,
                ["input"] = text,
                ["voice"] = voice,
                ["response_format"] = "mp3",
                ["speed"] = speed
            };

            string jsonBody = Newtonsoft.Json.JsonConvert.SerializeObject(requestBody);
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);

            using (var request = new UnityEngine.Networking.UnityWebRequest(url, "POST"))
            {
                request.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new UnityEngine.Networking.DownloadHandlerAudioClip(url,
                    UnityEngine.AudioType.MPEG);
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", $"Bearer {apiKey}");
                request.timeout = 30;

                yield return request.SendWebRequest();

                if (request.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    var clip = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(request);
                    if (clip != null && audioSource != null)
                    {
                        // ▼ ISSUE #8 FIX: 이전 clip 정리 후 새 clip 참조 저장
                        if (_lastPlayedClip != null)
                        {
                            Destroy(_lastPlayedClip);
                            _lastPlayedClip = null;
                        }
                        _lastPlayedClip = clip;
                        audioSource.PlayOneShot(clip);
                        Log($"TTS: {text.Length} chars → {clip.length:F1}s audio");
                    }
                }
                else
                {
                    Debug.LogWarning($"[NPCVoiceController] TTS Error: {request.error}");
                    isSpeaking = false;
                    PlayNextInQueue(); // 다음으로 넘어감
                }
            }
        }

        private void Log(string msg)
        {
            if (debugLogging) Debug.Log($"[NPCVoiceController] {msg}");
        }
    }
}
