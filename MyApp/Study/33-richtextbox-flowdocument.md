# RichTextBox · FlowDocument — 형광펜과 글자색, 그리고 "바인딩 안 되는 속성" 감싸기

> 처음 나온 버전 **v0.2.8** (기록 형광펜 · 글자색) · 먼저 읽기 [10 의존성 · 첨부 속성](note:10-dependency-attached-property) · [24 템플릿 값 전달](note:24-template-plumbing)

## 한 줄 요약

`TextBox` 는 글자만, **`RichTextBox`** 는 **FlowDocument**(문단 → 글 조각 Run, 조각마다 색 · 굵기)를 편집합니다. 그런데 `RichTextBox.Document` 는 **의존성 속성이 아니라 바인딩이 안 됩니다** → 바인딩 가능한 속성을 가진 **UserControl 로 감싸서** MVVM 에 붙였습니다.

## 왜 필요했나

"공부한 기록에 형광펜이나 글자 색을 넣고 싶다". 저장 · 검색 · AI 는 지금처럼 **글자만**(Content) 써야 하므로, 서식은 따로 저장합니다.

## 핵심 개념

### FlowDocument 구조

```
FlowDocument
 └ Paragraph (한 줄)
     ├ Run "ViewModel 속성이 바뀌면 "
     ├ Run "PropertyChanged"   Background=노랑, FontWeight=Bold
     └ Run " 이벤트로 …"
```

글자를 선택하고 `Selection.ApplyPropertyValue(Background, 노랑)` 을 부르면 RichTextBox 가 **선택 범위에 맞게 Run 을 쪼개고** 그 부분에만 값을 칠합니다.

### 저장 형식을 직접 정한 이유

FlowDocument 를 XAML 로 통째로 저장(`TextRange.Save`)할 수도 있지만

- 그때 **물려받은 테마 글자색 · 글꼴까지** 같이 저장돼서 다크 테마로 바꾸면 검정 글자가 안 보이고
- 웹에서 붙여 넣은 온갖 서식이 섞입니다.

→ "정해 둔 색 이름 + 굵게" 만 뽑아 **작은 JSON** 으로:

```json
{"v":1,"lines":[[{"t":"ViewModel 속성이 바뀌면 "},{"t":"PropertyChanged","hl":"yellow","b":true}]]}
```

색은 이름(`yellow`, `red`)으로 저장하고, 실제 색은 코드의 팔레트에서 찾으므로 나중에 색을 바꿔도 기록은 그대로입니다.

### "직접 칠한 값" 읽기 — ReadLocalValue

`run.Foreground` 를 읽으면 테마에서 **물려받은** 글자색까지 나와서 "빨강을 칠했는지" 구분이 안 됩니다.
`ReadLocalValue(속성)` 은 **그 요소에 직접 넣은 값만** 돌려주고, 없으면 `UnsetValue`. Run → 감싼 Span → 문단 순으로 올라가며 찾습니다.

### 감싸는 UserControl (RichNoteBox)

| 속성 | 방향 |
|---|---|
| `DocumentJson` | 서식 JSON. 편집 화면은 TwoWay |
| `PlainText` | 글자만(Content). 편집 화면은 TwoWay |
| `IsReadOnly` | 읽기 화면: 글자는 못 고치고 칠하기만 |
| `MarksChangedCommand` | 읽기 화면에서 칠할 때마다 JSON 을 넘겨 저장 |

**무한 반복 막기**: 글자가 바뀜 → 속성 갱신 → "속성이 바뀌었네, 문서 다시 만들자" → 글자가 바뀜 … → `_pushing` 깃발로 "내가 바꾸는 중이면 건너뛰기".
**SetCurrentValue**: 컨트롤 안에서 자기 속성을 바꿀 때 `SetValue` 를 쓰면 바깥에서 걸어 둔 바인딩이 덮일 수 있음 → 값만 바꾸고 바인딩은 살려 두는 `SetCurrentValue`.

## 이 앱에서 따라가기

1. **저장값 ↔ 문서** — [ToDocument](src:Core/RichNoteFormat.cs#public+static+FlowDocument+ToDocument), [FromDocument](src:Core/RichNoteFormat.cs#public+static+%28string+Json,+string+Plain%29+FromDocument)
2. **직접 칠한 값만** — [LocalValue](src:Core/RichNoteFormat.cs#private+static+object%3F+LocalValue) 의 [ReadLocalValue](src:Core/RichNoteFormat.cs#current.ReadLocalValue%28property%29)
3. **바인딩 가능한 속성** — [DocumentJsonProperty](src:Views/RichNoteBox.xaml.cs#public+static+readonly+DependencyProperty+DocumentJsonProperty), [SetCurrentValue](src:Views/RichNoteBox.xaml.cs#SetCurrentValue%28DocumentJsonProperty,+json%29%3B), [반복 막기](src:Views/RichNoteBox.xaml.cs#if+%28!box._pushing%29)
4. **칠하기** — [ApplyPropertyValue](src:Views/RichNoteBox.xaml.cs#Editor.Selection.ApplyPropertyValue%28property,+value%29%3B), 붙여 넣기는 글자만 [AddPastingHandler](src:Views/RichNoteBox.xaml.cs#DataObject.AddPastingHandler%28Editor,+OnPasting%29%3B)
5. **툴바를 눌러도 선택이 보이게** — [IsInactiveSelectionHighlightEnabled](src:Themes/RichNote.xaml#IsInactiveSelectionHighlightEnabled) + 툴바 버튼 `Focusable=False`
6. **DB** — [RichContent 칼럼](src:Data/AppDatabase.cs#ADD+COLUMN+RichContent), 읽기 화면에서 칠하면 [SaveMarks](src:ViewModels/EntryListViewModel.cs#private+async+Task+SaveMarks) (로그인 안 하면 되돌림)

## 흔한 실수 (이번에 겪은 것)

- **MaterialDesign 의 RichTextBox 스타일을 BasedOn** → 글 위에 빈 칸이 생김 (안내 문구 Hint 자리를 비워 둠). 기본 WPF 템플릿을 쓰고 테두리 · 배경만 없앰.
- **`RelativeSource AncestorType=UserControl` 이 자기 자신을 찾을까?** RichNoteBox 도 UserControl 이라 `AncestorLevel=2` 를 넣을 뻔했지만, 조상 찾기는 **부모부터** 시작하므로 기본값(1)이 바깥 화면(EntryListView)입니다.
- **UserControl 루트에 `DataContext = this`** 를 넣으면 바깥에서 건 `{Binding Draft.Content}` 가 RichNoteBox 를 기준으로 찾게 되어 깨집니다 → 루트 DataContext 는 건드리지 않음.

## 직접 해 보기

1. 팔레트([Highlights](src:Core/RichNoteFormat.cs#public+static+readonly+IReadOnlyList%3CRichNoteColor%3E+Highlights))에 보라 형광펜을 하나 추가해 보세요. 툴바에 저절로 생기나요?
2. 기록 하나에 형광펜을 칠하고, DB(myapp.db)의 `Entries.RichContent` 를 열어 JSON 을 확인해 보세요.
3. `SetCurrentValue` 를 `SetValue` 로 바꾸고 편집 화면에서 저장해 보세요. 내용이 저장되나요?

## 자가 점검

1. `RichTextBox.Document` 에 바로 바인딩할 수 없는 이유는?
2. 서식 JSON 이 비어 있는 예전 기록은 어떻게 보이나요?
3. 서식이 있어도 검색과 AI 가 영향을 받지 않는 이유는?

### 정답

1. 일반 CLR 속성이라 바인딩 대상(의존성 속성)이 아니기 때문.
2. `ToDocument(json, plain)` 이 JSON 이 없으면 Content 글자로 문단을 만들어 보여 줌.
3. Content 는 항상 글자만 따로 저장하고(PlainText), 검색 · AI · 미리보기는 Content 만 쓰기 때문.
