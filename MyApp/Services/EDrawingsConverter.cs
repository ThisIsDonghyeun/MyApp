using Microsoft.Win32;
using System.IO;
using System.Runtime.InteropServices;
using WinForms = System.Windows.Forms;

namespace MyApp.Services
{
    // eDrawings 파일(.easm 어셈블리 / .eprt 부품) → STL 변환 (3D 뷰어 업로드).
    //
    // EASM 은 SOLIDWORKS eDrawings 의 비공개 이진 형식이라 직접 읽을 방법이 없다.
    // 대신 PC 에 설치된 **eDrawings 의 ActiveX 컨트롤**(EModelView.dll)을 숨긴 창에 올려
    //   OpenDoc(파일) → [다 읽었음 이벤트] → Save("이름.stl") 로 eDrawings 가 직접 STL 로 저장하게 한다.
    //
    //  - 컴파일할 때 eDrawings 참조(Interop dll)를 쓰지 않는다: eDrawings 가 없는 PC 에서도 빌드되게.
    //    컨트롤은 CLSID 로 만들고(AxHost), 메서드는 dynamic 으로 부르고, 이벤트 인터페이스만 아래에 직접 선언한다.
    //  - ActiveX 는 STA 스레드 + 메시지 루프가 있어야 동작한다 → 전용 STA 스레드 하나에서 WinForms 메시지 루프를 돌린다
    //    (UI 스레드와 떨어져 있어서 eDrawings 가 오래 걸려도 화면이 멈추지 않음)
    //  - 시험해 보니 Save() 는 빈 파일만 만들고 돌아오고, 내용은 컨트롤이 없어질 때 써진다 (저장 끝 이벤트도 그때)
    //    → 저장하고 바로 컨트롤을 버린 뒤, 파일 크기가 더 이상 안 바뀌면 끝. 그래서 컨트롤은 변환마다 새로 만든다
    public static class EDrawingsConverter
    {
        // EModelView.EModelNonVersionSpecificViewControl (eDrawings 버전과 상관없이 같은 CLSID)
        private const string ControlClsid = "22945a69-1191-4dcf-9e6f-409bde94d101";

        // eDrawings 가 3D 로 여는 형식 (.edrw 는 2D 도면이라 제외)
        public static readonly string[] Extensions = { ".easm", ".eprt" };

        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);   // 한 번에 하나씩

        // 진행 기록 (앱은 TraceLog 로 연결. 어디서 멈췄는지 알 수 있게)
        public static Action<string>? Log { get; set; }

        // 전용 STA 스레드 하나 + 숨긴 창 하나를 계속 쓴다.
        // 변환마다 새 스레드를 만들었더니 두 번째에 프로그램이 죽었다 (eDrawings 가 다른 스레드에서 다시 만들어지는 것을 못 견딤)
        private static Task<Worker>? _worker;

        public static bool CanConvert(string path) =>
            Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

        // eDrawings 컨트롤이 등록되어 있고 dll 이 실제로 있는지
        public static bool IsInstalled
        {
            get
            {
                using RegistryKey? key = Registry.ClassesRoot.OpenSubKey($@"CLSID\{{{ControlClsid}}}\InprocServer32");
                return key?.GetValue(null) is string dll && File.Exists(dll);
            }
        }

        // source(.easm/.eprt) → targetStl. 실패하면 예외 (사용자에게 보여 줄 문장)
        public static async Task ConvertToStlAsync(string source, string targetStl, TimeSpan? timeout = null)
        {
            if (!IsInstalled)
                throw new InvalidOperationException("eDrawings 가 설치되어 있어야 변환할 수 있어요 (무료 eDrawings Viewer)");

            await Gate.WaitAsync();
            try
            {
                Worker worker = await (_worker ??= Worker.StartAsync());
                await worker.ConvertAsync(source, targetStl, timeout ?? TimeSpan.FromMinutes(3));
            }
            finally
            {
                Gate.Release();
            }
        }

        // ── 전용 STA 스레드: 숨긴 창 + 메시지 루프. eDrawings 컨트롤은 변환마다 새로 만들고 버린다 ──
        private sealed class Worker
        {
            private WinForms.Form _form = null!;

            // 지금 하고 있는 변환 (이 스레드에서만 만짐)
            private TaskCompletionSource? _job;
            private ControlHost? _host;
            private WinForms.AxHost.ConnectionPointCookie? _cookie;
            private dynamic? _ocx;
            private string _target = string.Empty;
            private readonly WinForms.Timer _poll = new WinForms.Timer { Interval = 200 };
            private long _lastSize;
            private int _stableTicks;

            public static Task<Worker> StartAsync()
            {
                var ready = new TaskCompletionSource<Worker>(TaskCreationOptions.RunContinuationsAsynchronously);
                var thread = new Thread(() => new Worker().Run(ready)) { IsBackground = true, Name = "eDrawings" };
                thread.SetApartmentState(ApartmentState.STA);   // ActiveX 는 STA 에서만
                thread.Start();
                return ready.Task;
            }

            private void Run(TaskCompletionSource<Worker> ready)
            {
                try
                {
                    // 화면 밖에 둔 보이지 않는 창. ActiveX 는 창(핸들)에 올라가야 파일을 연다
                    _form = new WinForms.Form
                    {
                        Width = 800,
                        Height = 600,
                        ShowInTaskbar = false,
                        StartPosition = WinForms.FormStartPosition.Manual,
                        Left = -20000,
                        Top = -20000,
                    };
                    _form.Show();
                    _poll.Tick += OnPoll;
                    ready.SetResult(this);
                }
                catch (Exception ex)
                {
                    ready.SetException(ex);
                    return;
                }

                WinForms.Application.Run();   // 메시지 루프 (앱이 끝날 때까지. 배경 스레드라 앱 종료를 막지 않음)
            }

            // UI 쪽에서 부름 → 이 스레드로 넘겨서 시작, 끝나면 Task 완료
            public async Task ConvertAsync(string source, string target, TimeSpan timeout)
            {
                var job = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _form.BeginInvoke(() => Start(job, source, target));

                if (await Task.WhenAny(job.Task, Task.Delay(timeout)) != job.Task)
                    _form.BeginInvoke(() => Finish(job, new TimeoutException($"eDrawings 변환이 {timeout.TotalSeconds:0}초 안에 끝나지 않았어요 (eDrawings 로 열리는 파일인지 확인)")));
                await job.Task;
            }

            private void Start(TaskCompletionSource job, string source, string target)
            {
                _job = job;
                _target = target;
                _lastSize = -1;
                _stableTicks = 0;
                try
                {
                    if (File.Exists(target))
                        File.Delete(target);

                    _host = new ControlHost { Dock = WinForms.DockStyle.Fill };
                    _form.Controls.Add(_host);
                    _ocx = _host.GetOcx() ?? throw new InvalidOperationException("eDrawings 컨트롤을 만들지 못했어요");
                    var events = new EDrawingsEvents
                    {
                        Loaded = _ => _form.BeginInvoke(() => SaveStl(job)),
                        Failed = message => _form.BeginInvoke(() => Finish(job, new InvalidOperationException("eDrawings: " + message))),
                    };
                    _cookie = new WinForms.AxHost.ConnectionPointCookie(_ocx, events, typeof(IEDrawingsEvents));

                    Log?.Invoke($"eDrawings 열기: {source}");
                    // OpenDoc(파일, 임시 파일?, 닫을 때 저장 물어보기?, 읽기 전용, 명령 문자열). 다 읽으면 OnFinishedLoadingDocument
                    _ocx.OpenDoc(source, false, false, true, string.Empty);
                }
                catch (Exception ex)
                {
                    Finish(job, new InvalidOperationException("eDrawings 가 파일을 열지 못했어요: " + ex.Message));
                }
            }

            // 다 읽었으면 STL 로 저장 (확장자로 형식이 정해진다. SaveAs=false → 저장 창 없이)
            // 시험해 보니 Save() 는 빈 파일만 만들고 돌아오고, 내용은 컨트롤을 없앨 때 써진다 → 저장 후 바로 컨트롤을 버린다
            private void SaveStl(TaskCompletionSource job)
            {
                if (_job != job || _ocx == null)
                    return;
                try
                {
                    Log?.Invoke("eDrawings 읽기 끝 → STL 저장");
                    _ocx!.Save(_target, false, string.Empty);
                    ReleaseControl();
                    _poll.Start();
                }
                catch (Exception ex)
                {
                    Finish(job, new InvalidOperationException("STL 로 저장하지 못했어요: " + ex.Message));
                }
            }

            // 파일 크기가 0.4초 동안 그대로면 끝
            private void OnPoll(object? sender, EventArgs e)
            {
                long size = File.Exists(_target) ? new FileInfo(_target).Length : -1;
                _stableTicks = size > 84 && size == _lastSize ? _stableTicks + 1 : 0;   // 84 = 이진 STL 머리(80) + 삼각형 수(4)
                _lastSize = size;
                if (_stableTicks >= 2 && _job != null)
                    Finish(_job, null);
            }

            private void Finish(TaskCompletionSource job, Exception? error)
            {
                if (_job != job)
                    return;   // 이미 끝난 일 (시간 초과와 완료가 겹칠 때)
                _poll.Stop();
                _job = null;
                ReleaseControl();
                Log?.Invoke(error == null ? "eDrawings STL 저장 끝" : "eDrawings 실패: " + error.Message);
                if (error == null)
                    job.TrySetResult();
                else
                    job.TrySetException(error);
            }

            private void ReleaseControl()
            {
                try { _cookie?.Disconnect(); } catch { /* 무시 */ }
                _cookie = null;
                _ocx = null;
                if (_host != null)
                {
                    _form.Controls.Remove(_host);
                    _host.Dispose();
                    _host = null;
                }
            }
        }

        // CLSID 로 ActiveX 컨트롤을 만드는 WinForms 그릇
        private sealed class ControlHost : WinForms.AxHost
        {
            public ControlHost() : base(ControlClsid) { }
        }
    }

    // eDrawings 컨트롤의 이벤트 (_IEModelViewControlEvents). Interop dll 에서 GUID 와 DispId 를 읽어 필요한 것만 선언.
    // COM 은 이벤트를 "이 번호(DispId)의 메서드를 불러 줘" 로 보낸다 → 번호가 맞아야 불린다
    [ComImport, Guid("1b7519e6-1898-491e-9a5d-6dc7af1dc159"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IEDrawingsEvents
    {
        [DispId(3)] void OnFinishedLoadingDocument(string fileName);
        [DispId(5)] void OnFailedLoadingDocument(string fileName, int errorCode, string errorString);
        [DispId(6)] void OnFailedSavingDocument(string fileName, int errorCode, string errorString);
    }

    // 이벤트를 받는 쪽 (COM 이 부를 수 있게 ComVisible)
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public class EDrawingsEvents : IEDrawingsEvents
    {
        public Action<string>? Loaded { get; set; }
        public Action<string>? Failed { get; set; }

        public void OnFinishedLoadingDocument(string fileName) => Loaded?.Invoke(fileName);
        public void OnFailedLoadingDocument(string fileName, int errorCode, string errorString) => Failed?.Invoke($"{errorString} ({errorCode})");
        public void OnFailedSavingDocument(string fileName, int errorCode, string errorString) => Failed?.Invoke($"저장 실패: {errorString} ({errorCode})");
    }
}
