# async/await 심화 — Task.Run 과 "어느 스레드로 돌아오나"

> 처음 나온 버전 **v0.2.0** (형상 관리 RunAsync) · 먼저 읽기 [06 작업 스레드](note:06-work-thread) · [17 팝업과 async](note:17-dialog-async)

## 한 줄 요약

`await Task.Run(() => 무거운일())` 은 일을 **스레드 풀**에 맡기고, 끝나면 **await 했던 그 스레드(UI)로 돌아와** 다음 줄을 실행합니다. "돌아올 곳" 을 기억하는 장치가 **SynchronizationContext** 입니다.

## 왜 필요했나

git Push 는 몇 초 ~ 몇십 초 걸립니다. 지금까지의 방법은

| 방법 | 문제 |
|---|---|
| 작업 스레드(노트 06) | 그동안 DB 작업이 줄 서서 기다림 |
| `Worker.Run(작업, 끝나면)` 콜백 | Stage → Commit → Push 처럼 **이어지는 일**이 콜백 안에 콜백으로 깊어짐 |

`await` 를 쓰면 이어지는 일을 **위에서 아래로** 쓸 수 있습니다.

```csharp
GitResult staged = await Host.Git.RunAsync("Stage All", git => git.StageAll());
if (!staged.Ok) return;
GitResult committed = await Host.Git.RunAsync("Commit", git => git.Commit(message));
if (!committed.Ok) return;
await Host.Git.RunAsync("Push", git => git.Push(branch, hasUpstream));
```

## 핵심 개념

### Task.Run + await 의 흐름

```
UI 스레드: IsBusy = true
           await Task.Run(git push)  ──▶ 스레드 풀: git push 실행 (UI 는 그동안 자유)
                                     ◀── 끝남
UI 스레드: (SynchronizationContext 덕분에 UI 로 돌아옴) IsBusy = false, 토스트
```

`await` 다음 줄이 **UI 스레드에서** 실행되기 때문에, 거기서 ObservableCollection 이나 화면 상태를 바로 바꿔도 안전합니다.

### SynchronizationContext — 실제로 겪은 일

화면 캡처용 테스트 프로그램(하네스)에서 히스토리 탭을 바꾸게 했더니 목록이 비어 있었습니다. 하네스는 WPF 메시지 루프 밖에서 코드를 불렀기 때문에 SynchronizationContext 가 없었고, `await` 다음 줄이 **스레드 풀에서** 실행되어 ObservableCollection 변경이 실패했던 것입니다. 실제 앱에서는 클릭이 항상 UI 루프 안에서 오므로 문제가 없습니다.

→ 교훈: "await 하면 UI 로 돌아온다" 는 **UI 스레드에서 시작했을 때만** 참입니다.

### 한곳에 모은 RunAsync

```csharp
public async Task<GitResult> RunAsync(string title, Func<GitService, GitResult> work)
{
    State.IsBusy = true;                           // UI: 바쁨 표시
    GitResult result = await Task.Run(() => work(Service));   // 스레드 풀: git
    State.IsBusy = false;                          // UI: 다시
    // 로그, 실패면 토스트, 상태 새로고침
    return result;
}
```

모든 git 작업이 이 한 메서드를 지나서 "바쁨 표시 · 로그 · 실패 안내" 를 빠뜨리지 않습니다.

## 이 앱에서 따라가기

1. **공통 실행기** — [RunAsync](src:Core/GitUpdater.cs#RunAsync%28string+title) 의 [await Task.Run](src:Core/GitUpdater.cs#await+Task.Run)
2. **이어지는 작업** — [빠른 창 CommitAll](src:ViewModels/GitQuickPanel.cs#private+async+Task+CommitAll)
3. **탭 데이터 불러오기** — [LoadTabAsync](src:ViewModels/GitViewModel.cs#private+async+Task+LoadTabAsync)
4. **옛 방식 ContinueWith** — [히스토리 파일 목록](src:ViewModels/GitViewModel.cs#ContinueWith) : `TaskScheduler.FromCurrentSynchronizationContext()` 로 "UI 로 돌아와서 실행해" 를 직접 지정. await 가 대신 해 주는 일입니다.
5. **기다리기만** — [Task.Delay](src:ViewModels/UiAssetsViewModel.cs#await+Task.Delay) (UI Assets 의 "2초 처리" 시험)

## 흔한 실수

- **`Task.Run` 안에서 화면 값 변경** → 다른 스레드 예외. 화면은 await 다음 줄에서.
- **`.Result` / `.Wait()`** → UI 스레드가 막혀서, await 가 돌아올 곳이 없어 교착 (노트 17).
- **`async void`** → 예외를 잡을 수 없음.
- **람다 안에서 ViewModel 속성 읽기** → 그 사이 값이 바뀔 수 있음. `string branch = Git.Branch;` 처럼 미리 복사 (CommitAll 참고).

## 직접 해 보기

1. `RunAsync` 의 `await Task.Run(...)` 을 `work(Service)` 로 바꾸고 Push 해 보세요. 화면이 어떻게 되나요?
2. `LoadTabAsync` 에서 `await Task.Run(() => Host.GitApi.GetLog(150))` 다음 줄에 `Thread.CurrentThread.ManagedThreadId` 를 로그로 남기고, 앞줄과 비교해 보세요.

## 자가 점검

1. await 다음 줄이 UI 스레드에서 실행되는 이유는?
2. 작업 스레드(WorkThread) 대신 Task.Run 을 쓴 이유는?

### 정답

1. await 할 때 SynchronizationContext(UI 의 디스패처)를 기억해 두고, 끝나면 거기에 나머지 실행을 맡기기 때문.
2. 오래 걸리는 네트워크 작업이 DB 작업 줄을 막지 않게, 그리고 이어지는 작업을 위에서 아래로 쓰기 위해.
