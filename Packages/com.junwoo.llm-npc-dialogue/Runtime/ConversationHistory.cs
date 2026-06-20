using System;
using System.Collections.Generic;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// 대화 메시지 하나를 나타냅니다.
    /// </summary>
    [Serializable]
    public struct DialogueMessage
    {
        public string role;    // "system", "user", "assistant"
        public string content;

        public DialogueMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }

    /// <summary>
    /// 대화 기록을 관리합니다.
    /// - 메시지 저장/조회
    /// - 슬라이딩 윈도우로 토큰 제한 관리
    /// - 토큰 수 추정 (대략 4글자 = 1토큰)
    /// </summary>
    [Serializable]
    public class ConversationHistory
    {
        [SerializeField]
        private List<DialogueMessage> messages = new List<DialogueMessage>();

        private int maxPairs;     // 유지할 최대 user-assistant 쌍 수
        private int systemMessageIndex = -1;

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
                // 항상 맨 앞에 삽입
                messages.Insert(0, msg);
                systemMessageIndex = 0;

                // 나머지 인덱스 조정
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
        /// 사용자 메시지를 추가합니다.
        /// </summary>
        public void AddUserMessage(string content)
        {
            messages.Add(new DialogueMessage("user", content));
            TrimToMaxPairs();
            RecalculateTokens();
        }

        /// <summary>
        /// NPC 응답을 추가합니다.
        /// </summary>
        public void AddAssistantMessage(string content)
        {
            messages.Add(new DialogueMessage("assistant", content));
            TrimToMaxPairs();
            RecalculateTokens();
        }

        /// <summary>
        /// 특정 인덱스의 메시지 내용을 업데이트합니다 (스트리밍 응답용).
        /// </summary>
        public void UpdateLastAssistantMessage(string content)
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].role == "assistant")
                {
                    messages[i] = new DialogueMessage("assistant", content);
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
        /// 대화 기록을 초기화합니다 (system 메시지는 유지).
        /// </summary>
        public void Clear()
        {
            var systemMsg = systemMessageIndex >= 0 && systemMessageIndex < messages.Count
                ? messages[systemMessageIndex]
                : new DialogueMessage("system", "");

            messages.Clear();

            if (!string.IsNullOrEmpty(systemMsg.content))
            {
                messages.Add(systemMsg);
                systemMessageIndex = 0;
            }

            RecalculateTokens();
        }

        /// <summary>
        /// 대화 기록 전체를 초기화합니다 (system 메시지 포함).
        /// </summary>
        public void ClearAll()
        {
            messages.Clear();
            systemMessageIndex = -1;
            EstimatedTokenCount = 0;
        }

        /// <summary>
        /// OpenAI API 요청용 메시지 배열을 반환합니다.
        /// </summary>
        public List<DialogueMessage> GetApiMessages()
        {
            return new List<DialogueMessage>(messages);
        }

        /// <summary>
        /// 최대 쌍 수를 변경합니다 (변경 후 자동 정리).
        /// </summary>
        public void SetMaxPairs(int maxPairs)
        {
            this.maxPairs = Mathf.Max(1, maxPairs);
            TrimToMaxPairs();
            RecalculateTokens();
        }

        // ---- Private ----

        private void TrimToMaxPairs()
        {
            // system 메시지 제외 user-assistant 쌍 계산
            int pairCount = 0;
            int messagesToRemove = 0;

            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].role == "system") continue;

                if (messages[i].role == "assistant" || messages[i].role == "user")
                {
                    // 한 쌍으로 카운트
                    if (messages[i].role == "assistant")
                    {
                        pairCount++;
                    }
                }
            }

            // 초과분 제거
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
        }

        private void RecalculateTokens()
        {
            // 대략적인 추정: 영어 4글자 = 1토큰, 한글 2글자 = 1토큰
            int tokens = 0;
            foreach (var msg in messages)
            {
                tokens += EstimateTokens(msg.content);
                // 역할 오버헤드
                tokens += 4;
            }
            // 포맷 오버헤드
            tokens += 3;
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
                // 한글/한자/기타 유니코드: 2글자 ≈ 1토큰
                if (c > 0x7F)
                    tokens += 2;
                else
                    tokens += 1;
            }
            return Mathf.Max(1, tokens / 4);
        }
    }
}
