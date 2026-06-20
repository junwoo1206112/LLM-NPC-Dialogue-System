using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

namespace Junwoo.LLMNPCDialogue.Samples
{
    /// <summary>
    /// 기본 NPC 대화 UI 샘플 (v2).
    /// UGUI + TextMeshPro 기반 채팅 UI.
    /// 구조화 응답, 감정 표시, TTS, 다중 NPC 지원.
    /// </summary>
    public class SampleDialogueUI : MonoBehaviour
    {
        [Header("NPC 연결")]
        [Tooltip("대화할 NPC 매니저 (단일 NPC 모드)")]
        public NPCDialogueManager npcManager;

        [Tooltip("그룹 채팅 디렉터 (다중 NPC 모드)")]
        public GroupChatDirector groupDirector;

        [Header("UI 요소")]
        public TMP_Text npcNameText;
        public RectTransform dialogueContent;
        public GameObject playerMessagePrefab;
        public GameObject npcMessagePrefab;
        public GameObject systemMessagePrefab;
        public GameObject typingIndicator;
        public TMP_InputField inputField;
        public Button sendButton;

        [Header("감정 표시")]
        [Tooltip("NPC 프로필 설정에서 감정 아이콘 표시")]
        public bool showEmotionIcons = true;
        public TMP_Text emotionDisplayText;

        [Header("설정")]
        public bool autoScroll = true;
        public int maxMessages = 50;

        [Header("API 키 입력")]
        public TMP_InputField apiKeyInput;
        public Button setApiKeyButton;

        // 런타임
        private Queue<GameObject> messagePool = new Queue<GameObject>();
        private ScrollRect scrollRect;
        private bool isGroupMode = false;

        // 감정 아이콘 매핑
        private static readonly Dictionary<EmotionType, string> EmotionIcons = new Dictionary<EmotionType, string>
        {
            { EmotionType.Neutral, "🗿" },
            { EmotionType.Happy, "😊" },
            { EmotionType.Sad, "😢" },
            { EmotionType.Angry, "😠" },
            { EmotionType.Surprised, "😲" },
            { EmotionType.Afraid, "😨" },
            { EmotionType.Confused, "😕" },
            { EmotionType.Thoughtful, "🤔" },
            { EmotionType.Suspicious, "😒" },
            { EmotionType.Excited, "🤩" },
            { EmotionType.Bored, "😐" },
            { EmotionType.Flirty, "😏" },
            { EmotionType.Sarcastic, "🙄" },
            { EmotionType.Disgusted, "🤢" }
        };

        // ======================================================================
        // Unity Messages
        // ======================================================================

        private void Start()
        {
            InitializeUI();
            InitializeNPC();

            if (apiKeyInput != null && setApiKeyButton != null)
            {
                setApiKeyButton.onClick.AddListener(OnSetApiKeyClicked);
            }
        }

        private void OnDestroy()
        {
            if (npcManager != null)
            {
                npcManager.OnResponseStarted -= OnResponseStarted;
                npcManager.OnResponseChunk -= OnResponseChunk;
                npcManager.OnStructuredResponse -= OnStructuredResponse;
                npcManager.OnResponseComplete -= OnResponseComplete;
                npcManager.OnError -= OnError;
            }
            if (groupDirector != null)
            {
                groupDirector.OnNPCSpeaks -= OnGroupNPCSpeaks;
                groupDirector.OnGroupDialogueUpdate -= OnGroupDialogueUpdate;
            }
        }

        // ======================================================================
        // Initialization
        // ======================================================================

        private void InitializeUI()
        {
            if (dialogueContent != null)
                scrollRect = dialogueContent.GetComponentInParent<ScrollRect>();

            if (sendButton != null)
                sendButton.onClick.AddListener(OnSendClicked);

            if (inputField != null)
            {
                inputField.onSubmit.AddListener((text) => OnSendClicked());
            }

            if (typingIndicator != null)
                typingIndicator.SetActive(false);

            SetInputEnabled(false);
        }

        private void InitializeNPC()
        {
            isGroupMode = groupDirector != null && groupDirector.npcAgents.Count > 0;

            if (isGroupMode)
            {
                // Group mode
                groupDirector.OnNPCSpeaks += OnGroupNPCSpeaks;
                groupDirector.OnGroupDialogueUpdate += OnGroupDialogueUpdate;

                if (npcNameText != null)
                    npcNameText.text = "Group Chat";

                AddSystemMessage("🎭 그룹 채팅에 오신 것을 환영합니다!");

                // NPC 목록 표시
                string npcList = "참여 NPC: ";
                foreach (var agent in groupDirector.GetAgents())
                {
                    if (agent.profile != null)
                        npcList += $"[{agent.profile.npcName}] ";
                }
                AddSystemMessage(npcList);

                bool hasKey = groupDirector.npcAgents.Count > 0 &&
                    !string.IsNullOrEmpty(groupDirector.npcAgents[0].manager?.apiKey);
                SetInputEnabled(hasKey);
            }
            else if (npcManager != null)
            {
                // Single NPC mode
                npcManager.OnResponseStarted += OnResponseStarted;
                npcManager.OnResponseChunk += OnResponseChunk;
                npcManager.OnStructuredResponse += OnStructuredResponse;
                npcManager.OnResponseComplete += OnResponseComplete;
                npcManager.OnError += OnError;

                if (npcNameText != null)
                    npcNameText.text = npcManager.NpcName;

                AddSystemMessage($"{npcManager.NpcName}과(와) 대화를 시작합니다.");

                bool hasKey = !string.IsNullOrEmpty(npcManager.apiKey);
                SetInputEnabled(hasKey);

                if (!hasKey && apiKeyInput != null)
                    apiKeyInput.Select();
            }
        }

        // ======================================================================
        // Event Handlers
        // ======================================================================

        private void OnSendClicked()
        {
            if (inputField == null) return;
            string message = inputField.text.Trim();
            if (string.IsNullOrEmpty(message)) return;

            if (isGroupMode)
            {
                if (groupDirector == null) return;
                AddPlayerMessage(message);
                inputField.text = "";
                inputField.ActivateInputField();

                SetInputEnabled(false);
                groupDirector.SendPlayerMessage(message);

                // 타이핑 인디케이터 표시
                if (typingIndicator != null)
                    typingIndicator.SetActive(true);
            }
            else if (npcManager != null && !npcManager.IsBusy)
            {
                AddPlayerMessage(message);
                inputField.text = "";
                inputField.ActivateInputField();
                npcManager.SendMessage(message);
            }
        }

        private void OnResponseStarted()
        {
            if (typingIndicator != null)
                typingIndicator.SetActive(true);
            SetInputEnabled(false);
        }

        private void OnResponseChunk(string chunk)
        {
            UpdateLastNPCMessage();
        }

        private void OnStructuredResponse(LLMNPCResponse response)
        {
            if (response == null) return;

            // 감정 표시
            if (showEmotionIcons && emotionDisplayText != null)
            {
                string icon = EmotionIcons.TryGetValue(response.GetEmotionType(), out var e) ? e : "🗿";
                emotionDisplayText.text = $"{icon} {response.emotion}";
            }
        }

        private void OnResponseComplete(string fullResponse)
        {
            if (typingIndicator != null)
                typingIndicator.SetActive(false);

            AddNPCMessage(fullResponse, npcManager?.NpcName ?? "NPC", npcManager?.npcProfile?.nameColor ?? Color.white);
            SetInputEnabled(true);

            if (inputField != null)
                inputField.ActivateInputField();
        }

        private void OnError(string error)
        {
            if (typingIndicator != null)
                typingIndicator.SetActive(false);

            AddSystemMessage($"⚠️ {error}");
            SetInputEnabled(true);
        }

        // Group chat handlers
        private void OnGroupNPCSpeaks(NPCAgent agent, LLMNPCResponse response)
        {
            if (typingIndicator != null)
                typingIndicator.SetActive(false);

            Color nameColor = agent.profile?.nameColor ?? Color.white;
            string emotionStr = showEmotionIcons && response != null
                ? $" {EmotionIcons.GetValueOrDefault(response.GetEmotionType(), "")}"
                : "";

            AddNPCMessage(response?.dialogue ?? "...", agent.profile?.npcName ?? "NPC", nameColor, emotionStr);
            SetInputEnabled(true);
        }

        private void OnGroupDialogueUpdate(string raw)
        {
            // Optional: raw log display
        }

        private void OnSetApiKeyClicked()
        {
            if (apiKeyInput == null) return;
            string key = apiKeyInput.text.Trim();
            if (string.IsNullOrEmpty(key)) return;

            if (isGroupMode && groupDirector != null)
            {
                groupDirector.apiKey = key;
                foreach (var agent in groupDirector.GetAgents())
                {
                    agent.manager?.SetApiKey(key);
                }
                AddSystemMessage("✅ API 키가 설정되었습니다 (그룹 채팅)");
            }
            else if (npcManager != null)
            {
                npcManager.SetApiKey(key);
                AddSystemMessage("✅ API 키가 설정되었습니다");
            }

            SetInputEnabled(true);
            apiKeyInput.text = "";

            if (apiKeyInput.gameObject.activeSelf)
            {
                apiKeyInput.gameObject.SetActive(false);
                if (setApiKeyButton != null)
                    setApiKeyButton.gameObject.SetActive(false);
            }
        }

        // ======================================================================
        // UI Helpers
        // ======================================================================

        private void AddPlayerMessage(string text)
        {
            if (playerMessagePrefab == null || dialogueContent == null) return;

            var msgObj = CreateMessage(playerMessagePrefab);
            var textComp = msgObj.GetComponentInChildren<TMP_Text>();
            if (textComp != null) textComp.text = text;

            TrimMessages();
            ScrollToBottom();
        }

        private void AddNPCMessage(string text, string speakerName, Color nameColor, string emotionIcon = "")
        {
            if (npcMessagePrefab == null || dialogueContent == null) return;

            var msgObj = CreateMessage(npcMessagePrefab);

            // 이름 설정
            var nameTexts = msgObj.GetComponentsInChildren<TMP_Text>();
            foreach (var t in nameTexts)
            {
                if (t.gameObject.name.Contains("Name") || t.gameObject.name.Contains("name"))
                {
                    t.text = $"{emotionIcon} {speakerName}";
                    t.color = nameColor;
                }
            }

            // 내용 설정
            var contentText = msgObj.GetComponentInChildren<TMP_Text>();
            if (contentText != null)
            {
                contentText.text = text;
            }

            TrimMessages();
            ScrollToBottom();
        }

        private void UpdateLastNPCMessage()
        {
            if (dialogueContent == null || npcManager == null) return;

            string currentText = npcManager.Conversation?.GetLastAssistantMessage();
            if (string.IsNullOrEmpty(currentText)) return;

            for (int i = dialogueContent.childCount - 1; i >= 0; i--)
            {
                var child = dialogueContent.GetChild(i);
                if (child == null) continue;

                // ▼ ISSUE #10 FIX: playerMessagePrefab 인스턴스는 이름으로 식별
                bool isPlayerMessage = child.name.StartsWith("PlayerMsg") ||
                    child.name.Contains("Player");

                var textComp = child.GetComponentInChildren<TMP_Text>();
                if (textComp != null && !isPlayerMessage)
                {
                    textComp.text = currentText + "▌";
                    return;
                }
            }
        }

        private void AddSystemMessage(string text)
        {
            GameObject prefab = systemMessagePrefab != null ? systemMessagePrefab : npcMessagePrefab;
            if (prefab == null || dialogueContent == null) return;

            var msgObj = CreateMessage(prefab);
            var textComp = msgObj.GetComponentInChildren<TMP_Text>();
            if (textComp != null)
            {
                textComp.text = text;
                textComp.fontStyle = FontStyles.Italic;
                textComp.color = new Color(0.5f, 0.5f, 0.5f);
            }

            TrimMessages();
            ScrollToBottom();
        }

        private GameObject CreateMessage(GameObject prefab)
        {
            var obj = Instantiate(prefab, dialogueContent);
            messagePool.Enqueue(obj);
            return obj;
        }

        private void TrimMessages()
        {
            while (messagePool.Count > maxMessages)
            {
                var old = messagePool.Dequeue();
                if (old != null) Destroy(old);
            }
        }

        private void ScrollToBottom()
        {
            if (autoScroll && scrollRect != null)
            {
                StartCoroutine(ScrollCoroutine());
            }
        }

        private IEnumerator ScrollCoroutine()
        {
            yield return new WaitForEndOfFrame();
            if (scrollRect != null)
                scrollRect.verticalNormalizedPosition = 0f;
        }

        private void SetInputEnabled(bool enabled)
        {
            if (inputField != null) inputField.interactable = enabled;
            if (sendButton != null) sendButton.interactable = enabled;
        }
    }
}
