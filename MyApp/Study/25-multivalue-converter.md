# 값 변환기 — IValueConverter 와 IMultiValueConverter

> 처음 나온 버전 **v0.2.0** (RingProgress) · 처음 쓴 변환기는 v0.0.2 의 ShowIfHasValue · 먼저 읽기 [01 MVVM](note:01-mvvm-binding)

## 한 줄 요약

바인딩 값이 **화면 속성이 원하는 형태와 다를 때** 중간에서 바꿔 주는 작은 클래스입니다. 값 하나면 `IValueConverter`, **여러 값을 합쳐서** 하나를 만들면 `IMultiValueConverter`.

## 왜 필요했나

- **v0.0.2** — "값이 있으면 보이기": `bool`, 숫자, 문자열, 목록을 받아서 `Visibility` 로. → `HasValueToVisibilityConverter`
- **v0.2.0** — 원형 진행 표시: 값(64%)만으로는 원을 얼마나 그릴지 모릅니다. **원의 크기, 선 두께, 최대값**까지 알아야 호의 길이가 나옵니다. → 값 4개를 받는 `RingDashConverter`

## 핵심 개념

### 값 하나 → 값 하나

```csharp
public class HasValueToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }    // XAML 에서 Invert="True" 로 반대 버전 만들기
    public object Convert(object value, ...) => (값이 있나?) ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(...) => throw new NotSupportedException();   // 화면 → 값 방향은 안 씀
}
```

XAML 에서 `<conv:HasValueToVisibilityConverter x:Key="ShowIfHasValue" />` 로 사전에 등록하고 `Converter={StaticResource ShowIfHasValue}` 로 씁니다.

### 값 여러 개 → 값 하나 (RingProgress 의 수학)

원 테두리를 **점선**으로 그리면서 "선 길이 = 둘레 × 비율" 로 만들면 진행률만큼만 호가 보입니다.

```
둘레 = π × (지름 - 선두께)          ← 선 가운데를 기준으로 그리기 때문
선 길이 = 둘레 × (Value / Maximum)
StrokeDashArray 단위 = "선 두께" 배수 → 선 길이 / 선두께
결과: [선 길이, 1000]               ← 그리고 아주 긴 빈칸
```

```xml
<Ellipse.StrokeDashArray>
    <MultiBinding Converter="{StaticResource RingDash}">
        <Binding Path="Value"  RelativeSource="{RelativeSource TemplatedParent}" />
        <Binding Path="Maximum" RelativeSource="{RelativeSource TemplatedParent}" />
        <Binding Path="ActualWidth" ElementName="Root" />
        <Binding Path="BorderThickness.Left" RelativeSource="{RelativeSource TemplatedParent}" />
    </MultiBinding>
</Ellipse.StrokeDashArray>
```

값 중 하나라도 바뀌면 (진행률, 크기 조절) 변환기가 다시 불려서 호가 다시 그려집니다.

## 이 앱에서 따라가기

1. **가장 많이 쓰는 변환기** — [HasValueToVisibilityConverter](src:Converters/HasValueToVisibilityConverter.cs#public+bool+Invert) , 사전 등록 [ShowIfHasValue / ShowIfEmpty](src:Themes/Converters.xaml#ShowIfHasValue)
2. **여러 값 변환기** — [RingDashConverter](src:Converters/RingDashConverter.cs#IMultiValueConverter) 의 [둘레 계산](src:Converters/RingDashConverter.cs#double+circumference)
3. **MultiBinding** — [RingProgress 템플릿](src:Themes/UiAssets/Progress.xaml#MultiBinding+Converter)
4. **직접 보기** — UI Assets → Progress → 슬라이더를 움직이면 RingProgress 가 따라 움직입니다.

## 흔한 실수

- **값이 아직 준비 안 됨** — 화면이 처음 그려질 때 `ActualWidth` 가 0 이거나 값이 `DependencyProperty.UnsetValue` 일 수 있습니다. 타입 확인 후 기본값 반환 (RingDash 의 첫 줄).
- **변환기 안에서 무거운 일** → 값이 바뀔 때마다 불리니 가볍게.
- **ConvertBack 을 안 만들고 TwoWay 바인딩** → 입력하는 순간 예외.
- **변환기를 남발** — 단순한 건 ViewModel 에 계산 속성(`public bool HasItems => Items.Count > 0`)을 두는 게 읽기 쉽습니다.

## 직접 해 보기

1. `PercentToColorConverter` 를 만들어 진행률이 30% 미만이면 빨강, 아니면 초록 브러시를 돌려주고, GradientProgressBar 의 Background 에 써 보세요.
2. RingDash 의 `1000` 을 `0` 으로 바꾸면 어떻게 보이나요?

## 자가 점검

1. RingProgress 에 IMultiValueConverter 가 필요한 이유는?
2. StrokeDashArray 값을 선 두께로 나누는 이유는?

### 정답

1. 호 길이를 정하려면 진행률뿐 아니라 최대값 · 원 크기 · 선 두께가 모두 필요하기 때문.
2. StrokeDashArray 의 단위가 픽셀이 아니라 "선 두께의 배수" 이기 때문.
