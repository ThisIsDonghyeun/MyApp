# HTTP API 와 JSON — 날씨 받아오기

> 처음 나온 버전 **v0.0.9** · 이어서 [14 주기 스레드](note:14-periodic-updater)

## 한 줄 요약

인터넷 주소(URL)로 요청을 보내면 서버가 **JSON 글자**로 답합니다. `HttpClient` 로 받아서 `JsonDocument` 로 필요한 값만 꺼내 **Model 객체**에 담습니다.

## 왜 필요했나

v0.0.9 대시보드에 날씨 위젯을 넣으면서 처음으로 **바깥 세상의 데이터**가 필요해졌습니다. Open-Meteo 는 API 키 없이 무료라 공부용으로 좋습니다.

## 핵심 개념

### 요청 → 응답

```
GET https://api.open-meteo.com/v1/forecast?latitude=37.5&longitude=127.0&current=temperature_2m
                                            └──────────── 쿼리: 무엇을 원하는지 ────────────┘
응답(JSON):
{ "current": { "temperature_2m": 18.3, ... }, "daily": { "time": ["2026-11-21", ...], ... } }
```

### 꼭 알아야 할 3가지

| 주제 | MyApp 의 선택 | 이유 |
|---|---|---|
| **HttpClient 는 하나만** | `static readonly` 로 하나 만들어 계속 사용 | 요청마다 `new HttpClient()` 하면 연결(소켓)이 계속 쌓여 고갈될 수 있음 |
| **시간 제한** | `Timeout = 15초` | 서버가 답이 없을 때 스레드가 영원히 기다리지 않게 |
| **숫자 형식** | `CultureInfo.InvariantCulture` | 어떤 PC 는 소수점이 `,` 라서 `37,5` 로 보내질 수 있음 |

### JsonDocument 로 필요한 것만

응답 전체를 클래스로 만들 필요 없이, 길을 따라 내려가며 값을 꺼냅니다.

```csharp
using JsonDocument doc = JsonDocument.Parse(json);
double temp = doc.RootElement.GetProperty("current").GetProperty("temperature_2m").GetDouble();
```

- 없을 수도 있는 값은 `TryGetProperty` (검색 결과가 0개면 `"results"` 자체가 없음)
- `null` 일 수 있는 값은 `ValueKind` 확인 (강수 확률이 비어 있는 날)

## 이 앱에서 따라가기

1. **HttpClient 하나** — [static readonly HttpClient](src:Services/WeatherService.cs#private+static+readonly+HttpClient+Http)
2. **URL 만들기** — [InvariantCulture 로 위도 · 경도 넣기](src:Services/WeatherService.cs#CultureInfo.InvariantCulture) , 사용자가 친 지역 이름은 [Uri.EscapeDataString](src:Services/WeatherService.cs#Uri.EscapeDataString) 으로 (한글 · 공백을 URL 에 넣을 수 있게).
3. **받기** — [Download](src:Services/WeatherService.cs#private+static+string+Download) : 비동기 메서드를 `.GetAwaiter().GetResult()` 로 **기다려서** 동기로 씁니다. 이 서비스는 **백그라운드 스레드에서만** 부르기 때문에 괜찮습니다 (UI 스레드에서 이러면 화면이 멈춤).
4. **꺼내기** — [JsonDocument.Parse](src:Services/WeatherService.cs#JsonDocument.Parse) → `GetProperty` 로 내려가기.
5. **없을 수도 있는 값** — [TryGetProperty](src:Services/WeatherService.cs#TryGetProperty) , [ValueKind 확인](src:Services/WeatherService.cs#JsonValueKind.Number)
6. **누가 부르나** — 날씨 주기 스레드 (노트 14).

## 흔한 실수

- **UI 스레드에서 `.Result` / `.GetResult()`** → 화면이 멈추고, 상황에 따라 영원히 멈추는 교착(deadlock).
- **요청마다 `new HttpClient()`** → 많이 부르면 소켓 고갈.
- **`GetProperty` 로 없는 값 꺼내기** → `KeyNotFoundException`. 응답이 늘 같다고 믿지 말 것.
- **비공식 API 의존** → 주식(Yahoo) 주소는 공식이 아니라 예고 없이 막힐 수 있습니다. 실패해도 앱이 죽지 않게 try/catch + 재시도 (노트 14).

## 직접 해 보기

1. 브라우저 주소창에 `https://api.open-meteo.com/v1/forecast?latitude=37.5&longitude=127&current=temperature_2m` 를 넣어 JSON 을 직접 보세요.
2. `WeatherService` 에 `current` 의 `wind_direction_10m` 을 추가로 꺼내 `WeatherModel` 에 담아 보세요.

## 자가 점검

1. HttpClient 를 하나만 만들어 쓰는 이유는?
2. 위도를 문자열에 넣을 때 InvariantCulture 를 쓰는 이유는?

### 정답

1. 요청마다 새로 만들면 연결이 바로 정리되지 않아 쌓이고(소켓 고갈), 매번 연결을 새로 맺어 느립니다.
2. 지역 설정에 따라 소수점이 쉼표로 바뀌어 서버가 못 알아듣는 일을 막기 위해.
