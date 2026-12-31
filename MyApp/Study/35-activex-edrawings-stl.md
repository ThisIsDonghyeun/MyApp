# 35. ActiveX(COM) 컨트롤로 eDrawings 파일을 STL 로 — 3D 뷰어 easm 업로드

> 한 줄 요약: 우리가 못 읽는 형식은 **그 형식을 읽는 프로그램(eDrawings)에게 시킨다**. eDrawings 의 ActiveX 컨트롤을 숨긴 창에 올려 `OpenDoc → Save("x.stl")`.

## 왜

- `.easm`(어셈블리) · `.eprt`(부품)는 SOLIDWORKS eDrawings 의 **비공개 형식**: 스펙도 공개 라이브러리도 없다 (zip 처럼 PK 로 시작하지만 안의 내용은 비공개 이진)
- 대신 PC 에 무료 eDrawings Viewer 가 깔려 있으면, 그 안의 **ActiveX 컨트롤**(EModelView.dll)이 열기 · 저장(STL 포함)을 해 준다
- ActiveX = 화면에 올릴 수 있는 COM 부품. Office · Acrobat · CAD 뷰어가 이런 식으로 "다른 앱 안에 끼워 쓰기" 를 제공한다

## 핵심

1. **COM 객체 찾기** — 레지스트리 `HKCR\CLSID\{GUID}\InprocServer32` = 그 GUID 의 dll 경로. 있으면 설치된 것
2. **AxHost** — WinForms 가 ActiveX 를 담는 그릇. `class ControlHost : AxHost { base("CLSID") }` 만으로 컨트롤이 만들어진다 (WPF 에는 그릇이 없어서 `UseWindowsForms` 를 켬)
3. **참조 없이 부르기** — Interop dll 을 참조하면 eDrawings 없는 PC 에서 빌드가 안 된다 →
   - 메서드: `dynamic ocx = host.GetOcx(); ocx.OpenDoc(...)` (IDispatch 로 이름을 찾아 부름)
   - 이벤트: 인터페이스를 **직접 선언** (`[ComImport, Guid(..), InterfaceIsIDispatch]` + 메서드마다 `[DispId(n)]`) → `ConnectionPointCookie` 로 연결. GUID · DispId 는 Interop dll 을 리플렉션으로 열어서 읽었다
4. **STA + 메시지 루프** — ActiveX 는 STA 스레드에서, 창 메시지가 돌아야 일한다. 전용 스레드에 `SetApartmentState(STA)` + 숨긴 Form + `Application.Run()` → UI 스레드는 안 멈춤
5. **다른 스레드에서 일 시키기** — `form.BeginInvoke(...)` 로 그 스레드에 넘기고, 결과는 `TaskCompletionSource` 로 await

## 따라가기

1. [EDrawingsConverter 맨 위 설명](src:Services/EDrawingsConverter.cs#eDrawings+파일) · [IsInstalled (레지스트리)](src:Services/EDrawingsConverter.cs#public+static+bool+IsInstalled)
2. [전용 STA 스레드](src:Services/EDrawingsConverter.cs#ApartmentState.STA) · [메시지 루프](src:Services/EDrawingsConverter.cs#WinForms.Application.Run())
3. [컨트롤 만들고 이벤트 연결 (OpenAsync)](src:Services/EDrawingsConverter.cs#public+async+Task+OpenAsync) · [이벤트 인터페이스 선언](src:Services/EDrawingsConverter.cs#interface+IEDrawingsEvents)
4. [저장 후 바로 컨트롤 버리고 다 쓸 때까지 기다리기 (SaveStlAndCloseAsync)](src:Services/EDrawingsConverter.cs#public+async+Task+SaveStlAndCloseAsync) · [다 썼는지 (IsComplete)](src:Services/EDrawingsConverter.cs#private+static+bool+IsComplete)
5. 3D 화면: [ImportFiles](src:ViewModels/Model3DViewModel.cs#public+async+void+ImportFiles) → [ConvertEDrawingsAsync](src:ViewModels/Model3DViewModel.cs#ConvertEDrawingsAsync(List)
6. [WinForms 전체 using 빼기 (csproj)](src:MyApp.csproj#Using+Remove)

## 실수 (실제로 겪은 것)

- **Save 는 했는데 파일이 0 바이트** — `Save()` 는 바로 돌아오고 "저장 끝" 이벤트도 안 옴. 창 다시 그리기 · 크기 바꾸기 · 투명 창으로 화면에 두기 모두 소용없음 → 시험해 보니 **컨트롤을 Dispose 할 때** 내용이 써짐 (0.2초 안). `CloseActiveDoc` 은 오히려 0 바이트로 끝냄
- **두 번째 변환에서 프로그램이 통째로 죽음(Segmentation fault)** — 변환마다 새 STA 스레드를 만들었더니. 네이티브 컨트롤은 .NET 예외가 아니라 프로세스가 죽는다 → 스레드 하나를 계속 쓰고, 컨트롤만 변환마다 새로
- **SaveAs=true** — 저장 창이 화면 밖 숨긴 창에 떠서 영원히 대기. `false` + 경로 확장자(.stl)로 형식 지정
- **eDrawings 가 못 여는 파일** — 실패 이벤트가 안 오고 그냥 조용함 → 시간 제한(10분)으로 끊고, 다음 변환은 정상
- **큰 어셈블리(2GB)에서 "Could not find file"** — "크기가 0.4초 그대로면 끝" 으로 봤더니, 쓰는 도중 잠깐 멈춘 순간에 끝내 버림 (그 뒤 eDrawings 가 파일을 바꿔치기). 이진 STL 은 크기가 **84 + 50 × 삼각형 수** 로 정해져 있으니 → 크기가 딱 맞고 + 다른 프로그램이 안 잡고 있을 때(`FileShare.None` 으로 열림)만 끝 ([IsComplete](src:Services/EDrawingsConverter.cs#private+static+bool+IsComplete))
- **원래 색** — STL 에는 색이 안 들어감. 부품 사진 · 떼어 놓기로 가져오는 방법은 노트 37
- **변환은 됐는데 열자마자 앱이 죽음** — 삼각형 4,190만 개를 WPF 3D 가 못 그림 (COMException UCEERR_MISSINGENDCOMMAND) → 100만 개 넘으면 줄여서 올림 (노트 36)
- **WinForms 를 켜자 이름 충돌** — `Application`, `MessageBox`, `Brush` … 가 두 곳에 → csproj 에서 `<Using Remove="System.Windows.Forms" />`, 쓰는 파일만 `using WinForms = System.Windows.Forms;`

## 해 보기

1. 3D 뷰어에 eDrawings 로 저장한 `.eprt` 를 끌어다 놓고 로그(3D)에서 걸린 시간을 보세요
2. `SaveStl` 의 `ReleaseControl()` 을 지우면? (파일이 0 바이트 → 시간 초과)
3. `Save` 경로 확장자를 `.eprt` 로 바꾸면 STL → eDrawings 변환기가 됩니다

## 자가 점검

1. Interop dll 을 참조하지 않고 이벤트를 받으려면 무엇을 직접 써야 하나?
2. UI 스레드에서 바로 eDrawings 컨트롤을 쓰지 않은 이유는?
3. 변환 끝을 이벤트가 아니라 파일 크기로 보는 이유는?

### 정답

1. 이벤트 인터페이스 선언(GUID, InterfaceIsIDispatch, 메서드별 DispId) + 그것을 구현한 ComVisible 클래스 + ConnectionPointCookie.
2. WPF 창에는 ActiveX 그릇이 없고(WinForms 필요), 큰 어셈블리는 오래 걸려 화면이 멈춘다. 전용 STA 스레드면 둘 다 해결.
3. eDrawings 가 저장 끝 이벤트를 늦게(컨트롤을 없앨 때) 보내서 믿을 수 없다. 크기가 0.4초 동안 그대로면 다 쓴 것으로 본다.
