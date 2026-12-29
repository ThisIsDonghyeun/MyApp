# 싱글톤 — AppHost 하나에 모아 두기

> 처음 나온 버전 **v0.0.2** · 관련 노트 [05 화면 공장](note:05-page-factory) · [06 작업 스레드](note:06-work-thread)

## 한 줄 요약

**프로그램 전체에서 딱 하나만 있어야 하는 객체**(DB 연결, 작업 스레드, 설정 …)를 한 번만 만들고, 어디서든 같은 것을 꺼내 쓰게 하는 방법입니다.

## 왜 필요했나

v0.0.2 에서 기록을 SQLite 에 저장하기 시작하면서, 화면(ViewModel) 여러 곳이 **같은 DB, 같은 작업 스레드**를 써야 했습니다.

- 화면마다 `new AppDatabase(...)` 를 하면 → 같은 파일을 여러 객체가 따로 열고, 설정도 화면마다 다를 수 있습니다.
- 작업 스레드를 화면마다 만들면 → DB 작업이 동시에 돌면서 순서가 엉킵니다. (작업 스레드는 **하나**여야 순서가 보장됩니다)

그래서 "공용 물건 보관함"을 하나 두고, 모두가 그것을 통해 꺼내 쓰도록 했습니다. 그게 `AppHost` 입니다.

## 핵심 개념

| 조건 | AppHost 에서 |
|---|---|
| 밖에서 `new` 를 못 하게 | 생성자가 `private` |
| 하나뿐인 객체를 꺼내는 길 | `static` 속성 `Instance` |
| 처음 꺼낼 때 한 번만 만들기 | `Lazy<AppHost>` |

```csharp
public sealed class AppHost
{
    // 처음 Instance 를 읽는 순간 한 번만 new AppHost() 가 실행된다 (스레드 안전)
    private static readonly Lazy<AppHost> _instance = new Lazy<AppHost>(() => new AppHost());

    public static AppHost Instance => _instance.Value;

    private AppHost() { ... }   // 밖에서는 new 불가
}
```

`Lazy<T>` 는 "필요할 때 만들어 주는 상자" 입니다. 여러 스레드가 동시에 `.Value` 를 읽어도 **딱 한 번만** 만들어지도록 .NET 이 보장합니다.

## 이 앱에서 따라가기

1. **보관함 정의** — [AppHost.cs · Lazy 필드](src:Core/AppHost.cs#private+static+readonly+Lazy) 와 [Instance 속성](src:Core/AppHost.cs#public+static+AppHost+Instance)
2. **무엇을 보관하나** — 생성자에서 DB, 저장소, 서비스를 차례로 만듭니다: [생성자 시작](src:Core/AppHost.cs#private+AppHost%28%29)
   - 순서가 중요합니다. `Database` 를 먼저 만들어야 그걸 받는 `GroupRepository` 등을 만들 수 있습니다.
3. **프로그램 시작 때 처음 꺼냄** — [App.OnStartup](src:App.xaml.cs#AppHost.Instance.Start) 에서 `Instance` 를 처음 읽으면서 만들어지고, `Start()` 로 스레드를 켭니다.
4. **어디서든 꺼내 쓰기** — 모든 화면의 부모 [PageViewModelBase.Host](src:ViewModels/PageViewModelBase.cs#protected+static+AppHost+Host) 덕분에 ViewModel 에서는 `Host.Entries.GetAll()` 처럼 짧게 씁니다.
5. **프로그램 끝날 때** — [App.OnExit](src:App.xaml.cs#AppHost.Instance.Stop) → 스레드들을 멈춥니다.

## 장점과 대가

- 👍 찾기 쉬움: "DB 어디 있지?" → 항상 `AppHost`.
- 👍 순서 보장: 작업 스레드가 하나라서 DB 작업이 차례대로.
- 👎 **모두가 AppHost 를 직접 안다**: 지금 ViewModel 에서 `Host.` / `AppHost.Instance` 를 쓰는 곳이 250곳이 넘습니다. 나중에 DB 를 서버로 바꾸려면 이 길목을 다 지나가야 합니다. (평가 덱의 "보완 필요" 첫 줄)
- 👎 테스트하기 어려움: 가짜 DB 로 바꿔 끼울 틈이 없습니다.

> 그래서 큰 프로그램에서는 싱글톤 대신 **의존성 주입(DI)** 을 씁니다. 필요한 것을 생성자로 "받아서" 쓰는 방식입니다. 지금 앱 규모에서는 싱글톤이 더 읽기 쉬워서 이 방식을 골랐습니다.

## 흔한 실수

- **생성자 안에서 `AppHost.Instance` 를 다시 부르기** — 아직 만드는 중인 자기 자신을 부르게 되어 무한 반복(또는 예외)이 납니다. 생성자에서는 이미 만든 필드를 넘겨 주세요. (예: `new WeatherUpdater(WeatherApi, Settings, ...)`)
- **`Lazy` 없이 `static AppHost Instance = new AppHost();`** — 동작은 하지만 프로그램이 시작하자마자 만들어져서, `Application.Current` 가 준비되기 전이면 오류가 날 수 있습니다.

## 직접 해 보기

1. `AppHost` 에 `public DateTime StartedAt { get; } = DateTime.Now;` 를 추가하고, 대시보드 제목 옆에 "실행한 지 N분" 을 표시해 보세요. 어느 화면에서 읽어도 같은 값인지 확인!
2. `AppHost()` 생성자 첫 줄에 `Log.Write(...)` 를 넣어 보면 실행될까요? (힌트: `Log` 는 몇 번째 줄에서 만들어지나요?)

## 자가 점검

1. `private AppHost()` 를 `public` 으로 바꾸면 무엇이 깨질 수 있나요?
2. 작업 스레드가 화면마다 하나씩 있으면 어떤 문제가 생기나요?
3. 싱글톤의 가장 큰 단점 하나를 이 앱의 확장 계획(웹 · 모바일)과 연결해서 말해 보세요.

### 정답 (먼저 생각해 보고 읽기)

1. 누군가 `new` 로 두 번째 AppHost 를 만들면 DB · 작업 스레드가 두 벌이 되어 순서와 데이터가 어긋납니다.
2. DB 작업이 동시에 실행되어 순서가 섞이고, SQLite 파일 잠금 충돌이 날 수 있습니다.
3. 모든 화면이 AppHost(WPF Dispatcher, 로컬 SQLite)에 묶여 있어서 웹 · 모바일에서 그대로 재사용하기 어렵습니다.
