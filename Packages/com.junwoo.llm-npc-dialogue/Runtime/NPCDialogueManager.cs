using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// NPC 대화 시스템의 메인 매니저.
    /// NPC GameObject에 attach하여 사용합니다.
    /// NPCProfile과 LLMClient를 연결하고 대화 흐름을 제어합니다.
    /// 
    /// 사용법:
    /// 1. NPCProfile ScriptableObject 생성 (Create → LLM NPC Dialogue → NPC Profile)
    /// 2. NPC GameObject에 NPCDialogueManager 컴포넌트 추가
    /// 3. Inspector에서 NPC Profile 할당
    /// 4. 런타임에 API 키 설정 (inspector 또는 코드에서)
    /// 5. StartDialogue() 호출하여 대화 시작
    /// </summary>
    public class NPCDialogueManager : MonoBehaviour
    {
        [Header("NPC 설정")]
        [Tooltip("NPC 프로필 (ScriptableObject)")]
        public NPCProfile npcProfile;

        [Header("API 설정")]
        [Tooltip("OpenAI API 키 (inspector에서 설정 가능, 보안에 주의)")]
        public string apiKey;

        [Tooltip("API 엔드포인트 URL (OpenAI 호환)")]
        public string apiEndpoint = "https://api.openai.com/v1/chat/completions";

        [Header("디버그")]
        [SerializeField]
        private bool debugLogging = false;

        // 런타임 컴포넌트
        private LLMClient llmClient;
        private ConversationHistory conversation;

        // 이벤트 (UI 바인딩용)
        /// <summary>NPC가 응답을 생성하기 시작했을 때</summary>
        public event System.Action OnResponseStarted;

        /// <summary>NPC 응답이 스트리밍 중일 때 (부분 텍스트)</summary>
        public event System.Action<string> OnResponseChunk;

        /// <summary>NPC 응답이 완료되었을 때</summary>
        public event System.Action<string> OnResponseComplete;

        /// <summary>에러 발생 시</summary>
        public event System.Action<string> OnError;

        /// <summary>NPC의 현재 대화 기록</summary>
        public ConversationHistory Conversation => conversation;

        /// <summary>LLM 클라이언트 (직접 설정 변경용)</summary>
        public LLMClient Client => llmClient;

        /// <summary>대화 진행 중인지 여부</summary>
        public bool IsBusy => llmClient != null && llmClient.IsBusy;

        /// <summary>NPC 이름 (Profile에서 가져옴)</summary>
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
            }
        }

        private void OnDestroy()
        {
            if (llmClient != null)
            {
                llmClient.OnStreamChunk -= HandleStreamChunk;
                llmClient.OnStreamComplete -= HandleStreamComplete;
                llmClient.OnError -= HandleError;
                llmClient.Cancel();
            }
        }

        // ======================================================================
        // Public Methods
        // ======================================================================

        /// <summary>
        /// NPC와 대화를 시작합니다.
        /// </summary>
        public void StartDialogue()
        {
            if (npcProfile == null)
            {
                Debug.LogError("[NPCDialogueManager] NPC Profile이 설정되지 않았습니다.");
                return;
            }

            InitializeConversation();
            Log($"[{npcProfile.npcName}] 대화 시작");
        }

        /// <summary>
        /// NPC에게 메시지를 보내고 응답을 받습니다 (스트리밍).
        /// </summary>
        /// <param name="message">플레이어의 메시지</param>
        public void SendMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                LogWarning("빈 메시지는 전송할 수 없습니다.");
                return;
            }

            if (llmClient == null)
            {
                InitializeComponents();
            }

            if (!ValidateConfiguration()) return;

            // 사용자 메시지 기록
            conversation.AddUserMessage(message);
            Log($"[{npcProfile.npcName}] 플레이어: {message}");

            // API 요청
            OnResponseStarted?.Invoke();
            var apiMessages = conversation.GetApiMessages();
            llmClient.SendChatStreaming(apiMessages);
        }

        /// <summary>
        /// API 키를 설정합니다 (PlayerPrefs, UI 입력 등).
        /// </summary>
        public void SetApiKey(string key)
        {
            apiKey = key;
            if (llmClient != null)
            {
                llmClient.SetApiKey(key);
            }
        }

        /// <summary>
        /// 대화 기록을 초기화합니다 (NPC는 기억을 잃습니다).
        /// </summary>
        public void ResetConversation()
        {
            if (conversation != null)
            {
                conversation.Clear();
                Log($"[{npcProfile.npcName}] 대화 기록 초기화됨");
            }
        }

        /// <summary>
        /// 현재 진행 중인 요청을 취소합니다.
        /// </summary>
        public void CancelResponse()
        {
            if (llmClient != null)
            {
                llmClient.Cancel();
                Log($"[{npcProfile.npcName}] 응답 취소됨");
            }
        }

        /// <summary>
        /// 새로운 NPC 프로필을 런타임에 적용합니다.
        /// </summary>
        public void SetProfile(NPCProfile profile)
        {
            if (profile == null) return;

            npcProfile = profile;
            InitializeConversation();
            Log($"[{profile.npcName}] 프로필 적용됨");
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
                model = npcProfile != null ? npcProfile.model : "gpt-4o-mini",
                temperature = npcProfile != null ? npcProfile.temperature : 0.7f,
                topP = npcProfile != null ? npcProfile.topP : 0.9f,
                maxTokens = npcProfile != null ? npcProfile.maxTokens : 300
            };

            llmClient = new LLMClient(settings);
            llmClient.OnStreamChunk += HandleStreamChunk;
            llmClient.OnStreamComplete += HandleStreamComplete;
            llmClient.OnError += HandleError;
        }

        private void InitializeConversation()
        {
            if (npcProfile == null) return;

            int maxPairs = npcProfile.maxConversationPairs;

            if (conversation == null)
            {
                conversation = new ConversationHistory(maxPairs);
            }
            else
            {
                // NPC가 기억하지 않는 옵션이면 초기화
                if (!npcProfile.rememberAcrossConversations)
                {
                    conversation.Clear();
                }
                conversation.SetMaxPairs(maxPairs);
            }

            // System prompt 설정
            if (!string.IsNullOrEmpty(npcProfile.systemPrompt))
            {
                string systemMessage = BuildSystemMessage();
                conversation.SetSystemMessage(systemMessage);
            }

            // API 설정 업데이트
            if (llmClient != null)
            {
                var settings = llmClient.GetSettings();
                settings.model = npcProfile.model;
                settings.temperature = npcProfile.temperature;
                settings.topP = npcProfile.topP;
                settings.maxTokens = npcProfile.maxTokens;
                settings.apiUrl = apiEndpoint;
                settings.apiKey = apiKey;
            }

            Log($"[{npcProfile.npcName}] 대화 초기화 완료 (System Prompt: {npcProfile.systemPrompt?.Length ?? 0}자)");
        }

        private string BuildSystemMessage()
        {
            if (npcProfile == null) return "";

            // 기본 system prompt + NPC 정보 강화
            return npcProfile.systemPrompt
                .Replace("{npc_name}", npcProfile.npcName)
                .Replace("{npc_description}", npcProfile.description);
        }

        private bool ValidateConfiguration()
        {
            if (npcProfile == null)
            {
                HandleError("NPC Profile이 설정되지 않았습니다.");
                return false;
            }

            if (string.IsNullOrEmpty(apiKey))
            {
                HandleError("API 키가 설정되지 않았습니다.\nInspector에서 apiKey를 설정하거나 SetApiKey()를 호출하세요.");
                return false;
            }

            return true;
        }

        private void HandleStreamChunk(string chunk)
        {
            OnResponseChunk?.Invoke(chunk);

            // Conversation 기록 업데이트 (스트리밍)
            if (conversation != null)
            {
                string currentFull = conversation.GetLastAssistantMessage() ?? "";
                conversation.UpdateLastAssistantMessage(currentFull + chunk);
            }
        }

        private void HandleStreamComplete(string fullResponse)
        {
            Log($"[{npcProfile?.npcName ?? "NPC"}] 응답 완료 ({fullResponse.Length}자)");

            // 최종 응답 저장
            if (npcProfile != null)
            {
                npcProfile.lastResponse = fullResponse;
            }

            OnResponseComplete?.Invoke(fullResponse);
        }

        private void HandleError(string error)
        {
            Debug.LogError($"[NPCDialogueManager] {error}");
            OnError?.Invoke(error);
        }

        private void Log(string message)
        {
            if (debugLogging)
                Debug.Log(message);
        }

        private void LogWarning(string message)
        {
            if (debugLogging)
                Debug.LogWarning(message);
        }
    }
}
