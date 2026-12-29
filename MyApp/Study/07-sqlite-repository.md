# SQLite 와 Repository — SQL 을 한곳에

> 처음 나온 버전 **v0.0.2** · 먼저 읽기 [06 작업 스레드](note:06-work-thread)

## 한 줄 요약

데이터는 파일 하나짜리 DB **SQLite** 에 저장하고, 테이블마다 **Repository** 클래스를 두어 SQL 을 그 안에만 씁니다. 화면(ViewModel)은 SQL 을 모르고 `Host.Entries.GetAll()` 처럼 부르기만 합니다.

## 왜 필요했나

- 기록이 늘어나고, 검색 · 날짜별 조회가 필요해짐 → 파일(JSON)로는 검색이 느리고 불편.
- SQLite 는 **설치가 필요 없는** DB 입니다. `myapp.db` 파일 하나가 DB 전체.
- SQL 이 화면 코드 곳곳에 흩어지면 테이블을 바꿀 때 다 찾아다녀야 합니다 → **Repository** 에 모음.

## 핵심 개념

```
ViewModel ──▶ Host.Glossary.GetAll()        (Repository: 무엇을 가져올지)
          ──▶ Db.Query(sql, 읽는법, 매개변수) (AppDatabase: 연결 열고 실행하는 공통 부분)
          ──▶ myapp.db
```

| 개념 | 설명 |
|---|---|
| **매개변수(@이름)** | SQL 에 값을 글자로 이어 붙이지 않고 `@t` 자리에 넣음 → **SQL 인젝션 방지**, 따옴표 문제 없음 |
| **CREATE TABLE IF NOT EXISTS** | 처음 실행이면 만들고, 있으면 건너뜀 |
| **칼럼 추가 마이그레이션** | 새 버전에서 칼럼이 늘면 "없으면 ALTER TABLE" |
| **트랜잭션** | 여러 줄 쓰기를 "전부 성공 아니면 전부 취소" 로 묶음. 한 번에 쓰면 훨씬 빠름 |

```csharp
// 나쁜 예: 이름에 ' 가 들어가면 SQL 이 깨지고, 공격에도 열림
Db.Execute($"DELETE FROM Glossary WHERE Term = '{term}'");

// MyApp 방식: 값은 매개변수로
Db.Execute("DELETE FROM Glossary WHERE Id = @id", ("@id", id));
```

## 이 앱에서 따라가기

1. **DB 파일 위치** — [AppPaths.DatabaseFile](src:Core/AppPaths.cs#DatabaseFile+=+Path.Combine) (`%LOCALAPPDATA%\MyApp\myapp.db`)
2. **테이블 만들기** — [CREATE TABLE … Entries](src:Data/AppDatabase.cs#CREATE+TABLE+IF+NOT+EXISTS+Entries)
3. **나중에 칼럼 추가** — [Category 칼럼 추가](src:Data/AppDatabase.cs#ADD+COLUMN+Category) (v0.1.9 용어 카테고리)
4. **공통 실행 도우미** — [Execute](src:Data/AppDatabase.cs#public+int+Execute) / [Query&lt;T&gt;](src:Data/AppDatabase.cs#public+List%3CT%3E+Query) / [매개변수 넣기](src:Data/AppDatabase.cs#command.Parameters.AddWithValue)
5. **Repository 예** — [EntryRepository 의 공통 SELECT](src:Data/EntryRepository.cs#private+const+string+SelectSql) : JOIN 을 한 번만 써 두고 조건만 붙여 재사용.
6. **트랜잭션** — [용어 여러 개 등록](src:Data/GlossaryRepository.cs#BeginTransaction) : 100개를 넣어도 한 번에.
7. **항상 작업 스레드에서** — Repository 메서드는 화면에서 직접 부르지 않고 `Host.Worker.Run(...)` 안에서 부릅니다 (노트 06).

## 흔한 실수

- **문자열로 SQL 조립** → 인젝션 · 따옴표 오류. 항상 매개변수.
- **`using` 없이 연결 열기** → 파일 잠금이 풀리지 않아 다음 작업이 실패. MyApp 은 `using SqliteConnection` 으로 매번 닫습니다.
- **날짜를 문자열로 저장** → MyApp 은 `"yyyy-MM-ddTHH:mm:ss"` 문자열을 씁니다. 정렬은 되지만 시간대 정보가 없습니다 (서버 DB 로 갈 때 바꿀 점, 평가 덱 참고).
- **스키마 버전 없이 칼럼만 확인** → 지금은 `HasColumn` 으로 버팁니다. 변경이 많아지면 `PRAGMA user_version` 으로 번호를 매기는 게 안전합니다.

## 직접 해 보기

1. `GlossaryRepository` 에 `public int Count()` 를 만들어 `SELECT COUNT(*) FROM Glossary` 를 돌려 보세요 (`Db.Scalar` 사용).
2. [DB Browser for SQLite](https://sqlitebrowser.org) 로 `myapp.db` 를 열어 테이블 5개를 직접 보세요.

## 자가 점검

1. `@t` 매개변수를 쓰는 이유 두 가지는?
2. 트랜잭션 없이 100개를 넣다가 50번째에서 오류가 나면?

### 정답

1. SQL 인젝션 방지, 값 안의 따옴표 · 특수문자 걱정 없음 (+ 같은 SQL 재사용).
2. 49개는 이미 들어가 있어 반쪽짜리 데이터가 남습니다. 트랜잭션이면 전부 취소됩니다.
