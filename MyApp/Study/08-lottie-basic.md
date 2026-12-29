# Lottie 기초 — JSON 으로 된 애니메이션

> 처음 나온 버전 **v0.0.2** · 이어서 [10 첨부 속성 (LottieAssist)](note:10-dependency-attached-property) · [28 Lottie JSON 직접 만들기](note:28-lottie-json)

## 한 줄 요약

**Lottie** 는 디자이너가 After Effects 로 만든 애니메이션을 **JSON 파일**로 내보낸 것입니다. 이미지(GIF)보다 작고, 크기를 키워도 깨지지 않습니다. WPF 에서는 **LottieSharp** 패키지의 `LottieAnimationView` 로 재생합니다.

## 왜 필요했나

"작업 중" 표시, 빈 목록, 저장 완료처럼 **살아 있는 느낌**이 필요한 곳이 있었습니다. GIF 는 크고 흐리고, Storyboard 로 직접 만들기엔 복잡한 움직임이었습니다.

## 핵심 개념

| 속성 | 뜻 |
|---|---|
| `ResourcePath` | JSON 위치. 실행 파일 안에 넣었으면 `pack://application:,,,/MyApp;component/...` |
| `AutoPlay` | 화면에 나오면 바로 재생 |
| `RepeatCount` | `-1` 무한 반복, `0` 한 번만 |
| `PlayAnimation()` / `StopAnimation()` | 코드에서 재생 / 정지 |

**JSON 을 실행 파일에 넣기** — csproj 에 `<Resource Include="Assets\Lottie\**\*.json" />` 를 쓰면 JSON 이 exe 안에 들어가고, `pack://` 주소로 읽습니다 (원리는 노트 11).

**스타일로 재사용** — 매번 `AutoPlay="True" RepeatCount="-1"` 을 쓰는 대신 `LottieLoop` 스타일 하나로.

```xml
<lottie:LottieAnimationView Style="{StaticResource LottieLoop}" Width="34" Height="34"
                            ResourcePath="{StaticResource LottieLoading}" />
```

## 이 앱에서 따라가기

1. **파일을 exe 에 넣기** — [MyApp.csproj 의 Lottie Resource](src:MyApp.csproj#Lottie+애니메이션:)
2. **경로를 키로** — [LottieLoading](src:Themes/Animations.xaml#LottieLoading) : 경로 문자열을 리소스로 두면 XAML 에서 `{StaticResource LottieLoading}` 으로 짧게.
3. **반복 / 한 번 스타일** — [LottieLoop](src:Themes/Animations.xaml#LottieLoop)
4. **상단 바 로딩 표시** — [작업 중일 때만 보이는 Lottie](src:MainWindow.xaml#StaticResource+LottieLoading) : `Visibility` 를 작업 스레드 상태(노트 06)에 바인딩.
5. **메뉴 아이콘 경로를 코드로 만들기** — [MenuGroupModel.IconPath](src:Models/MenuModels.cs#IconPath+=%3E)

## 흔한 실수

- **csproj 에 Resource 등록을 빼먹음** → 파일은 있는데 화면에 아무것도 안 나옵니다 (오류도 없음).
- **pack 경로 오타** (`component` 빠짐, 어셈블리 이름 틀림) → 마찬가지로 조용히 실패.
- **보이지 않는 곳에서 무한 재생** → Visibility=Collapsed 여도 재생 중이면 CPU 를 씁니다. 필요할 때만 재생하도록 (노트 10 의 LottieAssist).

## 직접 해 보기

1. [LottieFiles](https://lottiefiles.com) 에서 무료 JSON 하나를 받아 `Assets/Lottie/` 에 넣고, 대시보드 제목 옆에 띄워 보세요.
2. `RepeatCount` 를 0 으로 바꾸면 마지막 장면에서 멈추나요?

## 자가 점검

1. Lottie 가 GIF 보다 좋은 점 두 가지는?
2. JSON 파일을 넣었는데 안 나올 때 먼저 볼 곳 두 군데는?

### 정답

1. 파일이 작고, 벡터라서 크기를 키워도 선명합니다 (색 · 속도도 코드로 다루기 쉬움).
2. csproj 의 `Resource` 등록, `pack://application:,,,/MyApp;component/...` 경로.
