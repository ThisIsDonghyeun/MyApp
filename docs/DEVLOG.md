# MyApp 개발 기록 (DEVLOG)

> 대화(세션) 기록은 언제든 사라질 수 있으므로, **무엇을 왜 했는지**를 여기에 남긴다.
> 새 세션을 시작하면 이 파일을 먼저 읽고 이어서 작업한다. 버전마다 맨 아래에 추가한다.

---

## 0. 프로젝트 원칙 (가장 처음 받은 요청)

- **공부용 소스**다. 과도한 추상화(인터페이스 남발, 제네릭 프레임워크, DI 컨테이너 등)는 피하고 **이미 있는 틀 안에서** 개발한다.
- 코드에는 한국어 설명 주석을 단다. (왜 이렇게 했는지)
- 변경할 때마다 버전을 올린다.
  - `MyApp/Assets/revisions.json` 맨 아래에 항목 추가 (짧은 태그 형태의 변경 내용)
  - `MyApp/MyApp.csproj` 의 `<Version>` 을 같은 값으로
  - 각 자리는 0~9 (0.0.9 다음은 0.1.0)

## 1. 구조 한눈에 보기

| 위치 | 역할 |
|---|---|
| `Core/AppHost.cs` | 싱글톤. DB, 작업 스레드, 설정, 화면 공장 등을 한 번만 만들고 `AppHost.Instance.xxx` 로 꺼내 씀 |
| `Core/WorkThread.cs` | 작업 스레드 1개. DB/파일 작업은 `Worker.Run(작업, 끝나면UI에서)` 로 |
| `Core/PageRequest.cs` · `PageFactory.cs` · `Navigator.cs` | 화면 전환. 새 화면 = `PageKind` 값 1개 + 팩토리 switch 1줄 + `Themes/PageTemplates.xaml` DataTemplate 1줄 |
| `Core/MenuCatalog.cs` | 오른쪽 탭 메뉴 구성 (DB 그룹/항목 + 고정 메뉴) |
| `Data/*Repository.cs` · `AppDatabase.cs` | SQLite (`%LOCALAPPDATA%\MyApp\myapp.db`). 테이블 추가/칼럼 추가는 `AppDatabase.Initialize()` 에서 |
| `Data/ImageStore.cs` | 업로드 파일을 앱 폴더로 복사해 보관하는 방식의 예 |
| `Data/RevisionStore.cs` | `Assets/revisions.json` (버전 이력, 실행 파일에 포함) |
| `Themes/*.xaml` | 화면별 ResourceDictionary. View 는 `StaticResource` 로 스타일 키만 씀 |
| `Themes/Styles/*.xaml` | 디자인 스타일 5종 (Normal, Glass, Neu, Clay, Minimal) – 설정에서 교체 |
| `ViewModels` / `Views` | MVVM (CommunityToolkit.Mvvm 의 `[ObservableProperty]`, `[RelayCommand]`) |

패키지: CommunityToolkit.Mvvm, MaterialDesignThemes 5.3, LottieSharp, HelixToolkit.Core.Wpf 2.27, Microsoft.Data.Sqlite

DB 의 메뉴 그룹 (사용자가 이름을 바꿈): `Study`(WPF, 3D 항목 포함) · `HTR` · `ARC` · `Device` · `EHS` · `UI Assets`

## 2. 지금까지의 진행 (Revision History 기준)

| 버전 | 날짜 | 내용 | 방향 |
|---|---|---|---|
| 0.0.1 | 10-19 | 최초 작성, WPF+MVVM+MaterialDesign, 커스텀 타이틀 바, 우측 탭 메뉴 | 뼈대 |
| 0.0.2 | 11-10 | M/VM/V 재구성, 싱글톤·팩토리, 작업 스레드, SQLite, 기록 등록·조회, 이미지 뷰어, Dashboard 위젯, 테마 색, Lottie | 공부 기록 앱의 핵심 기능 |
| 0.0.3~0.0.8 | 11-10 | 서브 메뉴 투명, ResourceDictionary 분기, 메뉴 Lottie 아이콘, Quit 확인, Revision History, 스크롤바, 앱 아이콘 | 디자인 다듬기 + 리소스 정리 |
| 0.0.9 | 11-10 | 날짜별 조회, 저장 일시, 날씨 Service/Thread/위젯 | 외부 API + 백그라운드 스레드 공부 |
| 0.1.0~0.1.1 | 11-11 | 미국 주식 Service/Thread/위젯, 업데이트 Thread 공통화, 프리/애프터마켓 | 〃 |
| 0.1.2~0.1.3 | 11-11 | 글래스모피즘, Trace 로그, 기록 이동, 삭제 확인, Neu/Clay/Minimal 스타일 | 최신 UI 트렌드 디자인 실습 |
| 0.1.4~0.1.5 | 11-12~13 | Dashboard 영역 분리, 7일 예보, API 위젯 소형화, 재시도 | 대시보드 완성도 |
| 0.1.6~0.1.7 | 11-13 | 공통 스크롤바, 메뉴/항목 이름 변경·삭제, 로그인, 비밀번호 변경, 오류 로그 | 관리 기능 |
| 0.1.8 | 11-17 | 용어 사전, 여러 개 등록, 초성 검색, 검색 결과 용어 구역 | 업무 지식 정리 도구로 확장 |
| (기록 안 됨) | 11-17~18 | 메뉴 관리에서 그룹 아이콘 변경 (Lottie 아이콘 고르기 팝업, `LottieIconCatalog`), `Assets/3D` 에 샘플 STL 2개 준비 | 0.1.9 에 함께 기록 |

**흐름 요약**: 공부 기록 앱 뼈대 → 스레드/DB/API 등 기술 실습 → 최신 디자인 스타일 실습 → 관리 기능 → 업무 용어 사전.
다음 단계는 **3D(Helix) 실습**과 **UI 에셋(디자인 카탈로그) 정리**.

## 3. 버전별 작업 상세

### 0.1.9 (2026-11-19)
요청:
1. 용어 사전에 **카테고리**
2. HelixToolkit 으로 **STL 업로드 + 3D 뷰어** (Study 그룹의 `3D` 메뉴), 샘플 도형을 만들어 두고 업로드까지
3. `UI Assets` 탭 안에 **Lottie / Animation / Buttons / Controls** 를 메뉴로 나눠서, MaterialDesign 데모 앱처럼 실물로 보는 카탈로그
4. 대화 유실 대비 이 문서(DEVLOG) + 루트 `CLAUDE.md` 작성

#### 1. 용어 사전 카테고리
- DB: `Glossary.Category` 칼럼 (`AppDatabase.Initialize` 에서 없으면 `ALTER TABLE` → 기존 용어는 `''` = 미분류)
- `TermModel.Category / CategoryText / HasCategory`, `GlossaryRepository.AddMany(terms, category)`, `Update(..., category)`
  - 여러 개 등록 시 카테고리를 비우면 **기존 용어의 카테고리는 유지** (SQL `CASE WHEN @c = '' THEN Category ELSE @c END`)
- 화면: 목록 위에 카테고리 칩(전체 / 카테고리들 / 미분류) + 색인 칩 두 줄, 각 줄에 카테고리 표시, 줄 수정 시 카테고리 ComboBox(IsEditable: 고르거나 새로 입력), 오른쪽 등록 칸에도 카테고리 ComboBox
- 카테고리는 별도 테이블 없이 **용어에 붙은 문자열**. (카테고리 이름 바꾸기 기능은 아직 없음)

#### 2. 3D Viewer (STL)
- 메뉴: `MenuCatalog` 에서 이름이 `3D` 인 항목은 `MenuAction.Model3D` (부제목 "STL 뷰어"). 화면 오른쪽 위 [3D 공부 기록] 으로 원래 기록 목록에 갈 수 있음
- 파일: `Data/ModelStore.cs` – 업로드한 STL 을 `%LOCALAPPDATA%\MyApp\Models3D` 로 복사 (ImageStore 와 같은 방식, DB 없이 폴더 = 목록)
- 샘플: `Data/SampleShapes.cs` – HelixToolkit `MeshBuilder` 로 큐브/구/원기둥/원뿔/피라미드/토러스/파이프/화살표/볼트/계단을 만들고, `ModelStore.WriteBinaryStl` (직접 구현한 Binary STL 쓰기)로 저장 → 업로드한 파일과 똑같이 목록에 나옴. `Assets/3D/*.stl` (픽업 노즐, 그리퍼 브래킷)은 출력 폴더로 복사되고 [샘플 도형] 버튼이 함께 업로드
- 읽기: 작업 스레드에서 `StLReader { Freeze = true }` → 메쉬만 꺼내 UI 로. 색을 바꿀 땐 파일을 다시 읽지 않고 재질만 새로
- View: `HelixViewport3D` + `DefaultLights` + `GridLinesVisual3D`. **Visual3D 는 DataContext 를 물려받지 않아** 모델/격자 표시는 `Model3DView.xaml.cs` 에서 넣어 줌 (카메라 맞춤 `ZoomExtents` 도 code-behind)
- 업로드: [STL 업로드] (여러 개 선택) 또는 3D 화면에 끌어다 놓기. 업로드/샘플/삭제는 로그인 필요 (기존 규칙과 같음)
- 스타일: `Themes/Viewer3D.xaml`

#### 3. UI Assets 카탈로그
- 메뉴: `MenuCatalog.UiAssetItems` – `UI Assets` 그룹 탭 앞쪽에 Lottie / Animation / Buttons / Controls 고정 (그 아래 DB 항목은 그대로)
- 화면: `UiAssetsViewModel` + `Views/UiAssetsView.xaml` (위 세그먼트로 구역 전환, `Section` DataTrigger 로 `Views/UiAssets/Ui*Section.xaml` 교체)
- 카드 틀: `ShowcaseCard` (HeaderedContentControl) – Header=이름, Content=실물, **Tag=XAML 예시** → [</>] 코드 보기, [복사] 클립보드
- 직접 만든 스타일은 전부 `Themes/UiAssets.xaml` (다른 화면에서도 Style 키로 바로 사용 가능)
  - 버튼: `GradientButton` `NeonButton` `GlassButton` `SoftButton`(뉴모피즘) `ClayButton` `FillSweepButton` `ShineButton` `GradientIconButton` `PulseFab` `LoadingButton`(ToggleButton) `ShakeOnClickButton`
  - 컨트롤: `ModernSwitch` `SegmentedList` `ChipToggle` `ModernSlider` `GradientProgressBar` `SpinnerRing` `PillSearchBox` `LiveBadge` `SkeletonBlock`
  - 애니메이션(Style, TargetType=FrameworkElement): `AnimPulse` `AnimSpin` `AnimBounce` `AnimHeartbeat` `AnimFloat` `AnimElasticHover` `AnimFadeInUp`
  - 조합 애니메이션(Ripple, Typing, Gradient Flow, Orbit)은 `UiAnimationSection.xaml` 안에 Storyboard 를 직접 적어 BeginTime 시간차를 보여줌
  - Lottie 갤러리: `Assets/Lottie` 상태 3개 + `LottieIconCatalog` 메뉴 아이콘 39개, 분류 칩, 마우스 올리면 재생(`LottieAssist`), 왼쪽 크게 보기 + XAML 복사
  - MaterialDesign 기본 컨트롤도 같은 카드로 옆에 두어 비교
- 테마 연동: `ThemeService.ApplyAccent` 가 `Accent.Gradient / GradientHover / GradientHorizontal / GlowColor` 를 Primary→Secondary 로 만듦 (기본값은 `Themes/Colors.xaml`)

#### 확인
- `dotnet build` 경고 0 / 오류 0
- 화면 6개(용어 사전, 3D, UI Assets 4구역)를 화면 밖 창에 띄워 캡처해서 확인 (XAML 런타임 오류 없음)

#### 다음에 할 만한 것
- 용어 카테고리 이름 바꾸기 / 합치기
- 3D: 와이어프레임 보기, 단면(Clipping), 모델별 메모를 3D 기록과 연결
- UI Assets: 카드 검색, 다크 테마에서 네온/글래스 무대 확인

### 0.2.0 (2026-11-20)
요청:
1. UI Assets 의 Controls 를 분리하고 에셋 양을 늘리기. **"말 그대로 asset — 사용성 있어야 함, 퀄리티 높이기"**
2. Lottie 를 더 다양하게, STL 샘플(2개뿐)을 더 다양하게
3. **형상 관리 모듈**: GitHub 연동, 프로그램 안에서 커밋 / 업로드 등. Main 상단에 배치

#### 1. UI Assets → 진짜 "가져다 쓰는" 에셋으로
- `Themes/UiAssets.xaml` 하나 → `Themes/UiAssets/` 폴더로 분리:
  `Buttons` `Selection` `Inputs` `Progress` `Feedback` `Cards` `Motion` `Lottie` (+ 카탈로그 틀 `Showcase`)
- 메뉴(UI Assets 탭)와 화면 위 세그먼트: Lottie · Lottie Kit · Motion · Buttons · Selection · Inputs · Progress · Feedback · Cards (9개, `MenuCatalog.UiAssetItems`)
- **사용성 규칙** (모든 에셋 공통)
  - 색은 `Background` / `Foreground` 로 바꿈. 마우스/누름 효과는 흰/검정 막(Overlay)을 덮는 방식이라 어떤 색에도 맞음
  - 크기는 `Height` / `Padding` / `FontSize`, 비활성은 `IsEnabled=False`
  - `Behaviors/AssetAssist.cs` 첨부 속성 (MaterialDesign 의 ButtonAssist 와 같은 방식):
    `Icon`(앞 아이콘), `CornerRadius`, `Hint`(안내 문구 / 카드 설명), `IsBusy`(스피너 + 클릭 막기, 버튼 크기 유지)
  - 표준 컨트롤의 모양만 바꿈 → 바인딩 / 키보드 / Command 그대로
  - 입력칸은 MaterialDesign 스타일을 BasedOn → 지우기 버튼 · 떠오르는 안내 · 글자 수 · 오류 표시 그대로
- 에셋 목록 (Style 키)
  - Buttons: `GradientButton`(+Danger/Success/Dark) `TonalButton` `GhostButton` `LinkButton` `NeonButton` `GlassButton` `SoftButton` `ClayButton` `FillSweepButton` `ShineButton` `GradientIconButton` `PulseFab` `CopyButton` `ShakeOnClickButton` `ButtonGroupFrame/Item`
  - Selection: `ModernSwitch` `ModernCheckBox`(체크가 그려짐) `ModernRadioButton` `ChoiceCard` `SegmentedList` `UnderlineTabs` `ChipToggle` `IconToggle` `SwatchList`
  - Inputs: `RoundedTextBox` `PillSearchBox` `SoftFilledTextBox` `MemoTextBox` `RevealPasswordBox` `RoundedComboBox` `RoundedDatePicker` `RoundedTimePicker` `RoundedNumericUpDown` `UnderlineGlowTextBox`
  - Progress: `ModernSlider` `GradientProgressBar`(IsIndeterminate 지원) `ThinProgressBar` `RingProgress`(값만큼 호 + %, `Converters/RingDashConverter`) `SpinnerRing` `DotsLoader` `BarsLoader`
  - Feedback: `AlertInfo/Success/Warning/Error` `TagPill`(색 하나로 연한 바탕+진한 글자) `NumberBadge` `LiveBadge` `StatusDot*` `Avatar` `AvatarStack` `SkeletonBlock` `ModernToolTip` `KeyCap`
  - Cards: `HoverLiftCard` `GlassCard` `GradientCard` `NeuCard` `KpiCard` `FeatureCard` `DashedDropArea`
  - Motion: `AnimPulse` `AnimSpin` `AnimBounce` `AnimHeartbeat` `AnimFloat` `AnimWiggle` `AnimBlink` `AnimElasticHover` `AnimHoverLift` `AnimFadeInUp` `AnimSlideInLeft` `AnimPopIn`
- ⚠️ 키 충돌 주의: 처음에 `StatCard`, `CountBadge` 가 기존 Dashboard 스타일(Themes/Cards.xaml)과 이름이 겹쳐 **Dashboard 가 열리지 않는** 문제가 있었음 → `KpiCard`, `NumberBadge` 로 변경. 새 키를 만들 때는 다른 Themes 파일과 겹치는지 확인할 것

#### 2. Lottie
- `tools/lottie/gen_fx.py` (Python) 로 컬러 애니메이션 28종 생성 → `Assets/Lottie/Fx/*.json`
  - 로딩 6 · 피드백 7(성공/실패/경고/안내/좋아요/별점/축하) · 인터랙션 15(알림 종, 업로드, 다운로드, 동기화, 검색, 보내기, 삭제, 잠금 해제, 스위치, 신호, 충전, 입력 중, 출발, 모래시계, 체크리스트)
  - 모양(el/rc/sh) + 칠/선 + 자르기(tm, 그려지는 효과) + 키프레임. **마지막 장면 = 완성된 모습**이 되도록 만듦 (한 번 재생 후 멈춰도 보이게)
- `Core/LottieLibrary.cs`: 상태 3 + FX 28 + 메뉴 아이콘 39 = 70개 목록
- `Themes/UiAssets/Lottie.xaml`: 파일 키 `{StaticResource Lottie.Fx.success_check}` + 부품
  `LottieIconButton`(올리면 다시 재생) `LottieToggle`(켜질 때 한 번) `LottieEmptyState` `LottieBusyOverlay`(IsBusy 덮개) `LottieInlineStatus`
- `LottieAssist.ReplayWhen` 추가: true 가 될 때마다 처음부터 다시 (AutoPlay + RepeatCount=0 과 같이 → 마지막 장면으로 쉬다가 다시)
- 갤러리: 찾기 + 분류 + 크게 보기(한 번만 / 왕복 / 크기 / 배경 밝게·어둡게·테마색·체크무늬 / XAML 복사)
- LottieSharp 2.4 에는 속도 조절이 없음 (RepeatCount, Repeat(Restart/Reverse), Play/Stop 만)

#### 3. STL 샘플
- `Data/SampleShapes.cs`: `Basic()` 10개 + `Parts()` 19개 (평기어, 육각 너트, 와셔, 플랜지, 볼 베어링, 코일 스프링, 나사 볼트, 엘보, L 브래킷, I 빔, 방열판, PCB, 서보 모터, 바퀴, 체인 고리, 손잡이, 깔때기, 단 축, 흡착 패드)
  - 구멍 있는 판(너트/와셔/기어)은 `AddRing`: 바깥·안쪽 테두리 점 개수를 같게 해서 사각형으로 이음
  - 스프링 / 나사산 / 체인은 경로를 따라 관(`AddTube`)
- `Assets/3D/Basic`, `Assets/3D/Parts` 에 파일로도 저장 (업로드 대화상자에서 고를 수 있게, 출력 폴더로 복사). `cube_ascii.stl` 은 ASCII 형식 예시 (`ModelStore.WriteAsciiStl`)

#### 4. 형상 관리 모듈 (Git · GitHub)
구조 (날씨 / 주식과 같은 틀):
| 파일 | 역할 |
|---|---|
| `Services/GitService.cs` | git.exe 를 Process 로 실행 · 결과 읽기. 한 번에 하나씩(lock), 네트워크 120초 / 그 외 30초 제한, `GIT_TERMINAL_PROMPT=0` |
| `Core/GitUpdater.cs` | PeriodicUpdater 스레드: 1분마다 상태 → `GitState`. 작업은 `RunAsync(제목, git => ...)` 한곳에서 (바쁨 표시, 로그, 실패 토스트, 끝나면 새로고침) |
| `ViewModels/GitQuickPanel.cs` + `MainWindow.xaml` | **상단 바 Git 칩** `[Git main ● 3 ↑1 ↓0]` → 빠른 창: 바뀐 파일, 메시지, [모두 커밋 + 올리기], 당겨오기 / 올리기 |
| `ViewModels/GitViewModel.cs` + `Views/GitView.xaml` | 형상 관리 화면 (설정 탭 메뉴 "형상 관리" 로도 열림) |
| `Themes/Git.xaml` | 칩, 빠른 창, 종류 칩, diff 색, 출력 창 |
| `Models/GitModels.cs` | GitResult, GitStatusModel, GitFileChange, GitCommitInfo, GitBranchInfo, DiffLine |

- 화면 탭: **변경 사항**(체크 = 스테이지, 차이 보기, 커밋 / 커밋+올리기, 변경 버리기) · **히스토리**(커밋 → 파일 → 차이, GitHub 에서 보기) · **브랜치**(바꾸기 / 만들기 / 원격 가져오기) · **연결 · 설정**(GitHub 주소, 작성자, 저장소 폴더, 버전 태그)
- 저장소가 아니면 처음 연결 안내 (폴더 확인 → 저장소 만들기(git init -b main + .gitignore) → GitHub 연결)
- 저장소 폴더: 설정 `Git.RepoPath`, 비우면 실행 파일 위쪽에서 `.git` → `.sln` 폴더를 자동으로 찾음 (= 솔루션 폴더)
- **GitHub 로그인**: Git for Windows 의 Git Credential Manager 가 처음 push 때 창을 띄움. 앱은 비밀번호/토큰을 저장하지 않음. gh CLI 는 쓰지 않고 브라우저 링크(저장소, 커밋, Pull Request, 새 저장소)로 연결
- Revision History 연동: [버전 정보 넣기] 로 커밋 메시지 채우기, [vX.Y.Z 태그 만들고 올리기]
- 입력/수정 규칙과 같게, 저장소를 바꾸는 동작은 모두 로그인 필요
- 솔루션 폴더에 `.gitignore` 추가 (bin / obj / .vs / *.user …)

#### 확인
- `dotnet build` 경고 0 / 오류 0
- GitService 통합 테스트 36개 통과 (임시 저장소 + 로컬 bare 저장소를 GitHub 대신 사용): init, 한글/공백 경로, 첫 커밋 전 스테이지 해제, 여러 줄/따옴표 메시지, push -u, ahead/behind, fetch, 다른 PC 커밋 pull, 브랜치, 태그, 버리기
- UI Assets 9구역 · 3D · Git 화면(4탭) · 메인 창 상단 칩 · 빠른 창을 화면 밖 창에 띄워 캡처 확인
- 실제 GitHub 로의 push 는 사용자의 GitHub 저장소 / 로그인이 필요해서 아직 하지 않음

#### 처음 GitHub 에 올리는 순서
1. 앱 상단 Git 칩 → [저장소 만들고 GitHub 연결하기] → [저장소 만들기]
2. github.com/new 에서 빈 저장소 생성 (README 없이) → 주소 복사
3. [연결 · 설정] 탭: 주소 붙여넣기 → [연결], 작성자 이름/이메일 저장
4. [변경 사항] 탭: [버전 정보 넣기] → [커밋 + 올리기] → GitHub 로그인 창에서 로그인
5. (선택) [v0.2.0 태그 만들고 올리기]

### 0.2.1 (2026-11-20)
**문제**: GitHub 올리기 실패 — 로그: `git push -u origin "main" → error: src refspec main does not match any`
- 원인: `git init` 후 **커밋이 0개**인 상태에서 [올리기]를 누름. 커밋이 없으면 `main` 브랜치도 실제로 없어서 push 할 것이 없음
- 나머지는 정상이었음: 작성자(이름/이메일) 설정됨, Git Credential Manager 2.9 설치됨, 원격 `ThisIsDonghyeun/MyApp` 접속 OK(빈 저장소), 첫 커밋에 들어갈 파일 265개 중 bin/obj/.vs 0개
- 수정
  - `GitService.Push`: 올리기 직전 `rev-parse --verify HEAD` 로 커밋 유무 확인 → 없으면 한국어 안내 (화면 상태값이 아니라 git 에 직접 물어봄 → [커밋 + 올리기] 처럼 커밋 직후에도 정확)
  - `GitService.Explain`: 자주 나는 git 오류(커밋 없음, 로그인 실패, 저장소 없음, 권한, 원격이 앞섬, 갈라짐, 인터넷, 작성자 없음, index.lock)를 "어떻게 하면 되는지" 로 바꿔 토스트와 출력 창에 표시
  - 커밋이 없어서 실패하면 [변경 사항] 탭으로 이동
- 회귀 테스트 6개 추가 (GitService 테스트 총 42개 통과)

### 0.2.2 (2026-11-20)
- 요청: "올리기 / 당겨오기 / 커밋 같은 건 번역하지 말고 원래 이름으로. push · pull · commit 은 고유명사 취급"
- **규칙**: git 명령 · 개념은 영어 그대로 — Commit, Push, Pull, Fetch, Stage / Unstage, Discard, Branch, Switch, Checkout, Tag, Remote, Init, Merge, History, Changes
  파일 상태 칩도 Modified / Added / Deleted / Renamed / Untracked / Conflict. 그 밖의 설명 문장은 한국어 ("Commit 할 변경이 없습니다")
- 바꾼 곳: GitView.xaml, MainWindow.xaml(빠른 창), GitViewModel, GitQuickPanel, GitUpdater, GitService(오류 안내), GitModels(상태 칩)

### 0.2.3 (2026-11-23)
요청: "공부도 하고 싶다. 내 수준을 넘는 건 타이트한 설명이 필요. 별도로 말고 앱 안에 녹이자. Revision History 에 개념이 처음 나온 시점에 공부 문서를 링크. md 는 설명 + 코드 위치를 자세히, 개념 하나에 하나씩, 중복 제외"
- **공부 노트 화면** (설정 탭 → 공부 노트, 또는 Revision History 카드의 노트 칩)
  - 왼쪽 목록(버전 순) · 가운데 Markdown(MdXaml) · 오른쪽 코드 패널(AvalonEdit)
  - 노트 링크 규칙: `src:Core/AppHost.cs#찾을+글자` → 실제 소스를 열고 그 글자가 있는 줄로 이동 (+ = 공백, 경로는 MyApp 프로젝트 기준, `../tools/...` 가능) / `note:04-singleton` → 다른 노트
  - 소스가 있는 PC(솔루션 폴더 아래에서 실행)에서만 코드 패널이 열림
- **노트 29개** `MyApp/Study/NN-주제.md`, `revisions.json` 의 `"studies"` 로 처음 나온 버전에 연결
  - 0.0.1 MVVM·WindowChrome·MaterialDesign / 0.0.2 싱글톤·화면 공장·작업 스레드·SQLite·Lottie / 0.0.4 ResourceDictionary / 0.0.5 의존성·첨부 속성 / 0.0.6 Resource·ControlTemplate / 0.0.9 HTTP·JSON / 0.1.0 주기 스레드 / 0.1.3 실행 중 테마 / 0.1.6 비밀번호 해시·팝업 async / 0.1.8 초성 검색 / 0.1.9 Helix 3D·Freeze·STL·Storyboard·DataTrigger / 0.2.0 템플릿 값 전달(AssetAssist)·변환기·Process(git)·async 심화·Lottie JSON / 0.2.3 공부 노트 화면
  - 같은 틀: 한 줄 요약 → 왜 필요했나(이 앱의 실제 상황) → 핵심 개념 → 이 앱에서 따라가기(코드 링크) → 흔한 실수(가능하면 실제로 겪은 것) → 직접 해 보기 → 자가 점검 + 정답
- **링크 검사기** `python tools/study/check_links.py` : 코드 링크의 파일·글자, 노트 링크, 버전 연결을 모두 검사 (현재 29개 · 문제 0)
- 만들며 고친 것
  - MdXaml `ClickAction` 을 Style Setter 에 넣어 화면이 안 열림 → 일반 속성이라 요소에 직접 (노트 10 의 "흔한 실수" 로 기록)
  - 버튼 공통 몸체(AssetButtonBody)의 아이콘이 바인딩 실패 때 보이는 버그 → `FallbackValue=Collapsed` (노트 24)
  - Revision 노트 칩 글자 대비 수정
- **규칙 추가**: 새 개념을 쓰면 같은 작업에서 노트도 추가하고 revisions.json 에 연결, 검사기 실행 (CLAUDE.md)

### 0.2.4 (2026-11-26)
요청: "앞으로의 공부 계획을 탭으로 만들어 볼 수 있게"
- **공부 계획 메뉴** (설정 그룹, 공부 노트 아래): 공부 노트 화면에서 `Study/00-study-plan.md` 를 바로 연다 (`MenuAction.StudyPlan` → `PageRequest.Study("00-study-plan")`). 새 화면을 만들지 않고 기존 노트 뷰어 재사용
  - 내용: 추천 공부 순서 7단계(각 단계 파일을 `src:` 링크 + 관련 노트), 공부 방법, 넘어가도 되는 기준
  - 파일 이름이 00 이라 노트 목록 맨 위. revisions.json 0.2.4 의 studies 에 연결 (check_links 통과)
- 참고: 사용자의 개인 공부 기록(질문 정리)은 저장소가 아니라 **앱 DB**(공부 기록 / 용어 사전)에 넣는다 — 이번 대화에서 Study › WPF 1·3~5, C# 2, OOP 6 기록 추가 (코드 변경 아님)

### 0.2.5 (2026-11-26)
요청: "기록이 너무 빽빽하고 가독성이 안 좋다. 번호도 이상하다(탭마다 번호). 정렬 기준이 날짜인지 입력순인지 표시"
- **가독성** (`Views/EntryListView.xaml`, `Themes/Typography.xaml`)
  - 본문 `ReadOnlyBodyText`: 줄 간격 `TextBlock.LineHeight` 26 (BlockLineHeight), 왼쪽 정렬
  - 오른쪽 내용: 안쪽 여백 40,30 / 본문 폭 MaxWidth 900 (긴 줄 방지) / 구분선 위아래 여백
  - '설명' 은 테두리 상자 `EntryNoteBox` 로 본문과 구분, 글자 14
  - 왼쪽 목록 항목 간격 넓힘
- **항목별 번호**: `EntryModel.Number` (DB 칼럼 아님). `EntryListViewModel.ReadEntries` 에서 항목(Topic)마다 저장 순서(CreatedAt, 같으면 Id)로 1, 2, 3 … 계산. 목록 제목 앞 "3." , 내용 위 "Study › WPF · 3번째 기록"
  - 기존 공부 기록 제목의 전체 번호("1. ~ 6.")는 DB 에서 제거
- **정렬**: 기본 저장 날짜 최신순. 필터 막대의 정렬 버튼으로 최신순 ↔ 오래된순(번호순). 부제목에 "총 N개 · 저장 날짜 최신순" 표시. 정렬을 바꿔도 번호는 그대로

### 0.2.6 (2026-11-27)
요청: "전체 기록 탭이 뒤죽박죽 — 어느 탭에서 등록된 건지 있어야 하고 번호(1.2.3.)가 겹친다. 좌우 상하 컨트롤과 글씨가 붙어 있다"
- **위치 꼬리표**: 여러 항목이 섞이는 목록(전체 · 검색 · 날짜별, `EntryListViewModel.ShowTopicTag`)은 각 기록 위에 `Study › WPF  #3` 꼬리표(`EntryTopicTag`, Typography.xaml). 제목 앞 번호는 한 항목 목록에서만
- **여백**: 오른쪽 내용 영역 여백이 실제로는 0 이었음 — **이 앱의 ScrollViewer 스타일은 Padding 을 무시**해서 0.2.5 의 `Padding="40,30"` 이 적용 안 됨 → 안쪽 StackPanel `Margin` 으로 옮김. 목록 ListBox 안쪽 여백 · 항목 간격, 필터 막대 `FilterBar` Padding 18,10, 설명 상자 Padding 22,16 으로 넓힘

### 0.2.7 (2026-12-29)
요청: "LLamaSharp 을 적용해서 프로그램 안에서 내가 공부한 것을 자연어로 검색하고, 공부 내용 요약 · 개념 재설명 · 복습 문제 생성 · 관련 기록 연결 · 심화 개념 설명으로 이어질 수 있게"
- 사용자 선택: 모델 **Qwen2.5 7B (Q4_K_M, 4.7GB)**, **CPU**, 앱 안 **[모델 받기]** 버튼 (3B 1.9GB 도 버튼 제공, 다른 GGUF 는 [GGUF 고르기])
- **AI 도우미 메뉴** (통계 탭 › AI 도우미) + 기록 화면 오른쪽 위 로봇 버튼(그 기록을 골라 둔 채 열림)

| 파일 | 역할 |
|---|---|
| `Services/LocalLlmService.cs` | 모델 받기(Range 이어받기, `.part`) · 메모리에 올리기 · 글 만들기(StatelessExecutor, 토큰 스트리밍). 상태(State/Progress/StatusText)를 화면이 바인딩. `AppHost.Ai` |
| `Core/StudySearch.cs` | BM25 기록 찾기. 한국어 바이그램 + 한 글자(0.3배), 1등의 15% 미만 버림. `Related` = 기록 자체로 찾기 |
| `Core/AiPrompts.cs` | 모든 프롬프트 (역할, 검색어 넓히기, 답, 요약/재설명/복습 문제/심화, 관련 기록) |
| `ViewModels/StudyAiViewModel.cs` + `Views/StudyAiView.xaml` + `Themes/StudyAi.xaml` | 모델 카드 / 왼쪽 찾기 / 오른쪽 고른 기록 + 할 일 5개 + Markdown 결과(MdXaml) |
| `Models/AiModels.cs` | 모델 목록(Preset), 상태, 할 일 종류, 검색 결과(AiHit) |

- 흐름(RAG): [찾기] = BM25 만 (모델 없이 바로) / [AI 에게 묻기] = ① 모델이 검색어 넓히기(48토큰, 온도 0) → ② BM25 다시 → ③ 위 4개 기록으로 답(근거 [1] 칩)
- 설정 `settings.json` › `Ai`: ModelFile(비우면 `%LOCALAPPDATA%\MyApp\AiModels\` 의 7B), ContextSize 4096, Threads 0(자동), MaxAnswerTokens 700, MaxRecordChars 2400
- 다른 화면으로 가면 답 만들기는 멈춤(CPU 절약), 모델 받기는 계속
- 만들며 겪은 것 (노트 30 "흔한 실수")
  - LLamaSharp **1.1.2 는 .NET 11 라이브러리**를 끌고 와 net8 미지원 경고 → **0.30.0** (의존 .NET 10)
  - net8 에서는 LLamaSharp netstandard2.0 판이 쓰여 `runtimes\win-x64\native\<avx…>\llama.dll` 을 못 찾음 → CPU 명령어에 맞는 폴더를 골라 `NativeLibrary.Load` + `SetDllImportResolver` (`PrepareNativeLibrary`)
  - 시험 빌드 폴더에 1.1.2 의 DLL 이 `PreserveNewest` 때문에 남아 `GGML_ASSERT(n_backends > 0)` → 패키지 버전을 바꾸면 출력 폴더 `runtimes` 삭제
- 확인
  - `dotnet build` 경고 0 / 오류 0
  - 작은 모델(Qwen2.5 0.5B)로 같은 코드 경로 시험: 올리기 → 채팅 틀 → 토큰 세기 → 스트리밍(조각이 UI 스레드로) → 취소 OK
  - 검색: "화면이 안 멈추게 비동기로 처리하는 법" → async/await · UI 멈춤 막기 기록, "바인딩이 갱신 안 될 때" → INotifyPropertyChanged 기록
  - 화면 캡처(밝은/어두운 테마): AI 도우미, 기록 목록, 등록 화면
  - **7B 실제 품질/속도는 아직 확인 안 함** (4.7GB 받기는 사용자가 앱에서)

### 0.2.8 (2026-12-29)
요청: "공부한 거 기록한 것에 하이라이터나 글자 색상 넣는 기능"
- **등록/수정 화면**: 본문이 `Views/RichNoteBox` 로 바뀜 — 글자 선택 → 형광펜 4색 · 글자색 5색 · 굵게 · 서식 지우기
- **읽기 화면(기록 목록 오른쪽)**: 수정 화면에 가지 않고 글자를 선택해서 바로 칠하기 → 즉시 저장(`EntryRepository.SaveMarks`, 로그인 필요, 안 하면 되돌림, 수정 일시는 그대로)
- 저장: DB `Entries.RichContent` 칼럼 추가(`AppDatabase.Initialize` 에서 ALTER). 형식은 `Core/RichNoteFormat.cs` 의 작은 JSON (`{"v":1,"lines":[[{"t":"…","hl":"yellow","fg":"red","b":true}]]}`)
  - XAML 통째 저장을 안 한 이유: 테마 글자색이 같이 저장돼 다크 테마에서 깨짐 + 붙여 넣은 서식이 섞임. 색은 이름으로 저장 → 팔레트를 바꿔도 기록 유지
  - **Content 는 계속 글자만** → 검색 · AI · 목록 미리보기 · 대시보드는 그대로. 서식이 없으면 RichContent = ''
  - 붙여 넣기는 글자만, 형광펜은 반투명이라 밝은/어두운 테마 모두 읽힘
- 스타일 `Themes/RichNote.xaml` (MaterialDesign RichTextBox 스타일은 위에 Hint 빈칸이 생겨 기본 템플릿 사용)
- 확인: 저장값 ↔ 문서 왕복 일치, 편집 모드 칠하기 → JSON/글자 갱신, 읽기 모드 칠하기 → 명령으로 JSON 전달, 밝은/어두운 테마 캡처

#### 참고 (이번 작업과 별개)
- 화면 캡처 하네스가 처음에 `MyApp.App` 을 만들어서 WPF 가 `OnStartup`(AppHost.Start + MainWindow)까지 실행했음 → 그때 상단 Git 칩의 `DotsLoader` 에서 `'D1' 이름이 ControlTemplate 이름 범위에 없음` 예외가 났음. 하네스는 빈 Application 에 사전만 싣는 방식으로 고침
  - 로그 확인 결과 D1 은 **하네스 실행(12-29 16:00~16:53)에서만** 나왔고 실제 앱 실행(11월 전체, 12-29 15:29, 12-30 v0.2.8)에는 없음 → 앱 버그 아님. 하네스는 SQLite 초기화도 실패해서 실제 DB 는 건드리지 않았음
  - 대신 하네스 로그가 `Logs/trace_20261229.log` 와 GUID 로 시작하는 로그 9개(12-29)에 남음
- v0.2.8 실제 앱 실행 확인: 시작 → `DB 준비 완료`(RichContent 칼럼 추가) → 정상 종료, 오류 없음
- 다음에 할 만한 것: 의미 검색(임베딩 모델), AI 결과를 기록으로 저장, 복습 문제 풀기 화면, GPU(Vulkan/CUDA) 백엔드 선택

### 0.2.9 (2026-12-30)
요청: "어떤 파일 형식이든(메모장, ppt, excel 등) 업로드하면 AI 를 거쳐 내 공부에 추가되게. 카테고리를 안 골라도 AI 가 자동으로 매칭하거나 새 카테고리를 제안"
+ "공부도움형 AI 와 공부관리형 AI(지금 추가) 그리고 앱관리형 AI(계획 중)를 따로"
- **AI 역할 나눔** (모델 · `LocalLlmService` 는 하나를 같이 씀)

| 역할 | 메뉴 (통계 탭) | 코드 |
|---|---|---|
| ① 공부 도움형 | AI 공부 도우미 (이름만 바뀜) | `StudyAiViewModel` + `Core/AiPrompts.cs` |
| ② 공부 관리형 | **AI 공부 관리** (새로) | `StudyManageAiViewModel` + `Core/AiManagePrompts.cs` |
| ③ 앱 관리형 | 계획 중 | — |

- 모델 카드(받기 · 멈추기 · GGUF 고르기 · 폴더)는 `Views/AiModelCard` 공통 부품으로 뺌 (StudyAiViewModel 의 모델 명령 4개 삭제)
- **AI 공부 관리 흐름**: 파일 끌어다 놓기 / [파일 고르기] (여러 개 · 폴더) → ① 글자 뽑기 → ② 넣을 곳 추천(BM25, 모델 없이 바로) → ③ AI 정리(차례대로 하나씩) → ④ 확인 · 고치기 → [이대로 저장] / [모두 저장]

| 파일 | 역할 |
|---|---|
| `Core/FileTextReader.cs` | 확장자별 글자 뽑기. txt/md/코드/CSV(UTF-8 → 안 되면 CP949), docx · pptx(+발표자 노트) · xlsx(공유 문자열 · 시트 이름) · hwpx 는 zip + XML 직접, PDF 는 **PdfPig 0.1.16** (새 패키지, 의존성 없음). 옛 형식 · hwp · 그림 · 깨진/암호 파일은 안내 문장 |
| `Core/StudySearch.SuggestTopics` | 파일 앞 1500자로 기록을 찾아 항목별 위쪽 3개 점수 합 + 항목 이름이 파일에 나오면 +3. 점수 1 미만은 버림 |
| `Core/AiManagePrompts.cs` | 후보 항목을 **번호 목록**으로 주고 `제목 / 위치(번호 또는 '새 항목: 그룹 › 이름') / 이유 / 키워드 / --- / 정리 노트` 형식으로. 답 첫머리 `제목:` 을 **prefill**. `ParseImport` 는 굵게(*) · 전각 콜론 · 목록 키워드 · 두 번째 `---` 뒤 되풀이까지 견딤 |
| `ViewModels/StudyManageAiViewModel.cs` + `AiImportItem.cs` | 목록 · 상태(읽는 중 → AI 대기 → 정리 중 → 확인 → 저장됨 / 실패) · 저장(새 항목이면 `Topics.Add` 후 `Entries.Save`, 로그인 필요). 엉뚱한 번호 · 없는 그룹이면 BM25 추천 유지, 같은 이름 항목이 이미 있으면 그걸 고름 |
| `Views/StudyManageAiView.xaml(.cs)` + `Themes/StudyManageAi.xaml` (AiMgr*) | 왼쪽: 점선 놓기 칸 · 자동 정리 체크 · 목록 / 오른쪽: 넣을 곳(기존 ⟷ 새 항목) · 추천 칩 · 제목 · 정리 노트 · 원문 |

- 저장 내용: Content = 정리 노트 + (선택) `── 원문: 파일 ──` + 원문(최대 60,000자), Description = `가져온 파일: 이름 (종류, 날짜)` + 키워드
- `LocalLlmService.GenerateAsync` 에 `prefill` 인자, 모든 답에 `RepeatPenalty = 1.05` (도우미 쪽도 같이 적용)
- 설정 `Ai.MaxImportChars` 2800, `Ai.MaxImportTokens` 900
- 확인
  - `dotnet build MyApp.sln` 경고 0 / 오류 0, 실제 앱 v0.2.9 실행 → 정상 종료 (새 테마 사전 로드 확인)
  - AppHost 없이 도는 시험 프로그램으로: 9가지 파일 읽기(docx · pptx 노트/슬라이드 10 순서 · xlsx 공유 문자열/인라인/시트 이름 · hwpx · PDF · CP949 txt · md · 옛 ppt 안내 · 이진 파일 안내 · `~$` 임시 파일 안내), 답 해석 5가지, 항목 추천(MVVM docx → WPF › MVVM, 센서 xlsx → HW › 센서, DI pdf → 추천 없음 = 새 항목)
  - 작은 모델(0.5B)로 실제 프롬프트: prefill 전에는 제목/위치를 건너뜀 → prefill 후 제목 · 이유 · 키워드를 읽음. 위치 고르기는 0.5B 로는 엉뚱(→ BM25 추천 유지)
  - 화면 시험 프로그램(사용자 허락 후, 로그는 임시 폴더로): 모델 없이 9개 파일 → 확인 6 · 실패 3(옛 ppt · 이진 · PDF 는 시험 프로그램에만 PdfPig 가 빠져서. 실제 앱 bin 에는 PdfPig dll + deps.json 있음), 캡처 확인 후 고침: 못 읽은 파일은 편집 칸 숨김, 요약 줄이 잘려서 버튼 위 한 줄로
  - **7B 로 실제 정리** (파일 3개, 모델 올리기 포함 76초 · 엑셀 1개 26초): MVVM docx → WPF › MVVM, DI pdf → 일반(knowledge) › 기본 (맞는 항목이 없다고 판단), 센서 xlsx → HW(Peripherals) › 기본. 제목 · 이유 · 정리 노트 모두 형식대로
  - 7B 가 이유 문장 끝에서 중국어로 넘어감(`…카테고리에到…分：`) → 두 프롬프트에 "한자나 중국어는 쓰지 않는다", 한 줄 값(제목 · 이유 · 키워드)은 첫 한자에서 자름
  - **확인 못 함**: 저장(DB 쓰기) — 실제 앱에서 [이대로 저장] 으로 확인 필요
- 만들며 겪은 것 (노트 34 "흔한 실수"): `while (reader.Read())` + `ReadElementContentAsString` 이 노드를 건너뜀, 작은 모델이 형식 무시 → prefill, 약한 추천 → 점수 하한

### 0.3.0 (2026-12-30)
요청: "엑셀은 1개인데 탭별로 유형에 따라 정리된 파일을 업로드하면, 탭별로 각각 유형에 맞게 업로드되게" (+ 테스트)
- **엑셀 탭마다 따로**: `FileTextReader.ReadXlsx` 가 시트를 `FileText.Sections` 에 따로 담음. 탭 순서 · 이름 · 숨김은 `xl/workbook.xml` → `xl/_rels/workbook.xml.rels` 로 실제 시트 파일을 찾아감 (전에는 sheetN 번호 순서 = 탭 순서라고 가정). 빈 탭 · 숨긴 탭 제외. inlineStr 칸의 여러 `<t>` 를 한 칸으로
- `StudyManageAiViewModel.SplitIntoSheets`: 탭이 2개 이상이면 파일 한 줄을 지우고 탭마다 한 줄 (`파일.xlsx › 시트`, 제목 기본값 = 시트 이름) → 탭마다 추천 · AI 정리 · 저장. 체크박스 "엑셀은 탭(시트)마다 따로 정리" (기본 켬)
- **새 항목 제안이 잘 되도록** (7B 로 시험하며 고침)
  1. SQL 탭이 일반 › 기본 으로 → 프롬프트에 "'기본' 은 주제가 뚜렷하지 않을 때만" 을 넣어도 그대로
  2. '기본' 항목을 후보에서 빼니 → 상관없는 WPF › Tips / MVVM 으로 (모델이 "관련이 없으나" 라고 쓰면서도 번호를 고름)
  3. 원인 ①: 고를 수 있는 '없음' 이 없음 → 후보 목록에 `0. 주제가 같은 후보 없음 → 새 항목`, 답 형식을 `위치: (번호 또는 0)` + `새 항목: 그룹 › 이름 / 없음` 두 줄로
  4. 원인 ②: 항목 추천(BM25)이 센서 · SQL 탭에 WPF › Tips 를 추천 — 긴 글에서 한 글자 토큰 우연 일치가 쌓임 → `SuggestTopics` 는 한 글자 토큰 끔 (`Search(..., unigrams: false)`, 짧은 질문 찾기는 그대로)
  5. 그룹 이름 맞추기: 띄어쓰기 · 대소문자 무시 + 포함 관계 ("일반" → 일반(knowledge))
- 정리 노트 칸의 안내 문구가 글이 있어도 테두리에 떠 있던 것 → `HintAssist.IsFloating=False`
- 확인 (openpyxl 로 만든 탭 5개 엑셀: WPF 바인딩 · 센서 통신 · SQL 기초 · 빈 시트 · 숨긴 시트, 기존 항목 WPF › MVVM / WPF › Tips / HW › 기본 / 일반 › 기본)
  - 읽기: 탭 3개만 (빈 · 숨김 제외), 각 5행
  - 7B 결과 (모델 올리기 포함 87초): WPF 바인딩 → **WPF › MVVM**, 센서 통신 → **새 항목 HW(Peripherals) › 센서 통신**, SQL 기초 → **새 항목 일반(knowledge) › SQL**. 정리 노트는 탭 내용대로
  - (항목 목록에 HW › 센서 가 있는 콘솔 시험에서는 센서 통신 → 기존 HW › 센서)
  - **확인 못 함**: 저장(DB 쓰기) — 실제 앱에서 [모두 저장] 으로 확인 필요

### 0.3.1 (2026-12-30)
요청: "easm 파일을 업로드하면 stl 로 변환하여 업로드하는 기능 추가 (3D)"
- easm 은 SOLIDWORKS eDrawings 의 비공개 형식 → 직접 읽지 않고 **PC 에 깔린 eDrawings 의 ActiveX 컨트롤**(EModelView.dll, CLSID 22945a69-…)에게 `OpenDoc → Save("x.stl")` 을 시킴 (`Services/EDrawingsConverter`, 노트 35)
  - Interop dll 참조 없음 (eDrawings 없는 PC 에서도 빌드): AxHost(CLSID) + dynamic 호출 + 이벤트 인터페이스 직접 선언 (GUID · DispId 는 Interop dll 리플렉션으로 확인)
  - 전용 STA 스레드 하나 + 화면 밖 숨긴 Form + 메시지 루프. 한 번에 하나씩 (SemaphoreSlim), 시간 제한 3분
  - csproj `UseWindowsForms` 켬 + `<Using Remove>` 로 WinForms · Drawing 전체 using 제외 (WPF 이름 충돌 방지)
- 3D 뷰어: 업로드 창 필터 "STL, eDrawings easm · eprt", 끌어다 놓기도 같이. 변환 → 임시 폴더 `원래이름.stl` → 기존 Import. 변환 중 가운데 안내, 실패 파일은 토스트 + 로그 후 건너뜀, eDrawings 없으면 안내
- 시험하며 알게 된 것 (scratch 시험 프로그램 → 앱의 MyApp.dll 로 다시 확인)
  1. `Save(path, SaveAs=true)` → 숨긴 창에 저장 창이 떠서 대기 → `false`
  2. `Save()` 는 0 바이트 파일만 만들고 돌아옴, 저장 끝 이벤트 안 옴. 다시 그리기 · 크기 바꾸기 · 투명 창 모두 효과 없음, `CloseActiveDoc` 은 0 바이트로 끝 → **컨트롤 Dispose 때 내용이 써짐** → 저장 후 바로 컨트롤을 버리고 파일 크기가 0.4초 그대로면 끝
  3. 변환마다 새 STA 스레드 → 두 번째에 프로세스가 죽음(Segmentation fault) → 스레드는 하나, 컨트롤만 변환마다 새로
  4. eDrawings 가 못 여는 파일(가짜 easm)은 실패 이벤트도 없음 → 시간 제한으로 끊음, 그 뒤 변환 정상
- 확인: eDrawings 2027. 샘플 flange.stl → eDrawings 로 eprt 만들기 → **eprt → STL 2.6초 (86,484 바이트, 삼각형 1,728개)**, 가짜 easm → 시간 초과 알림, 이어서 다시 eprt → 정상 2.3초. `dotnet build MyApp.sln` 경고 0 · 오류 0
  - **확인 못 함**: 실제 .easm (이 PC 에 시험용 어셈블리 파일 없음) · 앱 화면에서 끌어다 놓기 (로그인 필요)

### 0.3.2 (2026-12-30)
문제: "STL 파일 변환하려고 업로드하니 could not find … 나옴" (실제 easm: 전체 어셈블리, 앱 로그로 확인)
- 로그
  1. 16:50 `FileNotFoundException: Could not find file '…\Temp\MyApp-eDrawings\…(TOTAL ASSY)….stl'` — 변환 끝 판단("크기가 0.4초 그대로")이 2GB 를 쓰는 도중 잠깐 멈춘 순간에 끝내 버림
  2. 16:52 다시 하니 변환 성공 (90.6초, **2GB · 삼각형 41,898,721개**) → 16:53 열자 `COMException UCEERR_MISSINGENDCOMMAND` 로 앱이 죽음 (WPF 3D 가 그 메쉬를 못 그림)
- 고침
  - 변환 끝 = 이진 STL 크기가 `84 + 50 × 삼각형 수` 와 딱 맞고 + `FileShare.None` 으로 열림(eDrawings 가 놓음) + 0.4초 유지 (`EDrawingsConverter.IsComplete`). 시간 제한 3분 → 10분
  - `Core/StlSimplifier` (노트 36): 꼭짓점 격자 군집으로 100만 개 이하로. 2GB 를 흘려 읽기(1MB 버퍼), 목표 2배 넘는 회차는 바로 그만, .tmp 에 쓰고 바꿔치기
  - 3D 화면: 올릴 때 100만 개 넘으면 줄여서 올림 (화면 가운데 진행 표시 + 토스트 "N개 → M개로 줄였어요"). **이미 올라간 큰 모델은 열 때 앱 폴더 복사본을 그 자리에서 줄임** (그 2GB 파일 포함). 변환 · 줄이기 임시 파일은 올린 뒤 지움
- 확인 (만든 구 + 볼트 STL): 300만 → 84만 9초 · 1,200만 → 84만 22초(메모리 최대 0.7GB) · 4,200만(2GB) → 83만(39MB) 58초(1.1GB), 겉 크기 그대로. eprt → STL 변환 3번 연속 정상 (2.3~2.7초)
  - **확인 못 함**: 실제 그 어셈블리를 앱에서 열어 줄인 결과 화면 (앱 폴더 파일 읽기는 자동 모드에서 막혀 시험 파일로 대신)

### 0.3.3 (2026-12-30)
요청: "업로드하면 원색을 잃어버리는데, 원래 색 옵션 있게" → B(원래 색) 로, **시험은 내 파일 말고 예제품으로**
- 시험 샘플 (scratch 에만 받음, 저장소에는 안 넣음): GitHub 공개 eDrawings 파일
  - `monozukuri-ai/edrawings-kit` tests/fixtures: reference-assembly.easm (파란 판 + 노란 핀 2개, 원본 STEP 의 색 #7CAAE7 · #E7DA7B, 삼각형 516 = 정답), japanese-names-assembly.easm
  - `hfl-cell/CAD_EMB-326_Xavante_AT-26` Xavante_edrawer.EASM (비행기, 부품 6개, 회색 + 유리 캐노피)
  - eDrawings 공식 갤러리 샘플은 저장소가 공개 접근을 막아서(409) 못 받음. SOLIDWORKS 원본(SLDASM)은 컨트롤이 못 엶
- 조사 (scratch 시험 프로그램)
  - eDrawings 가 내보내는 3D 형식은 STL 뿐 (obj · 3mf · step … 모두 실패), STL 속성 칸은 항상 0 → 색 없음. 색 API 도 없음
  - 부품 숨기기는 되지만 **숨긴 채로 STL 저장하면 멈춤**. PNG 는 메시지가 돌면 바로 써짐. SelectByRay 는 숨긴 창에서 안 잡힘
  - **ComponentTransform(4×4, [12..14] 이동)을 바꾸면 STL 에 반영** → 부품마다 떼어 놓고 한 번에 저장 가능. 그냥 저장한 STL 은 같은 이름 부품 하나가 빠짐(264), 떼어 놓은 쪽이 정답(516)
- 만든 것 (노트 37)
  - `EDrawingsConverter.ConvertWithColorsAsync`: 1번 읽기 = 부품마다 그 부품만 보이게 · 배경 자홍/초록 두 장 PNG → 색, 모두 보이게 STL(범위) / 2번 읽기 = 부품 i 를 격자 칸 i+1 로 옮겨 STL. 전용 STA 스레드 위 `Session` 을 async/await 로 (열기 · 사진 · 저장 기다리기)
  - `Core/ColoredStl`: VisCAM 색 속성 Encode/Decode, `EstimateColor`(두 배경으로 α → 투명 · 그림자 · 가장자리 처리), `Build`(칸으로 부품 판별 → 제자리, 같은 이름 부품은 모양 열쇠 다수결, 95% 이상 제자리 아니면 색 버리고 1번 STL), `ReadMeshes`(색마다 메쉬)
  - `StlSimplifier`: 줄여도 삼각형 속성(색) 유지
  - 3D 화면: 색 칩 맨 앞 **"원래 색"**(그라데이션 칩, 기본값). 색 있는 STL 은 색별 메쉬로 읽고(HelixToolkit StLReader 는 색을 버림) 재질은 색마다 하나. 정보줄에 "색 N가지". eDrawings 진행 로그를 앱 로그 [eDrawings] 로
- 시험하며 고친 것: 한 장 PNG → 유리 캐노피 보라색(배경 비침) → 두 장 α / 그림자 #BF3FBF 가 걸러지지 않음 → α 계산으로 해결 / 창을 줄였더니 좌표축 빨간 X 화살표가 영역 밖 → 부품이 빨강 → 제외 영역 넓힘 / 같은 이름 두 번째 핀이 회색 → 모양 열쇠
- 확인: 판+핀 6.5초 (판 #7BADCE, 핀 2개 모두 #FFEF84, 제자리 100%), 비행기 10초 (부품 6개, 회색 계열 + 진회색 캐노피, 제자리 100%), eprt 부품 하나 2.5초. 화면 밖 렌더 그림으로 eDrawings 화면과 같은 색 배치 확인. 줄이기(20만 → 4.8만) 후 색 5가지 유지. 빌드 경고 0 · 오류 0, check_links 노트 38개 문제 0
  - **확인 못 함**: 앱 3D 화면에서 직접 (실제 모델 폴더에 2GB 파일이 있어서 화면 시험은 피함), 하위 어셈블리가 회전된 모델(그때는 95% 검사에 걸려 색 없이 올라감), 부품이 수백 개인 큰 어셈블리의 시간 (부품마다 사진 2장 ≈ 0.3초)

### 0.3.4 (2026-12-31)
요청: "앱 투명도 설정 가능하게. 간추린 모드 추가 — 검색 → 기록만 찾을 수 있게 + AI 어시스턴트까지만", "간추린 모드는 display 작게, 기존의 1/5 이상"
- 창 투명도 (노트 38): 타이틀 바 버튼 → 슬라이더 카드(30~100%, 100 · 85 · 70 · 50% 버튼), settings.json `Window.Opacity` 에 저장
  - `Window.Opacity` + `AllowsTransparency` 대신 **Win32 layered window** (`Core/WindowOpacity`: `WS_EX_LAYERED` + `SetLayeredWindowAttributes`). 하드웨어 그리기 그대로, 실행 중 켜고 끄기 가능
  - 처음엔 안 비침 → UI 자동화로 보니 `layered=False`, 앱 밖에서 같은 호출도 무시됨 → WPF 가 `WM_STYLECHANGING` 에서 비트를 뺌 → `HwndSource` 훅(나중에 건 훅이 먼저)으로 `styleNew` 를 지켜 해결
- Lite Mode: 타이틀 바 ⤡ / ⤢ 버튼, `MainWindowViewModel.IsCompact` 하나로
  - 보이는 것: 기록 검색창(힌트 "기록 검색", 용어 바로 찾기 안 뜸) + AI 공부 도우미 버튼. 숨김: 오른쪽 메뉴, Dashboard, 용어 사전, 페이지 제목, Git, 로그인, 새 기록, 설정, 최대화, 버전 칩
  - 검색 결과는 기록만 (`EntryListViewModel` 이 용어를 안 찾음). 켜면 AI 도우미 화면, 끄면 Dashboard
  - 창: 넓이 = 작업 영역의 1/5 (가로 · 세로 × √(1/5)), 이게 최소 크기, 오른쪽 아래. 키운 크기 · 위치 기억, 다음 실행도 마지막 모드로
  - 여백: 디자인 스타일마다 `Shell.CompactPageMargin` (오른쪽 메뉴 자리 없앰), `ShellPageHost` 스타일의 DataTrigger
- 확인 (앱 실행 + UI 자동화 스크립트): 보통 1936×1216 → Lite Mode 859×510 (1041, 610), 용어 사전 버튼 사라짐, 70% → layered · 알파 178 · 화면 비침, 100% → layered 꺼짐, 보통 모드 복귀. 빌드 경고 0 · 오류 0, check_links 노트 39개 문제 0 (노트 01 의 DataContext 링크 고침)
  - 시험 끝에 설정은 Lite Mode 꺼짐 · 100% 로 되돌림. 고친 것: 투명도 카드가 모드를 바꿔도 남아 있음 → 바꿀 때 닫기
  - **확인 못 함**: Lite Mode에서 실제 검색 결과 화면(기록만 나오는지)

### 0.3.5 (2026-12-31)
요청: "Lite Mode 화면 레이아웃 벗어남, '간추린' 말고 Lite Mode 로" → "Lite 전용 레이아웃: Upload assistant / Answering assistant 두 개만, 딱딱한 탭 말고 sliding animation 메뉴탭" · "테스트할 때 화면 방해하지 말고 투명도 0(밝기 0)으로"
- 이름: 화면 · 노트 · 버전 이력 · 주석의 "간추린 모드" → **Lite Mode** (DEVLOG 의 요청 인용만 원문)
- Lite Mode 전용 화면 (노트 39): `Views/LiteShellView` + `LiteShellViewModel` + `Themes/Lite.xaml`
  - 탭 두 개 **Upload Assistant**(AI 공부 관리) / **Answering Assistant**(AI 공부 도우미): RadioButton + 밑에 깔린 색 알약(Accent 그라데이션)이 `TranslateTransform.X` 로 미끄러짐(380ms QuarticEase), 화면은 옆에서 ±70 밀려 들어오며 나타남
  - 두 화면은 켤 때 한 번 만들어 살려 둠 (탭을 오가도 답 · 파일 유지). Lite 에서 `Navigator.Go`(예: [기록 보기]) → 오른쪽에서 밀려 들어오는 자세히 화면 + [뒤로]
  - 보통 화면의 상단 바 · 가운데 페이지 · 오른쪽 메뉴는 Lite 에서 숨김. 0.3.4 의 Lite 상단 바 AI 버튼 · 검색 힌트 · `ShellPageHost` · `Shell.CompactPageMargin` 은 지움
  - 작은 창 맞춤: 페이지 `IsLite`(PageViewModelBase) 로 제목 · 모델 카드 · 날짜 필터 · 편집 버튼 숨김, 400/380 고정 열 → `2*` + MaxWidth, AI 버튼 줄은 WrapPanel
- 창 크기: 넓이 1/5(√ 배율)은 배율 125% 화면에서 687×408 DIP → 내용 280 높이로 넘침 → **가로 42% × 세로 60%** (최소 = 기본)
- 고침: Lite Mode 로 켠 뒤 보통 모드로 돌아가면 최대화 안 됨 → 생성자에서 Lite 창 크기 적용 (SourceInitialized 에서 하던 것)
- 투명도 슬라이더 숫자: "100% = 불투명" → **0% = 불투명, 최대 70%** (`Transparency = 1 - WindowOpacity`)
- 자동 시험 (사용자 화면 방해 금지)
  - 겪은 일: 시험 창이 화면에 뜸 / UI 자동화로 검색어를 넣자(ValuePattern) 창이 포커스를 가져가 사용자가 치던 글자("up", "w")가 앱 검색창에 들어감 / 슬라이더로 숨기기 실패한 채 계속 진행 → 사용자가 stop
  - `MYAPP_HIDDEN_TEST=1` 스위치 (`WindowOpacity.ApplyHiddenTest`): 창이 뜨기 전부터 알파 0 + `WS_EX_TRANSPARENT`(클릭 통과) + `WS_EX_NOACTIVATE` + 작업 표시줄 없음, settings.json 은 안 건드림. `ShowActivated=false` 는 최대화 창에 못 써서(InvalidOperationException, 앱 로그로 확인) 보통 크기로 띄운 뒤 최대화
  - 시험 스크립트: 제목으로 창 찾기 → 레이어 · 알파 0 확인, 아니면 바로 종료 · 매 단계 다시 확인, 캡처는 `PrintWindow`(화면 밖으로 옮기면 WPF 가 안 그려서 화면 안에 둔 채), 글자 입력 시험은 안 함
- 확인 (안 보이는 창 + 자동화): Upload Assistant 화면이 창 안에 맞음, 탭 전환 0.16초에 알약 거의 도착 · 새 화면 반쯤, Answering 에서 최근 기록 고르기 → [기록 보기] → 자세히 화면 → [뒤로] → 고른 기록 그대로, 보통 모드 복귀 최대화. 포커스 가져감 0번. 빌드 경고 0 · 오류 0, check_links 노트 40개 문제 0
  - **확인 못 함**: 업로드 · AI 답을 Lite 에서 실제로 돌리기 (파일 넣기 · 글자 입력이 필요해서 안 함)

### 0.3.6 (2026-12-31)
요청: "탭을 바꿀 때 잠깐 흰 바탕에 흰 글자 — 딜레이면 로딩창, 아니면 근본 해결"
- 원인: 지연(로딩)이 아님. 고른 탭 글자는 `IsChecked` 트리거로 **즉시** 흰색, 밑의 색 알약은 0.38초 동안 **움직이는 중** → 그사이 흰 바탕에 흰 글자
- 근본 해결 (노트 39 핵심 6): 글자색을 시간이 아니라 **알약 위치로** 정함
  - 탭 글자를 두 겹으로: 어두운 겹(누르는 RadioButton) + 흰 겹(같은 글자, 누를 수 없음)
  - 흰 겹 Clip = 알약 모양 `RectangleGeometry`(둥근 모서리), 그 Transform 을 알약의 `TranslateTransform` 과 **같은 객체**로 → 같이 움직임. 어두운 겹 Clip = `CombinedGeometry(Exclude, 탭 줄, 알약)`
  - `LiteTabButton` 의 IsChecked → 흰 글자 트리거 삭제
- 확인 (안 보이는 창 시험): 0 · 0.04 · 0.09 · 0.16초 · 끝 탭 줄 사진 → 0.09초에 알약이 가운데, 알약이 덮은 글자만 흰색 · 나머지 어두운 색, 흰 바탕 흰 글자 없음. 빌드 경고 0 · 오류 0, check_links 노트 40개 문제 0
  - 시험 중 [뒤로] 단계에서 한 번 앱이 포커스를 가져감 → 스크립트가 바로 돌려줌 (원인 못 찾음, 다음 시험에서 지켜볼 것)
