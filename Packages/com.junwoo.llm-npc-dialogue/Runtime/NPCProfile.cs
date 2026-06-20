using UnityEngine;
using System;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// NPC 캐릭터의 성격과 대화 설정을 정의하는 ScriptableObject.
    /// Inspector에서 설정하거나 코드로 생성할 수 있습니다.
    /// </summary>
    [CreateAssetMenu(fileName = "New NPC Profile", menuName = "LLM NPC Dialogue/NPC Profile", order = 1)]
    public class NPCProfile : ScriptableObject
    {
        [Header("기본 정보")]
        [Tooltip("NPC 이름")]
        public string npcName = "NPC";

        [Tooltip("NPC 설명 (짧은 소개)")]
        [TextArea(2, 4)]
        public string description = "Talkative village NPC";

        [Header("LLM 설정")]
        [Tooltip("NPC의 성격과 역할을 정의하는 System Prompt")]
        [TextArea(3, 10)]
        public string systemPrompt = "You are a friendly village NPC in a fantasy game world. " +
            "Speak in a warm and helpful tone. Keep responses under 100 words. " +
            "Stay in character as a medieval fantasy character.";

        [Tooltip("OpenAI 모델명 (gpt-4o-mini, gpt-4o 등)")]
        public string model = "gpt-4o-mini";

        [Range(0f, 2f)]
        [Tooltip("높을수록 창의적/랜덤한 응답")]
        public float temperature = 0.7f;

        [Range(0f, 1f)]
        [Tooltip("높을수록 확률적인 단어 선택 (반복 방지)")]
        public float topP = 0.9f;

        [Tooltip("응답 최대 토큰 수")]
        public int maxTokens = 300;

        [Header("대화 설정")]
        [Tooltip("대화 기록에 유지할 최대 메시지 쌍 수 (오래된 순으로 삭제)")]
        public int maxConversationPairs = 10;

        [Tooltip("새로운 대화 시작 시 이전 기록 유지 여부")]
        public bool rememberAcrossConversations = false;

        [Header("표현 설정")]
        [Tooltip("UI에서 사용할 NPC 색상")]
        public Color nameColor = new Color(0.17f, 0.43f, 0.39f);

        [Tooltip("타이핑 효과 속도 (초/글자)")]
        [Range(0.01f, 0.2f)]
        public float typingSpeed = 0.03f;

        // 런타임 상태 (직렬화되지 않음)
        [NonSerialized]
        public string lastResponse;

        /// <summary>
        /// 기본 판타지 NPC 프로필을 생성합니다.
        /// </summary>
        public static NPCProfile CreateDefault(string name = "NPC")
        {
            var profile = CreateInstance<NPCProfile>();
            profile.npcName = name;
            return profile;
        }

        /// <summary>
        /// NPC 프로필의 복사본을 만듭니다 (런타임 수정용).
        /// </summary>
        public NPCProfile Clone()
        {
            return Instantiate(this);
        }
    }
}
