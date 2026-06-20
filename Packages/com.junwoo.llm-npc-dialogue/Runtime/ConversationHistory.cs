using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// 대화 메시지 하나를 나타냅니다.
    /// 다중 화자, 감정 메타데이터를 포함합니다.
    /// </summary>
    [Serializable]
    public struct DialogueMessage
    {
        public string role;        // "system", "user", "assistant"
        public string speaker;     // 화자 이름 ("player", "npc_merchant", etc.)
        public string content;
        public string emotion;
        public string animation;
        public string target;      // 대상 ("player", "npc_name", "all")

        public DialogueMessage(string role, string content, string speaker = "",
            string emotion = "neutral", string animation = "none", string target = "")
        {
            this.role = role;
            this.speaker = speaker;
            this.content = content;
            this.emotion = emotion;
            this.animation = animation;
            this.target = target;
        }
    }

    /// <summary>
    /// 대화 기록을 관리합니다.
    /// v2: 다중 화자 지원, 개선된 토큰 추정, Scene 상태 메시지 지원.
    /// </summary>
    [Serializable]
    public class ConversationHistory
    {
        [SerializeField]
        private List<DialogueMessage> messages = new List<DialogueMessage>();

        private int maxPairs;
        private int systemMessageIndex = -1;
        private const int MaxEstimatedTokens = 8192;   // 안전 마진 포함
        private const int TokenSafetyMargin = 512;

        /// <summary>현재 메시지 목록 (읽기 전용)</summary>
        public IReadOnlyList<DialogueMessage> Messages => messages.AsReadOnly();

        /// <summary>메시지 총 개수</summary>
        public int Count => messages.Count;

        /// <summary>현재 추정 토큰 수</summary>
        public int EstimatedTokenCount { get; private set; }

        public ConversationHistory(int maxPairs = 10)
        {
            this.maxPairs = Mathf.Max(1, maxPairs);
        }

        // ======================================================================
        // Public API
        // ======================================================================

        /// <summary>
        /// System 메시지를 설정합니다 (기존 시스템 메시지가 있으면 대체).
        /// </summary>
        public void SetSystemMessage(string content)
        {
            var msg = new DialogueMessage("system", content);

            if (systemMessageIndex >= 0 && systemMessageIndex < messages.Count)
            {
                messages[systemMessageIndex] = msg;
            }
            else
            {
                messages.Insert(0, msg);
                systemMessageIndex = 0;

                // 중복 system 메시지 제거
                for (int i = 1; i < messages.Count; i++)
                {
                    if (messages[i].role == "system" && i != systemMessageIndex)
                    {
                        messages.RemoveAt(i);
                        i--;
                    }
                }
            }
            RecalculateTokens();
        }

        /// <summary>
        /// 사용자(플레이어) 메시지를 추가합니다.
        /// </summary>
        public void AddUserMessage(string content, string speaker = "player")
        {
            messages.Add(new DialogueMessage("user", content, speaker));
            TrimToLimit();
            RecalculateTokens();
        }

        /// <summary>
        /// NPC 응답을 추가합니다 (감정/애니메이션 메타데이터 포함).
        /// </summary>
        public void AddAssistantMessage(string content, string speaker = "npc",
            string emotion = "neutral", string animation = "none", string target = "")
        {
            messages.Add(new DialogueMessage("assistant", content, speaker, emotion, animation, target));
            TrimToLimit();
            RecalculateTokens();
        }

        /// <summary>
        /// 구조화된 NPC 응답을 추가합니다.
        /// </summary>
        public void AddStructuredResponse(LLMNPCResponse response)
        {
            if (response == null || string.IsNullOrEmpty(response.dialogue)) return;

            messages.Add(new DialogueMessage(
                "assistant",
                response.dialogue,
                string.IsNullOrEmpty(response.speaker) ? "npc" : response.speaker,
                response.emotion ?? "neutral",
                response.animation ?? "none",
                response.target ?? "player"
            ));
            TrimToLimit();
            RecalculateTokens();
        }

        /// <summary>
        /// Scene 상태를 주입합니다 (시스템 프롬프트에 추가할 게임 상태 정보).
        /// </summary>
        public void SetSceneState(string sceneDescription)
        {
            if (string.IsNullOrEmpty(sceneDescription)) return;

            // 기존 scene state 메시지 찾아서 업데이트 또는 추가
            for (int i = 0; i < messages.Count; i++)
            {
                if (messages[i].role == "system" && messages[i].speaker == "_scene_")
                {
                    messages[i] = new DialogueMessage("system", sceneDescription, "_scene_");
                    RecalculateTokens();
                    return;
                }
            }

            // system 메시지 바로 뒤에 삽입
            int insertIdx = systemMessageIndex >= 0 ? systemMessageIndex + 1 : 0;
            messages.Insert(insertIdx, new DialogueMessage("system", sceneDescription, "_scene_"));
            // systemMessageIndex 조정
            if (systemMessageIndex >= insertIdx) systemMessageIndex++;
            RecalculateTokens();
        }

        /// <summary>
        /// 스트리밍 응답 중 마지막 NPC 메시지를 업데이트합니다.
        /// </summary>
        public void UpdateLastAssistantMessage(string content, string emotion = null, string animation = null)
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].role == "assistant")
                {
                    var old = messages[i];
                    messages[i] = new DialogueMessage(
                        "assistant", content, old.speaker,
                        emotion ?? old.emotion,
                        animation ?? old.animation,
                        old.target
                    );
                    RecalculateTokens();
                    return;
                }
            }
        }

        /// <summary>
        /// 마지막 assistant 메시지 내용을 반환합니다.
        /// </summary>
        public string GetLastAssistantMessage()
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].role == "assistant")
                    return messages[i].content;
            }
            return null;
        }

        /// <summary>
        /// 특정 NPC의 마지막 메시지를 반환합니다.
        /// </summary>
        public string GetLastNPCMessage(string npcName)
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].role == "assistant" && messages[i].speaker == npcName)
                    return messages[i].content;
            }
            return null;
        }

        /// <summary>
        /// OpenAI API 요청용 메시지 배열을 반환합니다.
        /// </summary>
        public List<DialogueMessage> GetApiMessages()
        {
            // 추정 토큰이 한도를 초과하면 압축
            if (EstimatedTokenCount > MaxEstimatedTokens - TokenSafetyMargin)
            {
                CompressHistory();
            }

            return new List<DialogueMessage>(messages);
        }

        /// <summary>
        /// 모든 assistant 메시지의 speaker 목록을 반환합니다 (다중 NPC 감지용).
        /// </summary>
        public HashSet<string> GetSpeakers()
        {
            var speakers = new HashSet<string>();
            foreach (var msg in messages)
            {
                if (msg.role == "assistant" && !string.IsNullOrEmpty(msg.speaker))
                    speakers.Add(msg.speaker);
            }
            return speakers;
        }

        /// <summary>
        /// 대화 기록을 초기화합니다 (system 메시지는 유지).
        /// </summary>
        public void Clear()
        {
            string systemContent = "";
            string sceneContent = "";

            for (int i = 0; i < messages.Count; i++)
            {
                if (messages[i].role == "system" && messages[i].speaker == "_scene_")
                    sceneContent = messages[i].content;
                else if (messages[i].role == "system")
                    systemContent = messages[i].content;
            }

            messages.Clear();
            systemMessageIndex = -1;

            if (!string.IsNullOrEmpty(systemContent))
            {
                messages.Add(new DialogueMessage("system", systemContent));
                systemMessageIndex = 0;
            }
            if (!string.IsNullOrEmpty(sceneContent))
            {
                messages.Add(new DialogueMessage("system", sceneContent, "_scene_"));
            }

            RecalculateTokens();
        }

        /// <summary>
        /// 대화 기록 전체를 초기화합니다.
        /// </summary>
        public void ClearAll()
        {
            messages.Clear();
            systemMessageIndex = -1;
            EstimatedTokenCount = 0;
        }

        /// <summary>
        /// 최대 쌍 수를 변경합니다.
        /// </summary>
        public void SetMaxPairs(int maxPairs)
        {
            this.maxPairs = Mathf.Max(1, maxPairs);
            TrimToLimit();
            RecalculateTokens();
        }

        // ======================================================================
        // Private
        // ======================================================================

        private void TrimToLimit()
        {
            // 1) maxPairs 기반 트림 (system, _scene_ 제외)
            int pairCount = CountNonSystemPairs();

            if (pairCount > maxPairs)
            {
                int excess = pairCount - maxPairs;
                int removed = 0;

                for (int i = 0; i < messages.Count && removed < excess * 2;)
                {
                    if (messages[i].role == "system")
                    {
                        i++;
                        continue;
                    }
                    messages.RemoveAt(i);
                    removed++;
                }
            }

            // 2) 토큰 기반 트림 (과도하게 긴 대화 처리)
            if (EstimatedTokenCount > MaxEstimatedTokens)
            {
                ForceTrimToTokens();
            }
        }

        private int CountNonSystemPairs()
        {
            // ▼ ISSUE #9 FIX: user+assistant 쌍을 올바르게 카운트
            int assistantCount = 0;
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].role == "assistant")
                    assistantCount++;
            }
            return assistantCount;
        }

        private void ForceTrimToTokens()
        {
            // ▼ ISSUE #9 FIX: O(n²) → O(n) 단일 패스로 최적화
            int safetyLimit = MaxEstimatedTokens - TokenSafetyMargin;
            if (EstimatedTokenCount <= safetyLimit) return;

            // 한 번에 제거할 메시지 수 계산 (대략)
            int excessTokens = EstimatedTokenCount - safetyLimit;
            int toRemove = Mathf.Max(1, excessTokens / 100); // 평균 메시지당 ~100토큰 가정

            int removed = 0;
            for (int i = 0; i < messages.Count && removed < toRemove;)
            {
                if (messages[i].role == "system") { i++; continue; }
                messages.RemoveAt(i);
                removed++;
            }

            RecalculateTokens();

            // 여전히 초과면 재귀적으로 추가 제거
            if (EstimatedTokenCount > safetyLimit && messages.Count > 2)
            {
                ForceTrimToTokens();
            }
        }

        private void CompressHistory()
        {
            // 중간 메시지 요약 (실제 LLM 요약 없이 오래된 메시지 쌍 병합)
            // 현재는 단순 트림으로 대체
            ForceTrimToTokens();
        }

        private void RecalculateTokens()
        {
            int tokens = 0;
            foreach (var msg in messages)
            {
                tokens += EstimateTokens(msg.content);
                tokens += 4; // role 오버헤드
                if (!string.IsNullOrEmpty(msg.speaker)) tokens += 2;
            }
            tokens += 3; // 포맷 오버헤드
            EstimatedTokenCount = tokens;
        }

        /// <summary>
        /// 텍스트의 대략적인 토큰 수를 추정합니다.
        /// </summary>
        public static int EstimateTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            int tokens = 0;
            foreach (char c in text)
            {
                // 한글/한자/유니코드: 2글자 ≈ 1토큰 (GPT-4o의 한국어 토큰화 반영)
                if (c > 0x7F)
                    tokens += 2;
                else
                    tokens += 1;
            }
            return Mathf.Max(1, tokens / 4);
        }

        /// <summary>
        /// 디버그용: 현재 대화 기록을 문자열로 출력합니다.
        /// </summary>
        public string ToDebugString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== ConversationHistory ({messages.Count} msgs, ~{EstimatedTokenCount} tokens) ===");
            foreach (var msg in messages)
            {
                string speaker = string.IsNullOrEmpty(msg.speaker) ? msg.role : $"{msg.speaker} ({msg.role})";
                string meta = "";
                if (msg.emotion != "neutral" || msg.animation != "none")
                    meta = $" [{msg.emotion}:{msg.animation}]";
                string preview = msg.content.Length > 60 ? msg.content.Substring(0, 60) + "..." : msg.content;
                sb.AppendLine($"  {speaker}{meta}: {preview}");
            }
            return sb.ToString();
        }
    }
}
