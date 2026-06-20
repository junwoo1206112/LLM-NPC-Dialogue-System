# LLM NPC Dialogue System 🤖💬

> OpenAI API 기반 Unity NPC 대화 시스템. 게임 속 NPC가 LLM과 자연어로 대화합니다.

![Unity Version](https://img.shields.io/badge/Unity-2022.3%2B-blueviolet)
![License](https://img.shields.io/badge/license-MIT-green)
![OpenAI](https://img.shields.io/badge/API-OpenAI%20Compatible-success)

---

## ✨ Features

- **🧠 LLM 기반 NPC 대화** — OpenAI GPT-4o / GPT-4o-mini 등으로 NPC가 자연어 응답
- **🎭 NPC 프로필 시스템** — ScriptableObject로 NPC 성격/말투/지식 설정
- **⚡ 스트리밍 응답** — SSE 실시간 스트리밍으로 타이핑 효과 구현
- **💾 대화 기록 관리** — 슬라이딩 윈도우로 토큰 제한 자동 관리
- **🔌 OpenAI 호환** — OpenAI, DeepSeek, Anthropic 등 모든 OpenAI 호환 API 지원
- **🎨 커스텀 에디터** — 인스펙터에서 NPC 프리셋, System Prompt 미리보기
- **📦 샘플 UI 포함** — 바로 쓸 수 있는 UGUI 채팅 UI 샘플

---

## 🚀 설치

### 방법 1: Unity Package Manager (Git)

1. Unity에서 **Window → Package Manager** 열기
2. **+ → Add package from git URL**
3. 아래 URL 입력:
   ```
   https://github.com/junwoo1206112/LLM-NPC-Dialogue-System.git?path=Packages/com.junwoo.llm-npc-dialogue
   ```

### 방법 2: 수동 설치

1. `Packages/com.junwoo.llm-npc-dialogue/` 폴더를 프로젝트에 복사
2. `Packages/manifest.json`에 추가:
   ```json
   {
     "dependencies": {
       "com.junwoo.llm-npc-dialogue": "file:Packages/com.junwoo.llm-npc-dialogue"
     }
   }
   ```

### 방법 3: Samples Import

1. Package Manager → LLM NPC Dialogue → **Samples** → **Basic Dialogue** Import

---

## 🎮 빠른 시작

### 1. NPC Profile 생성

```
우클릭 → Create → LLM NPC Dialogue → NPC Profile
```

Inspector에서 설정:
- **이름**: NPC 이름
- **System Prompt**: NPC 성격/역할 정의
- **Model**: 사용할 LLM 모델
- **Temperature**: 응답 창의성

> 💡 **프리셋 활용!** Inspecter 하단의 **빠른 프리셋** 버튼으로 NPC 타입을 바로 적용할 수 있습니다.

### 2. NPC 오브젝트 설정

1. 씬에 GameObject 생성 (Cube, Sprite 등)
2. `NPCDialogueManager` 컴포넌트 추가
3. **NPC Profile**에 생성한 프로필 연결
4. **API Key**에 OpenAI API 키 입력

### 3. UI 연결

1. Canvas 생성
2. `SampleDialogueUI` 컴포넌트 추가
3. 각 UI 요소 연결:
   - `NPCDialogueManager` → 2번에서 만든 NPC 매니저
   - 말풍선 프리팹 (Player / NPC)
   - 입력 필드, 버튼 등

### 4. 실행!

```
Play! → 메시지 입력 → NPC가 자연어로 응답!
```

---

## 🏗 아키텍처

```
┌─────────────────────────────────────────────────────────┐
│                   SampleDialogueUI                       │
│              (UGUI 채팅 UI - 선택사항)                     │
└────────────────────────┬────────────────────────────────┘
                         │ events
┌────────────────────────▼────────────────────────────────┐
│                  NPCDialogueManager                      │
│           ┌─────────────────┐  ┌──────────────────┐     │
│           │   NPCProfile     │  │ ConversationHist.│     │
│           │ (ScriptableObj)  │  │ (메시지 기록 관리)│     │
│           └────────┬────────┘  └────────┬─────────┘     │
│                    │                    │                │
│           ┌────────▼────────────────────▼─────────┐     │
│           │           LLMClient                    │     │
│           │     (OpenAI API 통신 / 스트리밍)        │     │
│           └────────────────┬───────────────────────┘     │
└────────────────────────────┼─────────────────────────────┘
                             │ HTTPS / SSE
                    ┌────────▼────────┐
                    │  OpenAI API     │
                    │  (or 호환 API)  │
                    └─────────────────┘
```

### 핵심 컴포넌트

| 컴포넌트 | 설명 |
|----------|------|
| `NPCProfile` | NPC 성격/설정 ScriptableObject |
| `NPCDialogueManager` | 대화 흐름 제어 MonoBehaviour |
| `LLMClient` | OpenAI API 통신 (스트리밍) |
| `ConversationHistory` | 메시지 기록 + 토큰 관리 |
| `SampleDialogueUI` | UGUI 채팅 UI 샘플 |

---

## 🎨 NPC 프리셋

Inspector에서 한 번에 적용 가능한 5가지 NPC 타입:

| 프리셋 | 말투 | Temperature |
|--------|------|:-----------:|
| 🌾 친절한 마을 NPC | 따뜻하고 친근함 | 0.7 |
| 🔮 수수께끼의 현자 | 은유적, 신비로움 | 0.9 |
| 🗡️ 장난꾸러기 도적 | 재치있고 장난기 | 1.0 |
| ⚔️ 엄숙한 기사 | 격식있고 품위있음 | 0.5 |
| 💰 상인 | 활기차고 계산적 | 0.8 |

---

## ⚙️ 고급 설정

### 다른 API 사용 (DeepSeek, Anthropic 등)

```csharp
var manager = npcObject.GetComponent<NPCDialogueManager>();
manager.apiEndpoint = "https://api.deepseek.com/v1/chat/completions";
// 또는
manager.apiEndpoint = "https://api.anthropic.com/v1/messages"; // (Anthropic은 별도 파싱 필요)
```

### 런타임 API 키 설정

```csharp
manager.SetApiKey("sk-your-api-key");
```

### 코드로 NPC 대화 시작

```csharp
// NPC 매니저 찾기
var npc = FindObjectOfType<NPCDialogueManager>();

// 이벤트 구독
npc.OnResponseComplete += (response) => {
    Debug.Log($"NPC: {response}");
};

// 메시지 전송
npc.SendMessage("안녕! 오늘 날씨가 좋다.");
```

### 커스텀 NPC Profile 코드 생성

```csharp
var profile = ScriptableObject.CreateInstance<NPCProfile>();
profile.npcName = "커스텀 NPC";
profile.systemPrompt = "You are a custom NPC...";
profile.model = "gpt-4o";
profile.temperature = 0.8f;
```

---

## 📋 Requirements

- **Unity 2022.3** 이상
- **Newtonsoft Json** (package.json에 자동 포함)
- **TextMeshPro** (package.json에 자동 포함)
- **OpenAI API 키** ([platform.openai.com](https://platform.openai.com/api-keys))

---

## 📜 라이선스

MIT License — 자유롭게 사용/수정/배포하세요.

---

## 👨‍💻 제작

**Junwoo Kim** — Game & AI Developer

[GitHub](https://github.com/junwoo1206112)
