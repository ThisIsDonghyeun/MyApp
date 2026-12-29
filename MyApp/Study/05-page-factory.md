# 화면 공장 — PageRequest · PageFactory · Navigator

> 처음 나온 버전 **v0.0.2** · 먼저 읽기 [01 MVVM](note:01-mvvm-binding) · [04 싱글톤](note:04-singleton) · 이어서 [23 DataTrigger 로 화면 바꾸기](note:23-datatrigger-template)

## 한 줄 요약

"**어떤 화면을, 어떤 내용으로**" 를 담은 요청서(`PageRequest`)를 공장(`PageFactory`)에 주면 ViewModel 이 만들어지고, 안내원(`Navigator`)이 그것을 가운데 화면에 끼웁니다. **어떤 XAML 로 그릴지는 DataTemplate 이 자동으로 고릅니다.**

## 왜 필요했나

메뉴 · 검색 · 대시보드 · 버전 칩 등 **여러 곳에서 화면을 바꿉니다.** 곳곳에서 `CurrentPage = new EntryListViewModel(...)` 를 직접 쓰면

- 화면을 바꿀 때마다 로그 남기기, 이전 화면 정리(`OnLeave`) 같은 공통 일을 매번 써야 하고
- 새 화면을 만들 때 고칠 곳을 찾기 어렵습니다.

그래서 **화면 바꾸는 길을 하나로** 모았습니다.

## 핵심 개념 — 3단계

```
메뉴 클릭 ──▶ PageRequest.TopicEntries(topic)   (무엇을 열지 적은 요청서)
           ──▶ Navigator.Go(request)             (안내원: 이전 화면 정리 · 로그 · 알림)
           ──▶ PageFactory.Create(request)       (공장: Kind 를 보고 ViewModel 생성)
           ──▶ MainWindowViewModel.CurrentPage = vm
           ──▶ <ContentControl Content="{Binding CurrentPage}">
           ──▶ PageTemplates.xaml 의 DataTemplate 이 vm 타입에 맞는 View 를 그림
```

마지막 단계가 WPF 다운 부분입니다. `ContentControl` 에 **ViewModel 객체**를 넣으면, WPF 는 리소스에서 `DataType` 이 그 타입인 `DataTemplate` 을 찾아 **자동으로** 그 View 를 만들어 그립니다.

```xml
<DataTemplate DataType="{x:Type vm:GlossaryViewModel}">
    <views:GlossaryView />          <!-- GlossaryViewModel 이 오면 이 화면으로 -->
</DataTemplate>
```

그래서 **새 화면 추가 = 3줄**: PageKind 값 1개 + 공장 switch 1줄 + DataTemplate 1줄.

## 이 앱에서 따라가기

1. **화면 종류 목록** — [PageKind](src:Core/PageRequest.cs#public+enum+PageKind)
2. **요청서 만들기** — 예: [TopicEntries](src:Core/PageRequest.cs#public+static+PageRequest+TopicEntries) . 생성자 대신 이름 있는 static 메서드를 써서 "무엇을 여는지" 가 읽히게 했습니다.
3. **메뉴 → 요청** — [RunAction](src:ViewModels/MainWindowViewModel.cs#case+MenuAction.OpenTopic)
4. **안내원** — [Navigator.Go](src:Core/Navigator.cs#public+void+Go) : 이전 화면 `OnLeave()` → 공장 → 로그 → [Navigated 이벤트](src:Core/Navigator.cs#event+Action) → 새 화면 `Load()`
5. **공장** — [PageFactory switch](src:Core/PageFactory.cs#return+request.Kind+switch)
6. **창이 이벤트를 받아 바꿔 끼움** — [CurrentPage = page](src:ViewModels/MainWindowViewModel.cs#CurrentPage+=+page)
7. **가운데 자리** — [ContentControl](src:MainWindow.xaml#ContentControl+Content)
8. **ViewModel → View 짝** — [PageTemplates.xaml](src:Themes/PageTemplates.xaml#vm:DashboardViewModel)

## 흔한 실수

- **DataTemplate 줄을 빼먹음** → 화면 가운데에 `MyApp.ViewModels.XxxViewModel` 이라는 **글자**만 나옵니다 (WPF 가 ToString() 을 보여 줌). 이 증상을 보면 PageTemplates.xaml 부터 확인!
- **`Load()` 를 생성자에서 직접 부름** → Navigator 가 한 번 더 불러서 두 번 로드됩니다. 데이터 읽기는 `Load()` 에만.
- **`OnLeave()` 에서 이벤트 구독 해제를 안 함** → 화면을 떠나도 이전 ViewModel 이 이벤트를 계속 받습니다 (형상 관리 화면의 `StatusLoaded` 처럼).

## 직접 해 보기

1. "Hello" 라는 글자만 보이는 새 화면을 3줄 규칙으로 추가해 보세요. (`PageKind.Hello`, `HelloViewModel`, `HelloView`)
2. PageTemplates.xaml 에서 방금 만든 줄을 지우고 실행하면 어떻게 보이나요?

## 자가 점검

1. `Navigator.Go` 를 거치지 않고 `CurrentPage` 를 직접 바꾸면 무엇이 빠지나요?
2. ViewModel 에 맞는 View 를 고르는 것은 누구의 일인가요?

### 정답

1. 이전 화면 `OnLeave()`, 화면 이동 로그, 새 화면 `Load()` 호출.
2. WPF 가 리소스에서 `DataType` 이 맞는 DataTemplate 을 찾아 고릅니다 (PageTemplates.xaml).
