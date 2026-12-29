# 공부 계획 — 뼈대에서 기능 순으로

> 앞으로의 공부 순서 · 방법 · 다음으로 넘어가도 되는 기준. 각 단계의 파일 링크를 누르면 오른쪽에 코드가 열리고, 관련 공부 노트로도 바로 갈 수 있습니다.

## 추천 공부 순서

### 1. 앱 시작 흐름

[App.xaml.cs](src:App.xaml.cs#AppHost.Instance.Start%28%29) → [AppHost 생성자](src:Core/AppHost.cs#private+AppHost%28%29) · [Start](src:Core/AppHost.cs#public+void+Start%28%29)

무엇이 언제 만들어지는지 파악합니다. 생성(생성자)과 시작(Start)이 왜 나뉘어 있는지 비교해 보세요.
관련 노트: [04 싱글톤](note:04-singleton)

### 2. 화면 전환

[PageRequest](src:Core/PageRequest.cs) → [PageFactory](src:Core/PageFactory.cs) → [Navigator](src:Core/Navigator.cs) → [PageTemplates.xaml](src:Themes/PageTemplates.xaml)

화면 하나가 뜨기까지의 경로를 따라가 보세요.
관련 노트: [05 화면 공장](note:05-page-factory)

### 3. MVVM 하나 완주

[EntryListViewModel](src:ViewModels/EntryListViewModel.cs) 과 [EntryListView.xaml](src:Views/EntryListView.xaml) 을 같이 열고 바인딩, Command, `[ObservableProperty]` 를 짝지어 봅니다.
관련 노트: [01 MVVM 과 바인딩](note:01-mvvm-binding)

### 4. 데이터 계층

[AppDatabase.Initialize](src:Data/AppDatabase.cs#public+void+Initialize) → [EntryRepository.Save](src:Data/EntryRepository.cs#public+void+Save)

테이블 생성, SQL, [컬럼 추가 방식](src:Data/AppDatabase.cs#ALTER+TABLE) 을 봅니다. 확장할 때 가장 많이 바뀌는 곳입니다.
관련 노트: [07 SQLite 와 Repository](note:07-sqlite-repository)

### 5. 스레드

[WorkThread.Run](src:Core/WorkThread.cs#public+void+Run%28Action) → [PeriodicUpdater](src:Core/PeriodicUpdater.cs) → [WeatherUpdater 의 BeginInvoke](src:Core/WeatherUpdater.cs#Ui.BeginInvoke)

`Worker.Run` 과 `Dispatcher.BeginInvoke` 가 왜 필요한지 확인합니다.
관련 노트: [06 작업 스레드](note:06-work-thread) · [14 주기 스레드](note:14-periodic-updater)

### 6. 응용

[GitService 의 lock](src:Services/GitService.cs#lock+%28_sync%29) 과 [GitUpdater.RunAsync](src:Core/GitUpdater.cs#RunAsync%28string+title) (외부 프로세스 + 스레드 + lock), [ModelStore](src:Data/ModelStore.cs) (파일 저장).
관련 노트: [26 Process 로 git](note:26-process-git) · [27 async/await](note:27-async-await)

### 7. 스타일

[Themes/](src:App.xaml#Themes/Colors.xaml) 와 [AssetAssist](src:Behaviors/AssetAssist.cs). 확장 개발에는 덜 중요하니 마지막에 봐도 됩니다.
관련 노트: [09 ResourceDictionary](note:09-resource-dictionary) · [15 실행 중 테마](note:15-runtime-theme) · [24 AssetAssist](note:24-template-plumbing)

## 공부 방법

- **읽고 나서 설명해 보기** — 파일마다 "이건 왜 이렇게 했지?" 를 스스로 답해 보세요. 막히면 그 부분만 AI 에게 물어보면 됩니다.
- **직접 고쳐 보기** — 읽기만 하면 금방 잊습니다. 작은 기능을 하나 직접 추가해 보는 게 가장 좋습니다. 예를 들어 용어 사전의 카테고리 이름 바꾸기는 [DEVLOG 의 "다음에 할 만한 것"](src:../docs/DEVLOG.md#다음에+할+만한+것) 에 이미 있고, DB → [Repository](src:Data/GlossaryRepository.cs) → [ViewModel](src:ViewModels/GlossaryViewModel.cs) → View 를 한 바퀴 다 거치는 작업이라 연습용으로 딱 맞습니다.
- **브레이크포인트 걸어 보기** — 버튼 클릭부터 DB 저장까지 F10 · F11 로 따라가 보면 흐름이 한 번에 잡힙니다.

## 넘어가도 되는 기준

- ☐ 새 화면 하나를 AI 없이 추가할 수 있다.
- ☐ WorkThread, PeriodicUpdater, GitService 의 lock 이 각각 왜 필요한지 설명할 수 있다.
- ☐ 테이블에 컬럼을 추가하고 화면까지 연결할 수 있다.
