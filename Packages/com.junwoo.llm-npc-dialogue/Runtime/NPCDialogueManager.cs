using UnityEngine;
using System;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// NPC 대화 시스템의 메인 매니저.
    /// v2: 감정/애니메이션/음성 통합, 구조화 출력, 상태 머신.
    /// 
    /// 사용법:
    /// 1. NPCProfile 생성 (Create → LLM NPC Dialogue → NPC Profile)
    /// 2. NPC GameObject에 NPCDialogueManager 추가
    /// 3. Inspector에서 NPC Profile, API Key 설정
    /// 4. SendMessage() 호출하여 대화
    /// </summary>
    public class NPCDialogueManager : MonoBehaviour
    {
        public enum DialogueState
        {
            Idle,
            WaitingForResponse,
            StreamingResponse,
            Error
        }

        [Header("NPC 설정")]
        public NPCProfile npcProfile;

        [Header("API 설정")]
        public string apiKey;
        public string apiEndpoint = "https://api.openai.com/v1/chat/completions";

        [Header("컴포넌트 참조 (선택)")]
        [Tooltip("NPC 음성 컨트롤러 (연결 시 TTS 자동 재생)")]
        public NPCVoiceController voiceController;

        [Tooltip("NPC 감정 컨트롤러 (연결 시 표정/애니메이션 자동)")]
        public NPCEmotionController emotionController;

        [Tooltip("누적 감정·관계·기억 상태. 연결하면 다음 대화의 LLM 문맥에 반영됩니다.")]
        public NPCEmotionalState emotionalState;

        [Header("디버그")]
        [SerializeField] private bool debugLogging = false;

        // 런타임
        private LLMClient llmClient;
        private ConversationHistory conversation;
        private DialogueState state = DialogueState.Idle;

        // 이벤트
        public event Action OnResponseStarted;
        public event Action<string> OnResponseChunk;
        public event Action<LLMNPCResponse> OnStructuredResponse;
        public event Action<string> OnResponseComplete;
        public event Action<string> OnError;

        // Properties
        public ConversationHistory Conversation => conversation;
        public LLMClient Client => llmClient;
        public bool IsBusy => state == DialogueState.WaitingForResponse || state == DialogueState.StreamingResponse;
        public DialogueState State => state;
        public string NpcName => npcProfile ? npcProfile.npcName : "NPC";

        // ======================================================================
        // Unity Messages
        // ======================================================================

        private void Awake()
        {
            InitializeComponents();
        }

        private void Start()
        {
            if (npcProfile != null)
            {
                InitializeConversation();
                SyncComponentStates();
            }
        }

        private void OnDestroy()
        {
            if (llmClient != null)
            {
                llmClient.OnStreamChunk -= HandleStreamChunk;
                llmClient.OnStreamComplete -= HandleStreamComplete;
                llmClient.OnError -= HandleClientError;
                llmClient.Cancel();
            }
        }

        // ======================================================================
        // Public API
        // ======================================================================

        /// <summary>
        /// NPC에게 메시지를 보내고 응답을 받습니다.
        /// </summary>
        public void SendMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                LogWarning("Empty message.");
                return;
            }

            if (IsBusy)
            {
                LogWarning("Already waiting for response.");
                return;
            }

            if (llmClient == null) InitializeComponents();
            if (!ValidateConfig()) return;

            state = DialogueState.WaitingForResponse;
            RefreshSystemMessage();
            conversation.AddUserMessage(message, "player");
            Log($"[{NpcName}] Player: {message}");

            // ▼ BUG #2 FIX: 빈 assistant 메시지를 미리 추가하여 스트리밍 청크가 유실되지 않도록 함
            conversation.AddAssistantMessage("", NpcName, "neutral", "none");

            ConfigureStructuredOutputIfNeeded();
            OnResponseStarted?.Invoke();

            var apiMessages = conversation.GetApiMessages();
            llmClient.SendChatStreaming(apiMessages);
        }

        /// <summary>
        /// NPC가 직접 대화를 시작합니다 (인사 등).
        /// </summary>
        public void InitiateDialogue(string openingLine = null)
        {
            if (!ValidateConfig()) return;

            state = DialogueState.WaitingForResponse;
            StartDialogue();

            if (!string.IsNullOrEmpty(openingLine))
            {
                conversation.AddAssistantMessage(openingLine, NpcName);
                OnResponseComplete?.Invoke(openingLine);
                state = DialogueState.Idle;
            }
            else
            {
                // NPC가 먼저 말하게 system prompt에 지시
                // ▼ BUG #2 FIX: 빈 assistant 메시지 플레이스홀더
                conversation.AddAssistantMessage("", NpcName, "neutral", "none");
                var apiMessages = conversation.GetApiMessages();
                ConfigureStructuredOutputIfNeeded();
                OnResponseStarted?.Invoke();
                llmClient.SendChatStreaming(apiMessages);
            }
        }

        /// <summary>
        /// 대화를 시작합니다.
        /// </summary>
        public void StartDialogue()
        {
            if (npcProfile == null) return;
            InitializeConversation();
            SyncComponentStates();
            Log($"[{NpcName}] Dialogue started.");
        }

        /// <summary>
        /// API 키를 설정합니다.
        /// </summary>
        public void SetApiKey(string key)
        {
            apiKey = key;
            llmClient?.SetApiKey(key);
        }

        /// <summary>
        /// NPC 프로필을 변경합니다 (런타임).
        /// </summary>
        public void SetProfile(NPCProfile profile)
        {
            if (profile == null) return;
            npcProfile = profile;
            InitializeConversation();
            SyncComponentStates();
            Log($"[{profile.npcName}] Profile applied.");
        }

        /// <summary>
        /// 대화 기록을 리셋합니다.
        /// </summary>
        public void ResetConversation()
        {
            conversation?.Clear();
            state = DialogueState.Idle;
            Log($"[{NpcName}] Conversation reset.");
        }

        /// <summary>
        /// 현재 응답을 취소합니다.
        /// </summary>
        public void CancelResponse()
        {
            llmClient?.Cancel();
            state = DialogueState.Idle;
            Log($"[{NpcName}] Response cancelled.");
        }

        /// <summary>
        /// 음성 컨트롤러를 런타임에 연결합니다.
        /// </summary>
        public void SetVoiceController(NPCVoiceController vc)
        {
            voiceController = vc;
        }

        /// <summary>
        /// 감정 컨트롤러를 런타임에 연결합니다.
        /// </summary>
        public void SetEmotionController(NPCEmotionController ec)
        {
            emotionController = ec;
        }

        /// <summary>게임 이벤트가 NPC의 장기 감정과 기억에 미치는 영향을 기록합니다.</summary>
        public void RecordInteraction(NPCEmotionalState.InteractionType type, string summary = null, float strength = 1f)
        {
            if (emotionalState == null) emotionalState = GetComponent<NPCEmotionalState>();
            emotionalState?.RecordInteraction(type, summary, strength);
            RefreshSystemMessage();
        }

        // ======================================================================
        // Private
        // ======================================================================

        private void InitializeComponents()
        {
            if (llmClient != null) return;

            var settings = new LLMClient.RequestSettings
            {
                apiUrl = apiEndpoint,
                apiKey = apiKey,
                model = npcProfile?.model ?? "gpt-4o-mini",
                temperature = npcProfile?.temperature ?? 0.7f,
                topP = npcProfile?.topP ?? 0.9f,
                maxTokens = npcProfile?.maxTokens ?? 300
            };

            llmClient = new LLMClient(settings);
            llmClient.OnStreamChunk += HandleStreamChunk;
            llmClient.OnStreamComplete += HandleStreamComplete;
            llmClient.OnError += HandleClientError;
        }

        private void InitializeConversation()
        {
            if (npcProfile == null) return;

            if (conversation == null)
            {
                conversation = new ConversationHistory(npcProfile.maxConversationPairs);
            }
            else
            {
                if (!npcProfile.rememberAcrossConversations)
                    conversation.Clear();
                conversation.SetMaxPairs(npcProfile.maxConversationPairs);
            }

            // System prompt 설정
            string systemMessage = BuildSystemMessage();
            if (!string.IsNullOrEmpty(systemMessage))
            {
                conversation.SetSystemMessage(systemMessage);
            }

            // LLM 설정 동기화
            if (llmClient != null)
            {
                var s = llmClient.GetSettings();
                s.model = npcProfile.model;
                s.temperature = npcProfile.temperature;
                s.topP = npcProfile.topP;
                s.maxTokens = npcProfile.maxTokens;
                s.apiUrl = apiEndpoint;
                s.apiKey = apiKey;
                s.useStructuredOutput = npcProfile.useStructuredOutput;
            }

            Log($"[{npcProfile.npcName}] Initialized (~{conversation.EstimatedTokenCount} tokens)");
        }

        private void SyncComponentStates()
        {
            if (npcProfile == null) return;

            // VoiceController 동기화
            if (voiceController != null)
            {
                voiceController.SetVoiceProfile(npcProfile.ttsVoice, npcProfile.ttsSpeed);
            }

            // EmotionController 동기화
            if (emotionController != null)
            {
                emotionController.SetDefaultEmotion(npcProfile.defaultEmotion);
            }
        }

        private string BuildSystemMessage()
        {
            if (npcProfile == null) return "";

            string prompt = npcProfile.systemPrompt
                .Replace("{npc_name}", npcProfile.npcName)
                .Replace("{npc_description}", npcProfile.description);

            // 구조화 출력 사용 시 형식 지침 추가
            if (npcProfile.useStructuredOutput)
            {
                prompt += "\n\n" + ResponseParser.BuildStructuredOutputPrompt();
            }

            if (emotionalState != null)
            {
                prompt += "\n\n" + emotionalState.BuildPromptContext();
            }

            return prompt;
        }

        private void RefreshSystemMessage()
        {
            if (conversation != null) conversation.SetSystemMessage(BuildSystemMessage());
        }

        private void ConfigureStructuredOutputIfNeeded()
        {
            if (llmClient == null || npcProfile == null) return;

            var settings = llmClient.GetSettings();
            settings.useStructuredOutput = npcProfile.useStructuredOutput;

            if (npcProfile.useStructuredOutput && settings.responseFormat == null)
            {
                settings.responseFormat = new Dictionary<string, object>
                {
                    ["type"] = "json_schema",
                    ["json_schema"] = new Dictionary<string, object>
                    {
                        ["name"] = "npc_response",
                        ["strict"] = true,
                        ["schema"] = new Dictionary<string, object>
                        {
                            ["type"] = "object",
                            ["properties"] = new Dictionary<string, object>
                            {
                                ["speaker"] = new Dictionary<string, object> { ["type"] = "string" },
                                ["target"] = new Dictionary<string, object>
                                {
                                    ["type"] = "string",
                                    ["enum"] = new[] { "player", "all" }
                                },
                                ["dialogue"] = new Dictionary<string, object> { ["type"] = "string" },
                                ["emotion"] = new Dictionary<string, object>
                                {
                                    ["type"] = "string",
                                    ["enum"] = new[] { "neutral", "happy", "sad", "angry", "surprised", "confused", "excited", "thoughtful", "afraid", "suspicious" }
                                },
                                ["animation"] = new Dictionary<string, object>
                                {
                                    ["type"] = "string",
                                    ["enum"] = new[] { "none", "wave", "point", "nod", "shake_head", "cross_arms", "bow", "laugh", "think" }
                                },
                                ["next_speaker"] = new Dictionary<string, object> { ["type"] = "string" },
                                ["internal_thought"] = new Dictionary<string, object> { ["type"] = "string" }
                            },
                            ["required"] = new[] { "speaker", "target", "dialogue", "emotion", "animation" }
                        }
                    }
                };
            }
        }

        private bool ValidateConfig()
        {
            if (npcProfile == null)
            {
                HandleError("NPC Profile is not set.");
                return false;
            }
            if (string.IsNullOrEmpty(apiKey))
            {
                HandleError("API Key is not set. Set apiKey in inspector or call SetApiKey().");
                return false;
            }
            return true;
        }

        // ======================================================================
        // Event Handlers
        // ======================================================================

        private void HandleStreamChunk(string chunk)
        {
            state = DialogueState.StreamingResponse;
            OnResponseChunk?.Invoke(chunk);

            // Conversation 기록 업데이트
            if (conversation != null)
            {
                string current = conversation.GetLastAssistantMessage() ?? "";
                conversation.UpdateLastAssistantMessage(current + chunk);
            }
        }

        private void HandleStreamComplete(string fullResponse)
        {
            Log($"[{NpcName}] Response complete ({fullResponse.Length} chars)");

            // 구조화 응답 파싱
            var parsed = ResponseParser.Parse(fullResponse, NpcName);

            if (npcProfile != null)
            {
                npcProfile.lastResponse = parsed.dialogue;
                npcProfile.currentEmotion = parsed.GetEmotionType();
            }

            // 대화 기록에 구조화 응답 저장
            if (conversation != null)
            {
                conversation.UpdateLastAssistantMessage(parsed.dialogue, parsed.emotion, parsed.animation);
            }

            // 감정 표현
            if (emotionController != null && npcProfile != null && npcProfile.enableEmotionExpression)
            {
                emotionController.SetEmotion(parsed.GetEmotionType(), 1f, parsed.dialogue.Length * 0.05f);
            }

            // 제스처 애니메이션
            if (emotionController != null && npcProfile != null && npcProfile.enableGestures)
            {
                emotionController.PlayGesture(parsed.GetGestureType());
            }

            // TTS 음성 재생
            if (voiceController != null && npcProfile != null && npcProfile.enableTTS)
            {
                voiceController.Speak(parsed.dialogue);
            }

            state = DialogueState.Idle;
            OnStructuredResponse?.Invoke(parsed);
            OnResponseComplete?.Invoke(parsed.dialogue);
        }

        private void HandleClientError(string error)
        {
            state = DialogueState.Error;
            Log($"[{NpcName}] Error: {error}");
            OnError?.Invoke(error);
        }

        private void HandleError(string error)
        {
            Debug.LogError($"[NPCDialogueManager] {error}");
            OnError?.Invoke(error);
        }

        private void Log(string msg)
        {
            if (debugLogging) Debug.Log(msg);
        }

        private void LogWarning(string msg)
        {
            if (debugLogging) Debug.LogWarning(msg);
        }
    }
}
