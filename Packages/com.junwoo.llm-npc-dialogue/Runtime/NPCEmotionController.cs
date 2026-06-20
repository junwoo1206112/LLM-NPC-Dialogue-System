using UnityEngine;
using System.Collections;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// NPC 감정/애니메이션 컨트롤러.
    /// 블렌드 쉐이프(표정)와 메카님 애니메이션(제스처)을 통합 제어합니다.
    /// 
    /// 확장 포인트:
    /// - SkinnedMeshRenderer 블렌드 쉐이프
    /// - Animator 트리거/레이어
    /// - Animation Rigging (선택)
    /// - 사용자 정의 콜백
    /// </summary>
    public class NPCEmotionController : MonoBehaviour
    {
        [Header("표정 (Blend Shapes)")]
        [Tooltip("블렌드 쉐이프가 있는 SkinnedMeshRenderer")]
        public SkinnedMeshRenderer facialMesh;

        [Tooltip("감정별 블렌드 쉐이프 인덱스 매핑")]
        public EmotionBlendShapeMapping[] blendShapeMappings;

        [Header("애니메이션")]
        [Tooltip("NPC Animator (제스처 레이어)")]
        public Animator animator;

        [Tooltip("애니메이션 레이어 인덱스 (제스처용)")]
        public int gestureLayerIndex = 1;

        [Header("설정")]
        [Tooltip("표정 전환 속도")]
        public float blendDuration = 0.3f;

        [Tooltip("기본 감정 상태")]
        public EmotionType defaultEmotion = EmotionType.Neutral;

        // 런타임
        private EmotionType currentEmotion;
        private Coroutine transitionRoutine;
        private bool isInitialized;

        // 이벤트
        /// <summary>감정이 변경될 때 호출</summary>
        public event System.Action<EmotionType> OnEmotionChanged;
        /// <summary>제스처가 재생될 때 호출</summary>
        public event System.Action<GestureType> OnGesturePlayed;

        // ======================================================================
        // Unity Messages
        // ======================================================================

        private void Start()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (isInitialized) return;

            currentEmotion = defaultEmotion;

            // Animator 레이어 설정 확인
            if (animator != null && gestureLayerIndex < animator.layerCount)
            {
                animator.SetLayerWeight(gestureLayerIndex, 1f);
            }

            isInitialized = true;
        }

        // ======================================================================
        // Public API
        // ======================================================================

        /// <summary>
        /// NPC의 감정을 설정합니다 (블렌드 쉐이프 전환).
        /// </summary>
        public void SetEmotion(EmotionType emotion, float intensity = 1f, float duration = 2f)
        {
            Initialize();

            if (!isInitialized) return;
            if (emotion == currentEmotion && intensity >= 1f) return;

            currentEmotion = emotion;

            // 블렌드 쉐이프 전환
            if (facialMesh != null && blendShapeMappings.Length > 0)
            {
                if (transitionRoutine != null)
                    StopCoroutine(transitionRoutine);
                transitionRoutine = StartCoroutine(
                    BlendToEmotion(emotion, intensity));
            }

            OnEmotionChanged?.Invoke(emotion);
        }

        /// <summary>
        /// NPC 제스처/애니메이션을 재생합니다.
        /// </summary>
        public void PlayGesture(GestureType gesture)
        {
            Initialize();

            if (!isInitialized || animator == null) return;
            if (gesture == GestureType.None) return;

            string triggerName = $"Gesture_{gesture}";
            animator.SetTrigger(triggerName);
            OnGesturePlayed?.Invoke(gesture);
        }

        /// <summary>
        /// 감정+제스처를 동시에 적용합니다.
        /// </summary>
        public void ApplyEmotionAndGesture(EmotionType emotion, GestureType gesture,
            float intensity = 1f, float duration = 2f)
        {
            SetEmotion(emotion, intensity, duration);
            PlayGesture(gesture);
        }

        /// <summary>
        /// 기본 감정을 설정합니다.
        /// </summary>
        public void SetDefaultEmotion(EmotionType emotion)
        {
            defaultEmotion = emotion;
            if (!isInitialized) return;
            currentEmotion = emotion;
        }

        /// <summary>
        /// 현재 감정 상태를 반환합니다.
        /// </summary>
        public EmotionType CurrentEmotion => currentEmotion;

        /// <summary>
        /// 모든 표정을 중립으로 리셋합니다.
        /// </summary>
        public void ResetExpression()
        {
            if (transitionRoutine != null)
                StopCoroutine(transitionRoutine);

            if (facialMesh != null)
            {
                for (int i = 0; i < facialMesh.sharedMesh.blendShapeCount; i++)
                {
                    facialMesh.SetBlendShapeWeight(i, 0f);
                }
            }

            currentEmotion = EmotionType.Neutral;
        }

        // ======================================================================
        // Blend Shape Coroutine
        // ======================================================================

        private IEnumerator BlendToEmotion(EmotionType targetEmotion, float intensity)
        {
            float targetWeight = intensity * 100f;

            // 현재 활성화된 블렌드 쉐이프 초기화
            foreach (var mapping in blendShapeMappings)
            {
                if (facialMesh != null && mapping.index >= 0 &&
                    mapping.index < facialMesh.sharedMesh.blendShapeCount)
                {
                    float startWeight = facialMesh.GetBlendShapeWeight(mapping.index);
                    float endWeight = (mapping.emotion == targetEmotion) ? targetWeight : 0f;

                    if (Mathf.Abs(startWeight - endWeight) > 1f)
                    {
                        float elapsed = 0f;
                        bool isActivating = mapping.emotion == targetEmotion;

                        while (elapsed < blendDuration)
                        {
                            float t = elapsed / blendDuration;
                            t = t * t * (3f - 2f * t); // smoothstep
                            float weight = Mathf.Lerp(startWeight, endWeight, t);
                            facialMesh.SetBlendShapeWeight(mapping.index, weight);
                            elapsed += Time.deltaTime;
                            yield return null;
                        }

                        facialMesh.SetBlendShapeWeight(mapping.index, endWeight);
                    }
                }
            }
        }

        // ======================================================================
        // Visual Debug
        // ======================================================================

        private void OnValidate()
        {
            if (facialMesh == null)
            {
                // 자동 찾기
                facialMesh = GetComponentInChildren<SkinnedMeshRenderer>();
            }
            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }
        }
    }

    /// <summary>
    /// 감정-블렌드쉐이프 매핑.
    /// </summary>
    [System.Serializable]
    public class EmotionBlendShapeMapping
    {
        public EmotionType emotion = EmotionType.Happy;
        public int index = 0;
        public string blendShapeName = ""; // Inspector 참고용
    }
}
