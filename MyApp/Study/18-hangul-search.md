# 초성 검색 — 한글 글자를 숫자로 계산하기

> 처음 나온 버전 **v0.1.8** (용어 사전, 초성 바로 찾기)

## 한 줄 요약

한글 완성형 글자(가~힣)는 유니코드에서 **규칙적인 순서**로 놓여 있어서, 간단한 나눗셈으로 초성을 계산할 수 있습니다. `ㅇㄷㅇㅌ` → "업데이트" 를 찾는 원리입니다.

## 왜 필요했나

용어 사전을 만들고 보니 빠르게 찾고 싶을 때 한글 자판을 다 치기 귀찮았습니다. 휴대폰 연락처처럼 **초성만 쳐도** 찾고 싶었고, 목록 위에 **ㄱ ~ ㅎ, A ~ Z 색인**도 필요했습니다.

## 핵심 개념

### 한글 글자 번호의 규칙

완성형 한글 11,172자는 `'가'`(0xAC00)부터 이 순서로 놓여 있습니다.

```
번호 = (초성 × 21 + 중성) × 28 + 종성
         초성 19개, 중성 21개, 종성 28개(받침 없음 포함)
```

그래서 **초성 번호 = (글자 - '가') / 588** 입니다. (588 = 21 × 28)

```csharp
const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";   // 초성 19개, 순서 중요
char c = '업';
char initial = Initials[(c - '가') / 588];   // 'ㅇ'
```

### 검색 규칙 세 가지

| 함수 | 하는 일 |
|---|---|
| `Matches(query)` | 용어 · 설명에 글자가 들어 있으면 ✓, 또는 **초성만 쳤으면** 초성 문자열에서 찾기 |
| `Rank(query)` | 정렬 점수: 정확히 같음(0) → 앞부분 같음(1) → 포함(2) → 나머지(3) |
| `IndexOf(term)` | 색인 칩: 첫 글자 초성. 된소리는 기본 자음으로 (ㄲ → ㄱ) |

### LINQ 로 거르고 정렬

```csharp
AllTerms.Where(t => t.Matches(query))      // 거르기
        .OrderBy(t => t.Rank(query))       // 가까운 것부터
```

## 이 앱에서 따라가기

1. **초성 표** — [Initials](src:Models/TermModel.cs#private+const+string+Initials)
2. **초성 문자열 만들기** — [ToInitials](src:Models/TermModel.cs#public+static+string+ToInitials) : 한글이면 계산, 아니면 그대로.
3. **초성만 쳤는지** — [IsInitialsOnly](src:Models/TermModel.cs#public+static+bool+IsInitialsOnly)
4. **찾기** — [Matches](src:Models/TermModel.cs#public+bool+Matches)
5. **정렬 점수** — [Rank](src:Models/TermModel.cs#public+int+Rank)
6. **색인 칩** — [IndexOf](src:Models/TermModel.cs#public+static+string+IndexOf) + [BaseInitial (된소리 묶기)](src:Models/TermModel.cs#private+static+char+BaseInitial)
7. **쓰는 곳** — 용어 사전 [ApplyFilter](src:ViewModels/GlossaryViewModel.cs#private+void+ApplyFilter) , 검색 결과의 용어 구역 [t.Matches(query)](src:ViewModels/EntryListViewModel.cs#t.Matches%28query)

## 흔한 실수

- **초성 표 순서를 바꿈** (ㄲ 을 빼거나 위치 바꿈) → 계산이 전부 어긋남. 유니코드 순서 그대로 19개.
- **한글 범위 확인 없이 계산** → 'A' 같은 글자를 넣으면 음수 인덱스 예외. `c >= '가' && c <= '힣'` 확인 필수.
- **자모 'ㅇ' 과 완성형 '이' 혼동** → 'ㅇ'(호환 자모, 0x3147)는 완성형 범위 밖입니다. 그래서 `IsInitialsOnly` 로 따로 판단.

## 직접 해 보기

1. 중성(모음)도 계산해 보세요: `중성 번호 = ((c - '가') % 588) / 28`. "가나다" 의 중성이 모두 'ㅏ' 인지 확인.
2. `Rank` 에 "초성이 정확히 같으면 1" 규칙을 추가해서 `ㅇㄷㅇㅌ` 검색 때 "업데이트" 가 맨 위로 오게 해 보세요.

## 자가 점검

1. 왜 588 로 나누나요?
2. 'ㄲ' 으로 시작하는 용어가 색인 'ㄱ' 칩에 들어가는 이유는?

### 정답

1. 초성 하나마다 중성 21 × 종성 28 = 588 글자씩 묶여 있기 때문.
2. `BaseInitial` 이 된소리(ㄲ ㄸ ㅃ ㅆ ㅉ)를 기본 자음으로 바꿔서 색인을 만들기 때문 (칩 개수를 줄이려고).
