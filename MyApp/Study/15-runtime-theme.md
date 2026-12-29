# 실행 중 테마 바꾸기 — ThemeService

> 처음 나온 버전 **v0.1.3** (디자인 스타일 옵션) · 먼저 읽기 [03 MaterialDesign](note:03-materialdesign) · [09 ResourceDictionary](note:09-resource-dictionary)

## 한 줄 요약

설정에서 색 · 밝기 · 디자인 스타일을 고르면, ① MaterialDesign 팔레트를 바꾸고 ② 우리 색 키를 계산해서 덮어쓰고 ③ 스타일 사전 파일 하나를 **갈아 끼웁니다.** 화면은 DynamicResource 덕분에 다시 열지 않아도 바뀝니다.

## 왜 필요했나

v0.1.3 에서 같은 앱을 Glassmorphism · Neumorphism · Claymorphism · Minimalism · Normal 다섯 가지 모양으로 볼 수 있게 했습니다. 모양마다 상단 바 · 사이드 메뉴 템플릿이 다르고, 색은 사용자가 고른 주색에서 **계산**해야 했습니다 (뉴모피즘 그림자 색 등).

## 핵심 개념

### 세 단계

| 단계 | 하는 일 | 화면이 바뀌는 이유 |
|---|---|---|
| ① 팔레트 | `PaletteHelper` 로 Primary / Secondary / 밝음·어둠 설정 | `MaterialDesign.Brush.*` 키 값이 바뀜 |
| ② 계산한 색 | `Application.Current.Resources["Glass.Tint"] = ...` | 그 키를 DynamicResource 로 쓴 곳이 다시 그려짐 |
| ③ 사전 교체 | `MergedDictionaries` 에서 `Styles/Glassmorphism.xaml` 을 `Styles/Neumorphism.xaml` 로 바꿔 끼움 | 같은 키(`ShellTopBar` 등)가 새 사전의 값으로 |

③ 이 동작하려면 그 키를 쓰는 곳도 **DynamicResource** 여야 합니다. MainWindow 의 상단 바가 `Style="{DynamicResource ShellTopBar}"` 인 이유입니다.

### 색 섞기 · Freeze

- `Mix(a, b, 0.25)` : 두 색을 25% 섞기 → 주색에서 "더 밝은 주색" 을 만드는 식.
- 새로 만든 브러시는 `Freeze()` — 바뀌지 않는다고 못 박아 두면 WPF 가 더 빨리 그리고, 다른 스레드에서도 쓸 수 있습니다 (노트 20).

## 이 앱에서 따라가기

1. **시작할 때 적용** — [AppHost.Start](src:Core/AppHost.cs#Theme.Apply%28Settings.Current.Theme)
2. **① 팔레트** — [PaletteHelper](src:Core/ThemeService.cs#PaletteHelper)
3. **② 색 계산해서 덮어쓰기** — [ApplyGlass](src:Core/ThemeService.cs#private+static+void+ApplyGlass) , 뉴모피즘 그림자 색 [Neu.DarkColor](src:Core/ThemeService.cs#res%5B%22Neu.DarkColor%22%5D)
4. **③ 사전 교체** — [ApplyDesignStyle](src:Core/ThemeService.cs#private+static+void+ApplyDesignStyle) → [자리 그대로 바꿔 끼우기](src:Core/ThemeService.cs#dictionaries.IndexOf)
5. **App.xaml 에서 교체될 자리** — [Styles/Glassmorphism.xaml 줄](src:App.xaml#Themes/Styles/Glassmorphism.xaml)
6. **DynamicResource 로 쓰는 쪽** — [상단 바](src:MainWindow.xaml#DynamicResource+ShellTopBar)
7. **Freeze** — [Solid 브러시](src:Core/ThemeService.cs#brush.Freeze)

## 흔한 실수

- **StaticResource 로 쓴 곳** → 테마를 바꿔도 그 부분만 그대로.
- **사전을 Add 만 하고 이전 것을 안 뺌** → 같은 키가 겹겹이 쌓이고, 순서에 따라 엉뚱한 스타일.
- **교체 위치가 바뀜** → 다른 사전보다 뒤/앞으로 가면 키 우선순위가 달라짐. 그래서 같은 인덱스에 바꿔 끼웁니다.
- **Freeze 한 브러시를 나중에 고치려 함** → 예외. 바꿀 땐 새로 만들어 넣기.

## 직접 해 보기

1. `ApplyAccent` 에 `res["Accent.Warn"] = Solid(Colors.OrangeRed);` 를 추가하고, 아무 TextBlock 의 Foreground 를 `{DynamicResource Accent.Warn}` 로 써 보세요.
2. 설정에서 디자인 스타일을 바꾸면서 MainWindow 상단 바가 즉시 바뀌는 걸 확인하고, `DynamicResource ShellTopBar` 를 `StaticResource` 로 바꿔서 비교해 보세요.

## 자가 점검

1. 디자인 스타일 사전을 "같은 자리에" 바꿔 끼우는 이유는?
2. 실행 중 테마 변경이 반영되려면 XAML 쪽에서 지켜야 할 규칙은?

### 정답

1. 합치는 순서가 우선순위라서, 자리가 바뀌면 다른 사전과의 덮어쓰기 관계가 달라지기 때문.
2. 바뀔 수 있는 색 · 스타일은 DynamicResource 로 참조.
