# 팝업과 async/await — "확인을 누를 때까지 기다리기"

> 처음 나온 버전 **v0.1.6** (로그인 팝업, 삭제 확인) · 먼저 읽기 [05 화면 공장](note:05-page-factory) · 이어서 [27 async/await 심화](note:27-async-await)

## 한 줄 요약

`bool ok = await Host.Dialogs.ConfirmAsync(...)` 한 줄로 **팝업을 띄우고, 사용자가 누를 때까지 기다렸다가** 결과를 받습니다. 기다리는 동안에도 화면은 멈추지 않습니다.

## 왜 필요했나

삭제, 종료, 로그아웃처럼 "정말 할까요?" 를 물어야 하는 곳이 많아졌습니다. 콜백(누르면 이 함수 불러 줘) 방식으로 쓰면 코드가 둘로 쪼개집니다. **위에서 아래로 읽히는** 코드로 쓰고 싶었습니다.

```csharp
// 위에서 아래로 그대로 읽힘
bool confirmed = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel { Title = "용어 삭제", ... });
if (!confirmed)
    return;
Host.Worker.Run(() => Host.Glossary.Delete(id), ...);
```

## 핵심 개념

### await 는 "멈춤"이 아니라 "여기서 잠깐 내려놓기"

`await` 를 만나면 메서드는 **그 자리에서 잠시 빠져나가고**, UI 스레드는 다른 일(화면 그리기, 클릭 받기)을 계속합니다. 팝업에서 버튼을 누르면 **아까 그 줄 다음부터** 이어서 실행됩니다. 그래서 화면이 굳지 않습니다.

### MaterialDesign DialogHost

| 부품 | 역할 |
|---|---|
| `<md:DialogHost Identifier="RootDialog">` | MainWindow 전체를 감싸서 그 위에 팝업을 띄울 자리 |
| `DialogHost.Show(내용, "RootDialog")` | 내용(ViewModel 객체)을 띄우고, 닫힐 때까지 기다리는 `Task` 를 돌려줌 |
| 팝업 안 버튼 `Command="{x:Static md:DialogHost.CloseDialogCommand}"` + `CommandParameter="True"` | 닫으면서 결과값(True/False)을 돌려줌 |
| `DataTemplate DataType="ConfirmDialogModel"` | 내용 객체를 어떤 모양으로 그릴지 (노트 05 와 같은 원리) |

## 이 앱에서 따라가기

1. **팝업 자리** — [MainWindow 의 DialogHost](src:MainWindow.xaml#DialogHost+Identifier)
2. **띄우고 기다리기** — [ConfirmAsync](src:Core/DialogService.cs#public+async+Task%3Cbool%3E+ConfirmAsync) → [DialogHost.Show](src:Core/DialogService.cs#DialogHost.Show)
3. **팝업 모양** — [Dialogs.xaml 의 확인 팝업](src:Themes/Dialogs.xaml#ConfirmDialogModel)
4. **쓰는 곳** — [용어 삭제 확인](src:ViewModels/GlossaryViewModel.cs#Host.Dialogs.ConfirmAsync)
5. **로그인도 같은 원리** — [EnsureLoggedInAsync](src:Core/AuthService.cs#new+LoginDialogModel) : 로그인 팝업을 띄우고 닫힌 뒤 `IsLoggedIn` 을 돌려줌. 그래서 어디서든 `if (!await EnsureLoginAsync()) return;` 한 줄로 막을 수 있습니다.
6. **[RelayCommand] 와 async** — 명령 메서드를 `private async Task DeleteTerm(...)` 로 쓰면 CommunityToolkit 이 **실행 중에는 버튼을 자동으로 비활성화**합니다 (두 번 누르기 방지).

## 흔한 실수

- **`async void`** → 예외가 나면 잡을 곳이 없어 앱 전체 오류로 갑니다. 명령은 `async Task` 로 (예외: 이벤트 처리기). MyApp 에 아직 `async void` 가 4곳 남아 있습니다.
- **`.Result` 로 결과 기다리기** → UI 스레드가 팝업 결과를 기다리느라 굳고, 팝업도 못 그려서 **영원히 멈춤**(교착).
- **팝업이 열린 상태에서 또 Show** → "이미 열려 있음" 예외. 로그인 팝업 → 확인 팝업 순서처럼 차례로.

## 직접 해 보기

1. Dashboard 의 아무 버튼에 `await Host.Dialogs.ConfirmAsync(...)` 를 붙여서 "정말 새로고침할까요?" 를 물어보세요.
2. 같은 코드에서 `await` 대신 `.Result` 를 써 보고 무슨 일이 생기는지 보세요 (작업 관리자로 끌 준비!).

## 자가 점검

1. await 하는 동안 UI 스레드는 무엇을 하나요?
2. 명령 메서드를 `async void` 대신 `async Task` 로 쓰는 이유는?

### 정답

1. 다른 일을 계속합니다 (화면 그리기, 팝업 버튼 클릭 받기). 결과가 오면 await 다음 줄부터 이어서 실행합니다.
2. 예외를 Task 가 담아서 잡을 수 있고, RelayCommand 가 실행 중 상태(버튼 비활성화)를 알 수 있기 때문.
