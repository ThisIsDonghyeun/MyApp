# MaterialDesign 테마 — 남이 만든 스타일 위에 쌓기

> 처음 나온 버전 **v0.0.1** · 다음에 이어지는 노트 [09 ResourceDictionary](note:09-resource-dictionary) · [15 실행 중 테마 바꾸기](note:15-runtime-theme)

## 한 줄 요약

**MaterialDesignInXAML** 패키지는 버튼 · 입력칸 · 카드 등 WPF 기본 컨트롤에 구글 머티리얼 디자인 모양을 입혀 줍니다. MyApp 은 그 위에 `BasedOn` 으로 **조금씩만 바꾼 우리 스타일**을 쌓습니다.

## 왜 필요했나

WPF 기본 컨트롤은 Windows XP 시절 모양입니다. 버튼 하나를 예쁘게 만들려면 ControlTemplate 을 처음부터 그려야 합니다 (노트 12). 처음부터 다 그리는 대신, 잘 만든 디자인 시스템을 가져와 **색과 둥글기만 우리 것으로** 바꾸는 게 빠르고 품질도 높습니다.

## 핵심 개념

1. **테마 등록 (App.xaml)** — `BundledTheme` 이 밝음/어둠 + 주색(Primary) + 보조색(Secondary)을 정하고, `MaterialDesign2.Defaults.xaml` 이 모든 기본 컨트롤 스타일을 바꿉니다.
2. **색은 이름으로** — `MaterialDesign.Brush.Primary`, `MaterialDesign.Brush.Card.Background` 같은 **키** 로 색을 씁니다. 테마를 바꾸면 이 키의 값만 바뀌어서 화면 전체 색이 따라 바뀝니다. 그래서 색은 거의 항상 `{DynamicResource ...}` 로 씁니다 (노트 09).
3. **BasedOn 으로 이어 쓰기**

```xml
<!-- MaterialDesign 의 버튼 스타일을 그대로 받고, 둥글기만 바꾼다 -->
<Style x:Key="PillButton" TargetType="Button" BasedOn="{StaticResource MaterialDesignRaisedButton}">
    <Setter Property="md:ButtonAssist.CornerRadius" Value="16" />
</Style>
```

4. **Assist 속성** — `md:ButtonAssist.CornerRadius`, `md:HintAssist.Hint` 처럼 `XxxAssist.` 로 시작하는 것은 MaterialDesign 이 제공하는 **첨부 속성**입니다. 원래 Button 에는 없는 칸을 덧붙여서 템플릿에 값을 넘깁니다. 원리는 노트 10 에서.

## 이 앱에서 따라가기

1. **테마 등록** — [App.xaml · BundledTheme](src:App.xaml#BundledTheme) 과 바로 아래 [MaterialDesign2.Defaults](src:App.xaml#MaterialDesign2.Defaults.xaml)
2. **우리 스타일을 그 뒤에** — 같은 파일의 `Themes/Colors.xaml` 부터 아래 줄들. 순서가 중요합니다 (노트 09).
3. **BasedOn 예** — [PillButton](src:Themes/Buttons.xaml#PillButton) , [PageCard](src:Themes/Cards.xaml#PageCard) (MaterialDesign 의 `md:Card` 에 둥글기 · 그림자 단계만 지정)
4. **입력칸에 안내 문구** — 용어 사전 찾기 칸의 [HintAssist.Hint](src:Views/GlossaryView.xaml#HintAssist.Hint)
5. **실행 중 색 바꾸기** — [ThemeService · PaletteHelper](src:Core/ThemeService.cs#PaletteHelper) (노트 15)

## 흔한 실수

- **색을 `#673AB7` 처럼 직접 씀** → 설정에서 테마 색을 바꿔도 그 부분만 안 바뀝니다. 테마 키를 쓰세요.
- **`BasedOn` 없이 같은 TargetType 스타일을 만듦** → MaterialDesign 모양이 통째로 사라지고 WPF 기본 모양이 됩니다.
- **`StaticResource` 로 테마 색을 씀** → 처음 한 번만 읽어서, 실행 중 테마를 바꿔도 안 바뀝니다.

## 직접 해 보기

1. `PillButton` 의 CornerRadius 를 4 로 바꿔 보세요. 어느 화면 버튼들이 바뀌나요?
2. 설정 화면에서 주색을 바꾼 뒤, `Background="#673AB7"` 로 직접 색을 준 요소와 `{DynamicResource MaterialDesign.Brush.Primary}` 를 준 요소를 비교해 보세요.

## 자가 점검

1. `BasedOn` 을 쓰는 이유는?
2. 테마 색이 화면 전체에 바로 반영되려면 색을 어떻게 써야 하나요?

### 정답

1. 원래 스타일(MaterialDesign)의 설정을 모두 물려받고, 바꾸고 싶은 몇 개만 덮어쓰기 위해.
2. 테마 키를 `{DynamicResource ...}` 로 참조.
