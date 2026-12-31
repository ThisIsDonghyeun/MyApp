# 39. Lite Mode 전용 화면 — 미끄러지는 탭과 밀려 들어오는 화면

> 한 줄 요약: 작은 창 전용 화면(`LiteShellView`)에 탭 두 개(Upload / Answering Assistant)를 두고, 고른 탭 밑의 색 알약과 화면을 **DoubleAnimation + 감속 곡선(Easing)** 으로 `TranslateTransform.X` · `Opacity` 를 움직여 미끄러지게 한다. 데이터는 ViewModel, 움직임은 View(코드 비하인드).

## 왜

- 보통 화면에서 버튼만 숨기는 방식으로는 작은 창에 안 맞았다 (넓은 줄, 고정 폭 열) → 작은 창에 맞춘 전용 화면
- 딱딱하게 바뀌는 탭보다, 어디서 어디로 가는지 눈에 보이는 움직임이 덜 헷갈린다

## 핵심

1. **두 화면을 겹쳐 두고 살려 둔다** — Lite Mode 를 켤 때 `StudyManageAiViewModel` · `StudyAiViewModel` 을 한 번 만들고(`PageFactory`), 탭을 오가도 다시 만들지 않는다 → 쓰던 답 · 넣던 파일이 그대로. 보이는 것만 `Visibility` 로
2. **탭 = RadioButton** — 같은 `GroupName` 이라 하나만 켜진다. `IsChecked` 를 ViewModel 의 `IsUploadSelected` / `IsAnswerSelected`(SelectedTab 에서 계산) 와 묶음. 템플릿은 바탕 없이 글자만 (바탕은 밑의 색 알약이)
3. **색 알약 미끄러짐** — 알약 폭 = 탭 줄 폭 ÷ 2 (`SizeChanged` 에서 다시 계산). 탭이 바뀌면 `TranslateTransform.X` 를 `탭 번호 × 폭` 으로 `DoubleAnimation` (380ms, `QuarticEase` EaseOut = 빨리 출발해서 부드럽게 멈춤)
4. **화면 밀어 넣기** — 오른쪽 탭으로 가면 새 화면은 X +70 → 0 · Opacity 0 → 1, 옛 화면은 0 → −70 · 1 → 0, 끝나면(`Completed`) 접기. 그사이 다시 그 탭을 골랐으면 접지 않음
5. **자세히 화면** — Lite Mode 에서 다른 화면으로 가면(`Navigator.Go`, 예: [기록 보기]) `MainWindowViewModel` 이 가운데 페이지 대신 `LiteShell.ShowDetail` 로 → 오른쪽에서 밀려 들어오고, [뒤로] 는 밀어낸 **뒤에** ViewModel 의 `CloseDetail` (먼저 비우면 밀어낼 내용이 없어짐)
6. **글자색은 시간이 아니라 위치로** — 고른 탭 글자를 `IsChecked` 로 바로 흰색으로 바꾸면 알약이 오는 동안(0.38초) 흰 바탕에 흰 글자. 지연(로딩) 문제가 아니라 "색은 즉시, 알약은 천천히" 라서 어긋난 것 → 글자를 두 겹(어두운 · 흰)으로 그리고, 흰 겹은 **알약 모양으로 자르고(Clip)** 그 모양에 알약과 **같은 TranslateTransform** 을 걸어 같이 움직이게. 어두운 겹은 `CombinedGeometry(Exclude)` 로 알약 자리만 빼고. 알약이 덮은 부분만 흰색이라 애니메이션 중에도 절대 안 어긋난다
7. **애니메이션 값이 남는다** — `BeginAnimation` 은 끝난 뒤에도 마지막 값을 붙잡고 있어서(FillBehavior.HoldEnd) 그냥 `X = 0` 을 넣어도 안 바뀐다 → `BeginAnimation(속성, null)` 로 애니메이션을 떼고 값을 넣는다 (`ShowTabNow`)

## 따라가기

1. [LiteShellViewModel (탭 · 자세히)](src:ViewModels/LiteShellViewModel.cs#public+partial+class+LiteShellViewModel) → [Open (두 화면 만들기)](src:ViewModels/LiteShellViewModel.cs#public+void+Open)
2. [MainWindowViewModel.OnNavigated (Lite 면 자세히로)](src:ViewModels/MainWindowViewModel.cs#private+void+OnNavigated)
3. [LiteShellView.xaml (탭 줄 · 겹친 화면 · 자세히)](src:Views/LiteShellView.xaml#x:Name=%22TabGrid%22)
4. [SlideToTab (알약 + 화면)](src:Views/LiteShellView.xaml.cs#private+void+SlideToTab) · [Animate 도우미](src:Views/LiteShellView.xaml.cs#private+static+void+Animate) · [Back_Click](src:Views/LiteShellView.xaml.cs#private+void+Back_Click)
5. [글자 두 겹 자르기 (_pillShape)](src:Views/LiteShellView.xaml.cs#_pillShape+=+new+RectangleGeometry) · 모양: [LiteTabButton](src:Themes/Lite.xaml#x:Key=%22LiteTabButton%22) · [LiteTabIndicator](src:Themes/Lite.xaml#x:Key=%22LiteTabIndicator%22)

## 실수 · 알게 된 것

- 시험 사진(창 캡처)에서 0.09초 장면은 아직 안 움직였고 0.16초 장면에서 알약이 거의 도착 · 새 화면이 반쯤 나타남 → 380ms · EaseOut 이라 처음에 많이 움직인다
- (0.3.5) 고른 탭 글자는 바로 흰색이 되는데 알약은 아직 옛 자리 → 아주 잠깐 흰 바탕에 흰 글자. 글자색 애니메이션 시간을 맞추는 것보다 **위치로 정하기(Clip)** 가 근본 해결 (0.3.6): 0.09초 장면에서 알약이 걸친 글자는 반은 흰색 · 반은 어두운 색

## 직접 해 보기

1. `TabSlide` 를 1초로, `EaseOut` 을 `ElasticEase` 로 바꿔 보세요. 알약이 통통 튀나요?
2. `PageOffset` 을 0 으로 하면 밀려 들어오지 않고 그냥 나타났다 사라짐 (Opacity 만)

## 자가 점검

1. 탭을 오갈 때 화면 ViewModel 을 다시 만들지 않는 이유는?
2. [뒤로] 에서 ViewModel 의 Detail 을 애니메이션 **뒤에** 비우는 이유는?
3. 애니메이션이 끝난 속성에 값을 넣어도 안 바뀌면?
4. 흰 글자 겹의 Clip 에 알약과 같은 Transform 을 쓰는 이유는?

### 정답

1. 쓰던 답 · 넣던 파일 목록이 사라지지 않게 (만들 때 Load 로 다시 읽는 비용도 없음)
2. 먼저 비우면 ContentControl 이 빈 채로 밀려 나가서 내용 없이 사라지는 것처럼 보임
3. `BeginAnimation(속성, null)` 로 애니메이션을 떼고 넣는다 (HoldEnd 가 값을 붙잡고 있음)
4. 같은 객체라 애니메이션 한 번으로 알약과 잘라 낸 모양이 늘 같은 자리 → 시간을 따로 맞출 필요가 없음
