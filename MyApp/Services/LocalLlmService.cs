using CommunityToolkit.Mvvm.ComponentModel;
using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;
using MyApp.Core;
using MyApp.Models;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Windows.Threading;

namespace MyApp.Services
{
    // PC 안에서 직접 돌리는 언어 모델 (LLamaSharp = llama.cpp 의 C# 포장).
    // 인터넷 API 가 아니라 내 CPU 가 계산하므로 공부 기록이 밖으로 나가지 않는다.
    //
    //  1) DownloadAsync : HuggingFace 에서 GGUF 파일 받기 (이어받기 지원)
    //  2) LoadAsync     : 파일 → 메모리 (LLamaWeights). 처음 한 번만, 수 초 ~ 수십 초
    //  3) GenerateAsync : 프롬프트 → 글자 조각(토큰)을 하나씩 받아 화면에 이어 붙임
    //
    // 상태(State, Progress, StatusText)는 화면이 바인딩해서 보여준다. 값은 UI 스레드에서만 바꾼다.
    public partial class LocalLlmService : ObservableObject
    {
        // 받을 수 있는 모델. 첫 번째가 기본
        public static readonly AiModelPreset[] Presets =
        {
            new AiModelPreset
            {
                Name = "Qwen2.5 7B",
                FileName = "Qwen2.5-7B-Instruct-Q4_K_M.gguf",
                Url = "https://huggingface.co/bartowski/Qwen2.5-7B-Instruct-GGUF/resolve/main/Qwen2.5-7B-Instruct-Q4_K_M.gguf",
                Bytes = 4_683_074_240,
                Note = "품질 좋음 · CPU 에서 느림",
            },
            new AiModelPreset
            {
                Name = "Qwen2.5 3B",
                FileName = "Qwen2.5-3B-Instruct-Q4_K_M.gguf",
                Url = "https://huggingface.co/bartowski/Qwen2.5-3B-Instruct-GGUF/resolve/main/Qwen2.5-3B-Instruct-Q4_K_M.gguf",
                Bytes = 1_929_903_264,
                Note = "가벼움 · 빠름",
            },
        };

        // 큰 파일을 받으므로 시간 제한 없음 (취소는 CancellationToken 으로)
        private static readonly HttpClient Http = CreateHttp();

        private readonly SettingsStore _settings;
        private readonly string _folder;
        private readonly Dispatcher _ui;

        // 한 번에 하나의 답만 만든다 (CPU 를 나눠 쓰면 둘 다 느려짐)
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        private LLamaWeights? _weights;
        private ModelParams? _params;
        private string? _loadedPath;
        private CancellationTokenSource? _downloadCts;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsMissing), nameof(IsDownloading), nameof(HasModelFile), nameof(IsLoading), nameof(IsReady))]
        private AiModelState _state;

        // 받기 / 불러오기 진행률 (0 ~ 1)
        [ObservableProperty]
        private double _progress;

        [ObservableProperty]
        private string _statusText = string.Empty;

        [ObservableProperty]
        private bool _isGenerating;

        public bool IsMissing => State is AiModelState.Missing or AiModelState.Error && !File.Exists(ModelPath);
        public bool IsDownloading => State == AiModelState.Downloading;
        public bool HasModelFile => State is AiModelState.OnDisk or AiModelState.Loading or AiModelState.Ready;
        public bool IsLoading => State == AiModelState.Loading;
        public bool IsReady => State == AiModelState.Ready;

        public IReadOnlyList<AiModelPreset> PresetList => Presets;

        // 실제로 쓸 모델 파일: 설정값 → 없으면 기본 모델 위치
        public string ModelPath
        {
            get
            {
                string configured = _settings.Current.Ai.ModelFile;
                return configured.Length > 0 ? configured : Path.Combine(_folder, Presets[0].FileName);
            }
        }

        public string ModelName => Path.GetFileNameWithoutExtension(ModelPath);
        public string ModelFolder => _folder;

        public LocalLlmService(SettingsStore settings, string modelFolder, Dispatcher ui)
        {
            _settings = settings;
            _folder = modelFolder;
            _ui = ui;

            // llama.cpp 는 불러올 때 로그를 아주 많이 쓴다 → 오류만 앱 Trace 로그로.
            // ※ 네이티브 라이브러리(llama.dll)를 처음 쓰기 전에 설정해야 한다
            NativeLibraryConfig.All.WithLogCallback((level, message) =>
            {
                if (level == LLamaLogLevel.Error)
                    AppHost.Instance.Log.Write("AI", "llama.cpp: " + message.Trim());
            });
        }

        // 시작할 때 / 모델을 바꾼 뒤: 파일이 있는지 보고 상태 정리 (UI 스레드)
        public void RefreshState()
        {
            if (State is AiModelState.Downloading or AiModelState.Loading)
                return;

            if (_weights != null && _loadedPath == ModelPath)
                SetState(AiModelState.Ready, $"{ModelName} · 준비됨");
            else if (File.Exists(ModelPath))
                SetState(AiModelState.OnDisk, $"{ModelName} · 처음 쓸 때 메모리에 올립니다");
            else
                SetState(AiModelState.Missing, "모델 파일이 없습니다");
        }

        private void SetState(AiModelState state, string text)
        {
            State = state;
            StatusText = text;
            OnPropertyChanged(nameof(ModelName));
        }

        // ── 1) 받기 ────────────────────────────────────────────────

        public async Task DownloadAsync(AiModelPreset preset)
        {
            if (IsDownloading)
                return;

            _downloadCts = new CancellationTokenSource();
            CancellationToken token = _downloadCts.Token;
            Directory.CreateDirectory(_folder);
            string target = Path.Combine(_folder, preset.FileName);
            string part = target + ".part";

            SetState(AiModelState.Downloading, $"{preset.Name} 받기 준비 중…");
            Progress = 0;

            // Progress<T> 는 "만든 스레드(UI)" 로 값을 보내 준다 → 작업 스레드에서 Report 해도 화면 갱신이 안전
            var progress = new Progress<(long Done, long Total, double MBps)>(p =>
            {
                Progress = p.Total > 0 ? (double)p.Done / p.Total : 0;
                StatusText = $"{preset.Name} 받는 중  {p.Done / 1e9:0.00} / {p.Total / 1e9:0.00} GB  ·  {p.MBps:0.0} MB/s";
            });

            try
            {
                await Task.Run(() => DownloadFile(preset, part, progress, token), token);
                File.Move(part, target, overwrite: true);

                _settings.Current.Ai.ModelFile = target;
                _settings.Save();
                Unload();
                AppHost.Instance.Log.Write("AI", $"모델 받기 완료: {target}");
                SetState(AiModelState.OnDisk, $"{ModelName} · 받기 완료");
                AppHost.Instance.Toast.Enqueue($"{preset.Name} 모델을 받았습니다");
            }
            catch (OperationCanceledException)
            {
                // .part 파일은 남겨 둔다 → 다음에 [받기] 하면 이어서 받음
                SetState(AiModelState.Missing, "받기를 멈췄습니다 (다시 누르면 이어서 받습니다)");
            }
            catch (Exception ex)
            {
                AppHost.Instance.Log.Error("AI", "모델 받기 실패", ex);
                SetState(AiModelState.Error, "받기 실패: " + ex.Message);
            }
            finally
            {
                _downloadCts = null;
            }
        }

        public void CancelDownload() => _downloadCts?.Cancel();

        // 작업 스레드(스레드 풀)에서 실행. 이미 받은 .part 가 있으면 Range 헤더로 그 뒤부터 이어받기
        private static async Task DownloadFile(AiModelPreset preset, string part, IProgress<(long, long, double)> progress, CancellationToken token)
        {
            long have = File.Exists(part) ? new FileInfo(part).Length : 0;

            using var request = new HttpRequestMessage(HttpMethod.Get, preset.Url);
            if (have > 0)
                request.Headers.Range = new RangeHeaderValue(have, null);

            // ResponseHeadersRead: 본문(수 GB)을 메모리에 다 받기 전에 바로 돌려받아 조금씩 읽는다
            using HttpResponseMessage response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (have > 0 && response.StatusCode != HttpStatusCode.PartialContent)
                have = 0; // 서버가 이어받기를 안 해 줌 → 처음부터
            response.EnsureSuccessStatusCode();

            long total = have + (response.Content.Headers.ContentLength ?? preset.Bytes - have);

            await using Stream input = await response.Content.ReadAsStreamAsync(token);
            await using var output = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true);

            byte[] buffer = new byte[1 << 20];
            long done = have;
            var watch = Stopwatch.StartNew();
            long lastReport = -1000;
            int read;
            while ((read = await input.ReadAsync(buffer, token)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), token);
                done += read;

                // 화면 갱신은 0.25초에 한 번이면 충분
                if (watch.ElapsedMilliseconds - lastReport >= 250)
                {
                    lastReport = watch.ElapsedMilliseconds;
                    double mbps = (done - have) / 1e6 / Math.Max(0.001, watch.Elapsed.TotalSeconds);
                    progress.Report((done, total, mbps));
                }
            }
        }

        private static HttpClient CreateHttp()
        {
            var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MyApp-StudyAssistant/1.0");
            return http;
        }

        // 다른 GGUF 파일로 바꾸기 (설정 저장 + 지금 메모리의 모델 내리기)
        public void UseModelFile(string path)
        {
            if (IsGenerating)
                return;

            _settings.Current.Ai.ModelFile = path;
            _settings.Save();
            Unload();
            RefreshState();
        }

        // ── 2) 메모리에 올리기 ──────────────────────────────────────

        public async Task<bool> EnsureLoadedAsync()
        {
            if (_weights != null && _loadedPath == ModelPath)
                return true;

            string path = ModelPath;
            if (!File.Exists(path))
            {
                RefreshState();
                return false;
            }

            try
            {
                PrepareNativeLibrary();
            }
            catch (Exception ex)
            {
                AppHost.Instance.Log.Error("AI", "llama.dll 불러오기 실패", ex);
                SetState(AiModelState.Error, "llama.cpp 라이브러리를 열지 못했습니다: " + ex.Message);
                return false;
            }

            Unload();
            AiSettings ai = _settings.Current.Ai;
            SetState(AiModelState.Loading, $"{ModelName} 메모리에 올리는 중…");
            Progress = 0;

            // ModelParams = 모델(가중치) 설정 + 문맥(Context) 설정을 함께 담는다
            var parameters = new ModelParams(path)
            {
                ContextSize = (uint)Math.Max(1024, ai.ContextSize),
                GpuLayerCount = 0,                                  // CPU 전용 (Backend.Cpu 패키지)
                Threads = ai.Threads > 0 ? ai.Threads : null,       // null = 자동
            };

            try
            {
                var progress = new Progress<float>(v => Progress = v);
                var watch = Stopwatch.StartNew();
                _weights = await Task.Run(() => LLamaWeights.LoadFromFileAsync(parameters, CancellationToken.None, progress));
                _params = parameters;
                _loadedPath = path;
                AppHost.Instance.Log.Write("AI", $"모델 올림: {ModelName} ({watch.Elapsed.TotalSeconds:0.0}초)");
                SetState(AiModelState.Ready, $"{ModelName} · 준비됨");
                return true;
            }
            catch (Exception ex)
            {
                AppHost.Instance.Log.Error("AI", "모델 올리기 실패", ex);
                SetState(AiModelState.Error, "모델을 열지 못했습니다: " + ex.Message);
                return false;
            }
        }

        // ── llama.dll 직접 연결 ──
        // LLamaSharp 는 net8 에서 netstandard2.0 판이 쓰이는데, 이 판은 출력 폴더의
        // runtimes\win-x64\native\<avx2 …>\llama.dll 을 스스로 찾지 못한다 ("native library cannot be correctly loaded").
        // → CPU 가 지원하는 명령어(AVX512 / AVX2 / AVX)에 맞는 폴더를 골라 직접 올리고,
        //   LLamaSharp 의 [DllImport("llama")] 가 그 핸들을 쓰도록 DllImportResolver 를 건다. (앱에서 딱 한 번)
        private static bool _nativeReady;

        private static void PrepareNativeLibrary()
        {
            if (_nativeReady)
                return;

            string cpu = Avx512F.IsSupported && Avx512BW.IsSupported ? "avx512"
                : Avx2.IsSupported ? "avx2"
                : Avx.IsSupported ? "avx"
                : "noavx";
            string folder = Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", cpu);

            // 의존 순서대로 (llama → ggml → ggml-cpu → ggml-base 를 쓰므로 거꾸로 먼저 올림)
            var handles = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in new[] { "ggml-base", "ggml-cpu", "ggml", "llama" })
                handles[name] = NativeLibrary.Load(Path.Combine(folder, name + ".dll"));

            NativeLibrary.SetDllImportResolver(typeof(LLamaWeights).Assembly, (name, assembly, searchPath) =>
            {
                string key = Path.GetFileNameWithoutExtension(name);
                if (key.StartsWith("lib", StringComparison.Ordinal))
                    key = key.Substring(3);
                return handles.TryGetValue(key, out IntPtr handle) ? handle : IntPtr.Zero; // Zero = 원래 방법으로 찾기
            });

            _nativeReady = true;
            AppHost.Instance.Log.Write("AI", $"llama.cpp 라이브러리: {cpu}");
        }

        public void Unload()
        {
            _weights?.Dispose();
            _weights = null;
            _params = null;
            _loadedPath = null;
        }

        // ── 3) 글 만들기 ────────────────────────────────────────────

        // system: 역할/규칙, user: 이번 요청. onPiece 는 UI 스레드에서 조각마다 불린다.
        // prefill: 답의 첫머리를 미리 써 두기 (예: "제목:"). 모델은 그 뒤를 이어 쓰므로 정해 둔 형식을 훨씬 잘 지킨다.
        //          돌려주는 글과 onPiece 에는 prefill 도 포함된다
        // 반환값: 만든 글 전체. 취소하면 OperationCanceledException
        public async Task<string> GenerateAsync(string system, string user, int maxTokens, float temperature,
            Action<string> onPiece, CancellationToken token, string prefill = "")
        {
            if (!await EnsureLoadedAsync())
                throw new InvalidOperationException("모델이 준비되지 않았습니다.");

            await _gate.WaitAsync(token);
            IsGenerating = true;
            try
            {
                LLamaWeights weights = _weights!;
                string prompt = BuildPrompt(weights, system, user) + prefill;

                // 문맥 크기를 넘으면 답이 잘리거나 오류 → 답 길이를 남은 만큼으로 줄인다
                int promptTokens = weights.Tokenize(prompt, false, true, Encoding.UTF8).Length;
                int room = (int)_params!.ContextSize!.Value - promptTokens - 8;
                if (room < 64)
                    throw new InvalidOperationException($"질문과 기록이 너무 깁니다 ({promptTokens} 토큰). 설정의 ContextSize 를 늘리거나 기록 글자 수를 줄이세요.");

                // StatelessExecutor: 부를 때마다 새 문맥으로 시작 (대화 기억 없음 → 요청끼리 섞이지 않음)
                var executor = new StatelessExecutor(weights, _params) { ApplyTemplate = false };
                var inference = new InferenceParams
                {
                    MaxTokens = Math.Min(maxTokens, room),
                    AntiPrompts = new[] { "<|im_end|>", "<|endoftext|>" },
                    // RepeatPenalty: 방금 쓴 토큰을 또 쓰면 점수를 조금 깎는다 → 같은 문장을 되풀이하는 고리에 덜 빠짐
                    SamplingPipeline = new DefaultSamplingPipeline { Temperature = temperature, RepeatPenalty = 1.05f },
                };

                var all = new StringBuilder(prefill);
                if (prefill.Length > 0)
                    _ = _ui.BeginInvoke(() => onPiece(prefill));

                // InferAsync 는 IAsyncEnumerable<string>: 토큰이 하나 나올 때마다 한 조각씩 돌려준다.
                // 계산이 무거우므로 통째로 스레드 풀에서 돌리고, 조각만 UI 로 보낸다
                await Task.Run(async () =>
                {
                    await foreach (string piece in executor.InferAsync(prompt, inference, token))
                    {
                        all.Append(piece);
                        _ = _ui.BeginInvoke(() => onPiece(piece));
                    }
                }, token);

                return all.ToString();
            }
            finally
            {
                IsGenerating = false;
                _gate.Release();
            }
        }

        // 채팅 틀(Chat Template): 모델마다 "누가 말하는지" 표시하는 특수 글자가 다르다.
        //   Qwen 예) <|im_start|>system\n…<|im_end|>\n<|im_start|>user\n…<|im_end|>\n<|im_start|>assistant\n
        // GGUF 파일 안에 그 모델의 틀이 들어 있어서 LLamaTemplate 이 알아서 만들어 준다
        private static string BuildPrompt(LLamaWeights weights, string system, string user)
        {
            var template = new LLamaTemplate(weights) { AddAssistant = true };
            template.Add("system", system);
            template.Add("user", user);
            return Encoding.UTF8.GetString(template.Apply());
        }
    }
}
