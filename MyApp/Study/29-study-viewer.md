# 공부 노트 화면 — Markdown 보기 · 코드로 이동

> 처음 나온 버전 **v0.2.3** · 먼저 읽기 [05 화면 공장](note:05-page-factory) · [10 의존성 속성](note:10-dependency-attached-property) · [11 Content 파일](note:11-embedded-resource)

## 한 줄 요약

지금 보고 있는 이 화면입니다. md 파일을 **MdXaml** 로 WPF 화면으로 바꾸고, 본문의 `src:` 링크를 누르면 **AvalonEdit** 코드 패널에 실제 소스를 열어 그 줄로 이동합니다.

## 왜 필요했나

"설명만 읽는 것" 보다 "설명을 읽고 바로 그 코드를 보는 것" 이 훨씬 빨리 이해됩니다. 그리고 공부 자료가 앱 밖(별도 문서)에 있으면 버전과 따로 놀기 쉬워서, **Revision History 에 개념이 처음 나온 버전과 노트를 연결**했습니다.

## 핵심 개념

### 노트 파일과 버전 연결

```
MyApp/Study/04-singleton.md         ← 개념 하나 = 파일 하나 (Content 로 출력 폴더에 복사)
Assets/revisions.json
  { "version": "0.0.2", "studies": [ "04-singleton", ... ], ... }   ← 처음 나온 버전
```

### 링크 규칙

| 링크 | 동작 |
|---|---|
| `src:Core/AppHost.cs#public+static+AppHost` | MyApp 프로젝트 기준 파일을 열고, 그 글자가 있는 **첫 줄**로 이동 (`+` = 공백) |
| `note:04-singleton` | 다른 노트로 |
| `https://...` | 브라우저 |

줄 **번호**가 아니라 **글자**로 찾는 이유: 코드를 고치면 줄 번호는 금방 바뀌지만, `public static AppHost Instance` 같은 글자는 잘 안 바뀝니다. 바뀌면 `tools/study/check_links.py` 가 알려 줍니다.

### 바인딩이 안 되는 두 곳 → code-behind

- MdXaml 의 링크 클릭 콜백 `OnHyperLinkClicked` 는 **의존성 속성이 아님** → 바인딩 불가 → 생성자에서 직접 연결.
- AvalonEdit 의 `Text` 도 **일반 속성** → ViewModel 이 `CodeRequested` 이벤트로 알리면 View 가 넣고 줄 이동.

3D 뷰어(노트 19)와 같은 패턴입니다: **"ViewModel 이 결정하고, View 는 바인딩이 안 되는 부분만 손으로 연결".**

### 화면을 만들며 겪은 실수 (노트 10 과 연결)

- Style Setter 에 일반 속성(`ClickAction`)을 넣음 → 스타일 사전이 실패 → 화면이 안 열림.
- 버튼 공통 몸체의 아이콘 바인딩이 잠깐 실패 → 기본값 Visible 로 이상한 아이콘 → `FallbackValue=Collapsed` (노트 24).

## 이 앱에서 따라가기

1. **노트 목록 만들기** — [StudyLibrary 생성자](src:Core/StudyLibrary.cs#public+StudyLibrary) : Study 폴더의 md → 제목(첫 `# ` 줄) → revisions.json 의 버전 연결.
2. **소스 파일 찾기** — [ResolveSource](src:Core/StudyLibrary.cs#ResolveSource) : 솔루션 폴더 밖은 열지 않음.
3. **링크 처리** — [OpenLink](src:ViewModels/StudyViewModel.cs#public+void+OpenLink) → [OpenSource](src:ViewModels/StudyViewModel.cs#private+void+OpenSource) 의 [+ 와 %XX 풀기](src:ViewModels/StudyViewModel.cs#UnescapeDataString%28parts%5B1%5D)
4. **콜백 연결** — [Viewer.OnHyperLinkClicked](src:Views/StudyView.xaml.cs#Viewer.OnHyperLinkClicked)
5. **코드 패널** — [색칠 규칙 고르기](src:Views/StudyView.xaml.cs#HighlightingManager.Instance.GetDefinitionByExtension) , [줄로 이동](src:Views/StudyView.xaml.cs#CodeEditor.ScrollTo)
6. **Markdown 보기** — [MarkdownScrollViewer](src:Views/StudyView.xaml#mdxam:MarkdownScrollViewer)
7. **버전 연결 데이터** — [revisions.json 의 studies](src:Assets/revisions.json#%22studies%22) → Revision History 카드의 노트 칩
8. **링크 검사기** — [check_links.py](src:../tools/study/check_links.py#link+=+re.compile) : `python tools/study/check_links.py`

## 새 노트를 쓸 때

1. `MyApp/Study/NN-주제.md` (같은 틀: 한 줄 요약 → 왜 → 핵심 → 따라가기 → 실수 → 해 보기 → 자가 점검)
2. `revisions.json` 의 그 버전에 `"studies": [ "NN-주제" ]`
3. `python tools/study/check_links.py` 로 링크 확인

## 직접 해 보기

1. `30-my-first-note.md` 를 직접 써 보세요. 아무 코드 줄을 `src:` 링크로 걸고, revisions.json 현재 버전에 연결한 뒤 앱에서 확인!
2. 일부러 없는 글자로 `src:` 링크를 만들고 check_links.py 가 잡아내는지 보세요.

## 자가 점검

1. 줄 번호 대신 글자로 위치를 찾는 장단점은?
2. 이 화면에서 code-behind 를 쓴 두 곳과 그 이유는?

### 정답

1. 장점: 코드가 바뀌어 줄이 밀려도 대부분 그대로 맞음. 단점: 같은 글자가 앞에 또 있으면 첫 번째로 감, 글자가 바뀌면 깨짐(검사기로 찾음).
2. MdXaml 링크 콜백, AvalonEdit Text — 둘 다 의존성 속성이 아니라 바인딩이 안 되기 때문.
