using UnityEngine;
using System;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// NPC 캐릭터 설정 ScriptableObject.
    /// v2: 음성, 감정, 애니메이션 설정 추가.
    /// </summary>
    [CreateAssetMenu(fileName = "New NPC Profile", menuName = "LLM NPC Dialogue/NPC Profile", order = 1)]
    public class NPCProfile : ScriptableObject
    {
        [Header("기본 정보")]
        public string npcName = "NPC";
        [TextArea(2, 4)]
        public string description = "Talkative village NPC";

        [Header("LLM 설정")]
        [TextArea(5, 15)]
        public string systemPrompt = "You are a friendly village NPC in a fantasy game world. " +
            "Speak in a warm and helpful tone. Keep responses under 100 words. " +
            "Stay in character as a medieval fantasy character.";
        public string model = "gpt-4o-mini";
        [Range(0f, 2f)] public float temperature = 0.7f;
        [Range(0f, 1f)] public float topP = 0.9f;
        public int maxTokens = 300;
        public bool useStructuredOutput = false;

        [Header("대화 설정")]
        public int maxConversationPairs = 10;
        public bool rememberAcrossConversations = false;

        [Header("UI 표현")]
        public Color nameColor = new Color(0.17f, 0.43f, 0.39f);
        [Range(0.01f, 0.2f)]
        public float typingSpeed = 0.03f;

        [Header("음성 (TTS)")]
        [Tooltip("TTS 사용 여부")]
        public bool enableTTS = false;

        [Tooltip("OpenAI TTS 음성 (alloy, echo, fable, onyx, nova, shimmer)")]
        public string ttsVoice = "alloy";

        [Tooltip("TTS 속도 (0.25~4.0)")]
        [Range(0.25f, 4.0f)]
        public float ttsSpeed = 1.0f;

        [Header("감정/애니메이션")]
        [Tooltip("기본 감정 상태")]
        public EmotionType defaultEmotion = EmotionType.Neutral;

        [Tooltip("감정 표현 사용 여부 (블렌드 쉐이프 등)")]
        public bool enableEmotionExpression = false;

        [Tooltip("제스처 애니메이션 사용 여부")]
        public bool enableGestures = false;

        // 런타임 상태
        [NonSerialized] public string lastResponse;
        [NonSerialized] public EmotionType currentEmotion = EmotionType.Neutral;

        /// <summary>
        /// 기본 NPC 프로필을 생성합니다.
        /// </summary>
        public static NPCProfile CreateDefault(string name = "NPC")
        {
            var profile = CreateInstance<NPCProfile>();
            profile.npcName = name;
            return profile;
        }

        /// <summary>
        /// NPC 프로필의 복사본을 만듭니다.
        /// </summary>
        public NPCProfile Clone()
        {
            return Instantiate(this);
        }
    }
}
