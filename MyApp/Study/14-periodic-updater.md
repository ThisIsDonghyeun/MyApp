# 주기 스레드 — PeriodicUpdater 와 상속

> 처음 나온 버전 **v0.1.0** (업데이트 Thread 공통화) · 먼저 읽기 [06 작업 스레드](note:06-work-thread) · [13 HTTP](note:13-http-json)

## 한 줄 요약

"N분마다 무언가를 받아오기" 를 하는 **백그라운드 스레드의 뼈대**를 부모 클래스 하나에 두고, 날씨 · 주식 · Git 은 **"무엇을 받아올지(Update)" 만** 채워 넣습니다.

## 왜 필요했나

v0.0.9 날씨 스레드를 만든 뒤 v0.1.0 에서 주식 스레드를 만들다 보니 **똑같은 코드**(스레드 만들기, 반복, 기다리기, 멈추기, 실패하면 재시도)가 두 번 생겼습니다. 그래서 공통 부분을 부모로 올렸습니다. v0.2.0 의 Git 상태 확인도 같은 부모를 썼습니다.

**왜 작업 스레드(노트 06)를 안 쓰나?** 네트워크 요청은 몇 초씩 걸릴 수 있습니다. 작업 스레드에서 하면 그동안 DB 작업이 줄 서서 기다립니다. 그래서 **따로** 돕니다.

## 핵심 개념

### 1. 추상 클래스 + 템플릿 메서드

```csharp
public abstract class PeriodicUpdater
{
    protected abstract int IntervalMinutes { get; }   // 자식이 정함: 몇 분마다
    protected abstract bool Update();                 // 자식이 정함: 무엇을 (성공 true)

    private void Loop()                               // 부모가 정함: 언제 · 어떻게 반복
    {
        while (_running)
        {
            bool ok = Update();
            _wake.WaitOne(TimeSpan.FromMinutes(ok ? IntervalMinutes : RetryMinutes));
        }
    }
}
```

부모가 **흐름**을, 자식이 **내용**을 채웁니다. 이걸 "템플릿 메서드 패턴" 이라고 부릅니다.

### 2. 잠자다가 깨우기 — AutoResetEvent

`Thread.Sleep(10분)` 을 쓰면 "지금 새로고침" 버튼을 눌러도 10분을 기다려야 합니다. `AutoResetEvent.WaitOne(10분)` 은 **최대 10분 기다리되, 누가 `Set()` 하면 바로 깨어납니다.**

- 새로고침 버튼 → `RefreshNow()` → `_wake.Set()` → 즉시 `Update()`
- 프로그램 종료 → `_running = false` + `_wake.Set()` → 루프 빠져나옴

### 3. 결과는 UI 스레드로

`Update()` 는 백그라운드에서 돌므로, 화면 상태는 `Ui.BeginInvoke(() => State.Apply(...))` 로 넘깁니다 (노트 06 과 같은 원리).

## 이 앱에서 따라가기

1. **부모** — [PeriodicUpdater](src:Core/PeriodicUpdater.cs#public+abstract+class+PeriodicUpdater) / [자식이 채울 Update](src:Core/PeriodicUpdater.cs#protected+abstract+bool+Update)
2. **반복과 대기** — [WaitOne](src:Core/PeriodicUpdater.cs#_wake.WaitOne) : 성공하면 설정한 분, 실패하면 1분 뒤 재시도 (v0.1.5 "API 실패 시 재시도").
3. **바로 깨우기** — [RefreshNow](src:Core/PeriodicUpdater.cs#public+void+RefreshNow)
4. **자식 1: 날씨** — [WeatherUpdater](src:Core/WeatherUpdater.cs#class+WeatherUpdater+:+PeriodicUpdater) → 결과를 [UI 로 넘김](src:Core/WeatherUpdater.cs#State.Apply%28weather)
5. **화면이 바인딩하는 상태** — [WeatherState](src:Core/WeatherUpdater.cs#public+partial+class+WeatherState) (ObservableObject)
6. **자식 3: Git** — [GitUpdater](src:Core/GitUpdater.cs#class+GitUpdater+:+PeriodicUpdater) : 같은 뼈대로 1분마다 저장소 상태.

## 흔한 실수

- **Update 안에서 예외를 안 잡음** → 스레드가 죽고 그 뒤로 영영 업데이트가 안 됩니다. 항상 try/catch 후 false.
- **`Thread.Sleep` 으로 기다림** → 새로고침 · 종료에 즉시 반응하지 못함.
- **Update 에서 화면 상태를 직접 바꿈** → 다른 스레드 예외. `Ui.BeginInvoke`.
- **`IsBackground = false`** → 창을 닫아도 프로세스가 안 끝남.

## 직접 해 보기

1. `ClockUpdater : PeriodicUpdater` 를 만들어 1분마다 현재 시각을 로그에 남겨 보세요. (IntervalMinutes = 1, Update 에서 Log.Write)
2. 날씨의 `RefreshMinutes` 를 바꾸지 않고 새로고침 버튼으로만 즉시 받아오는 흐름을 코드에서 따라가 보세요.

## 자가 점검

1. Thread.Sleep 대신 AutoResetEvent 를 쓴 이유는?
2. 날씨를 작업 스레드(WorkThread)에서 받지 않는 이유는?

### 정답

1. 기다리는 중에도 `Set()` 으로 바로 깨울 수 있어서 (새로고침, 종료).
2. 네트워크가 느리면 그동안 DB 작업이 모두 밀리기 때문.
