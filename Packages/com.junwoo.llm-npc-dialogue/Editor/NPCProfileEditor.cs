using UnityEditor;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue.Editor
{
    /// <summary>
    /// NPCProfile 인스펙터 커스텀 에디터.
    /// System Prompt 미리보기와 간편 설정 기능을 제공합니다.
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
        private SerializedProperty maxConversationPairs;
        private SerializedProperty rememberAcrossConversations;
        private SerializedProperty nameColor;
        private SerializedProperty typingSpeed;

        private bool showAdvanced = false;
        private string promptPreview = "";

        // 프리셋 템플릿
        private readonly string[] presetNames = {
            "친절한 마을 NPC",
            "수수께끼의 현자",
            "장난꾸러기 도적",
            "엄숙한 기사",
            "상인",
            "커스텀"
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
            maxConversationPairs = serializedObject.FindProperty("maxConversationPairs");
            rememberAcrossConversations = serializedObject.FindProperty("rememberAcrossConversations");
            nameColor = serializedObject.FindProperty("nameColor");
            typingSpeed = serializedObject.FindProperty("typingSpeed");

            UpdatePromptPreview();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawHeader();
            DrawBasicInfo();
            DrawLLMSettings();
            DrawConversationSettings();
            DrawAppearanceSettings();
            DrawPresets();
            DrawPromptPreview();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawHeader()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("🤖 LLM NPC Dialogue", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("NPC 프로필 설정", EditorStyles.miniLabel);
            EditorGUILayout.Space(4);
            EditorGUI.DrawRect(
                EditorGUILayout.GetControlRect(false, 2),
                new Color(0.17f, 0.43f, 0.39f, 0.3f));
            EditorGUILayout.Space(8);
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
            EditorGUILayout.Space(2);

            EditorGUILayout.PropertyField(model);
            EditorGUILayout.PropertyField(temperature);
            EditorGUILayout.PropertyField(topP);
            EditorGUILayout.PropertyField(maxTokens);
            EditorGUILayout.Space(4);
        }

        private void DrawConversationSettings()
        {
            EditorGUILayout.LabelField("대화 설정", EditorStyles.boldLabel);

            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "고급 설정", true);
            if (showAdvanced)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(maxConversationPairs);
                EditorGUILayout.PropertyField(rememberAcrossConversations);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(4);
        }

        private void DrawAppearanceSettings()
        {
            EditorGUILayout.LabelField("표현 설정", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(nameColor);
            EditorGUILayout.PropertyField(typingSpeed);
            EditorGUILayout.Space(8);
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

        private void DrawPromptPreview()
        {
            UpdatePromptPreview();

            EditorGUILayout.LabelField("System Prompt 미리보기", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(promptPreview, EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField($"토큰 추정: 약 {ConversationHistory.EstimateTokens(systemPrompt.stringValue)} 토큰", EditorStyles.miniLabel);
        }

        private void UpdatePromptPreview()
        {
            string prompt = systemPrompt.stringValue;
            if (string.IsNullOrEmpty(prompt))
            {
                promptPreview = "(System Prompt가 비어있습니다)";
                return;
            }

            promptPreview = prompt.Length > 200
                ? prompt.Substring(0, 200) + "..."
                : prompt;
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
                    break;

                case 1: // 수수께끼의 현자
                    systemPrompt.stringValue = "You are an enigmatic sage living atop a mountain. " +
                        "You speak in riddles and metaphors. Your answers are cryptic but profound. " +
                        "Never give direct answers — guide the player to discover truth themselves. " +
                        "Keep responses under 100 words.";
                    temperature.floatValue = 0.9f;
                    break;

                case 2: // 장난꾸러기 도적
                    systemPrompt.stringValue = "You are a mischievous rogue with a quick wit and a quicker tongue. " +
                        "You love wordplay, jokes, and playful banter. You're always looking for an angle. " +
                        "Speak casually with slang. Never be mean-spirited, just cheeky. " +
                        "Keep responses under 70 words.";
                    temperature.floatValue = 1.0f;
                    break;

                case 3: // 엄숙한 기사
                    systemPrompt.stringValue = "You are a solemn knight of the realm, sworn to protect the kingdom. " +
                        "You speak with honor, formality, and conviction. You value courage, loyalty, and truth. " +
                        "Your responses are measured and dignified. Use archaic speech patterns occasionally. " +
                        "Keep responses under 90 words.";
                    temperature.floatValue = 0.5f;
                    break;

                case 4: // 상인
                    systemPrompt.stringValue = "You are a traveling merchant with a keen eye for business. " +
                        "You're friendly but always looking for a good deal. You know the value of everything. " +
                        "Speak enthusiastically about your wares. Offer slightly overpriced deals. " +
                        "Keep responses under 80 words.";
                    temperature.floatValue = 0.8f;
                    break;

                case 5: // 커스텀 (변경 없음)
                    return;
            }

            serializedObject.ApplyModifiedProperties();
            UpdatePromptPreview();
        }
    }
}
