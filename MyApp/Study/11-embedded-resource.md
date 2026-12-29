# 실행 파일에 파일 넣기 — Resource · Content · pack URI

> 처음 나온 버전 **v0.0.6** (Revision History) · 관련 노트 [08 Lottie](note:08-lottie-basic) · [13 JSON 읽기](note:13-http-json)

## 한 줄 요약

프로그램이 쓰는 파일(JSON, 이미지, STL, md)을 **exe 안에 넣을지(Resource)**, **exe 옆 폴더에 복사할지(Content)** 를 csproj 에서 정합니다. exe 안의 파일은 `pack://` 주소로 읽습니다.

## 왜 필요했나

v0.0.6 에서 버전 이력(Revision History)을 만들면서, 이력을 **DB 가 아니라 파일**로 두기로 했습니다.

- 이력은 "프로그램 코드의 변경 기록" → **소스와 같이 커밋**돼야 함
- DB 를 지워도 이력은 프로그램과 함께 남아야 함

그래서 `Assets/revisions.json` 을 **exe 안에 넣고** 실행 중에 읽습니다.

## 핵심 개념

| csproj 항목 | 파일이 가는 곳 | 읽는 방법 | MyApp 예 |
|---|---|---|---|
| `<Resource Include=...>` | **exe 안** | `pack://application:,,,/MyApp;component/경로` | revisions.json, Lottie JSON, 아이콘 |
| `<Content ... CopyToOutputDirectory=...>` | exe **옆 폴더** | 일반 파일 경로 `AppContext.BaseDirectory` | STL 샘플, 공부 노트 md |
| (없음) | 아무 데도 | — | 넣는 걸 잊은 파일 |

**어떻게 고르나?**
- 바뀌면 안 되고, 꼭 같이 다녀야 함 → **Resource**
- 사용자가 보거나 고를 수 있어야 함 (업로드 대화상자에서 STL 고르기) / 폴더째 훑어야 함 → **Content**

**pack URI 읽는 법**

```
pack://application:,,,/MyApp;component/Assets/revisions.json
        └ 이 앱 ┘     └어셈블리┘└ 고정 ┘ └ 프로젝트 안 경로 ┘
```

## 이 앱에서 따라가기

1. **exe 안에 넣기** — [csproj 의 revisions.json](src:MyApp.csproj#Assets%5Crevisions.json)
2. **pack 경로** — [RevisionStore.ResourcePath](src:Data/RevisionStore.cs#private+const+string+ResourcePath)
3. **스트림으로 열기** — [Application.GetResourceStream](src:Data/RevisionStore.cs#Application.GetResourceStream)
4. **JSON → 객체** — [JsonSerializer.Deserialize](src:Data/RevisionStore.cs#JsonSerializer.Deserialize) : JSON 의 `"version"` 이 `RevisionModel.Version` 으로 (대소문자 무시 옵션).
5. **옆 폴더로 복사하는 쪽** — [Content Include](src:MyApp.csproj#Content+Include) → 코드에서는 [ModelStore.BundledFolder](src:Data/ModelStore.cs#BundledFolder+=%3E) 처럼 `AppContext.BaseDirectory` 기준으로 찾습니다.
6. **공부 노트도 Content** — [StudyLibrary.NotesFolder](src:Core/StudyLibrary.cs#NotesFolder) : 폴더의 md 를 전부 훑어야 해서 Content 로 했습니다 (Resource 는 폴더 목록을 얻기 어려움).

## 흔한 실수

- **파일만 만들고 csproj 등록을 잊음** → 개발 PC 에서는 되는데 배포하면 없음 / 아예 안 보임.
- **pack 경로의 어셈블리 이름이 틀림** (`;component` 앞) → 조용히 실패.
- **Content 인데 PreserveNewest 를 빼먹음** → 출력 폴더로 복사가 안 됨.
- **Resource 파일을 실행 중에 고치려 함** → exe 안이라 못 고칩니다. 바뀌어야 하는 파일은 `%LOCALAPPDATA%`(settings.json 처럼).

## 직접 해 보기

1. `Assets/hello.txt` 를 Resource 로 넣고, 대시보드에 그 내용을 띄워 보세요 (`Application.GetResourceStream` + `StreamReader`).
2. 빌드 후 `bin\Debug\net8.0-windows` 폴더를 열어 `Study\`, `Assets\3D\` 는 있고 `revisions.json` 은 없는 걸 확인하세요. (revisions.json 은 exe 안에 있음)

## 자가 점검

1. revisions.json 을 Resource 로 둔 이유는?
2. 공부 노트를 Content 로 둔 이유는?

### 정답

1. 프로그램 버전과 한 몸이어야 하고 실행 중 바뀌면 안 되기 때문.
2. 폴더 안의 md 를 전부 목록으로 훑어야 하고, 업로드 대화상자처럼 실제 파일 경로가 편하기 때문.
