using UnityEditor;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue.Editor
{
    /// <summary>
    /// NPCProfile 인스펙터 커스텀 에디터.
    /// v2: 음성, 감정, 애니메이션 설정 지원.
    /// </summary>
    [CustomEditor(typeof(NPCProfile), true)]
    public class NPCProfileEditor : UnityEditor.Editor
    {
        private SerializedProperty npcName;
        private SerializedProperty description;
        private SerializedProperty systemPrompt;
        private SerializedProperty model;
        private SerializedProperty temperature;
        private SerializedProperty topP;
        private SerializedProperty maxTokens;
        private SerializedProperty useStructuredOutput;
        private SerializedProperty maxConversationPairs;
        private SerializedProperty rememberAcrossConversations;
        private SerializedProperty nameColor;
        private SerializedProperty typingSpeed;
        private SerializedProperty enableTTS;
        private SerializedProperty ttsVoice;
        private SerializedProperty ttsSpeed;
        private SerializedProperty defaultEmotion;
        private SerializedProperty enableEmotionExpression;
        private SerializedProperty enableGestures;

        private bool showAdvanced = false;
        private bool showVoice = false;
        private bool showEmotion = false;

        private readonly string[] voiceOptions = { "alloy", "echo", "fable", "onyx", "nova", "shimmer" };
        private readonly string[] presetNames = {
            "친절한 마을 NPC", "수수께끼의 현자", "장난꾸러기 도적",
            "엄숙한 기사", "상인", "커스텀"
        };

        private void OnEnable()
        {
            npcName = serializedObject.FindProperty("npcName");
            description = serializedObject.FindProperty("description");
            systemPrompt = serializedObject.FindProperty("systemPrompt");
            model = serializedObject.FindProperty("model");
            temperature = serializedObject.FindProperty("temperature");
            topP = serializedObject.FindProperty("topP");
            maxTokens = serializedObject.FindProperty("maxTokens");
            useStructuredOutput = serializedObject.FindProperty("useStructuredOutput");
            maxConversationPairs = serializedObject.FindProperty("maxConversationPairs");
            rememberAcrossConversations = serializedObject.FindProperty("rememberAcrossConversations");
            nameColor = serializedObject.FindProperty("nameColor");
            typingSpeed = serializedObject.FindProperty("typingSpeed");
            enableTTS = serializedObject.FindProperty("enableTTS");
            ttsVoice = serializedObject.FindProperty("ttsVoice");
            ttsSpeed = serializedObject.FindProperty("ttsSpeed");
            defaultEmotion = serializedObject.FindProperty("defaultEmotion");
            enableEmotionExpression = serializedObject.FindProperty("enableEmotionExpression");
            enableGestures = serializedObject.FindProperty("enableGestures");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawHeader();
            DrawBasicInfo();
            DrawLLMSettings();
            DrawConversationSettings();
            DrawUISettings();
            DrawVoiceSettings();
            DrawEmotionSettings();
            DrawPresets();
            DrawStats();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawHeader()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("🤖 LLM NPC Dialogue  v2", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("NPC 프로필 설정", EditorStyles.miniLabel);
            EditorGUILayout.Space(2);
            EditorGUI.DrawRect(
                EditorGUILayout.GetControlRect(false, 2),
                new Color(0.17f, 0.43f, 0.39f, 0.3f));
            EditorGUILayout.Space(6);
        }

        private void DrawBasicInfo()
        {
            EditorGUILayout.LabelField("기본 정보", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(npcName);
            EditorGUILayout.PropertyField(description);
            EditorGUILayout.Space(4);
        }

        private void DrawLLMSettings()
        {
            EditorGUILayout.LabelField("LLM 설정", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(systemPrompt);
            EditorGUILayout.PropertyField(model);
            EditorGUILayout.PropertyField(temperature);
            EditorGUILayout.PropertyField(topP);
            EditorGUILayout.PropertyField(maxTokens);
            EditorGUILayout.PropertyField(useStructuredOutput,
                new GUIContent("Structured Output", "JSON 구조화 출력 사용 (NPC 응답에 감정/애니메이션 정보 포함)"));
            EditorGUILayout.Space(4);
        }

        private void DrawConversationSettings()
        {
            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "대화 고급 설정", true);
            if (showAdvanced)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(maxConversationPairs);
                EditorGUILayout.PropertyField(rememberAcrossConversations);
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.Space(4);
        }

        private void DrawUISettings()
        {
            EditorGUILayout.LabelField("UI 표현", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(nameColor);
            EditorGUILayout.PropertyField(typingSpeed);
            EditorGUILayout.Space(4);
        }

        private void DrawVoiceSettings()
        {
            showVoice = EditorGUILayout.Foldout(showVoice, "🔊 음성 (TTS)", true);
            if (showVoice)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(enableTTS);

                if (enableTTS.boolValue)
                {
                    int currentVoice = System.Array.IndexOf(voiceOptions, ttsVoice.stringValue);
                    if (currentVoice < 0) currentVoice = 0;

                    int newVoice = EditorGUILayout.Popup("Voice", currentVoice, voiceOptions);
                    if (newVoice != currentVoice)
                    {
                        ttsVoice.stringValue = voiceOptions[newVoice];
                    }

                    EditorGUILayout.PropertyField(ttsSpeed);
                    EditorGUILayout.HelpBox(
                        "OpenAI TTS 사용. NPCDialogueManager.apiKey 필요.",
                        MessageType.Info);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.Space(4);
        }

        private void DrawEmotionSettings()
        {
            showEmotion = EditorGUILayout.Foldout(showEmotion, "🎭 감정/애니메이션", true);
            if (showEmotion)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(enableEmotionExpression);
                EditorGUILayout.PropertyField(enableGestures);
                EditorGUILayout.PropertyField(defaultEmotion);

                if (enableEmotionExpression.boolValue || enableGestures.boolValue)
                {
                    EditorGUILayout.HelpBox(
                        "NPCEmotionController 컴포넌트를 NPC에 추가하고 블렌드 쉐이프를 설정하세요.",
                        MessageType.Info);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.Space(4);
        }

        private void DrawPresets()
        {
            EditorGUILayout.LabelField("빠른 프리셋", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < presetNames.Length; i++)
            {
                if (GUILayout.Button(presetNames[i], GUILayout.ExpandWidth(true)))
                {
                    ApplyPreset(i);
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(8);
        }

        private void DrawStats()
        {
            string prompt = systemPrompt.stringValue;
            string preview = string.IsNullOrEmpty(prompt) ? "(System Prompt가 비어있습니다)" :
                (prompt.Length > 150 ? prompt.Substring(0, 150) + "..." : prompt);

            EditorGUILayout.LabelField("System Prompt 미리보기", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(preview, EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.LabelField(
                $"추정 토큰: ~{ConversationHistory.EstimateTokens(prompt)} 토큰 | " +
                $"NPC: {npcName.stringValue} | " +
                $"모델: {model.stringValue}",
                EditorStyles.miniLabel);
        }

        private void ApplyPreset(int index)
        {
            switch (index)
            {
                case 0: // 친절한 마을 NPC
                    systemPrompt.stringValue = "You are a friendly village NPC in a fantasy game world. " +
                        "Speak warmly and helpfully. You know everyone in town and love to share rumors. " +
                        "Keep responses under 80 words. Stay in character as a medieval fantasy villager.";
                    temperature.floatValue = 0.7f;
                    defaultEmotion.enumValueIndex = (int)EmotionType.Happy;
                    break;

                case 1: // 수수께끼의 현자
                    systemPrompt.stringValue = "You are an enigmatic sage living atop a mountain. " +
                        "You speak in riddles and metaphors. Your answers are cryptic but profound. " +
                        "Never give direct answers — guide the player to discover truth themselves. " +
                        "Keep responses under 100 words.";
                    temperature.floatValue = 0.9f;
                    defaultEmotion.enumValueIndex = (int)EmotionType.Thoughtful;
                    break;

                case 2: // 장난꾸러기 도적
                    systemPrompt.stringValue = "You are a mischievous rogue with a quick wit and a quicker tongue. " +
                        "You love wordplay, jokes, and playful banter. You're always looking for an angle. " +
                        "Speak casually with slang. Never be mean-spirited, just cheeky. " +
                        "Keep responses under 70 words.";
                    temperature.floatValue = 1.0f;
                    defaultEmotion.enumValueIndex = (int)EmotionType.Excited;
                    break;

                case 3: // 엄숙한 기사
                    systemPrompt.stringValue = "You are a solemn knight of the realm, sworn to protect the kingdom. " +
                        "You speak with honor, formality, and conviction. You value courage, loyalty, and truth. " +
                        "Your responses are measured and dignified. Use archaic speech patterns occasionally. " +
                        "Keep responses under 90 words.";
                    temperature.floatValue = 0.5f;
                    defaultEmotion.enumValueIndex = (int)EmotionType.Neutral;
                    break;

                case 4: // 상인
                    systemPrompt.stringValue = "You are a traveling merchant with a keen eye for business. " +
                        "You're friendly but always looking for a good deal. " +
                        "Speak enthusiastically about your wares. Keep responses under 80 words.";
                    temperature.floatValue = 0.8f;
                    defaultEmotion.enumValueIndex = (int)EmotionType.Happy;
                    break;

                case 5: return; // 커스텀
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
