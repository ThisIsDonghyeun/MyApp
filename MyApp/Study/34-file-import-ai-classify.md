# 파일에서 글자 뽑기 · AI 로 분류하기 — docx 는 zip · 인코딩 · prefill · 끌어다 놓기

> 처음 나온 버전 **v0.2.9** (AI 공부 관리) · 먼저 읽기 [30 LLamaSharp](note:30-local-llm-llamasharp) · [31 RAG 와 BM25](note:31-rag-bm25-search)

## 한 줄 요약

**docx · pptx · xlsx · hwpx 는 사실 zip 파일**이고 안에 XML 이 들어 있어서, zip 을 열고 글자 요소만 읽으면 라이브러리 없이 본문을 뽑을 수 있습니다. 뽑은 글은 **BM25 로 비슷한 항목을 먼저 추천**하고, 모델에게는 **번호 목록에서 고르게** 하고, 답의 첫머리를 **"제목:" 으로 미리 써 두면(prefill)** 작은 모델도 형식을 잘 지킵니다.

## 왜 필요했나

"어떤 파일이든 올리면 AI 를 거쳐 내 공부 기록에 추가되게. 카테고리를 안 골라도 AI 가 맞춰 넣거나 새 카테고리를 제안" →
① 파일마다 글자를 꺼내는 방법이 다르고 ② 모델이 "어느 항목?" 을 안정적으로 답해야 하고 ③ 사람이 확인할 기회도 있어야 합니다.

AI 를 **역할별로 나눴습니다** (모델은 하나를 같이 씀):

| 역할 | 화면 | 프롬프트 |
|---|---|---|
| ① 공부 도움형 | AI 공부 도우미 (찾기 · 요약 · 복습 문제) | `Core/AiPrompts.cs` |
| ② 공부 관리형 | AI 공부 관리 (파일 → 기록) | `Core/AiManagePrompts.cs` |
| ③ 앱 관리형 | (계획 중) | |

## 핵심 개념

### Office 파일 = zip + XML

`보고서.docx` 의 이름을 `보고서.zip` 으로 바꿔 열어 보면:

```
word/document.xml        ← 본문. <w:p>(문단) 안에 <w:t>(글자)
ppt/slides/slide1.xml    ← 슬라이드. <a:p> 안에 <a:t>
xl/sharedStrings.xml     ← 엑셀의 글자는 여기 한 번씩만, 칸(<c t="s"><v>3</v>)은 번호로 가리킴
Contents/section0.xml    ← 한글 hwpx. <hp:p> 안에 <hp:t>
```

옛 형식(doc · ppt · xls · hwp)은 zip 이 아닌 이진 형식이라 이 방법이 안 됩니다 → "새 형식으로 저장" 안내.
**PDF** 는 글자가 "좌표 + 글꼴 번호" 로 흩어져 있어서 직접 읽기 어렵습니다 → PdfPig 라이브러리.

### 인코딩 — 메모장 파일이 깨지는 이유

한국어 Windows 의 옛 메모장 파일은 UTF-8 이 아니라 **CP949** 입니다. .NET 8 은 기본으로 UTF-8/UTF-16 만 알아서 `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)` 를 한 번 해야 949 를 씁니다.
순서: BOM 이 있으면 그대로 → UTF-8 로 **엄격하게**(`throwOnInvalidBytes`) 읽어 보고 → 깨지면 CP949.

### 작은 모델에게 "분류" 시키는 요령

1. **먼저 BM25 로 후보를 좁힌다** — 모델 없이 바로. 이 결과가 기본값이라 AI 가 엉뚱한 답을 해도 버틸 수 있음
2. **번호로 고르게 한다** — "WPF › MVVM" 을 그대로 쓰라고 하면 철자를 틀리기 쉬움. `위치: 2` 는 틀리기 어려움
3. **출력 모양을 정해 둔다** — `제목: / 위치: / 이유: / 키워드: / --- / 본문` → 코드가 줄 단위로 읽음
4. **prefill** — 답의 첫머리 `제목:` 을 프롬프트 끝(assistant 차례)에 미리 써 두면, 모델은 "이어 쓰기" 만 하므로 형식을 건너뛰지 않음
5. **"없음" 도 번호로 고를 수 있게** — `0. 주제가 같은 후보 없음 → 새 항목`. 고를 수 있는 '없음' 이 없으면 모델은 주제가 달라도 아무 번호나 고른다
6. **두루뭉술한 칸('기본')은 후보에서 빼기** — 있으면 모델이 거기로 다 넣어 버려서 새 항목을 제안하지 않음
7. **사람이 마지막에 확인** — 넣을 곳 · 제목 · 노트를 고치고 [이대로 저장] / [모두 저장]

### 엑셀 탭(시트)마다 따로 (v0.3.0)

한 파일에 "WPF 바인딩", "센서 통신", "SQL 기초" 탭이 섞여 있으면, 파일 하나 = 기록 하나로는 어느 항목에도 맞지 않습니다 → 탭마다 한 줄로 나눠 **따로 분류 · 정리 · 저장**.

탭 순서 · 이름 · 숨김은 `xl/workbook.xml` 에 있고, 실제 시트 파일은 관계 파일로 찾아갑니다:

```
workbook.xml          <sheet name="SQL 기초" state="visible" r:id="rId3"/>
_rels/workbook.xml.rels  <Relationship Id="rId3" Target="worksheets/sheet3.xml"/>
```

`sheet1.xml` 이 꼭 첫 탭은 아닙니다 (탭 순서를 바꾸면 달라짐). 빈 탭 · 숨긴 탭(`state="hidden"`)은 뺍니다.

## 이 앱에서 따라가기

1. **역할 나눔** — [AiManagePrompts 맨 위](src:Core/AiManagePrompts.cs#①+공부+도움형), 메뉴 [AI 공부 관리](src:Core/MenuCatalog.cs#AI+공부+관리)
2. **확장자별 읽기** — [ReadByKind](src:Core/FileTextReader.cs#private+static+FileText+ReadByKind), [ReadDocx](src:Core/FileTextReader.cs#private+static+FileText+ReadDocx), [ReadPptx](src:Core/FileTextReader.cs#private+static+FileText+ReadPptx) (발표자 노트는 [_rels 관계 파일](src:Core/FileTextReader.cs#private+static+string%3F+NotesPathOf)로 찾음), [ReadXlsx](src:Core/FileTextReader.cs#private+static+FileText+ReadXlsx), [ReadPdf](src:Core/FileTextReader.cs#private+static+FileText+ReadPdf)
3. **인코딩** — [RegisterProvider](src:Core/FileTextReader.cs#Encoding.RegisterProvider), [DecodeText](src:Core/FileTextReader.cs#private+static+string+DecodeText)
4. **항목 추천 (모델 없이)** — [SuggestTopics](src:Core/StudySearch.cs#public+static+List%3CTopicSuggestion%3E+SuggestTopics)
5. **프롬프트 · prefill · 읽기** — [Import](src:Core/AiManagePrompts.cs#public+static+string+Import), [Prefill](src:Core/AiManagePrompts.cs#public+const+string+Prefill), [GenerateAsync 의 prefill](src:Services/LocalLlmService.cs#BuildPrompt%28weights,+system,+user%29+%2B+prefill), [ParseImport](src:Core/AiManagePrompts.cs#public+static+ImportPlan+ParseImport)
6. **답을 화면 값으로 (엉뚱한 답 막기)** — [Apply](src:ViewModels/StudyManageAiViewModel.cs#private+void+Apply)
7. **한 번에 하나씩 정리** — [ProcessQueueAsync](src:ViewModels/StudyManageAiViewModel.cs#private+async+Task+ProcessQueueAsync)
8. **끌어다 놓기** — [OnDrop](src:Views/StudyManageAiView.xaml.cs#private+void+OnDrop) (`AllowDrop="True"` + `DataFormats.FileDrop`)
9. **모델 카드를 여러 화면이 같이** — [AiModelCard](src:Views/AiModelCard.xaml.cs#public+partial+class+AiModelCard)
10. **탭별로 나누기** — 시트 찾기 [VisibleSheets](src:Core/FileTextReader.cs#private+static+List%3C%28string+Name,+string+Path%29%3E+VisibleSheets), 목록에서 나누기 [SplitIntoSheets](src:ViewModels/StudyManageAiViewModel.cs#private+List%3CAiImportItem%3E+SplitIntoSheets)
11. **'없음' 번호 · '기본' 빼기** — [0번 후보](src:Core/AiManagePrompts.cs#0.+주제가+같은+후보+없음), [기본 항목 빼기](src:ViewModels/StudyManageAiViewModel.cs#t.Name+!=+MenuCatalog.DefaultTopicName)

## 흔한 실수 (이번에 실제로 겪은 것)

- **`while (reader.Read())` 안에서 `ReadElementContentAsString()`** — 이 메서드는 끝 태그 **다음 노드로 이미 넘어가 있는데**, 반복문이 `Read()` 를 또 불러 노드 하나를 건너뜁니다. 엑셀 `<si><t>글자</t></si>` 에서 `</si>` 를 놓쳐 공유 글자 목록이 텅 비는 문제가 생길 뻔했음 → `while (!reader.EOF)` + 읽었으면 `continue`.
- **작은 모델이 형식을 무시** — 0.5B 모델은 "제목: … 위치: …" 를 건너뛰고 바로 `## 핵심 요약` 부터 썼습니다 → prefill 로 해결 (제목 · 이유 · 키워드를 읽게 됨).
- **모델이 본문 뒤에 프롬프트를 되풀이** — 두 번째 `---` 에서 자르고, `RepeatPenalty` 로 되풀이를 줄임.
- **`**제목**: …` 처럼 굵게** — `*` 를 지우고 읽기.
- **약한 추천** — 기록과 우연히 한두 글자 겹친 항목(점수 0.3)을 추천 → 점수 1 미만은 버려서 "새 항목 제안" 으로 가게.
- **`~$보고서.docx`** — Office 가 파일을 여는 동안 만드는 임시 파일. 폴더째 넣을 때 빼기.
- **(v0.3.0, 7B 로 실제 시험) SQL 탭이 'WPF › MVVM' 으로** — 모델 스스로 "관련이 없으나 …" 라고 쓰면서도 번호를 골랐음 → `0 = 없음` 을 만들고 새 항목은 따로 한 줄(`새 항목:`)로.
- **센서 · SQL 탭에 'WPF › Tips' 추천** — 긴 글을 질문으로 쓰면 **한 글자 토큰**의 우연 일치가 쌓임 → 항목 추천은 한 글자 토큰을 끔([unigrams: false](src:Core/StudySearch.cs#unigrams:+false)). 짧은 질문 찾기는 그대로.

## 직접 해 보기

1. 아무 docx 의 확장자를 zip 으로 바꿔 열고 `word/document.xml` 을 메모장으로 보세요. `<w:t>` 가 보이나요?
2. [Prefill](src:Core/AiManagePrompts.cs#public+const+string+Prefill) 을 빈 문자열로 바꾸고 같은 파일을 정리해 보세요. 제목 · 위치가 잘 나오나요?
3. `SuggestTopics` 의 `score < 1.0` 을 0 으로 바꾸면 추천 칩이 어떻게 달라지나요?

## 자가 점검

1. xlsx 에서 칸의 값이 "3" 인데 화면에는 "온도센서" 가 보이는 이유는?
2. 모델에게 항목 이름 대신 번호로 답하게 한 이유는?
3. prefill 은 프롬프트의 어디에 붙나요?

### 정답

1. 그 칸이 `t="s"` (공유 문자열) 이고, 3 은 `xl/sharedStrings.xml` 의 4번째(0부터) 글자를 가리키는 번호라서.
2. 번호는 짧고 틀리기 어렵고, 코드가 목록에서 바로 찾을 수 있어서 (이름은 철자 · 띄어쓰기 · 기호를 틀리기 쉬움).
3. 채팅 틀을 적용한 프롬프트의 맨 끝, 즉 `<|im_start|>assistant` 다음 — 모델이 쓸 답의 첫머리.
