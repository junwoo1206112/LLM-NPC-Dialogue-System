using UnityEngine;
using System.Collections.Generic;

namespace Junwoo.LLMNPCDialogue
{
    [System.Serializable]
    public class NPCAgent
    {
        public NPCDialogueManager manager;
        public NPCProfile profile;
        public string agentId;

        public bool IsSpeaking { get; set; }
        public float LastSpeakTime { get; set; }
        public int SpeakCount { get; set; }
        public float ParticipationRate { get; set; }

        public NPCAgent(NPCDialogueManager mgr)
        {
            manager = mgr;
            profile = mgr?.npcProfile;
            agentId = profile?.npcName ?? "npc";
            SpeakCount = 0;
            LastSpeakTime = 0f;
        }
    }

    /// <summary>
    /// 다중 NPC 채팅방 디렉터.
    /// v2.1: RoundRobin 모드 완전 구현, 이벤트 누수 수정.
    /// </summary>
    public class GroupChatDirector : MonoBehaviour
    {
        [Header("NPC 목록")]
        public List<NPCAgent> npcAgents = new List<NPCAgent>();

        [Header("플레이어")]
        public NPCDialogueManager playerManager;

        [Header("API 설정 (공유)")]
        public string apiKey;
        public string apiEndpoint = "https://api.openai.com/v1/chat/completions";

        [Header("그룹 채팅 설정")]
        public TurnMode turnMode = TurnMode.LLMDecided;
        public int maxActiveNPCs = 0;
        public float minNPCDelay = 1.5f;

        [Header("디버그")]
        public bool debugLogging = false;

        public enum TurnMode
        {
            LLMDecided,
            RoundRobin,
            PlayerDriven
        }

        // 런타임
        private LLMClient sharedLLMClient;
        private ConversationHistory sharedHistory;
        private int currentTurnIndex = 0;
        private float lastSpeakTime = 0f;
        private bool isProcessing = false;

        // 이벤트
        public event System.Action<NPCAgent, LLMNPCResponse> OnNPCSpeaks;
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
        /// 모든 TurnMode에서 동작합니다.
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
            sharedHistory?.AddUserMessage(message, "player");

            switch (turnMode)
            {
                case TurnMode.LLMDecided:
                    RequestGroupResponse();
                    break;
                case TurnMode.RoundRobin:
                    // ▼ BUG #7 FIX: RoundRobin 모드 구현
                    HandleRoundRobinTurn(message);
                    break;
                case TurnMode.PlayerDriven:
                    // PlayerDriven: SendPlayerMessageToNPC()를 직접 호출해야 함
                    isProcessing = false;
                    Debug.Log("[GroupChatDirector] PlayerDriven mode: use SendPlayerMessageToNPC()");
                    break;
            }
        }

        /// <summary>
        /// 특정 NPC에게 직접 메시지를 보냅니다 (PlayerDriven 모드).
        /// </summary>
        public void SendPlayerMessageToNPC(string message, string targetNPCName)
        {
            if (isProcessing) return;

            var target = npcAgents.Find(a => a.profile != null &&
                a.profile.npcName.Equals(targetNPCName, System.StringComparison.OrdinalIgnoreCase));

            if (target?.manager == null)
            {
                Debug.LogWarning($"[GroupChatDirector] NPC '{targetNPCName}' not found.");
                return;
            }

            isProcessing = true;
            sharedHistory?.AddUserMessage(message, "player");

            // ▼ BUG #3 FIX: 로컬 핸들러로 이벤트 구독 후 즉시 해제
            System.Action<string> handler = null;
            handler = (response) =>
            {
                target.manager.OnResponseComplete -= handler; // 반드시 해제!
                HandleDirectNPCResponse(response);
            };

            target.manager.OnResponseComplete += handler;
            target.manager.SendMessage(message);
        }

        public void RegisterNPC(NPCDialogueManager npcManager)
        {
            if (npcManager == null) return;
            if (npcAgents.Exists(a => a.manager == npcManager)) return;

            var agent = new NPCAgent(npcManager);
            npcAgents.Add(agent);

            if (!string.IsNullOrEmpty(apiKey)) npcManager.SetApiKey(apiKey);
            npcManager.apiEndpoint = apiEndpoint;

            Log($"NPC registered: {agent.agentId}");
        }

        public void UnregisterNPC(NPCDialogueManager npcManager)
        {
            npcAgents.RemoveAll(a => a.manager == npcManager);
        }

        public IReadOnlyList<NPCAgent> GetAgents() => npcAgents.AsReadOnly();

        // ======================================================================
        // Private — Shared
        // ======================================================================

        private void InitializeSharedComponents()
        {
            sharedHistory = new ConversationHistory(20);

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
            sharedLLMClient.OnStreamChunk += (chunk) => { };
            sharedLLMClient.OnStreamComplete += HandleGroupStreamComplete;
            sharedLLMClient.OnError += HandleGroupError;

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
                    prompt += $"- {agent.profile.npcName}: {agent.profile.description}\n";
            }

            prompt += "\nThe player is also present.\n\n";
            prompt += ResponseParser.BuildStructuredOutputPrompt();
            prompt += "\n\nIMPORTANT: Only one character speaks at a time. " +
                "The 'speaker' field MUST be one of the character names listed above. " +
                "Set 'target' to 'player' when addressing the player.";

            sharedHistory.SetSystemMessage(prompt);
        }

        // ======================================================================
        // Private — LLMDecided Mode
        // ======================================================================

        private void RequestGroupResponse()
        {
            if (sharedLLMClient == null || sharedHistory == null) return;
            var messages = sharedHistory.GetApiMessages();
            // ▼ BUG #2 FIX: 빈 assistant 메시지 플레이스홀더
            sharedHistory.AddAssistantMessage("", "system", "neutral", "none", "all");
            sharedLLMClient.SendChatStreaming(messages);
        }

        private void HandleGroupStreamComplete(string fullResponse)
        {
            var response = ResponseParser.Parse(fullResponse,
                npcAgents.Count > 0 ? npcAgents[0].profile?.npcName ?? "npc" : "npc"); // ▼ BUG #5 FIX

            NPCAgent speakingAgent = null;
            if (!string.IsNullOrEmpty(response.speaker))
            {
                speakingAgent = npcAgents.Find(a =>
                    a.profile != null &&
                    a.profile.npcName.Equals(response.speaker, System.StringComparison.OrdinalIgnoreCase));
            }

            if (speakingAgent == null && npcAgents.Count > 0)
                speakingAgent = npcAgents[Random.Range(0, npcAgents.Count)];

            if (speakingAgent?.manager != null)
            {
                speakingAgent.manager.Conversation?.AddStructuredResponse(response);
                sharedHistory?.AddStructuredResponse(response);

                speakingAgent.SpeakCount++;
                speakingAgent.LastSpeakTime = Time.time;
                speakingAgent.IsSpeaking = true;

                if (speakingAgent.manager.emotionController != null)
                    speakingAgent.manager.emotionController.ApplyEmotionAndGesture(
                        response.GetEmotionType(), response.GetGestureType());

                if (speakingAgent.manager.voiceController != null &&
                    speakingAgent.manager.npcProfile != null &&
                    speakingAgent.manager.npcProfile.enableTTS)
                {
                    speakingAgent.manager.voiceController.Speak(response.dialogue);
                }

                StartCoroutine(DelayedSpeakComplete(speakingAgent, response));
            }
            else
            {
                isProcessing = false;
            }

            OnGroupDialogueUpdate?.Invoke(fullResponse);
        }

        // ======================================================================
        // Private — RoundRobin Mode (▼ BUG #7 FIX)
        // ======================================================================

        private void HandleRoundRobinTurn(string playerMessage)
        {
            if (npcAgents.Count == 0) { isProcessing = false; return; }

            // 순차적으로 NPC 선택
            var agent = npcAgents[currentTurnIndex % npcAgents.Count];
            currentTurnIndex++;

            if (agent.manager == null) { isProcessing = false; return; }

            // NPC별 히스토리에 플레이어 메시지 추가
            agent.manager.Conversation?.AddUserMessage(playerMessage, "player");

            // ▼ BUG #3 FIX: 로컬 핸들러
            System.Action<string> handler = null;
            handler = (response) =>
            {
                agent.manager.OnResponseComplete -= handler;
                OnRoundRobinResponse(agent, response);
            };

            agent.manager.OnResponseComplete += handler;
            agent.manager.SendMessage(playerMessage);
        }

        private void OnRoundRobinResponse(NPCAgent agent, string response)
        {
            // 응답을 shared history에도 반영
            var parsed = ResponseParser.Parse(response, agent.agentId);
            sharedHistory?.AddStructuredResponse(parsed);

            agent.SpeakCount++;
            agent.LastSpeakTime = Time.time;

            StartCoroutine(DelayedSpeakComplete(agent, parsed));
        }

        // ======================================================================
        // Private — Shared
        // ======================================================================

        private System.Collections.IEnumerator DelayedSpeakComplete(NPCAgent agent, LLMNPCResponse response)
        {
            float ttsDuration = response.dialogue.Length / 15f;
            yield return new WaitForSeconds(Mathf.Max(ttsDuration, minNPCDelay));

            agent.IsSpeaking = false;
            lastSpeakTime = Time.time;
            isProcessing = false;

            OnNPCSpeaks?.Invoke(agent, response);
        }

        private void HandleDirectNPCResponse(string response)
        {
            isProcessing = false;
            playerManager?.Conversation?.AddAssistantMessage(response);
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

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, 0.5f);
        }
    }
}
