# 38. 창 투명도 (layered window) 와 Lite Mode

> 한 줄 요약: WPF 의 `Window.Opacity` 대신 **Win32 layered window** 로 창 전체를 비치게 하고(WPF 가 지우는 비트는 **메시지 훅**으로 지킨다), **Lite Mode**는 ViewModel 의 `IsCompact` 하나로 창 크기와 화면(보통 화면 ↔ Lite 전용 화면, 노트 39)을 바꾼다.

## 왜

- `Window.Opacity` 는 `AllowsTransparency="True"` 일 때만 먹는다. 그런데 이걸 켜면 WPF 가 매번 화면을 그린 뒤 비트맵으로 다시 읽어 넘겨서(UpdateLayeredWindow) 큰 창 · 3D 뷰어가 느려지고, 실행 중에 켜고 끌 수도 없다
- Lite Mode: 공부하면서 옆에 작게 띄워 두고 **Upload Assistant(파일 → 기록) + Answering Assistant(찾기 · 답)** 만 쓰고 싶을 때

## 핵심

1. **Layered window** — 창 핸들(HWND)의 확장 스타일에 `WS_EX_LAYERED` 를 켜고 `SetLayeredWindowAttributes(hwnd, 0, 알파, LWA_ALPHA)` → Windows 화면 합성기(DWM)가 창 전체를 그 알파로 섞는다. WPF 그리기(하드웨어)는 그대로
2. **WPF 가 비트를 지운다** — 그냥 `SetWindowLongPtr` 하면 아무 일도 안 일어난다(오류도 없음). 스타일이 바뀌기 직전에 오는 `WM_STYLECHANGING` 을 WPF 창이 받아서 `WS_EX_LAYERED` 를 빼 버리기 때문 (앱 밖에서 같은 호출을 해 봐도 그대로였음)
3. **HwndSource 훅** — `HwndSource.AddHook` 으로 건 훅은 **나중에 건 것이 먼저** 불린다. 우리 훅이 `WM_STYLECHANGING` 의 `STYLESTRUCT.styleNew` 를 원하는 값으로 고치고 `handled = true` → WPF 처리 없이 그대로 적용
4. **Lite Mode = bool 하나** — `IsCompact` 를 XAML 이 보고 보통 화면(상단 바 · 페이지 · 오른쪽 메뉴)을 숨기고 Lite 전용 화면(`LiteShellView`)을 보이고(`ShowIfEmpty` / `ShowIfHasValue`), 창 크기는 code-behind 가 바꾼다 (창 크기 · 최소 크기 · 위치는 View 의 일이라서). 처음엔 보통 화면에서 버튼만 숨겼는데 작은 창에 안 맞아서 전용 화면으로 바꿈
5. **크기 (1/5 이상)** — 처음엔 넓이 1/5 (가로 · 세로 각각 √(1/5) ≈ 0.447 배) 로 했는데, 배율 125% 화면에서는 WPF 단위(DIP)로 687 × 408 밖에 안 돼서 상단 바를 빼면 내용이 280 높이 → 넘침. 지금은 **가로 42% × 세로 60%** (넓이 약 1/4). 화면은 가로로 긴데 내용은 세로가 모자라서 세로를 더 남긴다. 이게 최소 크기이고, 키운 크기 · 옮긴 위치는 settings.json 에 기억
6. **좁은 창에 맞추기** — 페이지 ViewModel 의 `IsLite` (만들 때 한 번 읽음: 모드를 바꾸면 화면을 새로 만들기 때문) 로 넓은 줄(날짜 필터) · 편집 버튼 · 제목 · 모델 카드를 숨기고, 고정 400 열은 `2*` + `MaxWidth=400` 으로 (넓은 창에서는 그대로 400, 좁으면 줄어듦). 가로로 늘어선 버튼은 `WrapPanel`
7. **투명도 숫자** — 저장은 불투명도(1 = 불투명), 화면은 **투명도**(0% = 불투명, 최대 70%). ViewModel 의 `Transparency` 가 `1 - WindowOpacity`

## 따라가기

1. [WindowOpacity.Apply](src:Core/WindowOpacity.cs#public+static+void+Apply) → [KeepLayered 훅](src:Core/WindowOpacity.cs#private+static+IntPtr+KeepLayered)
2. [MainWindow: 투명도 · Lite Mode 받기](src:MainWindow.xaml.cs#private+void+OnViewModelChanged) → [EnterCompact (크기)](src:MainWindow.xaml.cs#private+void+EnterCompact)
3. [ViewModel: IsCompact · WindowOpacity](src:ViewModels/MainWindowViewModel.cs#private+bool+_isCompact) · [ToggleCompact](src:ViewModels/MainWindowViewModel.cs#private+void+ToggleCompact)
4. [페이지의 IsLite](src:ViewModels/PageViewModelBase.cs#public+bool+IsLite) · [설정 (WindowSettings)](src:Models/AppSettings.cs#public+class+WindowSettings)
5. 화면: [CompactModeIcon](src:Themes/Shell.xaml#x:Key=%22CompactModeIcon%22) · [자동 시험용: 처음부터 안 보이는 창](src:Core/WindowOpacity.cs#public+static+void+ApplyHiddenTest)

## 실수 · 알게 된 것

- 처음엔 `SetWindowLongPtr` 만 했는데 슬라이더가 70% 여도 창은 그대로 → UI 자동화로 확인해 보니 `layered=False`. 앱 밖에서 같은 호출 → 그래도 안 바뀜 → 앱(WPF) 쪽이 막는 것 → 훅으로 해결
- `Popup` 은 따로 된 창이라 본 창 투명도와 상관없이 불투명하다 (슬라이더 카드가 또렷하게 보이는 이유)
- 속성 이름 `WindowOpacity` 와 클래스 `Core.WindowOpacity` 가 같아서 ViewModel 안에서는 `Core.WindowOpacity.Min` 처럼 이름공간을 붙여야 한다
- 열려 있는 `Popup` 은 모드를 바꿔도 남는다 → 바꿀 때 닫기
- `<views:AiModelCard DataContext="{Binding Ai}" Visibility="{Binding IsLite …}"/>` 는 안 숨겨졌다: 같은 요소의 DataContext 를 바꾸면 그 요소의 다른 바인딩도 **새 DataContext(Ai)** 에서 찾는다 → 바깥 ContentControl 에서 숨김
- 앱을 Lite Mode 로 켜고 보통 모드로 돌아가면 최대화가 안 됐다: `SourceInitialized` 에서 WindowState 를 바꾸지 말고 생성자(창을 띄우기 전)에서
- 처음 슬라이더는 "100% = 불투명" 이라 이름(투명도)과 거꾸로였다 → 0% = 불투명
- **자동 시험이 사용자 화면을 방해**: 시험 창이 화면에 뜨고, UI 자동화로 글자를 넣으면(ValuePattern) 창이 포커스를 가져가 사용자가 치던 글자가 앱에 들어갔다 → `MYAPP_HIDDEN_TEST=1` 이면 처음부터 알파 0 + 클릭 통과(`WS_EX_TRANSPARENT`) + 활성 안 됨(`WS_EX_NOACTIVATE`). 창을 화면 밖으로 옮기면 WPF 가 다시 그리지 않아서 화면 안에 둔 채 안 보이게, 캡처는 `PrintWindow`
- `ShowActivated=false` + `WindowState=Maximized` 로 띄우면 `InvalidOperationException` → 보통 크기로 띄우고 다 그린 뒤(ContentRendered) 최대화

## 직접 해 보기

1. `KeepLayered` 훅을 빼고 실행해서 슬라이더를 움직여 보세요. 정말 안 비치나요?
2. `LiteWidthRatio` · `LiteHeightRatio` 를 바꾸면 창 크기가 얼마가 되는지 계산해 보고 확인 (배율 125% 화면이면 실제 픽셀은 1.25배)

## 자가 점검

1. `AllowsTransparency` 대신 layered window 를 쓰는 이유 두 가지는?
2. HwndSource 훅이 여러 개면 어떤 순서로 불리나?
3. 넓이 1/5 인데 가로를 1/5 로 하지 않는 이유는? 그리고 지금 42% × 60% 로 바꾼 이유는?

### 정답

1. 하드웨어 그리기를 그대로 써서 빠름, 실행 중에 켜고 끌 수 있음 (AllowsTransparency 는 창을 띄우기 전에만 정할 수 있음)
2. 나중에 건 훅이 먼저. 그래서 WPF 내부 처리보다 앞에서 메시지를 바꿀 수 있다
3. 가로 · 세로를 다 1/5 로 하면 넓이는 1/25. 넓이 1/5 이려면 각각 √(1/5). 그런데 화면 비율 그대로 줄이면 세로가 너무 짧아(상단 바가 고정 높이라) 내용이 넘쳐서, 넓이는 1/5 이상을 지키면서 세로를 더 줌
