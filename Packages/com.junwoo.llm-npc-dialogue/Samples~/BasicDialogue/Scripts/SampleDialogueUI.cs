using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

namespace Junwoo.LLMNPCDialogue.Samples
{
    /// <summary>
    /// 기본 NPC 대화 UI 샘플.
    /// UGUI + TextMeshPro 기반의 채팅 UI를 제공합니다.
    /// 
    /// 사용법:
    /// 1. Hierarchy에 UI/Canvas 생성
    /// 2. 이 스크립트를 Canvas에 추가
    /// 3. Inspector에서 각 UI 요소 연결
    /// 4. NPC 프리팹이나 씬에 NPCDialogueManager 연결
    /// 5. 실행!
    /// </summary>
    public class SampleDialogueUI : MonoBehaviour
    {
        [Header("NPC 연결")]
        [Tooltip("대화할 NPC 매니저")]
        public NPCDialogueManager npcManager;

        [Header("UI 요소")]
        [Tooltip("NPC 이름 표시 텍스트")]
        public TMP_Text npcNameText;

        [Tooltip("대화 내용이 표시될 ScrollView의 Content")]
        public RectTransform dialogueContent;

        [Tooltip("메시지 프리팹 (플레이어 말풍선)")]
        public GameObject playerMessagePrefab;

        [Tooltip("메시지 프리팹 (NPC 말풍선)")]
        public GameObject npcMessagePrefab;

        [Tooltip("NPC가 입력 중일 때 표시할 인디케이터")]
        public GameObject typingIndicator;

        [Tooltip("입력 필드")]
        public TMP_InputField inputField;

        [Tooltip("전송 버튼")]
        public Button sendButton;

        [Header("설정")]
        [Tooltip("새 메시지 추가 시 자동 스크롤")]
        public bool autoScroll = true;

        [Tooltip("최대 메시지 수 (초과 시 위에서부터 삭제)")]
        public int maxMessages = 50;

        [Header("API 키 입력")]
        [Tooltip("런타임 API 키 입력 필드 (선택사항)")]
        public TMP_InputField apiKeyInput;

        [Tooltip("API 키 설정 버튼 (선택사항)")]
        public Button setApiKeyButton;

        // 메시지 오브젝트 풀
        private Queue<GameObject> messagePool = new Queue<GameObject>();

        // 스크롤뷰
        private ScrollRect scrollRect;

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
                npcManager.OnResponseStarted -= OnNPCResponseStarted;
                npcManager.OnResponseChunk -= OnNPCResponseChunk;
                npcManager.OnResponseComplete -= OnNPCResponseComplete;
                npcManager.OnError -= OnNPCEror;
            }
        }

        // ======================================================================
        // Initialization
        // ======================================================================

        private void InitializeUI()
        {
            // ScrollRect 찾기
            if (dialogueContent != null)
            {
                scrollRect = dialogueContent.GetComponentInParent<ScrollRect>();
            }

            // 버튼 이벤트
            if (sendButton != null)
            {
                sendButton.onClick.AddListener(OnSendClicked);
            }

            // 입력 필드 이벤트 (Enter 키)
            if (inputField != null)
            {
                inputField.onSubmit.AddListener((text) => OnSendClicked());
                inputField.onSelect.AddListener((text) => { });
            }

            // 타이핑 인디케이터 숨김
            if (typingIndicator != null)
            {
                typingIndicator.SetActive(false);
            }

            // 입력 비활성화 (API 키 설정 전까지)
            SetInputEnabled(false);
        }

        private void InitializeNPC()
        {
            if (npcManager == null) return;

            // NPC 이벤트 구독
            npcManager.OnResponseStarted += OnNPCResponseStarted;
            npcManager.OnResponseChunk += OnNPCResponseChunk;
            npcManager.OnResponseComplete += OnNPCResponseComplete;
            npcManager.OnError += OnNPCEror;

            // NPC 이름 표시
            if (npcNameText != null)
            {
                npcNameText.text = npcManager.NpcName;
            }

            // API 키가 이미 설정되어 있는지 확인
            bool hasKey = !string.IsNullOrEmpty(npcManager.apiKey);
            SetInputEnabled(hasKey);

            if (!hasKey && apiKeyInput != null)
            {
                apiKeyInput.Select();
            }

            // 시작 메시지
            AddSystemMessage($"{npcManager.NpcName}과(와) 대화를 시작합니다.");
        }

        // ======================================================================
        // Event Handlers
        // ======================================================================

        private void OnSendClicked()
        {
            if (inputField == null) return;

            string message = inputField.text.Trim();
            if (string.IsNullOrEmpty(message)) return;

            if (npcManager == null || npcManager.IsBusy) return;

            // 플레이어 메시지 표시
            AddPlayerMessage(message);

            // 입력 필드 초기화
            inputField.text = "";
            inputField.ActivateInputField();

            // NPC 응답 요청
            npcManager.SendMessage(message);
        }

        private void OnNPCResponseStarted()
        {
            // 타이핑 인디케이터 표시
            if (typingIndicator != null)
            {
                typingIndicator.SetActive(true);
            }

            // 입력 비활성화
            SetInputEnabled(false);
        }

        private void OnNPCResponseChunk(string chunk)
        {
            // 마지막 NPC 메시지 업데이트 (스트리밍)
            UpdateLastNPCMessage();
        }

        private void OnNPCResponseComplete(string fullResponse)
        {
            // 타이핑 인디케이터 숨김
            if (typingIndicator != null)
            {
                typingIndicator.SetActive(false);
            }

            // NPC 메시지 최종 업데이트
            AddNPCMessage(fullResponse);

            // 입력 활성화
            SetInputEnabled(true);

            if (inputField != null)
            {
                inputField.ActivateInputField();
            }
        }

        private void OnNPCEror(string error)
        {
            if (typingIndicator != null)
            {
                typingIndicator.SetActive(false);
            }

            AddSystemMessage($"⚠️ {error}");
            SetInputEnabled(true);
        }

        private void OnSetApiKeyClicked()
        {
            if (apiKeyInput != null && npcManager != null)
            {
                string key = apiKeyInput.text.Trim();
                if (!string.IsNullOrEmpty(key))
                {
                    npcManager.SetApiKey(key);
                    SetInputEnabled(true);
                    AddSystemMessage("✅ API 키가 설정되었습니다. 대화를 시작하세요!");
                    apiKeyInput.text = "";

                    // API 키 입력 UI 숨기기
                    if (apiKeyInput.gameObject.activeSelf)
                    {
                        apiKeyInput.gameObject.SetActive(false);
                        if (setApiKeyButton != null)
                            setApiKeyButton.gameObject.SetActive(false);
                    }
                }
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
            if (textComp != null)
            {
                textComp.text = text;
            }

            TrimMessages();
            ScrollToBottom();
        }

        private void AddNPCMessage(string text)
        {
            if (npcMessagePrefab == null || dialogueContent == null) return;

            var msgObj = CreateMessage(npcMessagePrefab);

            // NPC 이름 설정
            var nameTexts = msgObj.GetComponentsInChildren<TMP_Text>();
            foreach (var t in nameTexts)
            {
                if (t.gameObject.name.Contains("Name") || t.gameObject.name.Contains("name"))
                {
                    t.text = npcManager != null ? npcManager.NpcName : "NPC";
                    if (npcManager != null && npcManager.npcProfile != null)
                        t.color = npcManager.npcProfile.nameColor;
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
            if (dialogueContent == null) return;

            // 마지막 NPC 메시지 업데이트
            string currentText = npcManager.Conversation?.GetLastAssistantMessage();
            if (string.IsNullOrEmpty(currentText)) return;

            for (int i = dialogueContent.childCount - 1; i >= 0; i--)
            {
                var child = dialogueContent.GetChild(i);
                if (child == null) continue;

                var textComp = child.GetComponentInChildren<TMP_Text>();
                if (textComp != null && !textComp.text.StartsWith("You:"))
                {
                    textComp.text = currentText + "▌"; // 커서 효과
                    return;
                }
            }
        }

        private void AddSystemMessage(string text)
        {
            if (npcMessagePrefab == null || dialogueContent == null) return;

            var msgObj = CreateMessage(npcMessagePrefab);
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
                if (old != null)
                    Destroy(old);
            }
        }

        private void ScrollToBottom()
        {
            if (autoScroll && scrollRect != null)
            {
                StartCoroutine(ScrollToBottomCoroutine());
            }
        }

        private IEnumerator ScrollToBottomCoroutine()
        {
            yield return new WaitForEndOfFrame();
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 0f;
            }
        }

        private void SetInputEnabled(bool enabled)
        {
            if (inputField != null)
                inputField.interactable = enabled;
            if (sendButton != null)
                sendButton.interactable = enabled;
        }
    }
}
