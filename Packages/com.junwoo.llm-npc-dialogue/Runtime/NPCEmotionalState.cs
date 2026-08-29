using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// Persistent, deterministic emotional state for one NPC. Attach this beside NPCDialogueManager.
    /// Gameplay code updates the relationship values; the model only expresses the resulting state.
    /// </summary>
    public class NPCEmotionalState : MonoBehaviour
    {
        [Serializable]
        public class Memory
        {
            [TextArea] public string summary;
            [Range(-1f, 1f)] public float emotionalImpact;
            public string createdAtUtc;
        }

        public enum InteractionType { Helped, KeptPromise, Gifted, Apologized, Ignored, Lied, Insulted, Threatened, Comforted, SharedSecret }

        [Header("Starting relationship")]
        [Range(0f, 100f)] public float trust = 50f;
        [Range(0f, 100f)] public float affection = 50f;
        [Range(0f, 100f)] public float fear = 0f;
        [Range(0f, 100f)] public float anger = 0f;

        [Header("Memory")]
        [Min(1)] public int maxMemories = 8;
        public bool persistWithPlayerPrefs = false;
        public string persistenceId = "";
        [SerializeField] private List<Memory> memories = new List<Memory>();

        public event Action OnStateChanged;
        public IReadOnlyList<Memory> Memories => memories;

        private void Awake()
        {
            if (persistWithPlayerPrefs) Load();
        }

        public void RecordInteraction(InteractionType type, string summary = null, float strength = 1f)
        {
            strength = Mathf.Clamp(strength, 0.1f, 2f);
            float impact = 0f;
            switch (type)
            {
                case InteractionType.Helped: trust += 8f * strength; affection += 5f * strength; impact = .6f; break;
                case InteractionType.KeptPromise: trust += 12f * strength; anger -= 5f * strength; impact = .8f; break;
                case InteractionType.Gifted: affection += 9f * strength; trust += 2f * strength; impact = .7f; break;
                case InteractionType.Apologized: anger -= 10f * strength; trust += 3f * strength; impact = .4f; break;
                case InteractionType.Ignored: affection -= 4f * strength; anger += 3f * strength; impact = -.25f; break;
                case InteractionType.Lied: trust -= 12f * strength; anger += 7f * strength; impact = -.8f; break;
                case InteractionType.Insulted: affection -= 8f * strength; anger += 12f * strength; impact = -.8f; break;
                case InteractionType.Threatened: fear += 14f * strength; trust -= 8f * strength; impact = -.9f; break;
                case InteractionType.Comforted: fear -= 10f * strength; affection += 7f * strength; impact = .6f; break;
                case InteractionType.SharedSecret: trust += 8f * strength; affection += 3f * strength; impact = .5f; break;
            }
            ClampValues();
            AddMemory(string.IsNullOrWhiteSpace(summary) ? type.ToString() : summary, impact);
            SaveIfEnabled();
            OnStateChanged?.Invoke();
        }

        public void AddMemory(string summary, float emotionalImpact = 0f)
        {
            if (string.IsNullOrWhiteSpace(summary)) return;
            memories.Add(new Memory { summary = summary.Trim(), emotionalImpact = Mathf.Clamp(emotionalImpact, -1f, 1f), createdAtUtc = DateTime.UtcNow.ToString("O") });
            while (memories.Count > maxMemories) memories.RemoveAt(0);
            SaveIfEnabled();
        }

        public string BuildPromptContext()
        {
            var builder = new StringBuilder();
            builder.AppendLine("NPC emotional state (do not reveal numeric values to the player):");
            builder.AppendLine($"- trust: {trust:0}/100; affection: {affection:0}/100; fear: {fear:0}/100; anger: {anger:0}/100.");
            builder.AppendLine("Use this state to choose a consistent tone, willingness to help, and emotional expression. Do not claim memories that are not listed.");
            if (memories.Count > 0)
            {
                builder.AppendLine("Relevant memories:");
                foreach (var memory in memories) builder.AppendLine($"- {memory.summary}");
            }
            return builder.ToString();
        }

        public void ResetState()
        {
            trust = 50f; affection = 50f; fear = 0f; anger = 0f; memories.Clear();
            if (persistWithPlayerPrefs) PlayerPrefs.DeleteKey(GetPersistenceKey());
            OnStateChanged?.Invoke();
        }

        private void ClampValues()
        {
            trust = Mathf.Clamp(trust, 0f, 100f); affection = Mathf.Clamp(affection, 0f, 100f);
            fear = Mathf.Clamp(fear, 0f, 100f); anger = Mathf.Clamp(anger, 0f, 100f);
        }

        [Serializable] private class SaveData { public float trust, affection, fear, anger; public List<Memory> memories; }
        private string GetPersistenceKey() => "LLMNPC.Emotion." + (string.IsNullOrWhiteSpace(persistenceId) ? gameObject.name : persistenceId);
        private void SaveIfEnabled()
        {
            if (!persistWithPlayerPrefs) return;
            PlayerPrefs.SetString(GetPersistenceKey(), JsonUtility.ToJson(new SaveData { trust = trust, affection = affection, fear = fear, anger = anger, memories = memories }));
            PlayerPrefs.Save();
        }
        private void Load()
        {
            if (!PlayerPrefs.HasKey(GetPersistenceKey())) return;
            var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(GetPersistenceKey()));
            if (data == null) return;
            trust = data.trust; affection = data.affection; fear = data.fear; anger = data.anger;
            memories = data.memories ?? new List<Memory>();
            ClampValues();
        }
    }
}
