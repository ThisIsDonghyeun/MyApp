# 조금씩 받기 — IAsyncEnumerable · CancellationToken · Progress&lt;T&gt; · 이어받기

> 처음 나온 버전 **v0.2.7** (AI 답 스트리밍, 모델 받기) · 먼저 읽기 [27 async/await 심화](note:27-async-await) · [13 HTTP · JSON](note:13-http-json)

## 한 줄 요약

- **IAsyncEnumerable&lt;T&gt;** + `await foreach` = "다 끝날 때까지 기다리지 말고 **나오는 대로 하나씩**".
- **CancellationToken** = "그만" 을 전하는 표준 방법. 받는 쪽이 확인해서 `OperationCanceledException` 으로 멈춤.
- **Progress&lt;T&gt;** = 작업 스레드가 `Report` 하면 **만든 스레드(UI)** 에서 콜백이 불림.

## 왜 필요했나

| 상황 | 기다렸다 한 번에 보여 주면 |
|---|---|
| CPU 7B 모델이 답을 씀 (1초에 몇 토큰, 수 분) | 몇 분 동안 빈 화면 |
| 4.7GB 모델 받기 | 진행률도 모르고, 중간에 끊기면 처음부터 |

→ 답은 **토큰마다 화면에 이어 붙이고**, 받기는 **진행률 표시 + 멈추기 + 이어받기**.

## 핵심 개념

### IAsyncEnumerable

```csharp
await foreach (string piece in executor.InferAsync(prompt, inference, token))
{
    all.Append(piece);                       // 스레드 풀
    _ = _ui.BeginInvoke(() => onPiece(piece)); // 화면은 UI 스레드에서
}
```

`IEnumerable` 의 비동기판. 다음 값이 준비될 때까지 `await` 로 기다리고, 값이 오면 반복문 몸통이 돕니다.
계산이 무거워서 이 반복문 **전체를 `Task.Run` 안에서** 돌리고, 조각만 `BeginInvoke` 로 UI 에 보냅니다. (`BeginInvoke` 는 순서를 지키므로 글자가 뒤섞이지 않음)

### CancellationToken

```
[멈추기] ─▶ _cts.Cancel() ─▶ token 이 "취소됨" ─▶ InferAsync 가 다음 토큰 전에 확인 ─▶ OperationCanceledException
```

- 취소는 **강제 종료가 아니라 부탁**입니다. 받는 쪽이 토큰을 확인해야 멈춥니다.
- 예외로 끝나므로 `catch (OperationCanceledException)` 에서 "멈춤" 으로 처리 (실패가 아님).
- 다른 화면으로 가면 [OnLeave](src:ViewModels/StudyAiViewModel.cs#public+override+void+OnLeave%28%29+=%3E+_cts%3F.Cancel%28%29%3B) 에서 취소 → CPU 를 계속 쓰지 않게. 모델 받기는 서비스에 있어서 화면을 떠나도 계속됩니다.

### Progress&lt;T&gt;

`new Progress<T>(콜백)` 을 **UI 스레드에서 만들면**, 어느 스레드에서 `Report(값)` 해도 콜백은 UI 스레드에서 실행됩니다 (만들 때의 SynchronizationContext 를 기억 — 노트 27 과 같은 원리). 그래서 진행률 속성을 바꿔도 안전.
0.25초에 한 번만 Report → 1MB 마다 화면을 갱신하면 UI 가 바빠짐.

### HTTP 로 큰 파일 받기 + 이어받기

- `HttpCompletionOption.ResponseHeadersRead` : 본문 4.7GB 를 메모리에 다 받기 전에 **헤더만 오면 돌려받아** 스트림으로 조금씩 읽기.
- 받는 중엔 `*.gguf.part` 로 쓰고, 다 받은 뒤 이름 바꾸기 → 덜 받은 파일을 모델로 착각하지 않음.
- 다시 [받기] 하면 `.part` 크기만큼 **Range 헤더**(`bytes=1234-`)로 요청 → 서버가 `206 Partial Content` 로 뒷부분만. 206 이 아니면(이어받기 안 됨) 처음부터.

## 이 앱에서 따라가기

1. **토큰 스트리밍** — [await foreach](src:Services/LocalLlmService.cs#await+foreach+%28string+piece+in+executor.InferAsync) → [UI 로 조각 보내기](src:Services/LocalLlmService.cs#_+=+_ui.BeginInvoke%28%28%29+=%3E+onPiece%28piece%29%29%3B)
2. **화면에 이어 붙이기 + 속도** — [RunAsync](src:ViewModels/StudyAiViewModel.cs#private+async+Task+RunAsync) (첫 조각 전 = "읽는 중", 그 뒤 = 토큰/초)
3. **취소** — [Stop](src:ViewModels/StudyAiViewModel.cs#private+void+Stop%28%29), [catch](src:ViewModels/StudyAiViewModel.cs#catch+%28OperationCanceledException%29)
4. **받기 진행률** — [Progress](src:Services/LocalLlmService.cs#var+progress+=+new+Progress%3C%28long+Done)
5. **헤더만 먼저** — [ResponseHeadersRead](src:Services/LocalLlmService.cs#HttpCompletionOption.ResponseHeadersRead), **이어받기** — [Range](src:Services/LocalLlmService.cs#request.Headers.Range+=+new+RangeHeaderValue)
6. **받기 멈추기** — [CancelDownload](src:Services/LocalLlmService.cs#public+void+CancelDownload)

## 흔한 실수

- **`_ui.BeginInvoke(...)` 결과를 버리면 경고 CS4014** — `BeginInvoke` 는 기다릴 수 있는 `DispatcherOperation` 을 돌려주므로 async 람다 안에서 "await 안 했다" 경고가 납니다. 일부러 안 기다리는 것이니 `_ =` 로 버린다고 표시 (이번에 실제로 남).
- **취소를 실패로 표시** — `OperationCanceledException` 을 일반 `Exception` 과 같이 잡으면 "실패" 로 보임. 먼저 따로 잡기.
- **진행률을 너무 자주 Report** — 매 1MB 마다 UI 갱신 → 화면이 버벅. 시간 간격으로 묶기.
- **시험 프로그램에서 `Dispatcher.Invoke` 로 "기다리기"** — UI 스레드에서 자기 자신에게 `Invoke` 하면 줄 서 있는 다른 일은 처리하지 않고 바로 실행만 합니다. 화면 갱신을 기다리려면 `DispatcherFrame` 으로 메시지 루프를 돌려야 함 (이번 하네스에서 겪음).

## 직접 해 보기

1. `RunAsync` 의 조각 콜백에서 `Output = text.ToString()` 을 10조각마다 한 번만 하도록 바꿔 보세요. 화면 느낌이 어떻게 달라지나요?
2. 모델 받기를 시작하고 [멈추기] → 다시 [받기]. `%LOCALAPPDATA%\MyApp\AiModels\*.part` 크기가 이어서 늘어나는지 보세요.

## 자가 점검

1. `Task<string>` 대신 `IAsyncEnumerable<string>` 을 쓰면 화면에서 무엇이 좋아지나요?
2. CancellationToken 으로 취소해도 바로 안 멈출 수 있는 이유는?
3. Progress&lt;T&gt; 를 작업 스레드 안에서 만들면?

### 정답

1. 첫 토큰이 나오자마자 보여 줄 수 있어, 다 끝날 때까지(수 분) 빈 화면이 아님.
2. 취소는 신호일 뿐이고, 받는 코드가 다음 확인 지점(다음 토큰, 다음 읽기)에 와야 멈추기 때문.
3. 그 스레드에는 UI 의 SynchronizationContext 가 없어서 콜백이 스레드 풀에서 불림 → 화면 속성 변경이 위험.
