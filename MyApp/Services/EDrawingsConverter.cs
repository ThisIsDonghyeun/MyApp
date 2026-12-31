using Microsoft.Win32;
using MyApp.Core;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using WinForms = System.Windows.Forms;

namespace MyApp.Services
{
    // eDrawings 파일(.easm 어셈블리 / .eprt 부품) → STL 변환 (3D 뷰어 업로드). 원래 색도 가져온다 (노트 35, 37).
    //
    // EASM 은 SOLIDWORKS eDrawings 의 비공개 이진 형식이라 직접 읽을 방법이 없다.
    // 대신 PC 에 설치된 **eDrawings 의 ActiveX 컨트롤**(EModelView.dll)을 숨긴 창에 올려
    //   OpenDoc(파일) → [다 읽었음 이벤트] → Save("이름.stl") 로 eDrawings 가 직접 STL 로 저장하게 한다.
    //
    //  - 컴파일할 때 eDrawings 참조(Interop dll)를 쓰지 않는다: eDrawings 가 없는 PC 에서도 빌드되게.
    //    컨트롤은 CLSID 로 만들고(AxHost), 메서드는 dynamic 으로 부르고, 이벤트 인터페이스만 아래에 직접 선언한다.
    //  - ActiveX 는 STA 스레드 + 메시지 루프가 있어야 동작한다 → 전용 STA 스레드 하나에서 WinForms 메시지 루프를 돌린다
    //    (UI 스레드와 떨어져 있어서 eDrawings 가 오래 걸려도 화면이 멈추지 않음).
    //    그 스레드에서 async/await 를 쓰면 이어지는 코드도 그 스레드로 돌아온다 (WinForms 가 SynchronizationContext 를 깔아 둠)
    //  - 시험해서 알게 된 eDrawings 의 버릇
    //    · STL 은 Save() 때 빈 파일만 만들고, 내용은 컨트롤이 없어질 때 써진다 → 저장 후 바로 컨트롤을 버린다 (그래서 매번 새로 만듦)
    //    · PNG 는 Save() 후 메시지가 돌면 바로 써지고 "저장 끝" 이벤트가 온다
    //    · 부품을 숨긴 채로 STL 을 저장하면 멈춘다 → STL 저장 전에는 모두 보이게
    //    · STL 에 색은 안 들어간다. 같은 이름 부품이 여러 개면 STL 에 하나만 들어가기도 한다
    public static class EDrawingsConverter
    {
        // EModelView.EModelNonVersionSpecificViewControl (eDrawings 버전과 상관없이 같은 CLSID)
        private const string ControlClsid = "22945a69-1191-4dcf-9e6f-409bde94d101";

        // eDrawings 가 3D 로 여는 형식 (.edrw 는 2D 도면이라 제외)
        public static readonly string[] Extensions = { ".easm", ".eprt" };

        // 색을 못 읽은 부품의 색
        public static readonly Color FallbackColor = Color.FromRgb(0xB0, 0xB8, 0xC0);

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

        // source(.easm/.eprt) → targetStl (색 없음). 실패하면 예외 (사용자에게 보여 줄 문장)
        public static Task ConvertToStlAsync(string source, string targetStl, TimeSpan? timeout = null) =>
            RunAsync(worker => worker.RunAsync(async session =>
            {
                await session.OpenAsync(source);
                await session.SaveStlAndCloseAsync(targetStl);
                return true;
            }, timeout ?? DefaultTimeout));

        public sealed record ColorResult(int Parts, int ColoredParts, int Colors, int Triangles, bool ColorsApplied, string Note);

        // source → targetStl (원래 색을 넣은 이진 STL). 두 번 읽는다 (맨 위 ColoredStl 설명)
        //   1번: 부품마다 그 부품만 보이게 PNG → 색. 그리고 모두 보이게 해서 그냥 STL (모델 범위 재기용)
        //   2번: 부품마다 격자 칸으로 옮겨 놓고 STL → ColoredStl.Build 가 제자리 + 색
        public static Task<ColorResult> ConvertWithColorsAsync(string source, string targetStl, IProgress<string>? progress = null, TimeSpan? timeout = null) =>
            RunAsync(async worker =>
            {
                TimeSpan limit = timeout ?? DefaultTimeout;
                string work = Path.Combine(Path.GetDirectoryName(targetStl)!, Path.GetFileNameWithoutExtension(targetStl) + "_work");
                Directory.CreateDirectory(work);
                string plain = Path.Combine(work, "plain.stl");
                string moved = Path.Combine(work, "moved.stl");
                try
                {
                    // ── 1번: 색 ──
                    progress?.Report("eDrawings 로 여는 중…");
                    var (parts, colors) = await worker.RunAsync(async session =>
                    {
                        await session.OpenAsync(source);
                        List<string> names = session.PartNames();
                        var found = new List<Color?>();
                        session.PrepareCapture();
                        if (names.Count == 0)
                        {
                            // 부품(eprt) 또는 부품 목록이 없는 파일: 전체를 한 장
                            progress?.Report("색 읽는 중…");
                            found.Add(await session.CaptureColorAsync(Path.Combine(work, "all")));
                        }
                        else
                        {
                            foreach (string name in names)
                                session.SetHidden(name, true);
                            for (int i = 0; i < names.Count; i++)
                            {
                                progress?.Report($"부품 색 읽는 중… {i + 1} / {names.Count}");
                                session.SetHidden(names[i], false);
                                found.Add(await session.CaptureColorAsync(Path.Combine(work, $"part{i}")));
                                session.SetHidden(names[i], true);
                            }
                            foreach (string name in names)
                                session.SetHidden(name, false);   // 숨긴 채로 STL 을 저장하면 eDrawings 가 멈춘다
                        }
                        progress?.Report("STL 로 저장 중… (1/2)");
                        await session.SaveStlAndCloseAsync(plain);
                        return (names, found);
                    }, limit);

                    var (min, max) = StlSimplifier.Bounds(plain);
                    var bounds = new Rect3D(min.X, min.Y, min.Z, max.X - min.X, max.Y - min.Y, max.Z - min.Z);
                    int colorCount = colors.Where(c => c.HasValue).Select(c => c!.Value).Distinct().Count();
                    int coloredParts = colors.Count(c => c.HasValue);

                    // 부품이 하나 이하면 옮길 필요 없이 그 색 하나로
                    if (parts.Count <= 1)
                    {
                        var result = ColoredStl.Build(plain, bounds, CellSizeOf(bounds), 2, new List<Color?>(), colors.FirstOrDefault() ?? FallbackColor, targetStl);
                        return new ColorResult(Math.Max(1, parts.Count), coloredParts, colorCount, result.Triangles, coloredParts > 0, "부품 하나 → 한 색");
                    }

                    // ── 2번: 부품마다 칸으로 옮겨서 STL ──
                    double cell = CellSizeOf(bounds);
                    int side = ColoredStl.GridSide(parts.Count);
                    progress?.Report("부품 나눠서 STL 로 저장 중… (2/2)");
                    await worker.RunAsync(async session =>
                    {
                        await session.OpenAsync(source);
                        for (int i = 0; i < parts.Count; i++)
                            session.Move(parts[i], ColoredStl.CellOffset(i + 1, side, cell));
                        await session.SaveStlAndCloseAsync(moved);
                        return true;
                    }, limit);

                    progress?.Report("색 입히는 중…");
                    var built = await Task.Run(() => ColoredStl.Build(moved, bounds, cell, side, colors, FallbackColor, targetStl));
                    Log?.Invoke($"eDrawings 색: 부품 {parts.Count}개, 색 읽음 {coloredParts}개, 삼각형 {built.Triangles:N0} (칸 안 {built.InsideRatio:P0}, 안 옮겨짐 {built.Unmoved:N0} 중 모양으로 맞춤 {built.UnmovedMatched:N0})");

                    // 거의 다 제자리로 돌아와야 맞게 나눈 것. 아니면 (부품 좌표계가 달라서 등) 색 없이 1번 STL 을 쓴다
                    if (built.InsideRatio < 0.95)
                    {
                        File.Copy(plain, targetStl, overwrite: true);
                        return new ColorResult(parts.Count, coloredParts, colorCount, (int)StlSimplifier.BinaryTriangleCount(plain), false,
                            $"부품 위치를 되돌리지 못해서 색 없이 올렸어요 (맞은 비율 {built.InsideRatio:P0})");
                    }
                    int left = built.Unmoved - built.UnmovedMatched;
                    string note = left > 0 ? $"같은 이름 부품 삼각형 {left:N0}개는 기본 색" : string.Empty;
                    return new ColorResult(parts.Count, coloredParts, colorCount, built.Triangles, true, note);
                }
                finally
                {
                    try { Directory.Delete(work, recursive: true); } catch (IOException) { /* 다음에 덮어씀 */ }
                }
            });

        // 칸 크기 = 모델의 가장 긴 변 × 3 (ColoredStl.Build 가 한 변만큼 여유를 두고 칸을 나눈다)
        private static double CellSizeOf(Rect3D bounds) => Math.Max(1e-6, Math.Max(bounds.SizeX, Math.Max(bounds.SizeY, bounds.SizeZ))) * 3;

        private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(10);   // 2GB 어셈블리가 90초 걸렸다

        private static async Task<T> RunAsync<T>(Func<Worker, Task<T>> work)
        {
            if (!IsInstalled)
                throw new InvalidOperationException("eDrawings 가 설치되어 있어야 변환할 수 있어요 (무료 eDrawings Viewer)");

            await Gate.WaitAsync();
            try
            {
                Worker worker = await (_worker ??= Worker.StartAsync());
                return await work(worker);
            }
            finally
            {
                Gate.Release();
            }
        }

        // ── 전용 STA 스레드: 숨긴 창 + 메시지 루프 ──
        private sealed class Worker
        {
            private WinForms.Form _form = null!;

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
                    // 화면 밖에 둔 보이지 않는 창. ActiveX 는 창(핸들)에 올라가야 파일을 연다.
                    // 크기 = PNG 크기 (색 읽기용이라 작게)
                    _form = new WinForms.Form
                    {
                        Width = 480,
                        Height = 360,
                        ShowInTaskbar = false,
                        StartPosition = WinForms.FormStartPosition.Manual,
                        Left = -20000,
                        Top = -20000,
                    };
                    _form.Show();
                    ready.SetResult(this);
                }
                catch (Exception ex)
                {
                    ready.SetException(ex);
                    return;
                }

                WinForms.Application.Run();   // 메시지 루프 (앱이 끝날 때까지. 배경 스레드라 앱 종료를 막지 않음)
            }

            // work 를 eDrawings 스레드에서 실행. 시간이 넘으면 그 세션의 기다림을 끊고 컨트롤을 버린다
            public async Task<T> RunAsync<T>(Func<Session, Task<T>> work, TimeSpan timeout)
            {
                var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
                Session? session = null;
                _form.BeginInvoke(async () =>
                {
                    session = new Session(_form);
                    try
                    {
                        done.TrySetResult(await work(session));
                    }
                    catch (Exception ex)
                    {
                        done.TrySetException(ex);
                    }
                    finally
                    {
                        session.Release();
                    }
                });

                if (await Task.WhenAny(done.Task, Task.Delay(timeout)) != done.Task)
                {
                    _form.BeginInvoke(() => session?.Abort(new TimeoutException(
                        $"eDrawings 변환이 {timeout.TotalMinutes:0.#}분 안에 끝나지 않았어요 (eDrawings 로 열리는 파일인지 확인)")));
                }
                return await done.Task;
            }
        }

        // ── 파일 하나를 연 eDrawings 컨트롤 하나 (eDrawings 스레드에서만 씀) ──
        private sealed class Session
        {
            private readonly WinForms.Form _form;
            private ControlHost? _host;
            private WinForms.AxHost.ConnectionPointCookie? _cookie;
            private dynamic? _ocx;

            // 지금 기다리는 것 (열기 · PNG 저장 · STL 저장). 실패 이벤트나 시간 초과면 이걸 실패로
            private TaskCompletionSource? _waiting;
            private Exception? _aborted;

            public Session(WinForms.Form form) => _form = form;

            private dynamic Ocx => _ocx ?? throw new InvalidOperationException("eDrawings 컨트롤이 없어요");

            private Task Wait()
            {
                if (_aborted != null)
                    throw _aborted;
                _waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                return _waiting.Task;
            }

            public void Abort(Exception error)
            {
                _aborted = error;
                _waiting?.TrySetException(error);
            }

            public async Task OpenAsync(string source)
            {
                Release();
                _host = new ControlHost { Dock = WinForms.DockStyle.Fill };
                _form.Controls.Add(_host);
                _ocx = _host.GetOcx() ?? throw new InvalidOperationException("eDrawings 컨트롤을 만들지 못했어요");
                var events = new EDrawingsEvents
                {
                    Loaded = () => _waiting?.TrySetResult(),
                    Saved = () => _waiting?.TrySetResult(),
                    Failed = message => _waiting?.TrySetException(new InvalidOperationException("eDrawings: " + message)),
                };
                _cookie = new WinForms.AxHost.ConnectionPointCookie(_ocx, events, typeof(IEDrawingsEvents));

                Log?.Invoke($"eDrawings 열기: {source}");
                Task loaded = Wait();
                // OpenDoc(파일, 임시 파일?, 닫을 때 저장 물어보기?, 읽기 전용, 명령 문자열). 다 읽으면 OnFinishedLoadingDocument
                Ocx.OpenDoc(source, false, false, true, string.Empty);
                await loaded;
                Log?.Invoke("eDrawings 읽기 끝");
            }

            // 맨 끝(잎) 부품 이름들. "어셈블리/하위어셈블리/부품" 처럼 경로라서 다른 이름의 앞부분이 아닌 것만
            public List<string> PartNames()
            {
                dynamic ocx = Ocx;
                int configs = ocx.ConfigurationCount;
                string config = configs > 0 ? (string)ocx.ConfigurationName[Math.Max(0, (int)ocx.CurrentConfigurationIndex)] : string.Empty;
                int count = ocx.ComponentCount[config];   // 매개변수 있는 COM 속성은 dynamic 에서 [ ] 로
                var names = new List<string>();
                for (int i = 0; i < count; i++)
                    names.Add((string)ocx.ComponentName[config, i]);
                return names.Where(n => !names.Any(other => other.StartsWith(n + "/", StringComparison.Ordinal))).Distinct().ToList();
            }

            // PNG 로 색 읽기 좋게: 배경을 단색으로 (색은 찍을 때마다 바꿈), 모서리 선 끄기
            public void PrepareCapture()
            {
                dynamic ocx = Ocx;
                ocx.ShowShadedEdges = false;
                ocx.BackgroundColorOverride = true;
                ocx.BackgroundColorGradient = false;
            }

            public void SetHidden(string name, bool hidden) => Ocx.ComponentState[name, 1] = hidden;   // 1 = eMVHidden

            // 배경 두 가지로 한 장씩 찍어서 색 (ColoredStl.EstimateColor: 투명 · 그림자 · 가장자리 빼기)
            public async Task<Color?> CaptureColorAsync(string pngBase)
            {
                string onA = pngBase + "_a.png", onB = pngBase + "_b.png";
                if (!await SavePngAsync(onA, ColoredStl.BackgroundA) || !await SavePngAsync(onB, ColoredStl.BackgroundB))
                    return null;
                return ColoredStl.EstimateColor(onA, onB);
            }

            private async Task<bool> SavePngAsync(string png, Color background)
            {
                if (File.Exists(png))
                    File.Delete(png);
                Ocx.BackgroundColor = background.B << 16 | background.G << 8 | background.R;   // COLORREF = 0x00BBGGRR
                Task saved = Wait();
                Ocx.Save(png, false, string.Empty);
                await saved;
                for (int i = 0; i < 20 && !File.Exists(png); i++)
                    await Task.Delay(50);
                return File.Exists(png);
            }

            // 부품 위치(4×4 행렬, [12][13][14] = 이동)에 offset 더하기
            public void Move(string name, Vector3D offset)
            {
                dynamic ocx = Ocx;
                if (ocx.ComponentTransform[name] is not Array matrix || matrix.Length != 16)
                    return;
                double[] values = new double[16];
                for (int i = 0; i < 16; i++)
                    values[i] = Convert.ToDouble(matrix.GetValue(i));
                values[12] += offset.X;
                values[13] += offset.Y;
                values[14] += offset.Z;
                ocx.ComponentTransform[name] = values;
            }

            // STL 저장 → 컨트롤을 버려야 내용이 써진다 → 다 썼을 때까지 기다림
            public async Task SaveStlAndCloseAsync(string target)
            {
                if (File.Exists(target))
                    File.Delete(target);
                Log?.Invoke("eDrawings STL 저장");
                Ocx.Save(target, false, string.Empty);
                Release();

                long lastSize = -1;
                int stable = 0;
                while (stable < 2)
                {
                    if (_aborted != null)
                        throw _aborted;
                    await Task.Delay(200);
                    long size = IsComplete(target) ? new FileInfo(target).Length : -1;
                    stable = size > 0 && size == lastSize ? stable + 1 : 0;
                    lastSize = size;
                }
                Log?.Invoke("eDrawings STL 저장 끝");
            }

            // 다 썼는지: ① 이진 STL 크기가 "84 + 50 × 삼각형 수" 와 딱 맞고 ② eDrawings 가 파일을 놓았고(혼자 열림)
            //           ③ 그 상태가 0.4초 이어지면 끝.
            // 처음엔 "크기가 0.4초 그대로면 끝" 이었는데, 2GB 어셈블리는 쓰는 도중에 잠깐 멈춰서 너무 일찍 끝내 버렸다
            // (그 뒤 eDrawings 가 파일을 바꿔치기해서 FileNotFoundException)
            private static bool IsComplete(string path)
            {
                try
                {
                    if (StlSimplifier.BinaryTriangleCount(path) <= 0)
                        return false;
                    using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                    return true;
                }
                catch (IOException)
                {
                    return false;   // 아직 쓰는 중 (eDrawings 가 잡고 있음)
                }
            }

            public void Release()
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
        [DispId(4)] void OnFinishedSavingDocument();
        [DispId(5)] void OnFailedLoadingDocument(string fileName, int errorCode, string errorString);
        [DispId(6)] void OnFailedSavingDocument(string fileName, int errorCode, string errorString);
    }

    // 이벤트를 받는 쪽 (COM 이 부를 수 있게 ComVisible)
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public class EDrawingsEvents : IEDrawingsEvents
    {
        public Action? Loaded { get; set; }
        public Action? Saved { get; set; }
        public Action<string>? Failed { get; set; }

        public void OnFinishedLoadingDocument(string fileName) => Loaded?.Invoke();
        public void OnFinishedSavingDocument() => Saved?.Invoke();
        public void OnFailedLoadingDocument(string fileName, int errorCode, string errorString) => Failed?.Invoke($"{errorString} ({errorCode})");
        public void OnFailedSavingDocument(string fileName, int errorCode, string errorString) => Failed?.Invoke($"저장 실패: {errorString} ({errorCode})");
    }
}
