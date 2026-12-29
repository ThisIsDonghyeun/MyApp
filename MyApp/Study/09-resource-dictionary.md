# ResourceDictionary — 스타일 사전과 StaticResource / DynamicResource

> 처음 나온 버전 **v0.0.4** · 먼저 읽기 [03 MaterialDesign](note:03-materialdesign) · 이어서 [15 실행 중 테마 바꾸기](note:15-runtime-theme)

## 한 줄 요약

색 · 스타일 · 템플릿을 **이름(키)을 붙여 사전에 넣어 두고** 화면에서는 이름으로 꺼내 씁니다. 사전을 여러 파일로 나눠 App.xaml 에서 **순서대로 합칩니다(Merge)**.

## 왜 필요했나

v0.0.3 까지는 스타일이 App.xaml 과 각 화면에 섞여 있었습니다. 화면이 늘면서

- 같은 버튼 스타일을 여러 화면에 복사하게 되고
- 색 하나를 바꾸려면 파일 여러 개를 고쳐야 했습니다.

그래서 v0.0.4 에서 `Themes/` 폴더에 **역할별 사전**(Colors, Buttons, Cards …)으로 나눴습니다.

## 핵심 개념

### 1. 합치는 순서 = 찾는 순서

App.xaml 의 `MergedDictionaries` 는 위에서 아래로 합쳐집니다. 같은 키가 두 번 나오면 **나중 것이 이깁니다.** 그리고 `StaticResource` 는 **자기보다 앞에 있는 것만** 볼 수 있습니다.

> 실제 사고 (v0.2.0): UI Assets 사전에 `StatCard` 라는 키를 새로 만들었는데, 이미 Dashboard 가 쓰던 `StatCard`(Themes/Cards.xaml)와 이름이 같았습니다. 나중에 합쳐진 UI Assets 쪽이 이겨서 **Dashboard 가 열리지 않는** 버그가 났고, `KpiCard` 로 이름을 바꿔 해결했습니다.

### 2. StaticResource vs DynamicResource

| | StaticResource | DynamicResource |
|---|---|---|
| 언제 찾나 | 화면을 만들 때 **한 번** | 값이 **바뀔 때마다** 다시 |
| 실행 중 테마 변경 | 반영 ❌ | 반영 ✅ |
| 속도 | 빠름 | 조금 느림 |
| 앞에 없는 키 | 오류 | 나중에 생기면 그때 반영 |
| 언제 쓰나 | 스타일 · 템플릿 · 변환기 | **색 (테마)** |

규칙: **색은 DynamicResource, 나머지는 StaticResource.**

## 이 앱에서 따라가기

1. **합치는 순서** — [App.xaml 의 Themes 목록](src:App.xaml#Themes/Colors.xaml) , 순서를 지켜야 하는 이유를 적은 주석 [Inputs 는 Dialogs 보다 먼저](src:App.xaml#Inputs+는+Dialogs+보다+먼저)
2. **색 사전** — [Colors.xaml](src:Themes/Colors.xaml#Glass.Tint) 의 기본값 → 실행 중엔 [ThemeService 가 같은 키를 덮어씀](src:Core/ThemeService.cs#Glass.Tint) (노트 15)
3. **DynamicResource 로 색 쓰기** — [Revision 타임라인 선](src:Themes/Revision.xaml#DynamicResource+MaterialDesign.Brush.Primary.Light)
4. **StaticResource 로 스타일 잇기** — [PageTitle](src:Themes/Typography.xaml#MaterialDesignHeadline5TextBlock)
5. **키 충돌 사고의 두 주인공** — [기존 Dashboard 용 StatCard](src:Themes/Cards.xaml#StatCard) / [이름을 바꾼 KpiCard](src:Themes/UiAssets/Cards.xaml#KpiCard)

## 흔한 실수

- **같은 키를 다른 파일에 또 만듦** → 오류 없이 한쪽이 조용히 덮어씁니다. 새 키를 만들 땐 전체 검색!
- **뒤에 있는 사전의 키를 StaticResource 로 참조** → "리소스를 찾을 수 없습니다". 순서를 바꾸거나 DynamicResource.
- **Style Setter 에 일반(CLR) 속성** → 사전이 그 키를 읽는 순간 실패하고 "리소스를 찾을 수 없습니다" 처럼 보입니다. (공부 노트 화면을 만들 때 실제로 겪음 → 노트 10)

## 직접 해 보기

1. `Themes/Colors.xaml` 에 `<SolidColorBrush x:Key="MyTest" Color="Red"/>` 를 만들고, `Themes/Buttons.xaml` 맨 아래에 같은 키를 `Blue` 로 또 만든 뒤, 어떤 색이 이기는지 확인하세요.
2. 대시보드의 어떤 색 하나를 StaticResource 로 바꾼 뒤, 설정에서 테마 색을 바꿔 보세요.

## 자가 점검

1. 같은 키가 두 사전에 있으면 누가 이기나요?
2. 테마 색을 StaticResource 로 쓰면 무슨 일이 생기나요?

### 정답

1. App.xaml 에서 나중에 합쳐진 사전.
2. 처음 화면을 만들 때의 색으로 고정되어, 설정에서 테마를 바꿔도 그 부분만 안 바뀝니다.
