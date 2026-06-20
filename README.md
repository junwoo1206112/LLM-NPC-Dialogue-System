# LLM NPC Dialogue System 🤖💬 v2.0

> OpenAI API 기반 Unity NPC 대화 시스템 — 이제 다중 NPC 채팅, TTS 음성, 감정 표현까지!

![Unity Version](https://img.shields.io/badge/Unity-2022.3%2B-blueviolet)
![License](https://img.shields.io/badge/license-MIT-green)
![Version](https://img.shields.io/badge/version-2.0.0-success)

---

## ✨ Features

| 기능 | v1 | v2 |
|------|:--:|:--:|
| **🧠 LLM 기반 NPC 대화** | ✅ | ✅ |
| **⚡ SSE 스트리밍** | ⚠️ Poll 기반 | ✅ DownloadHandlerScript |
| **🔧 Newtonsoft.Json** | ❌ 수동 문자열 | ✅ |
| **🎭 NPC 프로필 (ScriptableObject)** | ✅ 기본 | ✅ + 음성/감정 설정 |
| **📋 구조화 출력 (Structured Outputs)** | ❌ | ✅ JSON Schema |
| **👥 다중 NPC 그룹 채팅** | ❌ | ✅ GroupChatDirector |
| **🔊 TTS 음성 출력** | ❌ | ✅ OpenAI TTS |
| **🎭 감정 표현 (Blend Shape)** | ❌ | ✅ NPCEmotionController |
| **🕺 제스처 애니메이션** | ❌ | ✅ Mecanim 연동 |
| **🏗️ 코루틴 기반** | ❌ async void | ✅ Coroutines |

---

## 🚀 설치

**Unity Package Manager → Add package from git URL:**
```
https://github.com/junwoo1206112/LLM-NPC-Dialogue-System.git?path=Packages/com.junwoo.llm-npc-dialogue
```

의존성: `Newtonsoft.Json` (자동 포함), `TextMeshPro` (자동 포함)

---

## 🎮 빠른 시작

### 단일 NPC

1. **NPC Profile 생성**: `우클릭 → Create → LLM NPC Dialogue → NPC Profile`
2. **Inspector 설정**: 이름, System Prompt, 감정/음성 옵션
3. **NPC 오브젝트**: `NPCDialogueManager` 컴포넌트 추가 → Profile + API Key 연결
4. **UI**: `SampleDialogueUI`로 채팅 UI 구성
5. **실행!**

### 다중 NPC 그룹 채팅

1. 각 NPC마다 `NPCDialogueManager` 구성
2. 빈 GameObject에 `GroupChatDirector` 추가
3. Inspector에서 NPC 등록 (NPCAgent 목록)
4. `GroupChatDirector.SendPlayerMessage()` 호출

### TTS 음성 활성화

1. NPC에 `NPCVoiceController` 추가 (AudioSource 자동 생성)
2. NPC Profile에서 `Enable TTS = true` 설정
3. Voice 선택 (alloy / echo / fable / onyx / nova / shimmer)

### 감정 표현 활성화

1. NPC에 `NPCEmotionController` 추가
2. SkinnedMeshRenderer (블렌드 쉐이프) 연결
3. NPC Profile에서 `Enable Emotion Expression = true` 설정
4. NPC Profile에서 `Use Structured Output = true` 설정 (LLM이 감정 정보 반환)

---

## 🏗 아키텍처 (v2)

```
┌────────────────────────────────────────────────────────────┐
│                      SampleDialogueUI                       │
│              (UGUI 채팅 UI - 단일/그룹 모두 지원)              │
└──────────────────────┬─────────────────────────────────────┘
                       │ events
┌──────────────────────▼─────────────────────────────────────┐
│  ┌──────────────────────────────────────────────────────┐  │
│  │              GroupChatDirector                        │  │
│  │         (다중 NPC 채팅 오케스트레이터)                  │  │
│  │  ┌──────────┐ ┌──────────┐ ┌──────────────────────┐  │  │
│  │  │NPCAgent 1│ │NPCAgent 2│ │Shared Conversation   │  │  │
│  │  │          │ │          │ │+ Shared LLMClient     │  │  │
│  │  └────┬─────┘ └────┬─────┘ └──────────────────────┘  │  │
│  └───────┼─────────────┼────────────────────────────────┘  │
│          │             │                                    │
│  ┌───────▼─────────────▼────────────────────────────────┐  │
│  │              NPCDialogueManager (per NPC)             │  │
│  │  ┌────────────┐ ┌────────────┐ ┌──────────────────┐  │  │
│  │  │NPCProfile  │ │Conversation│ │   LLMClient      │  │  │
│  │  │(Scriptable)│ │  History   │ │(Newtonsoft+SSE)  │  │  │
│  │  └──────┬─────┘ └────────────┘ └──────────────────┘  │  │
│  └─────────┼─────────────────────────────────────────────┘  │
│            │                                                 │
│  ┌─────────▼─────────────────────────────────────────────┐  │
│  │  NPCVoiceController  │  NPCEmotionController          │  │
│  │  (OpenAI TTS)        │  (Blend Shapes + Animator)     │  │
│  └──────────────────────┴────────────────────────────────┘  │
└──────────────────────────────────────────────────────────────┘
```

---

## 📦 패키지 구성

```
Runtime/
├── NPCProfile.cs              NPC 설정 ScriptableObject (v2)
├── LLMNPCResponse.cs          구조화 응답 + 파서 + EmotionType
├── LLMClient.cs               OpenAI API 클라이언트 (Newtonsoft + SSE)
├── ConversationHistory.cs     대화 기록 + 다중 화자 지원
├── NPCDialogueManager.cs      대화 컨트롤러 (통합 버전)
├── GroupChatDirector.cs       다중 NPC 채팅 디렉터
├── NPCAgent.cs                개별 NPC 에이전트
├── NPCVoiceController.cs      TTS 음성 컨트롤러
├── NPCEmotionController.cs    감정/애니메이션 컨트롤러
└── UnityMainThreadDispatcher.cs [DEPRECATED]

Editor/
└── NPCProfileEditor.cs       커스텀 인스펙터 (v2 업데이트)

Samples~/BasicDialogue/
└── Scripts/SampleDialogueUI.cs  UGUI 채팅 UI (v2)
```

---

## 🎭 NPC 프리셋 (5종)

| 프리셋 | 말투 | Temperature | 기본 감정 |
|--------|------|:-----------:|:---------:|
| 🌾 친절한 마을 NPC | 따뜻하고 친근함 | 0.7 | 😊 Happy |
| 🔮 수수께끼의 현자 | 은유적, 신비로움 | 0.9 | 🤔 Thoughtful |
| 🗡️ 장난꾸러기 도적 | 재치있고 장난기 | 1.0 | 🤩 Excited |
| ⚔️ 엄숙한 기사 | 격식있고 품위있음 | 0.5 | 🗿 Neutral |
| 💰 상인 | 활기차고 계산적 | 0.8 | 😊 Happy |

---

## 🔊 TTS 음성 옵션

| Voice | 특징 | 추천 |
|-------|------|------|
| `alloy` | 중립적, 다재다능 | 기본 |
| `echo` | 낮고 차분한 | 현자, 기사 |
| `fable` | 밝고 경쾌한 | 상인 |
| `onyx` | 깊고 강한 | 악역, 보스 |
| `nova` | 부드러운 여성 | 친절한 NPC |
| `shimmer` | 맑은 여성 | 요정, 엘프 |

---

## 🎯 Structured Output (JSON Schema)

NPC 응답을 구조화된 JSON으로 받으면 감정/애니메이션을 자동으로 처리할 수 있습니다:

```json
{
  "speaker": "npc_merchant",
  "target": "player",
  "dialogue": "Welcome to my shop!",
  "emotion": "happy",
  "animation": "wave",
  "next_speaker": null,
  "internal_thought": "Another customer..."
}
```

**활성화**: NPC Profile → `Use Structured Output = true`

---

## 📋 Requirements

- Unity 2022.3+
- Newtonsoft Json (package dependency)
- TextMeshPro (package dependency)
- OpenAI API Key ([platform.openai.com](https://platform.openai.com/api-keys))

---

## 📜 라이선스

MIT License — 자유롭게 사용/수정/배포하세요.

---

## 👨‍💻 제작

**Junwoo Kim** — Game & AI Developer

[GitHub](https://github.com/junwoo1206112) | [Portfolio](http://164.68.110.20)
