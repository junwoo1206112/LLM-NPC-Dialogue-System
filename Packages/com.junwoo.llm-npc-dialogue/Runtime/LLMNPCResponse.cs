using System;
using System.Collections.Generic;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// NPC 감정 상태 열거형.
    /// LLM 응답에서 파싱하거나 애니메이션 시스템에서 사용합니다.
    /// </summary>
    public enum EmotionType
    {
        Neutral = 0,
        Happy,
        Sad,
        Angry,
        Surprised,
        Afraid,
        Confused,
        Thoughtful,
        Suspicious,
        Excited,
        Bored,
        Flirty,
        Sarcastic,
        Disgusted
    }

    /// <summary>
    /// NPC 제스처/애니메이션 종류.
    /// </summary>
    public enum GestureType
    {
        None = 0,
        Wave,
        Point,
        Nod,
        ShakeHead,
        CrossArms,
        PointAtPlayer,
        Bow,
        Laugh,
        Cry,
        Think
    }

    /// <summary>
    /// 감정 상태를 표현하는 구조체.
    /// </summary>
    [Serializable]
    public struct EmotionState
    {
        public EmotionType type;
        [Range(0f, 1f)] public float intensity;
        public float duration;
        public float blendSpeed;

        public EmotionState(EmotionType type, float intensity = 1f, float duration = 2f, float blendSpeed = 0.3f)
        {
            this.type = type;
            this.intensity = Mathf.Clamp01(intensity);
            this.duration = duration;
            this.blendSpeed = blendSpeed;
        }

        public static readonly EmotionState Default = new EmotionState(EmotionType.Neutral, 0f, 0f, 0.3f);
    }

    /// <summary>
    /// LLM의 구조화된 응답을 나타냅니다.
    /// OpenAI Structured Outputs / Function Calling 형식으로 파싱됩니다.
    /// </summary>
    [Serializable]
    public class LLMNPCResponse
    {
        [Tooltip("응답하는 NPC의 이름 (다중 NPC 채팅에서 사용)")]
        public string speaker = "";

        [Tooltip("NPC가 누구에게 말하는지 (player, npc_name, all)")]
        public string target = "player";

        [Tooltip("NPC의 대화 내용")]
        public string dialogue = "";

        [Tooltip("NPC의 감정 상태")]
        public string emotion = "neutral";

        [Tooltip("NPC의 제스처/애니메이션")]
        public string animation = "none";

        [Tooltip("다음 화자 제안 (다중 NPC 채팅, null이면 Director가 결정)")]
        public string next_speaker = null;

        [Tooltip("NPC의 내적 독백 (플레이어에게 표시되지 않음, 성격 표현용)")]
        public string internal_thought = null;

        /// <summary>
        /// 감정 타입을 파싱합니다.
        /// </summary>
        public EmotionType GetEmotionType()
        {
            if (string.IsNullOrEmpty(emotion)) return EmotionType.Neutral;
            return Enum.TryParse(emotion, true, out EmotionType result) ? result : EmotionType.Neutral;
        }

        /// <summary>
        /// 제스처 타입을 파싱합니다.
        /// </summary>
        public GestureType GetGestureType()
        {
            if (string.IsNullOrEmpty(animation)) return GestureType.None;
            return Enum.TryParse(animation, true, out GestureType result) ? result : GestureType.None;
        }

        /// <summary>
        /// 응답이 유효한지 확인합니다.
        /// </summary>
        public bool IsValid => !string.IsNullOrEmpty(dialogue);
    }

    /// <summary>
    /// LLM 응답 파서.
    /// JSON 구조화 출력 → 내부 파싱.
    /// </summary>
    public static class ResponseParser
    {
        /// <summary>
        /// 이 응답에서 구조화된 정보를 추출합니다.
        /// JSON 파싱 실패 시 전체 텍스트를 dialogue로 사용합니다.
        /// </summary>
        public static LLMNPCResponse Parse(string rawText, string defaultSpeaker = "npc")
        {
            if (string.IsNullOrEmpty(rawText))
            {
                return new LLMNPCResponse
                {
                    speaker = defaultSpeaker,
                    dialogue = "",
                    emotion = "neutral",
                    animation = "none"
                };
            }

            // 1) JSON 구조화 출력 시도
            LLMNPCResponse jsonResult = TryParseJson(rawText);
            if (jsonResult != null && !string.IsNullOrEmpty(jsonResult.dialogue))
            {
                if (string.IsNullOrEmpty(jsonResult.speaker))
                    jsonResult.speaker = defaultSpeaker;
                return jsonResult;
            }

            // 2) 태그 형식 시도: <emotion:happy>dialogue</emotion>
            LLMNPCResponse taggedResult = TryParseTagged(rawText, defaultSpeaker);
            if (taggedResult != null) return taggedResult;

            // 3) raw text를 dialogue로 사용
            return new LLMNPCResponse
            {
                speaker = defaultSpeaker,
                dialogue = rawText.Trim(),
                emotion = "neutral",
                animation = "none"
            };
        }

        private static LLMNPCResponse TryParseJson(string text)
        {
            try
            {
                // ```json ... ``` 블록 처리
                string json = text;
                int codeBlockStart = text.IndexOf("```json", StringComparison.OrdinalIgnoreCase);
                if (codeBlockStart >= 0)
                {
                    int contentStart = codeBlockStart + 7;
                    int codeBlockEnd = text.IndexOf("```", contentStart);
                    if (codeBlockEnd > contentStart)
                        json = text.Substring(contentStart, codeBlockEnd - contentStart).Trim();
                }

                json = json.Trim();
                if (!json.StartsWith("{")) return null;

                return Newtonsoft.Json.JsonConvert.DeserializeObject<LLMNPCResponse>(json);
            }
            catch
            {
                return null;
            }
        }

        private static LLMNPCResponse TryParseTagged(string text, string defaultSpeaker)
        {
            // <emotion:happy>dialogue content</emotion>
            var match = System.Text.RegularExpressions.Regex.Match(
                text, @"<emotion:(\w+)>(.*?)(?:</emotion>)?$",
                System.Text.RegularExpressions.RegexOptions.Singleline);

            if (match.Success)
            {
                return new LLMNPCResponse
                {
                    speaker = defaultSpeaker,
                    dialogue = match.Groups[2].Value.Trim(),
                    emotion = match.Groups[1].Value.ToLower(),
                    animation = "none"
                };
            }

            return null;
        }

        /// <summary>
        /// 시스템 프롬프트에 구조화 출력 형식을 추가합니다.
        /// </summary>
        public static string BuildStructuredOutputPrompt()
        {
            return @"
You MUST respond in the following JSON format. No other text before or after the JSON.
{
  ""speaker"": ""your_character_name"",
  ""target"": ""player"",
  ""dialogue"": ""your spoken dialogue here"",
  ""emotion"": ""happy|sad|angry|surprised|neutral|confused|excited|thoughtful|afraid|suspicious"",
  ""animation"": ""none|wave|point|nod|shake_head|cross_arms|bow|laugh|think"",
  ""next_speaker"": null,
  ""internal_thought"": ""character's private thought (not spoken aloud)""
}

Rules:
- ONLY one character speaks at a time
- dialogue is what the character actually says
- emotion reflects current emotional state
- animation describes accompanying body language
- next_speaker: suggest who should speak next (NPC name or ""player""), or null if unsure
- internal_thought: character's unspoken thoughts (for flavor)";
        }
    }
}
