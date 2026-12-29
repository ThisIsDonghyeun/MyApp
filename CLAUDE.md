# MyApp

WPF(.NET 8) 공부용 앱. 작업을 시작하기 전에 **docs/DEVLOG.md** 를 먼저 읽는다 (지금까지의 진행 / 원칙 / 버전별 기록).

- 공부용 소스: 과도한 추상화 금지, 이미 있는 틀(AppHost, Repository + WorkThread, PeriodicUpdater, PageKind/PageFactory, Themes/*.xaml) 안에서 개발
- 한국어 설명 주석 유지
- 변경마다 `MyApp/Assets/revisions.json` 항목 추가 + `MyApp/MyApp.csproj` `<Version>` 같은 값으로 (각 자리 0~9)
- 작업이 끝나면 docs/DEVLOG.md 에 버전 기록 추가
- 새 Style 키는 다른 Themes 파일과 겹치지 않게 (나중에 합쳐진 사전이 이겨서 기존 화면이 깨짐)
- UI Assets 는 "가져다 쓰는 에셋": 색/크기는 속성으로, 아이콘·둥글기·처리 중은 `Behaviors/AssetAssist`
- 빌드: `dotnet build MyApp.sln` (앱이 실행 중이면 exe 가 잠기므로 닫고 빌드)
- Lottie FX 다시 만들기: `python tools/lottie/gen_fx.py`
- Git 용어(Commit, Push, Pull, Fetch, Stage, Branch, Tag, Remote, Merge …)는 번역하지 않고 원래 이름 그대로 (고유명사 취급)
- 새 개념/기술을 처음 쓰면 같은 작업에서 공부 노트 `MyApp/Study/NN-주제.md` 를 추가하고 `revisions.json` 그 버전의 `studies` 에 연결, `python tools/study/check_links.py` 로 확인 (노트 틀: 29-study-viewer.md 의 '새 노트를 쓸 때')
