# LLM NPC Dialogue System

Unity 게임에서 사용할 수 있는 LLM 기반 NPC 대화 시스템 패키지입니다.
NPC별 프로필, 대화 기록, 스트리밍 응답, 구조화된 JSON 응답, 감정 표현, TTS, 다중 NPC 대화 흐름을 하나의 Unity 패키지 구조로 정리했습니다.

## 포트폴리오 핵심

- Unity Package 형태의 게임 AI 시스템
- NPC별 `ScriptableObject` 프로필 관리
- OpenAI Chat API 기반 스트리밍 대화
- Structured Output 기반 감정/애니메이션 정보 파싱
- 다중 NPC 그룹 채팅 디렉터
- TTS 음성 출력과 Blend Shape 기반 감정 표현 확장
- 샘플 UGUI 대화 UI 포함

## 주요 구현

| 영역 | 구현 내용 |
|---|---|
| Dialogue | `NPCDialogueManager`, 대화 상태머신, 응답 이벤트 |
| LLM Client | OpenAI API 요청, 스트리밍 응답 처리 |
| Profile | NPC 이름, 성격, 시스템 프롬프트, 모델 파라미터 관리 |
| Memory | 대화 기록 저장과 최대 대화 쌍 제한 |
| Group Chat | 여러 NPC가 순차적으로 응답하는 대화 디렉터 |
| Expression | 감정 타입, 제스처, Blend Shape/Animator 연동 |
| Voice | OpenAI TTS 기반 NPC 음성 출력 |
| Emotional State | 신뢰·호감·불안·분노·사건 기억을 누적하고 다음 대화의 LLM 문맥에 반영 |

## 설치 방법

Unity Package Manager에서 `Add package from git URL`을 선택한 뒤 아래 주소를 입력합니다.

```text
https://github.com/junwoo1206112/LLM-NPC-Dialogue-System.git?path=Packages/com.junwoo.llm-npc-dialogue
```

## 빠른 시작

1. Unity 2022.3 이상 프로젝트를 엽니다.
2. Package Manager로 패키지를 설치합니다.
3. `Create > LLM NPC Dialogue > NPC Profile`에서 NPC 프로필을 만듭니다.
4. NPC GameObject에 `NPCDialogueManager`를 추가합니다.
5. Inspector에서 NPC Profile과 API Key를 연결합니다.
6. 샘플 UI 또는 직접 만든 UI에서 `SendMessage()`를 호출합니다.

## 누적 감정과 기억 사용하기

NPC GameObject에 `NPCEmotionalState`를 추가하고 `NPCDialogueManager`의 **Emotional State** 슬롯에 연결합니다. 이 컴포넌트는 신뢰, 호감, 불안, 분노와 최근 사건 기억을 관리합니다. 수치는 게임 로직이 결정하므로 LLM이 임의로 관계도를 조작하지 않습니다.

```csharp
dialogueManager.RecordInteraction(
    NPCEmotionalState.InteractionType.KeptPromise,
    "플레이어가 약속한 약초를 가져왔다.");
```

각 상호작용 후 상태와 기억은 다음 대화의 시스템 문맥에 주입됩니다. 따라서 같은 NPC라도 도움을 받으면 더 협조적이 되고, 거짓말·모욕·위협을 기억하면 불신하거나 경계하는 반응을 보입니다. `persistWithPlayerPrefs`를 켜면 게임 재시작 후에도 상태를 유지합니다.

## 대표 코드

- `Packages/com.junwoo.llm-npc-dialogue/Runtime/NPCDialogueManager.cs`
  NPC 대화 상태, 이벤트, 프로필 동기화, 구조화 응답 처리의 중심 클래스입니다.

- `Packages/com.junwoo.llm-npc-dialogue/Runtime/LLMClient.cs`
  OpenAI API 요청과 스트리밍 응답을 담당합니다.

- `Packages/com.junwoo.llm-npc-dialogue/Runtime/NPCProfile.cs`
  NPC 이름, 설명, 시스템 프롬프트, 모델 설정, 감정/TTS 옵션을 관리합니다.

- `Packages/com.junwoo.llm-npc-dialogue/Runtime/GroupChatDirector.cs`
  여러 NPC가 같은 대화 맥락에서 순차적으로 응답하도록 조율합니다.

## Structured Output 예시

```json
{
  "speaker": "npc_merchant",
  "target": "player",
  "dialogue": "Welcome to my shop!",
  "emotion": "happy",
  "animation": "wave",
  "next_speaker": null,
  "internal_thought": "Another customer arrived."
}
```

이 구조를 사용하면 NPC 대사뿐 아니라 감정, 제스처, 다음 화자까지 게임 로직과 연결할 수 있습니다.

## 포트폴리오에서 강조할 점

이 프로젝트는 게임 개발과 AI 활용 능력을 동시에 보여주는 보조 포트폴리오입니다.
게임 회사에는 `NPC 대화 시스템`, `게임 AI`, `Unity 패키지화`를 강조하고, AI 회사에는 `LLM API 연동`, `구조화 응답`, `서비스형 컴포넌트 설계`를 강조하는 것이 좋습니다.

## 요구 사항

- Unity 2022.3 이상
- Newtonsoft.Json
- TextMeshPro
- OpenAI API Key

## 기술 스택

- Unity
- C#
- OpenAI API
- ScriptableObject
- UGUI
- TTS
