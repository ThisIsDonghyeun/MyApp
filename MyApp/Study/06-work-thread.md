# 작업 스레드 — 화면을 멈추지 않고 DB 쓰기

> 처음 나온 버전 **v0.0.2** · 먼저 읽기 [04 싱글톤](note:04-singleton) · 이어서 [14 주기 스레드](note:14-periodic-updater) · [27 async/await](note:27-async-await)

## 한 줄 요약

DB · 파일처럼 시간이 걸리는 일은 **작업 스레드 하나**에 줄 세워 차례로 처리하고, 결과는 **UI 스레드에게 돌려줘서** 화면에 넣습니다.

## 왜 필요했나

WPF 화면은 **UI 스레드 하나**가 그립니다. 그 스레드가 DB 를 읽느라 0.5초 멈추면 그동안 화면이 굳습니다 (버튼이 안 눌리고, 애니메이션이 멈춤).

그렇다고 일마다 새 스레드를 만들면

- 같은 SQLite 파일에 동시에 쓰기 → 잠금 충돌
- "저장 → 다시 읽기" 순서가 뒤집힐 수 있음

그래서 **딱 하나의 작업 스레드**가 일을 **들어온 순서대로** 처리하게 했습니다.

## 핵심 개념

| 부품 | 역할 |
|---|---|
| `BlockingCollection<Action>` | 일 대기열. 비어 있으면 꺼내는 쪽이 **기다림** (CPU 를 안 씀) |
| `GetConsumingEnumerable()` | "일이 오면 하나씩 꺼내고, 없으면 기다리기" 를 foreach 로 |
| `Dispatcher.BeginInvoke` | 다른 스레드에서 "이 코드는 UI 스레드에서 실행해 줘" 하고 맡기기 |
| `IsBackground = true` | 프로그램이 끝날 때 이 스레드 때문에 안 꺼지는 일이 없도록 |

```csharp
// 사용하는 쪽: "작업 스레드에서 읽고, 끝나면 UI 스레드에서 화면에 넣어"
Host.Worker.Run(
    () => Host.Glossary.GetAll(),          // ① 작업 스레드
    list => { AllTerms = list; ... });     // ② UI 스레드 (컨트롤 / ObservableCollection 을 만져도 안전)
```

**왜 ②를 UI 스레드에서?** WPF 컨트롤과 화면에 묶인 컬렉션은 **만든 스레드에서만** 만질 수 있습니다. 작업 스레드에서 `Terms.Add(...)` 를 하면 "다른 스레드가 이 개체를 소유하고 있어..." 예외가 납니다.

## 이 앱에서 따라가기

1. **대기열과 스레드** — [BlockingCollection 필드](src:Core/WorkThread.cs#private+readonly+BlockingCollection) , [IsBackground](src:Core/WorkThread.cs#IsBackground+=+true)
2. **일 넣기** — [Run&lt;T&gt;](src:Core/WorkThread.cs#public+void+Run%3CT%3E) : 일을 람다로 감싸서 대기열에 넣습니다. 안에서 `work()` 실행 → 성공하면 [_ui.BeginInvoke](src:Core/WorkThread.cs#_ui.BeginInvoke) 로 결과를 UI 에, 실패하면 로그 + 메시지.
3. **일 꺼내기** — [Loop](src:Core/WorkThread.cs#GetConsumingEnumerable) : 이 foreach 는 프로그램이 끝날 때까지 안 끝납니다. 일이 없으면 여기서 잠듭니다.
4. **첫 번째 일 = DB 준비** — [AppHost.Start](src:Core/AppHost.cs#Worker.Run%28Database.Initialize) : 순서대로 처리되니, 이후의 모든 DB 작업은 테이블이 만들어진 뒤에 실행됨이 보장됩니다.
5. **쓰는 곳 예** — [용어 사전 읽기](src:ViewModels/GlossaryViewModel.cs#Host.Worker.Run%28Host.Glossary.GetAll)
6. **작업 중 표시** — [WorkState](src:Core/WorkThread.cs#class+WorkState) 의 개수 → 상단 바 [로딩 Lottie](src:MainWindow.xaml#Work.IsBusy)

## 흔한 실수

- **① 람다 안에서 화면 값을 바꿈** → 다른 스레드 예외. 화면은 ② 에서만.
- **① 람다 안에서 ViewModel 속성을 읽음** — 읽기는 대개 괜찮지만, 그 사이 사용자가 값을 바꿀 수 있습니다. 필요한 값은 **미리 지역 변수에 복사**해서 넘기세요. (예: `string category = Bulk.Category.Trim();` 후 람다에서 사용)
- **작업 스레드에서 오래 기다리는 일 (네트워크)** → 그동안 DB 작업이 줄 서서 밀립니다. 그래서 날씨 · 주식 · git 은 **다른 스레드**(노트 14, 27)를 씁니다.

## 직접 해 보기

1. `GlossaryViewModel.Load` 의 ① 에 `Thread.Sleep(2000);` 을 넣고 용어 사전을 열어 보세요. 화면이 굳나요, 로딩 표시가 도나요?
2. 같은 곳에서 ② 의 내용을 ① 로 옮기면 어떤 예외가 나나요?

## 자가 점검

1. 작업 스레드를 하나로 둔 이유 두 가지는?
2. `BeginInvoke` 는 무엇을 하나요?

### 정답

1. ① DB 파일 동시 접근(잠금 충돌) 방지, ② 작업 순서 보장 (DB 준비가 항상 먼저).
2. 넘겨준 코드를 UI 스레드의 할 일 목록에 넣고 바로 돌아옵니다. UI 스레드가 차례가 되면 그 코드를 실행합니다.
