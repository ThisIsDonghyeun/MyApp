# 비밀번호 저장 — 해시 · 솔트 · PBKDF2

> 처음 나온 버전 **v0.1.6** (로그인, 비밀번호 변경) · 이어서 [17 팝업과 async](note:17-dialog-async)

## 한 줄 요약

비밀번호는 **절대 원문으로 저장하지 않습니다.** 되돌릴 수 없는 함수(해시)로 바꾼 값만 저장하고, 로그인할 때 입력값도 같은 방법으로 바꿔서 **결과끼리** 비교합니다.

## 왜 필요했나

v0.1.6 에서 "기록 입력 · 수정 · 삭제는 로그인해야 가능" 을 만들었습니다. 비밀번호를 `settings.json` 에 그대로 쓰면 파일을 연 누구나 볼 수 있습니다.

## 핵심 개념

| 용어 | 뜻 | 왜 |
|---|---|---|
| **해시** | 글자 → 고정 길이 값. 거꾸로 못 돌림 | 파일을 봐도 원래 비밀번호를 모름 |
| **솔트** | 사용자마다 다른 랜덤 값을 섞음 | 같은 비밀번호라도 저장 값이 달라짐 → 미리 계산한 표(레인보우 테이블) 무력화 |
| **반복(Iterations)** | 해시를 10만 번 반복 | 일부러 **느리게** → 무작위 대입 공격에 시간이 오래 걸림 |
| **PBKDF2** | 위 셋을 한 번에 해 주는 표준 방법 | .NET 에 들어 있음 |

```
저장할 때:  salt = 랜덤 16바이트
           hash = PBKDF2(비밀번호, salt, 100000번, SHA256)
           settings.json 에 salt, hash 저장 (Base64 글자로)

확인할 때:  PBKDF2(입력값, 저장된 salt, 100000번) == 저장된 hash ?
```

## 이 앱에서 따라가기

1. **해시 함수** — [Rfc2898DeriveBytes.Pbkdf2](src:Core/AuthService.cs#Rfc2898DeriveBytes.Pbkdf2) , 반복 횟수 [Iterations](src:Core/AuthService.cs#private+const+int+Iterations)
2. **솔트 만들기** — [RandomNumberGenerator.GetBytes(16)](src:Core/AuthService.cs#RandomNumberGenerator.GetBytes) : `Random` 이 아니라 **암호용 난수**.
3. **확인** — [Verify](src:Core/AuthService.cs#public+bool+Verify)
4. **약점 — 기본 비밀번호** — [DefaultPassword](src:Core/AuthService.cs#public+const+string+DefaultPassword) : 아직 비밀번호를 정하지 않았으면 `12345678`. 코드에 있으니 소스를 본 사람은 압니다. (평가 덱 "보완 필요")

> 이 로그인은 **"실수로 지우지 않게 막는 잠금"** 수준입니다. 진짜 보안은 서버가 확인하는 로그인(OAuth)이 필요하고, Web DB 로 갈 때 바꿀 부분입니다.

## 흔한 실수

- **원문 저장 / 단순 SHA256 한 번** → 빠른 해시는 컴퓨터가 초당 수억 번 시도할 수 있습니다.
- **솔트를 모두 같게** → 같은 비밀번호를 쓰는 사람끼리 해시가 같아져서 티가 남.
- **`new Random()` 으로 솔트** → 예측 가능한 난수.
- **문자열 비교로 끝** — 아주 엄밀하게는 걸리는 시간 차이로 정보가 샐 수 있어서 `CryptographicOperations.FixedTimeEquals` 를 쓰기도 합니다.

## 직접 해 보기

1. 비밀번호를 바꾼 뒤 `%LOCALAPPDATA%\MyApp\settings.json` 을 열어 `PasswordHash` 와 `PasswordSalt` 를 보세요. 같은 비밀번호로 한 번 더 바꾸면 값이 달라지나요?
2. `Iterations` 를 1,000,000 으로 바꾸면 로그인이 얼마나 느려지는지 재 보세요.

## 자가 점검

1. 솔트가 없으면 어떤 공격에 약해지나요?
2. 해시를 일부러 느리게 만드는 이유는?

### 정답

1. 흔한 비밀번호의 해시를 미리 계산해 둔 표(레인보우 테이블)로 바로 찾아내는 공격.
2. 한 번 확인은 사람에게 티가 안 나지만, 수십억 개를 대입해 보는 공격자에게는 그만큼 오래 걸리게 하려고.
