# 외부 프로그램 실행 — Process 로 git 부리기

> 처음 나온 버전 **v0.2.0** (형상 관리 모듈) · 먼저 읽기 [14 주기 스레드](note:14-periodic-updater) · 이어서 [27 async/await](note:27-async-await)

## 한 줄 요약

`Process` 로 `git.exe` 를 실행하고, **표준 출력 / 오류를 가로채서** 글자로 받은 뒤 파싱합니다. 라이브러리 없이 터미널에서 치는 git 명령을 그대로 씁니다.

## 왜 필요했나

앱 안에서 Commit · Push 를 하고 싶었습니다. git 라이브러리(LibGit2Sharp)도 있지만

- 사용자가 이미 설치한 **git 과 똑같이 동작** (설정 · 로그인 · .gitignore 그대로)
- GitHub 로그인을 **Git Credential Manager** 가 알아서 처리
- 터미널에서 배운 명령을 그대로 공부할 수 있음

## 핵심 개념

### Process 설정

| 설정 | 왜 |
|---|---|
| `UseShellExecute = false` | 출력을 가로채려면 필수 |
| `RedirectStandardOutput / Error = true` | 결과 글자를 받기 |
| `StandardOutputEncoding = UTF8` | 한글 파일 이름 |
| `CreateNoWindow = true` | 검은 콘솔 창 안 띄우기 |
| `WorkingDirectory = 저장소 폴더` | git 은 "지금 폴더" 의 저장소를 봄 |
| `GIT_TERMINAL_PROMPT=0` | 비밀번호를 콘솔에서 묻느라 **영원히 멈추는 것** 방지 |

### 출력과 오류를 동시에 읽기

```csharp
Task<string> output = process.StandardOutput.ReadToEndAsync();   // 동시에
Task<string> error  = process.StandardError.ReadToEndAsync();
process.WaitForExit(timeout);
```

하나를 다 읽은 다음 다른 걸 읽으면, 출력이 많을 때 **버퍼가 꽉 차서 git 이 멈추고 우리는 기다리는** 교착이 생길 수 있습니다.

### 기계가 읽기 좋은 출력 고르기

- `git status --porcelain=v1 -b -z` : 사람용이 아닌 **고정 형식**. `-z` 는 줄 구분을 NUL(`\0`)로 → 공백 · 한글 경로도 안전.
- `git log --pretty=format:%H%x1f%s%x1e` : 필드 사이 `\x1f`, 커밋 사이 `\x1e` 같은 **절대 안 나올 글자**로 나눔.

### 한 번에 하나만

상단 바 상태 확인(1분마다)과 사용자의 Commit 이 겹치면 git 이 `index.lock` 충돌을 냅니다. 그래서 `lock (_sync)` 로 **git 명령은 한 번에 하나**만.

## 이 앱에서 따라가기

1. **실행** — [Run](src:Services/GitService.cs#public+GitResult+Run) : [lock](src:Services/GitService.cs#lock+%28_sync%29) , [GIT_TERMINAL_PROMPT](src:Services/GitService.cs#GIT_TERMINAL_PROMPT) , [동시에 읽기](src:Services/GitService.cs#ReadToEndAsync) , [시간 제한](src:Services/GitService.cs#process.WaitForExit%28timeout%29)
2. **status 파싱** — [porcelain 명령](src:Services/GitService.cs#status+--porcelain=v1+-b+-z+-uall) → [브랜치 줄 해석](src:Services/GitService.cs#private+static+void+ParseBranchLine) ("## main...origin/main [ahead 1]")
3. **log 파싱** — [%x1f 구분](src:Services/GitService.cs#%25x1f)
4. **커밋 메시지는 표준 입력으로** — [commit -F -](src:Services/GitService.cs#commit+-F+-) : 따옴표 · 여러 줄 · 한글을 명령줄 이스케이프 걱정 없이.
5. **오류를 사람 말로** — [Explain](src:Services/GitService.cs#Explain%28GitResult) (v0.2.1, "커밋 없이 Push" 디버깅 후 추가)

## 흔한 실수

- **출력을 순서대로 읽기** → 큰 출력에서 교착.
- **시간 제한 없음** → 네트워크 문제로 Push 가 영원히 안 끝남.
- **사람용 출력 파싱** (`git status`) → git 버전 · 언어 설정에 따라 문구가 바뀜. `--porcelain` 같은 기계용 형식.
- **메시지를 명령줄에 넣기** (`commit -m "..."`) → 메시지 안의 따옴표에서 깨짐.

## 직접 해 보기

1. 터미널에서 `git status --porcelain=v1 -b` 와 그냥 `git status` 를 비교해 보세요.
2. `GitService` 에 `GetLastCommitDate()` 를 만들어 보세요 (`git log -1 --format=%ci`).

## 자가 점검

1. 표준 출력과 오류를 동시에 읽는 이유는?
2. `-z` 옵션을 쓰는 이유는?

### 정답

1. 한쪽 버퍼가 꽉 차면 git 이 쓰기를 멈추고, 우리는 다른 쪽을 기다려서 서로 영원히 기다리는 교착이 생길 수 있기 때문.
2. 항목을 NUL 문자로 구분해서 공백 · 특수문자 · 한글이 든 경로도 안전하게 나누려고.
