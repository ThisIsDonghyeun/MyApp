# 의존성 속성과 첨부 속성 — LottieAssist

> 처음 나온 버전 **v0.0.5** · 먼저 읽기 [01 MVVM](note:01-mvvm-binding) · [08 Lottie](note:08-lottie-basic) · 이어서 [24 템플릿 속 값 전달 (AssetAssist)](note:24-template-plumbing)

## 한 줄 요약

- **의존성 속성(DependencyProperty)** = WPF 가 관리하는 특별한 속성. **바인딩 · 스타일 · 애니메이션의 대상이 될 수 있는 건 이것뿐**입니다.
- **첨부 속성(Attached Property)** = 내 클래스에 정의해 두고 **남의 컨트롤에 붙여 쓰는** 의존성 속성. `Grid.Row` 가 대표 예입니다.

## 왜 필요했나

v0.0.5 에서 메뉴 탭에 Lottie 아이콘을 넣고 "**마우스를 올린 동안만 재생**" 하고 싶었습니다.

- 재생은 `PlayAnimation()` **메서드**, 정지는 `StopAnimation()` **메서드**라서 XAML 로는 부를 수 없습니다.
- XAML 에서 할 수 있는 건 **속성에 값을 바인딩**하는 것뿐.

그래서 "true 가 되면 Play, false 가 되면 Stop 을 불러 주는 **속성**" 을 하나 만들어서 `LottieAnimationView` 에 **붙였습니다.** 그게 `LottieAssist.IsPlaying` 입니다.

```xml
<lottie:LottieAnimationView ResourcePath="..."
    behaviors:LottieAssist.IsPlaying="{Binding IsMouseOver, ElementName=QuitButton}" />
```

## 핵심 개념

### 일반 속성 vs 의존성 속성

```csharp
public string Name { get; set; }    // 일반(CLR) 속성: 바인딩 대상 ❌, Style Setter ❌, 애니메이션 ❌
```

의존성 속성은 값을 객체 필드가 아니라 **WPF 의 속성 시스템**에 저장합니다. 그래서 "스타일에서 온 값, 바인딩에서 온 값, 애니메이션 중인 값" 중 무엇을 쓸지 WPF 가 정해 줄 수 있습니다.

### 첨부 속성 만드는 4줄

```csharp
public static class LottieAssist
{
    // ① 등록: 이름, 값 타입, 주인 클래스, 기본값 + 값이 바뀌면 부를 함수
    public static readonly DependencyProperty IsPlayingProperty =
        DependencyProperty.RegisterAttached("IsPlaying", typeof(bool), typeof(LottieAssist),
            new PropertyMetadata(false, OnIsPlayingChanged));

    // ② XAML 이 읽고 쓸 때 쓰는 Get / Set (이름 규칙: Get + 속성 이름)
    public static bool GetIsPlaying(DependencyObject e) => (bool)e.GetValue(IsPlayingProperty);
    public static void SetIsPlaying(DependencyObject e, bool v) => e.SetValue(IsPlayingProperty, v);

    // ③ 값이 바뀌면: 붙어 있는 대상(d)을 꺼내서 원하는 일
    private static void OnIsPlayingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { ... }
}
```

핵심은 ③ 입니다. **"속성 값이 바뀌는 순간" 을 이벤트처럼 받아서 메서드를 부를 수 있다** — 이게 XAML 과 메서드 사이의 다리가 됩니다.

## 이 앱에서 따라가기

1. **등록** — [RegisterAttached](src:Behaviors/LottieAssist.cs#RegisterAttached)
2. **Get / Set** — [GetIsPlaying](src:Behaviors/LottieAssist.cs#public+static+bool+GetIsPlaying)
3. **값이 바뀔 때** — [OnIsPlayingChanged](src:Behaviors/LottieAssist.cs#private+static+void+OnIsPlayingChanged) : 붙은 대상이 `LottieAnimationView` 인지 확인하고 Play / Stop.
4. **사용** — [Quit 버튼의 Lottie](src:MainWindow.xaml#behaviors:LottieAssist.IsPlaying) : 버튼의 `IsMouseOver`(의존성 속성)를 바인딩 → 마우스가 올라가면 true → Play.
5. **나중에 추가한 같은 방식** — [ReplayWhen](src:Behaviors/LottieAssist.cs#ReplayWhenProperty) (v0.2.0): true 가 될 때마다 처음부터 다시.

### 실제로 겪은 "일반 속성" 실수

공부 노트 화면을 만들 때 MdXaml 의 `ClickAction` 을 Style Setter 에 넣었더니, 화면이 열리지 않았습니다. `ClickAction` 은 **일반 속성**이라 Setter 에 쓸 수 없었기 때문입니다. → [Study.xaml 의 주석](src:Themes/Study.xaml#ClickAction+은+의존성+속성이+아니라서)

**확인 방법**: 그 클래스에 `XxxProperty` 라는 static 필드가 있으면 의존성 속성입니다. (`MarkdownProperty` 는 있고 `ClickActionProperty` 는 없음)

## 흔한 실수

- **Get/Set 이름을 규칙과 다르게** (`GetPlaying`) → XAML 에서 속성을 못 찾음.
- **③ 에서 대상 타입을 확인하지 않음** → 엉뚱한 컨트롤에 붙였을 때 예외.
- **값이 같으면 ③ 이 안 불림** → true → true 는 변화가 아님. 그래서 "다시 재생" 은 false 를 거쳐야 합니다.
- **첨부 속성을 남발** → 읽는 사람이 값의 흐름을 따라가기 어려워집니다. 다른 방법(Content 에 직접, BasedOn 스타일)이 없을 때만.

## 직접 해 보기

1. `LottieAssist` 에 `IsVisiblePlaying` 을 만들어서, 요소의 `IsVisible` 이 true 일 때만 재생되게 해 보세요.
2. 대시보드 아무 `TextBlock` 에 `Grid.Row="1"` 을 붙여 보세요 (Grid 안이 아니면 무시됨). 첨부 속성은 "붙일 수는 있지만 쓰는 건 주인이 정한다" 는 뜻을 확인하세요.

## 자가 점검

1. 바인딩 대상이 될 수 있는 속성의 조건은?
2. 메서드(PlayAnimation)를 XAML 에서 간접적으로 부를 수 있게 한 원리는?

### 정답

1. 의존성 속성이어야 합니다 (`XxxProperty` static 필드가 있는 속성).
2. 첨부 속성 값이 바뀔 때 부르는 콜백(PropertyChangedCallback)에서 그 메서드를 호출합니다. XAML 은 속성 값만 바꾸고, 콜백이 메서드를 부릅니다.
