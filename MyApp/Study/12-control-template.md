# ControlTemplate — 컨트롤의 모양을 통째로 다시 그리기

> 처음 나온 버전 **v0.0.6** (스크롤바 커스텀) · 먼저 읽기 [03 MaterialDesign](note:03-materialdesign) · [09 ResourceDictionary](note:09-resource-dictionary) · 이어서 [24 템플릿 속 값 전달](note:24-template-plumbing)

## 한 줄 요약

WPF 컨트롤은 **동작(로직)** 과 **모양(템플릿)** 이 분리되어 있습니다. `Template` 을 바꾸면 스크롤바는 여전히 스크롤바로 **동작**하면서 **모양**은 완전히 내 것이 됩니다.

## 왜 필요했나

Windows 기본 스크롤바는 두껍고 회색이라 카드 디자인과 어울리지 않았습니다. 색만 바꾸는 속성은 없고, **모양을 이루는 부품 자체를 다시 그려야** 했습니다.

## 핵심 개념

### Style vs Template

| | Style | ControlTemplate |
|---|---|---|
| 하는 일 | 속성 값 여러 개를 한 번에 (색, 크기…) | 컨트롤 안의 **시각 트리 전체** |
| 비유 | 옷 색 · 사이즈 고르기 | 옷을 처음부터 디자인 |

### 템플릿의 3가지 도구

1. **TemplateBinding** — 템플릿 안에서 "이 컨트롤에 설정된 값"을 가져옴. `Background="{TemplateBinding Background}"` → 사용하는 쪽이 `Background` 를 주면 템플릿 안 Border 색이 바뀜.
2. **PART_ 이름** — 컨트롤의 동작 코드가 **이름으로 찾는 부품**. ScrollBar 는 `PART_Track` 이라는 이름의 Track 을 찾아서 손잡이 위치를 계산합니다. 이름을 바꾸면 동작이 깨집니다.
3. **ControlTemplate.Triggers** — 상태(마우스 올림, 드래그 중…)에 따라 템플릿 안 요소의 속성을 바꿈. `TargetName` 으로 템플릿 안의 이름 붙은 요소를 지정.

```xml
<ControlTemplate TargetType="Thumb">
    <Border x:Name="Bar" CornerRadius="4" Opacity="0.7" Background="{DynamicResource MaterialDesign.Brush.Secondary}" />
    <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True">
            <Setter TargetName="Bar" Property="Opacity" Value="0.95" />
        </Trigger>
    </ControlTemplate.Triggers>
</ControlTemplate>
```

## 이 앱에서 따라가기

1. **손잡이** — [ThinScrollThumb](src:Themes/ScrollBars.xaml#ThinScrollThumb) : Border 하나 + 마우스 / 드래그 트리거.
2. **트리거로 상태 표현** — [ControlTemplate.Triggers](src:Themes/ScrollBars.xaml#ControlTemplate.Triggers)
3. **스크롤바 전체** — [PART_Track](src:Themes/ScrollBars.xaml#PART_Track) : Track 안에 위/아래 빈 곳(RepeatButton) + 손잡이(Thumb). `Command="ScrollBar.PageUpCommand"` 는 ScrollBar 가 원래 가진 명령을 그대로 연결.
4. **값 받아 쓰기** — [TemplateBinding Background](src:Themes/ScrollBars.xaml#TemplateBinding+Background)
5. **이 기술을 많이 쓴 곳** — UI Assets 의 버튼들 [GradientButton](src:Themes/UiAssets/Buttons.xaml#x:Key=%22GradientButton%22) (노트 24)

## 흔한 실수

- **PART_ 이름을 바꾸거나 빠뜨림** → 오류 없이 동작만 안 됨 (스크롤바 손잡이가 안 움직임).
- **템플릿 안에서 `{Binding Background}`** → 템플릿 안의 바인딩은 DataContext(데이터)를 봅니다. 컨트롤의 값은 `TemplateBinding`.
- **ContentPresenter 를 빼먹음** (버튼 템플릿) → 버튼 글자가 사라짐.
- **Template 을 바꾸면서 MaterialDesign 효과를 기대** → 템플릿을 바꾸면 원래 모양(물결 효과 포함)은 전부 사라집니다.

## 직접 해 보기

1. 손잡이 `CornerRadius` 를 0 으로, `Opacity` 를 1 로 바꿔 보세요.
2. 일반 `Button` 하나에 Border + ContentPresenter 만 있는 템플릿을 직접 써 보고, ContentPresenter 를 지우면 어떻게 되는지 보세요.

## 자가 점검

1. Style 로 충분할 때와 Template 까지 바꿔야 할 때의 차이는?
2. `PART_Track` 의 이름을 `Track1` 로 바꾸면?

### 정답

1. 기존 모양 안의 값(색, 크기)만 바꿀 거면 Style. 모양을 이루는 요소 구성 자체를 바꿀 거면 Template.
2. ScrollBar 코드가 Track 을 못 찾아서 스크롤바가 동작하지 않습니다 (오류 메시지는 없음).
