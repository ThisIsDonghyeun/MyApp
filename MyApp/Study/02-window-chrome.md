# 커스텀 타이틀 바 — WindowChrome

> 처음 나온 버전 **v0.0.1** · 관련 노트 [01 MVVM](note:01-mvvm-binding) · [12 ControlTemplate](note:12-control-template)

## 한 줄 요약

Windows 기본 제목 표시줄을 없애고 **내가 그린 타이틀 바**를 쓰되, 창 끌기 · 크기 조절 · 스냅 같은 **창 기능은 Windows 에게 그대로 맡기는** 방법입니다.

## 왜 필요했나

기본 제목 표시줄은 색 · 높이 · 버튼 모양을 바꿀 수 없습니다. MyApp 은 로고 · 버전 칩 · 둥근 버튼을 제목 줄에 넣고 싶었습니다.

`WindowStyle="None"` 만 하면 제목 줄이 사라지지만 **창을 끌 수도, 크기를 바꿀 수도 없게** 됩니다. 그걸 되살려 주는 게 `WindowChrome` 입니다.

## 핵심 개념

| 설정 | 뜻 |
|---|---|
| `WindowStyle="None"` | 기본 제목 줄 · 테두리 없앰 |
| `WindowChrome.CaptionHeight="44"` | 위에서 44px 까지는 **제목 줄처럼** 동작 (끌기, 더블클릭 최대화) |
| `ResizeBorderThickness="6"` | 가장자리 6px 은 크기 조절 손잡이 |
| `WindowChrome.IsHitTestVisibleInChrome="True"` | 제목 줄 영역 안이지만 **이 버튼은 클릭되게** |

마지막 줄이 핵심입니다. 제목 줄 영역(CaptionHeight) 안의 모든 것은 기본적으로 "창 끌기" 로 쓰여서 클릭이 안 됩니다. 최소화 · 최대화 · 닫기 버튼에는 이 값을 `True` 로 줘야 눌립니다.

## 이 앱에서 따라가기

1. **기본 제목 줄 끄기** — [WindowStyle](src:MainWindow.xaml#WindowStyle=) 
2. **WindowChrome 설정** — [CaptionHeight 44](src:MainWindow.xaml#WindowChrome+CaptionHeight) : 첫 행 높이(`RowDefinition Height="44"`)와 같게 맞춰서, 그 줄 전체가 끌기 영역이 됩니다.
3. **제목 줄 안의 버튼을 클릭되게** — [IsHitTestVisibleInChrome](src:MainWindow.xaml#IsHitTestVisibleInChrome) : 버전 칩, 최소화 · 최대화 · 닫기 버튼 모두에 붙어 있습니다.
4. **버튼이 하는 일** — [Maximize_Click](src:MainWindow.xaml.cs#private+void+Maximize_Click) : `WindowState` 를 바꾸는 3줄짜리 코드. 창 자체를 다루는 일이라 ViewModel 이 아닌 code-behind 에 둡니다.
5. **버튼 모양** — [TitleBarButton 스타일](src:Themes/Shell.xaml#TitleBarButton)

> **왜 이건 code-behind?** MVVM 은 "데이터와 로직" 을 ViewModel 로 보내는 규칙입니다. 창 최소화처럼 **순수하게 화면만의 일**은 View 에 둬도 괜찮습니다. 3D 뷰어(노트 19)도 같은 이유로 code-behind 를 씁니다.

## 흔한 실수

- **버튼에 `IsHitTestVisibleInChrome` 를 빼먹음** → 버튼이 안 눌리고 창만 끌립니다.
- **CaptionHeight 가 실제 타이틀 바보다 큼** → 그 아래 컨트롤(검색창 등)이 클릭되지 않습니다.
- **`AllowsTransparency="True"` 를 같이 켬** → 그림자 · 스냅 기능이 꺼지고 느려집니다. WindowChrome 만으로 충분합니다.

## 직접 해 보기

1. `CaptionHeight` 를 100 으로 바꾸고 실행해 보세요. 상단 바의 검색창을 누를 수 있나요?
2. 닫기 버튼의 `IsHitTestVisibleInChrome` 를 지우면 어떻게 되나요?

## 자가 점검

1. `WindowStyle="None"` 만 쓰면 잃는 기능 두 가지는?
2. 제목 줄 안에 새 버튼을 넣을 때 꼭 해야 하는 설정은?

### 정답

1. 창 끌어서 옮기기, 가장자리로 크기 조절 (더블클릭 최대화, 화면 끝 스냅도).
2. `shell:WindowChrome.IsHitTestVisibleInChrome="True"`.
