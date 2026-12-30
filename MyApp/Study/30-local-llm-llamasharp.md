# 내 PC 에서 돌리는 언어 모델 — LLamaSharp · GGUF · 토큰 · 채팅 틀

> 처음 나온 버전 **v0.2.7** (AI 공부 도우미) · 먼저 읽기 [27 async/await 심화](note:27-async-await) · 이어서 [31 RAG 와 BM25](note:31-rag-bm25-search)

## 한 줄 요약

**LLamaSharp** 는 C++ 로 된 llama.cpp 를 C# 에서 쓰게 해 주는 포장입니다. **GGUF 파일**(모델 한 개)을 메모리에 올리고, 프롬프트를 **토큰**으로 바꿔 넣으면, 모델이 다음 토큰을 하나씩 만들어 돌려줍니다. 인터넷 API 가 아니라 **내 CPU 가 계산**하므로 기록이 밖으로 나가지 않습니다.

## 왜 필요했나

"공부한 것을 자연어로 찾고, 요약하고, 복습 문제를 만들고 싶다" → 글을 이해하고 새 글을 쓰는 일은 규칙으로 짜기 어렵습니다. 언어 모델이 그 일을 합니다.
클라우드 API 대신 LLamaSharp 를 쓴 이유: 무료 · 오프라인 · 개인 기록이 PC 밖으로 안 나감. 대신 **느립니다** (CPU 7B 모델은 1초에 몇 토큰).

## 핵심 개념

### GGUF 와 양자화

| 말 | 뜻 |
|---|---|
| **7B** | 숫자(가중치) 70억 개짜리 모델. 클수록 똑똑하고 느림 |
| **GGUF** | llama.cpp 가 읽는 파일 형식. 가중치 + 토크나이저 + 채팅 틀이 한 파일에 |
| **Q4_K_M** | 숫자 하나를 16비트 → 약 4비트로 줄인 것(양자화). 크기 ¼, 품질은 조금만 손해 |

그래서 Qwen2.5 7B 가 15GB 대신 **4.7GB** 입니다.

### 토큰과 문맥(Context)

모델은 글자가 아니라 **토큰**(단어 조각) 단위로 읽고 씁니다. 한국어는 대략 한두 글자에 토큰 하나.
**ContextSize**(이 앱 4096) = 한 번에 다룰 수 있는 토큰 수 = **프롬프트 + 답**. 넘치면 잘립니다 → 이 앱은 프롬프트 토큰을 먼저 세어 답 길이를 줄입니다.

### 채팅 틀 (Chat Template)

모델은 "누가 말했는지" 를 특수 토큰으로 구분하도록 학습되어 있습니다. Qwen 은:

```
<|im_start|>system
너는 … 튜터다<|im_end|>
<|im_start|>user
이 기록을 요약해 …<|im_end|>
<|im_start|>assistant
```

마지막 `assistant` 줄까지 넣어 주면 모델이 "이제 내 차례" 로 알고 답을 씁니다. 모델마다 모양이 달라서 **GGUF 안의 틀을 `LLamaTemplate` 이 읽어 만들게** 했습니다.

### 샘플링 온도 (Temperature)

다음 토큰 후보 중 하나를 고를 때 얼마나 모험할지. **0 = 항상 1등**(검색어 뽑기처럼 정답이 정해진 일), **0.4 = 약간 다양**(설명 · 문제 만들기).

### 실행기 (Executor)

`StatelessExecutor` = 부를 때마다 새 문맥으로 시작. 대화 기억이 없어서 "요약" 요청과 "복습 문제" 요청이 서로 섞이지 않습니다. (대화를 이어 가려면 `InteractiveExecutor` + `ChatSession`)

## 이 앱에서 따라가기

1. **패키지** — [LLamaSharp + Backend.Cpu](src:MyApp.csproj#LLamaSharp.Backend.Cpu) (Backend 패키지가 실제 llama.dll 을 가져옴)
2. **받을 모델 목록** — [Presets](src:Services/LocalLlmService.cs#public+static+readonly+AiModelPreset%5B%5D+Presets)
3. **메모리에 올리기** — [EnsureLoadedAsync](src:Services/LocalLlmService.cs#public+async+Task%3Cbool%3E+EnsureLoadedAsync) 의 [ModelParams](src:Services/LocalLlmService.cs#var+parameters+=+new+ModelParams%28path%29) : ContextSize, Threads, GpuLayerCount=0(CPU)
4. **llama.dll 직접 연결** — [PrepareNativeLibrary](src:Services/LocalLlmService.cs#private+static+void+PrepareNativeLibrary) 의 [SetDllImportResolver](src:Services/LocalLlmService.cs#NativeLibrary.SetDllImportResolver) (아래 "흔한 실수" 참고)
5. **채팅 틀** — [BuildPrompt](src:Services/LocalLlmService.cs#private+static+string+BuildPrompt)
6. **토큰 세기 → 답 길이 조절** — [Tokenize](src:Services/LocalLlmService.cs#weights.Tokenize%28prompt)
7. **실행기 + 온도** — [StatelessExecutor](src:Services/LocalLlmService.cs#new+StatelessExecutor%28weights,+_params%29), [DefaultSamplingPipeline](src:Services/LocalLlmService.cs#SamplingPipeline+=+new+DefaultSamplingPipeline)
8. **역할(system) 프롬프트** — [AiPrompts.System](src:Core/AiPrompts.cs#public+const+string+System)

## 흔한 실수 (이번에 실제로 겪은 것)

- **최신 패키지가 .NET 8 을 지원 안 함** — LLamaSharp 1.1.2 는 .NET **11** 라이브러리(System.Text.Json 11 등)를 끌고 와서 "net8.0 은 지원 안 함" 경고가 났습니다. 의존 패키지가 .NET 10(= net8 지원) 인 **0.30.0** 으로 내렸습니다. → 패키지를 올릴 때는 **그 패키지가 끌고 오는 것**까지 봐야 합니다.
- **"native library cannot be correctly loaded"** — net8 에서는 LLamaSharp 의 netstandard2.0 판이 쓰이는데, 이 판은 `runtimes\win-x64\native\avx2\llama.dll` 같은 **하위 폴더를 스스로 못 찾습니다**. DLL 자체는 멀쩡했습니다(직접 `NativeLibrary.Load` 하면 성공). → CPU 가 지원하는 명령어(AVX512/AVX2/AVX)에 맞는 폴더를 골라 직접 올리고, `[DllImport("llama")]` 가 그 핸들을 쓰도록 **DllImportResolver** 를 걸었습니다.
- **`GGML_ASSERT(n_backends > 0) failed`** 로 프로그램이 죽음 — 시험 빌드 폴더에 1.1.2 때 복사된 llama.dll 이 남아 있었습니다. `CopyToOutputDirectory=PreserveNewest` 는 **날짜가 더 새 파일을 덮어쓰지 않아서** 0.30 의 C# 코드 + 1.1.2 의 DLL 이 섞였던 것. → 네이티브 패키지 버전을 바꾸면 출력 폴더의 `runtimes` 를 지우고 다시 빌드.
- **UI 스레드에서 추론** — 토큰 하나에 수백 ms. UI 에서 돌리면 화면이 멈춥니다 → 노트 32.

## 직접 해 보기

1. [AiPrompts.System](src:Core/AiPrompts.cs#public+const+string+System) 에 "답은 반말로" 를 넣고 요약을 다시 만들어 보세요. 역할 프롬프트가 말투를 바꾸는지?
2. 요약의 온도를 0.4 → 1.2 로 올려 같은 요약을 두 번 만들어 보세요. 무엇이 달라지나요?
3. 설정 `Ai.ContextSize` 를 1024 로 줄이고 긴 기록을 요약해 보세요. 어떤 안내가 나오나요?

## 자가 점검

1. 7B Q4_K_M 이 약 4.7GB 인 이유를 계산해 보세요.
2. 채팅 틀을 넣지 않고 글만 넣으면 어떤 일이 생길까요?
3. 검색어 뽑기에 온도 0 을 쓴 이유는?

### 정답

1. 70억 개 × 약 4.5~5비트(양자화 + 일부 층은 더 정밀) ÷ 8 ≈ 4~4.7GB.
2. 모델이 "내 차례" 를 몰라 질문을 이어 쓰거나 엉뚱한 글을 계속 씁니다 (끝 토큰 `<|im_end|>` 도 안 나와서 최대 길이까지).
3. 정해진 형식(단어, 쉼표)이 필요한 일이라 매번 가장 그럴듯한 답이 좋기 때문. 다양할 필요가 없음.
