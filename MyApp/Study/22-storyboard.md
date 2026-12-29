# Storyboard 애니메이션 — 속성 값을 시간에 따라 바꾸기

> 처음 나온 버전 **v0.1.9** (Storyboard 애니메이션 모음) · 먼저 읽기 [12 ControlTemplate](note:12-control-template) · [20 Freeze](note:20-freeze-threads)

## 한 줄 요약

WPF 애니메이션은 "**어떤 속성을, 어디서 어디까지, 몇 초 동안**" 바꿀지 적은 것입니다. 묶음이 `Storyboard`, 시작 신호가 `EventTrigger` / `Trigger.EnterActions` 입니다. Lottie 없이 XAML 만으로 움직임을 만듭니다.

## 왜 필요했나

버튼을 누르면 살짝 작아지는 느낌, 알림 종이 흔들리는 느낌 같은 **작은 움직임**은 Lottie 파일을 만들기엔 과하고, 코드로 타이머를 돌리기엔 번거롭습니다. Storyboard 는 XAML 몇 줄로 끝납니다.

## 핵심 개념

### 기본 문법

```xml
<Style x:Key="AnimPulse" TargetType="FrameworkElement">
    <Setter Property="RenderTransformOrigin" Value="0.5,0.5" />     <!-- 가운데 기준 -->
    <Setter Property="RenderTransform"><Setter.Value><ScaleTransform /></Setter.Value></Setter>
    <Style.Triggers>
        <EventTrigger RoutedEvent="FrameworkElement.Loaded">        <!-- 언제: 화면에 나오면 -->
            <BeginStoryboard>
                <Storyboard RepeatBehavior="Forever" AutoReverse="True">
                    <DoubleAnimation Storyboard.TargetProperty="(UIElement.RenderTransform).(ScaleTransform.ScaleX)"
                                     To="1.15" Duration="0:0:0.8" />  <!-- 무엇을 · 어디까지 · 얼마 동안 -->
                </Storyboard>
            </BeginStoryboard>
        </EventTrigger>
    </Style.Triggers>
</Style>
```

### 속성 경로 읽는 법

`(UIElement.RenderTransform).(ScaleTransform.ScaleX)` = "이 요소의 RenderTransform 을 꺼내서, 그게 ScaleTransform 이니 그 ScaleX".
여러 변환을 묶었으면 `(UIElement.RenderTransform).(TransformGroup.Children)[0].(ScaleTransform.ScaleX)` 처럼 **몇 번째**인지 씁니다.

> 실제 사고 (v0.2.0): 버튼 공통 스타일은 `ScaleTransform` 을 움직이는데, "흔들기" 버튼이 RenderTransform 을 `TranslateTransform` 으로 바꿔 버려서 경로가 안 맞아 예외가 날 뻔했습니다. → `TransformGroup` 에 [0] 크기, [1] 이동 두 개를 넣고 각자 번호로 지정해 해결.

### 시작 신호 3가지

| 신호 | 예 |
|---|---|
| `EventTrigger RoutedEvent="FrameworkElement.Loaded"` | 나타나자마자 (반복 애니메이션) |
| `EventTrigger RoutedEvent="UIElement.MouseEnter"` | 마우스 올릴 때 |
| `Trigger Property="IsPressed"` 의 `EnterActions` / `ExitActions` | 상태가 켜질 때 / 꺼질 때 |

### 느낌을 만드는 Easing

`CubicEase`(부드럽게), `BackEase`(살짝 넘었다 돌아옴), `ElasticEase`(탱글), `BounceEase`(통통). 같은 움직임도 Easing 하나로 성격이 바뀝니다.

### 시간차(BeginTime)

같은 애니메이션을 0초, 0.6초, 1.2초에 시작하면 물결 · 점 3개 타이핑 같은 효과가 됩니다.

## 이 앱에서 따라가기

1. **가장 단순한 예** — [AnimPulse](src:Themes/UiAssets/Motion.xaml#AnimPulse) , [Loaded 신호](src:Themes/UiAssets/Motion.xaml#FrameworkElement.Loaded)
2. **속성 경로** — [ScaleX 경로](src:Themes/UiAssets/Motion.xaml#%28UIElement.RenderTransform%29.%28ScaleTransform.ScaleX%29)
3. **TransformGroup 번호 지정** — [버튼 누름 효과 [0]](src:Themes/UiAssets/Buttons.xaml#TransformGroup.Children%29%5B0%5D)
4. **Easing** — [BounceEase](src:Themes/UiAssets/Motion.xaml#BounceEase) , [ElasticEase](src:Themes/UiAssets/Motion.xaml#ElasticEase)
5. **시간차 물결** — [BeginTime 0.6초](src:Views/UiAssets/UiMotionSection.xaml#Storyboard+RepeatBehavior=%22Forever%22+Duration=%220:0:1.8%22+BeginTime)
6. 앱에서 직접 보기: 설정 → UI Assets → **Motion** 구역의 카드마다 [</>] 코드 보기.

## 흔한 실수

- **RenderTransform 을 안 만들어 둠** → 움직일 대상이 없어서 예외 ("TransformGroup ... 경로를 확인할 수 없음").
- **경로의 변환 종류가 실제와 다름** (Scale 인데 Translate 로 씀) → 같은 예외.
- **Margin · Width 를 애니메이션** → 매 프레임 레이아웃을 다시 계산해서 느리고 주변이 출렁임. 가능하면 `RenderTransform` / `Opacity`.
- **안 보이는 곳에서 Forever 반복** → CPU 를 계속 씀.

## 직접 해 보기

1. `AnimPulse` 를 복사해서 `AnimFadeLoop` 를 만들어 보세요 (Opacity 1 → 0.3, AutoReverse).
2. Motion 구역의 Ripple 에서 BeginTime 을 0.3초 간격으로 바꾸면 느낌이 어떻게 달라지나요?

## 자가 점검

1. `(UIElement.RenderTransform).(TransformGroup.Children)[1].(TranslateTransform.X)` 를 말로 풀어 보세요.
2. 크기 변화를 Width 대신 ScaleTransform 으로 하는 이유는?

### 정답

1. 이 요소의 RenderTransform(= TransformGroup)의 두 번째 변환(TranslateTransform)의 X 값.
2. RenderTransform 은 레이아웃을 다시 계산하지 않고 그릴 때만 적용되어 빠르고, 주변 요소가 밀리지 않기 때문.
