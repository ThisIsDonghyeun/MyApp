# RAG — 내 기록을 찾아서 모델에게 같이 주기 (BM25 · 바이그램)

> 처음 나온 버전 **v0.2.7** (AI 공부 도우미) · 먼저 읽기 [30 LLamaSharp](note:30-local-llm-llamasharp) · [18 초성 검색](note:18-hangul-search)

## 한 줄 요약

모델은 **내 공부 기록을 모릅니다**. 그래서 질문과 가까운 기록을 **먼저 찾아서(Retrieval)** 프롬프트에 붙여 주고, 모델은 그걸 읽고 **답을 씁니다(Generation)**. 이 흐름을 **RAG** 라고 합니다. 찾는 방법은 검색 엔진의 고전 **BM25**.

## 왜 필요했나

- 모델에게 "내가 공부한 비동기 기록 찾아 줘" 라고만 하면, 기록을 본 적이 없으니 **지어냅니다**.
- 기록 전체를 프롬프트에 넣으면? CPU 에서는 프롬프트 1,000 토큰을 읽는 데만 수십 초 → 전부는 불가능.
- → **질문과 가까운 몇 개만** 골라서 넣어야 합니다.

## 핵심 개념

### 흐름 ([AI 에게 묻기])

```
질문 ──▶ ① 모델: 검색어 넓히기 ("비동기, async, Task.Run …")   ← 짧은 답, 온도 0
     ──▶ ② BM25: 질문 + 넓힌 검색어로 기록 점수 매기기 → 위 4개
     ──▶ ③ 모델: [기록] 4개 + [질문] → 근거 번호 [1] 을 붙여 답
```

①이 필요한 이유: 질문은 "화면이 안 멈추게" 인데 기록에는 "UI 스레드", "Task.Run" 이라고 써 있을 수 있음. 글자가 안 겹치면 ②가 못 찾습니다.

### BM25 한 줄

점수 = Σ (그 말이 **드문 정도** IDF) × (이 기록에 **자주 나오는 정도**, 긴 기록은 조금 깎음)

- "하는", "에서" 처럼 거의 모든 기록에 있는 말 → IDF 가 낮아 점수에 거의 안 보탬
- "바인딩", "async" 처럼 몇 기록에만 있는 말 → IDF 가 높음
- 같은 말이 10번 나와도 점수가 10배가 되지 않게 꺾임(K1), 긴 기록이 유리하지 않게 길이 보정(B)

### 한국어는 바이그램

조사 때문에 단어가 안 맞습니다: "비동기**로**" ≠ "비동기**는**". 글자 두 개씩 자르면

```
비동기로 → 비동, 동기, 기로
비동기는 → 비동, 동기, 기는      → "비동", "동기" 가 겹침
```

그래도 "멈추**게**" ↔ "멈**춤**" 은 바이그램이 하나도 안 겹칩니다(멈추 ≠ 멈춤) → **한 글자 토큰도 넣되 점수는 0.3배**.

### 의미 검색(임베딩)은 왜 안 썼나

문장을 숫자 벡터로 바꿔 "뜻이 가까운" 기록을 찾는 방법도 있지만, 모델을 하나 더 받아야 하고 기록마다 CPU 계산이 필요합니다. 이 앱은 **바로 되는 BM25 + 모델이 검색어를 넓혀 주는 방식**으로 단순하게 갔습니다. (공부 계획: 다음 단계로 임베딩)

## 이 앱에서 따라가기

1. **찾기** — [Search](src:Core/StudySearch.cs#public+static+List%3CAiHit%3E+Search) : 토큰 세기 → [IDF](src:Core/StudySearch.cs#Math.Log%281+%2B+%28docs.Count) → 점수
2. **바이그램 + 한 글자** — [Tokens](src:Core/StudySearch.cs#public+static+IEnumerable%3Cstring%3E+Tokens), [UnigramWeight](src:Core/StudySearch.cs#private+const+double+UnigramWeight)
3. **약한 결과 버리기** — [1등의 15%](src:Core/StudySearch.cs#best+*+0.15)
4. **관련 기록** — [Related](src:Core/StudySearch.cs#public+static+List%3CAiHit%3E+Related) : 기록 자체(제목 + 앞부분)를 질문처럼 써서 찾기. 모델 없이 바로
5. **흐름 ①②③** — [Ask](src:ViewModels/StudyAiViewModel.cs#private+async+Task+Ask)
6. **프롬프트에 붙이기** — [AiPrompts.Answer](src:Core/AiPrompts.cs#public+static+string+Answer) (글자 수 예산을 기록 수로 나눠 자름), 검색어 읽기 [ParseKeywords](src:Core/AiPrompts.cs#public+static+List%3Cstring%3E+ParseKeywords)

## 흔한 실수 (이번에 겪은 것)

- **"화면이 안 멈추게 …" 로 "UI 멈춤 막기" 기록을 못 찾음** → 바이그램이 안 겹침. 한 글자 토큰(낮은 무게)으로 보완했고, 그래도 못 찾는 건 ①(검색어 넓히기)의 몫.
- **한 글자 토큰을 넣었더니 상관없는 기록이 줄줄이** → 1등 점수의 15% 미만은 버림.
- **근거 없이 답하게 둠** → 모델이 지어냄. 프롬프트에 "기록에 없으면 '기록에서 찾지 못했어요' 라고 먼저 말해" + 근거 번호 [1] 을 요구.

## 직접 해 보기

1. [AI 도우미]에서 같은 질문으로 [찾기](모델 없음)와 [AI 에게 묻기]의 결과 목록을 비교해 보세요. 넓힌 검색어 칩이 어떤 기록을 더 찾아 줬나요?
2. `UnigramWeight` 를 0 으로 바꾸고 "멈추게" 로 찾아 보세요.
3. 제목을 두 번 넣는 [DocTokens](src:Core/StudySearch.cs#private+static+IEnumerable%3Cstring%3E+DocTokens) 에서 제목을 한 번만 넣으면 순위가 어떻게 바뀌나요?

## 자가 점검

1. RAG 의 R 과 G 는 이 앱에서 각각 어느 파일이 하나요?
2. IDF 가 없으면 어떤 기록이 위로 올라올까요?
3. 프롬프트에 기록을 4개만, 그것도 잘라서 넣는 이유는?

### 정답

1. R = `Core/StudySearch.cs` (BM25), G = `Services/LocalLlmService.cs` (모델). 둘을 잇는 건 `Core/AiPrompts.cs`.
2. "하는", "있다" 처럼 흔한 말이 많이 들어간 **긴 기록**.
3. CPU 에서는 프롬프트 토큰을 다 읽어야 첫 글자가 나오고(수십 초), 문맥 크기(4096)도 넘지 않아야 하므로.
