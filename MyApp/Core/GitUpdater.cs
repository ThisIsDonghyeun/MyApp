using CommunityToolkit.Mvvm.ComponentModel;
using MyApp.Models;
using MyApp.Services;
using System.Windows.Threading;

namespace MyApp.Core
{
    // 형상 관리(Git) 모듈의 중심. 날씨 / 주식과 같은 PeriodicUpdater 백그라운드 스레드.
    //   - 몇 분마다(설정) 저장소 상태를 읽어 State 에 넣는다 → 상단 바 Git 칩이 바인딩
    //   - 커밋 / 올리기 같은 작업은 RunAsync 로 (바쁨 표시, 로그, 실패 안내, 끝나면 상태 새로고침을 한곳에서)
    public class GitUpdater : PeriodicUpdater
    {
        public GitService Service { get; }
        public SettingsStore Settings { get; }

        // 화면이 바인딩하는 Git 상태 (UI 스레드에서만 바뀜)
        public GitState State { get; } = new GitState();

        // 상태를 새로 읽을 때마다 (Git 화면이 목록을 다시 그림)
        public event Action<GitStatusModel>? StatusLoaded;

        protected override int IntervalMinutes => Math.Max(1, Settings.Current.Git.RefreshMinutes);

        public GitUpdater(GitService service, SettingsStore settings, Dispatcher uiDispatcher)
            : base("MyApp.GitThread", uiDispatcher)
        {
            Service = service;
            Settings = settings;
            ApplyRepoPath();
        }

        // 설정의 저장소 폴더를 적용 (비어 있으면 자동으로 찾음)
        public void ApplyRepoPath()
        {
            string path = Settings.Current.Git.RepoPath;
            Service.RepoPath = string.IsNullOrWhiteSpace(path) ? GitService.FindDefaultRepoPath() : path;
        }

        protected override bool Update()
        {
            try
            {
                bool installed = Service.IsInstalled();
                bool isRepo = installed && Service.IsRepo();
                GitStatusModel? status = isRepo ? Service.GetStatus() : null;
                string remote = isRepo ? Service.GetRemoteUrl() : string.Empty;
                string path = Service.RepoPath;

                Ui.BeginInvoke(() =>
                {
                    State.Apply(installed, isRepo, path, status, remote);
                    if (status != null)
                        StatusLoaded?.Invoke(status);
                });
                return true;
            }
            catch (Exception ex)
            {
                AppHost.Instance.Log.Error("Git", "상태 확인 실패", ex);
                return false;
            }
        }

        // Git 작업 하나 실행 (다른 스레드에서). 실패하면 토스트 + 출력 창에 이유
        //   예) GitResult r = await Host.Git.RunAsync("커밋", git => git.Commit(message));
        public async Task<GitResult> RunAsync(string title, Func<GitService, GitResult> work)
        {
            State.IsBusy = true;
            State.BusyText = title + " 중...";
            GitResult result;
            try
            {
                result = await Task.Run(() => work(Service));
            }
            catch (Exception ex)
            {
                result = GitResult.Fail(title, ex.Message);
            }
            finally
            {
                State.IsBusy = false;
            }

            // 실패하면 git 원문 대신 "어떻게 하면 되는지" 를 먼저 (원문은 출력 창에 같이)
            string? hint = GitService.Explain(result);
            State.LastOutput = $"> {result.Command}\n{result.Text}".Trim() + (hint != null ? $"\n\n→ {hint}" : string.Empty);
            if (result.Ok)
            {
                AppHost.Instance.Log.Write("Git", $"{title}: {result.Command}");
            }
            else
            {
                AppHost.Instance.Log.Write("Git", $"{title} 실패 ({result.ExitCode}): {result.Command} → {result.Text}");
                AppHost.Instance.Toast.Enqueue($"{title} 실패: {hint ?? FirstLine(result.Text)}");
            }

            RefreshNow();
            return result;
        }

        private static string FirstLine(string text)
        {
            string line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "알 수 없는 오류";
            return line.Length > 80 ? line.Substring(0, 80) + "…" : line;
        }
    }

    // 상단 바 / Git 화면이 같이 보는 상태
    public partial class GitState : ObservableObject
    {
        [ObservableProperty]
        private bool _isInstalled = true;

        [ObservableProperty]
        private bool _isRepo;

        [ObservableProperty]
        private string _repoPath = string.Empty;

        [ObservableProperty]
        private string _branch = string.Empty;

        [ObservableProperty]
        private string? _upstream;

        [ObservableProperty]
        private int _ahead;

        [ObservableProperty]
        private int _behind;

        [ObservableProperty]
        private int _changedCount;

        [ObservableProperty]
        private bool _isInitial;

        [ObservableProperty]
        private string _remoteUrl = string.Empty;

        // 상단 칩 아래 팝업에 보여줄 바뀐 파일 (앞쪽 몇 개)
        [ObservableProperty]
        private List<GitFileChange> _files = new List<GitFileChange>();

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private string _busyText = string.Empty;

        // 마지막 git 명령과 출력 (오류 이유 확인용)
        [ObservableProperty]
        private string _lastOutput = string.Empty;

        [ObservableProperty]
        private bool _isLoaded;

        public bool HasRemote => RemoteUrl.Length > 0;
        public bool HasUpstream => !string.IsNullOrEmpty(Upstream);
        public bool IsDirty => ChangedCount > 0;

        // Git 은 있는데 아직 저장소가 아닌 폴더 → 처음 연결 안내
        public bool ShowSetup => IsLoaded && IsInstalled && !IsRepo;
        public string? WebUrl => GitService.ToWebUrl(RemoteUrl);
        public string RepoName => RepoPath.Length == 0 ? "-" : System.IO.Path.GetFileName(RepoPath.TrimEnd('\\', '/'));

        // 상단 칩 글자
        public string ChipText => !IsInstalled ? "Git 없음" : !IsRepo ? "Git 연결" : Branch;

        public string SyncText => IsRepo && HasUpstream ? $"↑{Ahead} ↓{Behind}" : IsRepo && HasRemote ? "Push 전" : string.Empty;

        public string SummaryText => !IsInstalled ? "Git 이 설치되어 있지 않습니다"
            : !IsRepo ? "아직 형상 관리하지 않는 폴더입니다"
            : ChangedCount == 0 ? "바뀐 파일 없음 · 깨끗함"
            : $"바뀐 파일 {ChangedCount}개";

        public void Apply(bool installed, bool isRepo, string path, GitStatusModel? status, string remote)
        {
            IsInstalled = installed;
            IsRepo = isRepo;
            RepoPath = path;
            Branch = status?.Branch ?? string.Empty;
            Upstream = status?.Upstream;
            Ahead = status?.Ahead ?? 0;
            Behind = status?.Behind ?? 0;
            IsInitial = status?.IsInitial ?? false;
            ChangedCount = status?.Files.Count ?? 0;
            Files = status?.Files.Take(6).ToList() ?? new List<GitFileChange>();
            RemoteUrl = remote;
            IsLoaded = true;

            foreach (string name in new[] { nameof(HasRemote), nameof(HasUpstream), nameof(IsDirty), nameof(ShowSetup), nameof(WebUrl), nameof(RepoName), nameof(ChipText), nameof(SyncText), nameof(SummaryText) })
                OnPropertyChanged(name);
        }
    }
}
