using UnityEngine;
using System.Collections.Generic;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// 개별 NPC 에이전트.
    /// GroupChatDirector에 등록되어 다중 NPC 대화에 참여합니다.
    /// </summary>
    [System.Serializable]
    public class NPCAgent
    {
        [Tooltip("NPC GameObject (NPCDialogueManager가 있어야 함)")]
        public NPCDialogueManager manager;

        [Tooltip("NPC 프로필 (manager의 profile과 동일해야 함)")]
        public NPCProfile profile;

        [Tooltip("NPC 고유 ID (대화에서 식별용)")]
        public string agentId;

        /// <summary>
        /// 이 NPC가 현재 발언 중인지 여부.
        /// </summary>
        public bool IsSpeaking { get; set; }

        /// <summary>
        /// 이 NPC의 마지막 발언 시간.
        /// </summary>
        public float LastSpeakTime { get; set; }

        /// <summary>
        /// 이 NPC의 대화 참여 횟수.
        /// </summary>
        public int SpeakCount { get; set; }

        /// <summary>
        /// 이 NPC의 최근 참여율 (0~1).
        /// </summary>
        public float ParticipationRate { get; set; }

        public NPCAgent(NPCDialogueManager mgr)
        {
            manager = mgr;
            profile = mgr?.npcProfile;
            agentId = profile?.npcName ?? $"npc_{Guid()}" ;
            SpeakCount = 0;
            LastSpeakTime = 0f;
        }

        private static string Guid()
        {
            return System.Guid.NewGuid().ToString("N").Substring(0, 6);
        }
    }

    /// <summary>
    /// 다중 NPC 채팅방 디렉터.
    /// 여러 NPC가 함께 대화하는 그룹 채팅을 관리합니다.
    /// 
    /// 사용법:
    /// 1. 빈 GameObject에 GroupChatDirector 추가
    /// 2. NPCAgent 목록에 NPC 등록
    /// 3. playerManager에 플레이어 NPC 연결
    /// 4. SendPlayerMessage()로 대화 시작
    /// </summary>
    public class GroupChatDirector : MonoBehaviour
    {
        [Header("NPC 목록")]
        [Tooltip("대화에 참여할 NPC 에이전트 목록")]
        public List<NPCAgent> npcAgents = new List<NPCAgent>();

        [Header("플레이어")]
        [Tooltip("플레이어의 NPCDialogueManager (API 키 공유)")]
        public NPCDialogueManager playerManager;

        [Header("API 설정 (공유)")]
        public string apiKey;
        public string apiEndpoint = "https://api.openai.com/v1/chat/completions";

        [Header("그룹 채팅 설정")]
        [Tooltip("턴 관리 방식")]
        public TurnMode turnMode = TurnMode.LLMDecided;
        [Tooltip("최대 참여 NPC 수 (0 = 무제한)")]
        public int maxActiveNPCs = 0;
        [Tooltip("NPC 간 최소 대답 간격 (초)")]
        public float minNPCDelay = 1.5f;

        [Header("디버그")]
        public bool debugLogging = false;

        public enum TurnMode
        {
            LLMDecided,      // LLM이 next_speaker 제안
            RoundRobin,      // 순서대로
            PlayerDriven     // 플레이어가 발언할 NPC 선택
        }

        // 런타임
        private LLMClient sharedLLMClient;
        private ConversationHistory sharedHistory;
        private int currentTurnIndex = 0;
        private float lastSpeakTime = 0f;
        private bool isProcessing = false;

        // 이벤트
        /// <summary>NPC가 발언할 때</summary>
        public event System.Action<NPCAgent, LLMNPCResponse> OnNPCSpeaks;
        /// <summary>그룹 대화 업데이트 시</summary>
        public event System.Action<string> OnGroupDialogueUpdate;

        // ======================================================================
        // Unity Messages
        // ======================================================================

        private void Start()
        {
            InitializeSharedComponents();
        }

        private void OnDestroy()
        {
            sharedLLMClient?.Cancel();
        }

        // ======================================================================
        // Public API
        // ======================================================================

        /// <summary>
        /// 플레이어 메시지를 그룹 채팅에 전송합니다.
        /// </summary>
        public void SendPlayerMessage(string message)
        {
            if (isProcessing) return;
            if (string.IsNullOrEmpty(message)) return;
            if (npcAgents.Count == 0)
            {
                Debug.LogWarning("[GroupChatDirector] No NPCs registered.");
                return;
            }

            isProcessing = true;

            // Shared history에 플레이어 메시지 추가
            if (sharedHistory != null)
            {
                sharedHistory.AddUserMessage(message, "player");
            }

            // 공유 LLM으로 그룹 응답 생성
            RequestGroupResponse();
        }

        /// <summary>
        /// 특정 NPC에게 직접 메시지를 보냅니다 (PlayerDriven 모드).
        /// </summary>
        public void SendPlayerMessageToNPC(string message, string targetNPCName)
        {
            if (isProcessing) return;

            var target = npcAgents.Find(a => a.profile != null && a.profile.npcName == targetNPCName);
            if (target == null)
            {
                Debug.LogWarning($"[GroupChatDirector] NPC '{targetNPCName}' not found.");
                return;
            }

            isProcessing = true;

            // 개인 NPC와 직접 대화 (기존 NPCDialogueManager 사용)
            if (target.manager != null)
            {
                target.manager.SendMessage(message);
                target.manager.OnResponseComplete += HandleDirectNPCResponse;
            }
        }

        /// <summary>
        /// NPC를 등록합니다.
        /// </summary>
        public void RegisterNPC(NPCDialogueManager npcManager)
        {
            if (npcManager == null) return;

            // 중복 체크
            if (npcAgents.Exists(a => a.manager == npcManager)) return;

            var agent = new NPCAgent(npcManager);
            npcAgents.Add(agent);

            // API 키 동기화
            if (!string.IsNullOrEmpty(apiKey))
            {
                npcManager.SetApiKey(apiKey);
            }
            npcManager.apiEndpoint = apiEndpoint;

            Log($"NPC registered: {agent.agentId}");
        }

        /// <summary>
        /// NPC를 등록 해제합니다.
        /// </summary>
        public void UnregisterNPC(NPCDialogueManager npcManager)
        {
            npcAgents.RemoveAll(a => a.manager == npcManager);
        }

        /// <summary>
        /// NPC 목록을 반환합니다.
        /// </summary>
        public IReadOnlyList<NPCAgent> GetAgents() => npcAgents.AsReadOnly();

        // ======================================================================
        // Private
        // ======================================================================

        private void InitializeSharedComponents()
        {
            // 공유 ConversationHistory 생성
            sharedHistory = new ConversationHistory(20);

            // 공유 LLMClient 생성
            var settings = new LLMClient.RequestSettings
            {
                apiUrl = apiEndpoint,
                apiKey = apiKey,
                model = "gpt-4o-mini",
                temperature = 0.8f,
                maxTokens = 500,
                useStructuredOutput = true
            };

            sharedLLMClient = new LLMClient(settings);
            sharedLLMClient.OnStreamChunk += HandleGroupStreamChunk;
            sharedLLMClient.OnStreamComplete += HandleGroupStreamComplete;
            sharedLLMClient.OnError += HandleGroupError;

            // System prompt 구축
            BuildGroupSystemPrompt();
        }

        private void BuildGroupSystemPrompt()
        {
            if (sharedHistory == null) return;

            string prompt = "You are the narrator of a group conversation in a game world. " +
                "The following characters are present:\n\n";

            foreach (var agent in npcAgents)
            {
                if (agent.profile != null)
                {
                    prompt += $"- {agent.profile.npcName}: {agent.profile.description}\n";
                }
            }

            prompt += "\nThe player is also present.\n\n";
            prompt += ResponseParser.BuildStructuredOutputPrompt();
            prompt += "\n\nIMPORTANT: Only one character speaks at a time. " +
                "The 'speaker' field MUST be one of the character names listed above. " +
                "Set 'target' to 'player' when addressing the player, or use another character's name for NPC-to-NPC dialogue.";

            sharedHistory.SetSystemMessage(prompt);
        }

        private void RequestGroupResponse()
        {
            if (sharedLLMClient == null || sharedHistory == null) return;

            // 타임스탬프 지침 추가
            var messages = sharedHistory.GetApiMessages();
            sharedLLMClient.SendChatStreaming(messages);
        }

        private void HandleGroupStreamChunk(string chunk)
        {
            // 실시간 청크 처리 (선택적으로 UI 업데이트)
        }

        private void HandleGroupStreamComplete(string fullResponse)
        {
            // 구조화 응답 파싱
            var response = ResponseParser.Parse(fullResponse, npcAgents.Count > 0 ? npcAgents[0].agentId : "npc");

            // 해당 NPC 찾기
            NPCAgent speakingAgent = null;
            if (!string.IsNullOrEmpty(response.speaker))
            {
                speakingAgent = npcAgents.Find(a =>
                    a.profile != null &&
                    a.profile.npcName.Equals(response.speaker, System.StringComparison.OrdinalIgnoreCase));
            }

            if (speakingAgent == null && npcAgents.Count > 0)
            {
                // 기본: 첫 번째 NPC
                speakingAgent = npcAgents[Random.Range(0, npcAgents.Count)];
            }

            if (speakingAgent != null && speakingAgent.manager != null)
            {
                // NPC별 ConversationHistory에 추가
                if (speakingAgent.manager.Conversation != null)
                {
                    speakingAgent.manager.Conversation.AddStructuredResponse(response);
                }

                // Shared history에도 추가
                if (sharedHistory != null)
                {
                    sharedHistory.AddStructuredResponse(response);
                }

                // NPC 통계 업데이트
                speakingAgent.SpeakCount++;
                speakingAgent.LastSpeakTime = Time.time;
                speakingAgent.IsSpeaking = true;

                // 감정/애니메이션/음성 적용
                if (speakingAgent.manager.emotionController != null)
                {
                    speakingAgent.manager.emotionController.ApplyEmotionAndGesture(
                        response.GetEmotionType(), response.GetGestureType());
                }

                if (speakingAgent.manager.voiceController != null &&
                    speakingAgent.manager.npcProfile != null &&
                    speakingAgent.manager.npcProfile.enableTTS)
                {
                    speakingAgent.manager.voiceController.Speak(response.dialogue);
                }

                // 밀리초 딜레이 후 발언 완료 처리
                StartCoroutine(DelayedSpeakComplete(speakingAgent, response));
            }
            else
            {
                isProcessing = false;
            }

            OnGroupDialogueUpdate?.Invoke(fullResponse);
        }

        private System.Collections.IEnumerator DelayedSpeakComplete(NPCAgent agent, LLMNPCResponse response)
        {
            // TTS 재생 시간 추정 (1초당 ~15글자)
            float ttsDuration = response.dialogue.Length / 15f;
            yield return new WaitForSeconds(Mathf.Max(ttsDuration, minNPCDelay));

            agent.IsSpeaking = false;
            lastSpeakTime = Time.time;
            isProcessing = false;

            OnNPCSpeaks?.Invoke(agent, response);
        }

        private void HandleDirectNPCResponse(string response)
        {
            // PlayerDriven 모드에서 개별 NPC 응답 처리
            isProcessing = false;

            if (playerManager != null && playerManager.Conversation != null)
            {
                playerManager.Conversation.AddAssistantMessage(response);
            }
        }

        private void HandleGroupError(string error)
        {
            Debug.LogError($"[GroupChatDirector] {error}");
            isProcessing = false;
        }

        private void Log(string msg)
        {
            if (debugLogging) Debug.Log($"[GroupChatDirector] {msg}");
        }

        // ======================================================================
        // Gizmos
        // ======================================================================

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, 0.5f);
        }
    }
}
