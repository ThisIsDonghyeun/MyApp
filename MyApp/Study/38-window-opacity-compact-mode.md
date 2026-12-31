# 38. 창 투명도 (layered window) 와 간추린 모드

> 한 줄 요약: WPF 의 `Window.Opacity` 대신 **Win32 layered window** 로 창 전체를 비치게 하고(WPF 가 지우는 비트는 **메시지 훅**으로 지킨다), **간추린 모드**는 ViewModel 의 `IsCompact` 하나로 화면 구성 · 창 크기를 바꾼다.

## 왜

- `Window.Opacity` 는 `AllowsTransparency="True"` 일 때만 먹는다. 그런데 이걸 켜면 WPF 가 매번 화면을 그린 뒤 비트맵으로 다시 읽어 넘겨서(UpdateLayeredWindow) 큰 창 · 3D 뷰어가 느려지고, 실행 중에 켜고 끌 수도 없다
- 간추린 모드: 공부하면서 옆에 작게 띄워 두고 **기록 찾기 + AI 도우미** 만 쓰고 싶을 때

## 핵심

1. **Layered window** — 창 핸들(HWND)의 확장 스타일에 `WS_EX_LAYERED` 를 켜고 `SetLayeredWindowAttributes(hwnd, 0, 알파, LWA_ALPHA)` → Windows 화면 합성기(DWM)가 창 전체를 그 알파로 섞는다. WPF 그리기(하드웨어)는 그대로
2. **WPF 가 비트를 지운다** — 그냥 `SetWindowLongPtr` 하면 아무 일도 안 일어난다(오류도 없음). 스타일이 바뀌기 직전에 오는 `WM_STYLECHANGING` 을 WPF 창이 받아서 `WS_EX_LAYERED` 를 빼 버리기 때문 (앱 밖에서 같은 호출을 해 봐도 그대로였음)
3. **HwndSource 훅** — `HwndSource.AddHook` 으로 건 훅은 **나중에 건 것이 먼저** 불린다. 우리 훅이 `WM_STYLECHANGING` 의 `STYLESTRUCT.styleNew` 를 원하는 값으로 고치고 `handled = true` → WPF 처리 없이 그대로 적용
4. **간추린 모드 = bool 하나** — `IsCompact` 를 XAML 이 보고 숨기거나(`ShowIfEmpty` / `ShowIfHasValue`) 여백을 바꾸고(`ShellPageHost` 스타일의 DataTrigger), 창 크기는 code-behind 가 바꾼다 (창 크기 · 최소 크기 · 위치는 View 의 일이라서)
5. **크기 1/5** — 넓이(가로 × 세로)가 화면 작업 영역의 1/5 → 가로 · 세로를 각각 √(1/5) ≈ 0.447 배. 이게 최소 크기이고, 키운 크기 · 옮긴 위치는 settings.json 에 기억

## 따라가기

1. [WindowOpacity.Apply](src:Core/WindowOpacity.cs#public+static+void+Apply) → [KeepLayered 훅](src:Core/WindowOpacity.cs#private+static+IntPtr+KeepLayered)
2. [MainWindow: 투명도 · 간추린 모드 받기](src:MainWindow.xaml.cs#private+void+OnViewModelChanged) → [EnterCompact (1/5 크기)](src:MainWindow.xaml.cs#private+void+EnterCompact)
3. [ViewModel: IsCompact · WindowOpacity](src:ViewModels/MainWindowViewModel.cs#private+bool+_isCompact) · [ToggleCompact](src:ViewModels/MainWindowViewModel.cs#private+void+ToggleCompact)
4. [간추린 모드 검색은 기록만](src:ViewModels/EntryListViewModel.cs#!Host.Settings.Current.Window.CompactMode) · [설정 (WindowSettings)](src:Models/AppSettings.cs#public+class+WindowSettings)
5. 화면: [ShellPageHost 여백](src:Themes/Shell.xaml#x:Key=%22ShellPageHost%22) · [CompactModeIcon](src:Themes/Shell.xaml#x:Key=%22CompactModeIcon%22)

## 실수 · 알게 된 것

- 처음엔 `SetWindowLongPtr` 만 했는데 슬라이더가 70% 여도 창은 그대로 → UI 자동화로 확인해 보니 `layered=False`. 앱 밖에서 같은 호출 → 그래도 안 바뀜 → 앱(WPF) 쪽이 막는 것 → 훅으로 해결
- `Popup` 은 따로 된 창이라 본 창 투명도와 상관없이 불투명하다 (슬라이더 카드가 또렷하게 보이는 이유)
- 속성 이름 `WindowOpacity` 와 클래스 `Core.WindowOpacity` 가 같아서 ViewModel 안에서는 `Core.WindowOpacity.Min` 처럼 이름공간을 붙여야 한다
- 열려 있는 `Popup` 은 모드를 바꿔도 남는다 → 바꿀 때 닫기

## 직접 해 보기

1. `KeepLayered` 훅을 빼고 실행해서 슬라이더를 움직여 보세요. 정말 안 비치나요?
2. `EnterCompact` 의 `1.0 / 5` 를 `1.0 / 4` 로 바꾸면 창 크기가 얼마가 되는지 계산해 보고 확인

## 자가 점검

1. `AllowsTransparency` 대신 layered window 를 쓰는 이유 두 가지는?
2. HwndSource 훅이 여러 개면 어떤 순서로 불리나?
3. 넓이 1/5 인데 가로를 1/5 로 하지 않는 이유는?

### 정답

1. 하드웨어 그리기를 그대로 써서 빠름, 실행 중에 켜고 끌 수 있음 (AllowsTransparency 는 창을 띄우기 전에만 정할 수 있음)
2. 나중에 건 훅이 먼저. 그래서 WPF 내부 처리보다 앞에서 메시지를 바꿀 수 있다
3. 가로 · 세로를 다 1/5 로 하면 넓이는 1/25. 넓이 1/5 이려면 각각 √(1/5)
