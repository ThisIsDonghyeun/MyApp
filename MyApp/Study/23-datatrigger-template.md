# DataTrigger 로 화면 바꾸기 — 한 화면 안의 구역 · 탭

> 처음 나온 버전 **v0.1.9** (UI Assets 구역 전환) · 먼저 읽기 [05 화면 공장](note:05-page-factory)

## 한 줄 요약

ViewModel 의 값(예: `Section`)에 따라 **ContentTemplate 을 바꿔 끼우면**, 한 화면 안에서 여러 하위 화면을 전환할 수 있습니다. 노트 05 의 "타입으로 고르기" 와 달리, 이건 "**값으로 고르기**" 입니다.

## 왜 필요했나

UI Assets 는 Lottie · Buttons · Inputs … 9개 구역이 있습니다. 구역마다 PageKind 를 만들면 화면이 9개로 늘어나고, 위쪽 세그먼트로 오가는 게 "다른 화면으로 이동" 이 되어 버립니다. **같은 ViewModel, 같은 화면** 안에서 아래 내용만 바꾸고 싶었습니다.

## 핵심 개념

| 방법 | 무엇으로 고르나 | 쓰는 곳 |
|---|---|---|
| `DataTemplate DataType=` (노트 05) | 객체의 **타입** | 페이지 전체 (Dashboard vs 용어 사전) |
| `Style` + `DataTrigger` → `ContentTemplate` | ViewModel 의 **값** | 한 페이지 안의 구역 · 탭 |

```xml
<ContentControl Content="{Binding}">              <!-- 내용 = 지금 ViewModel 그대로 -->
    <ContentControl.Style>
        <Style TargetType="ContentControl">
            <Setter Property="ContentTemplate">        <!-- 기본: Lottie 구역 -->
                <Setter.Value><DataTemplate><views:UiLottieSection/></DataTemplate></Setter.Value>
            </Setter>
            <Style.Triggers>
                <DataTrigger Binding="{Binding Section}" Value="{x:Static models:UiAssetSection.Buttons}">
                    <Setter Property="ContentTemplate"> ... UiButtonsSection ... </Setter>
                </DataTrigger>
                ...
```

- `Content="{Binding}"` — 하위 화면도 **같은 ViewModel** 을 DataContext 로 받습니다.
- 열거형 값 비교는 `Value="{x:Static 네임스페이스:열거형.값}"`.
- 구역이 바뀌면 새 DataTemplate 이 적용되면서 하위 화면이 **새로 만들어집니다** (이전 구역의 애니메이션 · 스크롤은 사라짐).

### 계산 속성 알림

`Section` 이 다른 속성(`SelectedSection`)에서 계산되는 값이라면, 원본이 바뀔 때 `OnPropertyChanged(nameof(Section))` 으로 **직접 알려야** DataTrigger 가 반응합니다.

## 이 앱에서 따라가기

1. **구역 전환** — [UiAssetsView 의 ContentControl](src:Views/UiAssetsView.xaml#Content=%22%7BBinding%7D%22) 과 [DataTrigger](src:Views/UiAssetsView.xaml#DataTrigger+Binding)
2. **계산 속성 알림** — [OnPropertyChanged(nameof(Section))](src:ViewModels/UiAssetsViewModel.cs#nameof%28Section%29)
3. **같은 방법, 다른 곳** — 형상 관리의 탭 [Binding Tab](src:Views/GitView.xaml#Binding+Tab%7D) : 탭 템플릿은 화면의 `UserControl.Resources` 에 `x:Key` 로 두고 `{StaticResource GitChangesTab}` 으로 끼웁니다.

## 흔한 실수

- **Content 를 비워 둠** → 하위 화면의 DataContext 가 null → 바인딩 전부 빈칸.
- **`Value="Buttons"` 처럼 글자로 비교** → 열거형과 문자열이 달라서 안 맞을 수 있습니다. `x:Static` 으로.
- **기본 Setter 를 안 둠** → 어떤 트리거에도 안 맞으면 아무것도 안 보임.
- **계산 속성 알림을 빼먹음** → 세그먼트를 눌러도 화면이 안 바뀜.

## 직접 해 보기

1. UI Assets 에 `Playground` 구역을 추가해 보세요: 열거형 값 + `MenuCatalog.UiAssetItems` 한 줄 + DataTrigger 하나 + 빈 UserControl.
2. 형상 관리 화면의 탭 하나를 지우고(DataTrigger 삭제) 그 탭을 누르면 어떻게 되나요?

## 자가 점검

1. "타입으로 고르기" 와 "값으로 고르기" 는 각각 언제 쓰나요?
2. `Content="{Binding}"` 의 뜻은?

### 정답

1. 타입: 서로 다른 ViewModel 을 담는 페이지 전체 전환. 값: 같은 ViewModel 안에서 구역 · 탭 전환.
2. 현재 DataContext(ViewModel) 자체를 내용으로 넣기 → 하위 화면이 같은 ViewModel 을 씀.
