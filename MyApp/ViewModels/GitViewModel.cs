using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MyApp.Core;
using MyApp.Models;
using MyApp.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace MyApp.ViewModels
{
    // 형상 관리 화면 (Git / GitHub). 탭 4개:
    //   변경 사항: 바뀐 파일 체크(스테이지) → 차이 보기 → 커밋 / 커밋 + 올리기
    //   히스토리 : 커밋 목록 → 바뀐 파일 → 차이, GitHub 에서 보기
    //   브랜치   : 바꾸기 / 새로 만들기
    //   연결     : 저장소 폴더, 사용자 이름 · 이메일, GitHub 원격 주소, 버전 태그
    // git 명령은 모두 Host.Git.RunAsync(...) 로 (다른 스레드 + 바쁨 표시 + 실패 안내 + 상태 새로고침)
    public partial class GitViewModel : PageViewModelBase
    {
        public GitState Git => Host.Git.State;

        public List<GitTabItem> Tabs { get; } = new List<GitTabItem>
        {
            new(GitTab.Changes, "Changes"),
            new(GitTab.History, "History"),
            new(GitTab.Branches, "Branches"),
            new(GitTab.Connect, "Remote · 설정"),
        };

        [ObservableProperty]
        private GitTabItem _selectedTab;

        public GitTab Tab => SelectedTab.Tab;

        // ── 변경 사항 ──
        public ObservableCollection<GitFileChange> Changes { get; } = new ObservableCollection<GitFileChange>();

        [ObservableProperty]
        private GitFileChange? _selectedChange;

        public ObservableCollection<DiffLine> Diff { get; } = new ObservableCollection<DiffLine>();

        [ObservableProperty]
        private string _diffTitle = string.Empty;

        [ObservableProperty]
        private string _commitSummary = string.Empty;

        [ObservableProperty]
        private string _commitBody = string.Empty;

        [ObservableProperty]
        private int _stagedCount;

        // ── 히스토리 ──
        public ObservableCollection<GitCommitInfo> Commits { get; } = new ObservableCollection<GitCommitInfo>();

        [ObservableProperty]
        private GitCommitInfo? _selectedCommit;

        public ObservableCollection<GitFileChange> CommitFiles { get; } = new ObservableCollection<GitFileChange>();

        [ObservableProperty]
        private GitFileChange? _selectedCommitFile;

        // ── 브랜치 ──
        public ObservableCollection<GitBranchInfo> LocalBranches { get; } = new ObservableCollection<GitBranchInfo>();
        public ObservableCollection<GitBranchInfo> RemoteBranches { get; } = new ObservableCollection<GitBranchInfo>();

        [ObservableProperty]
        private string _newBranchName = string.Empty;

        // ── 연결 · 설정 ──
        [ObservableProperty]
        private string _repoPathInput = string.Empty;

        [ObservableProperty]
        private string _userName = string.Empty;

        [ObservableProperty]
        private string _userEmail = string.Empty;

        [ObservableProperty]
        private string _remoteInput = string.Empty;

        [ObservableProperty]
        private bool _showOutput;

        public string VersionTag => $"v{Host.Revisions.Current.Version}";

        public GitViewModel()
        {
            Title = "형상 관리";
            _selectedTab = Tabs[0];
        }

        public override void Load()
        {
            Host.Git.StatusLoaded += OnStatusLoaded;
            RepoPathInput = Host.GitApi.RepoPath;
            Host.Git.RefreshNow();
        }

        public override void OnLeave() => Host.Git.StatusLoaded -= OnStatusLoaded;

        partial void OnSelectedTabChanged(GitTabItem value)
        {
            OnPropertyChanged(nameof(Tab));

            // 차이 보기는 탭끼리 같이 쓰므로, 탭을 바꾸면 그 탭의 선택으로 다시
            Diff.Clear();
            DiffTitle = string.Empty;
            if (value.Tab == GitTab.Changes && SelectedChange != null)
                OnSelectedChangeChanged(SelectedChange);

            _ = LoadTabAsync();
        }

        private async Task LoadTabAsync()
        {
            if (!Git.IsRepo)
                return;

            switch (Tab)
            {
                case GitTab.History:
                    List<GitCommitInfo> log = Git.IsInitial ? new List<GitCommitInfo>() : await Task.Run(() => Host.GitApi.GetLog(150));
                    Commits.Clear();
                    foreach (GitCommitInfo c in log)
                        Commits.Add(c);
                    SelectedCommit = Commits.FirstOrDefault();
                    break;

                case GitTab.Branches:
                    List<GitBranchInfo> branches = await Task.Run(Host.GitApi.GetBranches);
                    LocalBranches.Clear();
                    RemoteBranches.Clear();
                    foreach (GitBranchInfo b in branches)
                        (b.IsRemote ? RemoteBranches : LocalBranches).Add(b);
                    break;

                case GitTab.Connect:
                    (string name, string email, string remote) = await Task.Run(() =>
                        (Host.GitApi.GetConfig("user.name"), Host.GitApi.GetConfig("user.email"), Host.GitApi.GetRemoteUrl()));
                    UserName = name;
                    UserEmail = email;
                    RemoteInput = remote;
                    break;
            }
        }

        // 상태를 새로 읽을 때마다 바뀐 파일 목록 다시 (고른 파일은 유지)
        private void OnStatusLoaded(GitStatusModel status)
        {
            string? selected = SelectedChange?.Path;
            Changes.Clear();
            foreach (GitFileChange file in status.Files.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase))
                Changes.Add(file);
            StagedCount = Changes.Count(c => c.IsStaged);
            SelectedChange = Changes.FirstOrDefault(c => c.Path == selected) ?? Changes.FirstOrDefault();
            if (SelectedChange == null)
            {
                Diff.Clear();
                DiffTitle = string.Empty;
            }
        }

        partial void OnSelectedChangeChanged(GitFileChange? value)
        {
            if (value != null)
                _ = ShowDiffAsync(value.Path, () => Host.GitApi.GetDiff(value, !Git.IsInitial));
        }

        partial void OnSelectedCommitChanged(GitCommitInfo? value)
        {
            CommitFiles.Clear();
            if (value == null)
                return;
            _ = Task.Run(() => Host.GitApi.GetCommitFiles(value.Hash)).ContinueWith(t =>
            {
                foreach (GitFileChange f in t.Result)
                    CommitFiles.Add(f);
                SelectedCommitFile = CommitFiles.FirstOrDefault();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        partial void OnSelectedCommitFileChanged(GitFileChange? value)
        {
            if (value != null && SelectedCommit != null)
            {
                string hash = SelectedCommit.Hash;
                _ = ShowDiffAsync($"{SelectedCommit.ShortHash} · {value.Path}", () => Host.GitApi.GetCommitDiff(hash, value.Path));
            }
        }

        private async Task ShowDiffAsync(string title, Func<List<DiffLine>> load)
        {
            DiffTitle = title;
            List<DiffLine> lines = await Task.Run(load);
            if (DiffTitle != title)
                return;     // 그 사이 다른 파일을 골랐음
            Diff.Clear();
            foreach (DiffLine line in lines)
                Diff.Add(line);
        }

        // ── 변경 사항 동작 ─────────────────────────────────────

        // 체크박스: 커밋에 넣기 / 빼기
        [RelayCommand]
        private async Task ToggleStage(GitFileChange file)
        {
            if (!await EnsureLoginAsync())
            {
                Host.Git.RefreshNow();
                return;
            }
            bool hasHead = !Git.IsInitial;
            await Host.Git.RunAsync(file.IsStaged ? "Unstage" : "Stage",
                git => file.IsStaged ? git.Unstage(new[] { file.Path }, hasHead) : git.Stage(new[] { file.Path }));
        }

        [RelayCommand]
        private async Task StageAll()
        {
            if (await EnsureLoginAsync())
                await Host.Git.RunAsync("Stage All", git => git.StageAll());
        }

        [RelayCommand]
        private async Task UnstageAll()
        {
            if (!await EnsureLoginAsync())
                return;
            List<string> staged = Changes.Where(c => c.IsStaged).Select(c => c.Path).ToList();
            if (staged.Count > 0)
            {
                bool hasHead = !Git.IsInitial;
                await Host.Git.RunAsync("Unstage All", git => git.Unstage(staged, hasHead));
            }
        }

        [RelayCommand]
        private async Task Discard(GitFileChange file)
        {
            if (!await EnsureLoginAsync())
                return;
            bool confirmed = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "Discard",
                Message = file.IsUntracked
                    ? $"'{file.Path}' 새 파일을 지울까요?\n되돌릴 수 없습니다."
                    : $"'{file.Path}' 의 바뀐 내용을 버리고 마지막 Commit 으로 되돌릴까요?\n되돌릴 수 없습니다.",
                ConfirmText = "Discard",
                Icon = "UndoVariant",
            });
            if (confirmed)
                await Host.Git.RunAsync("Discard", git => git.Discard(file));
        }

        // Revision History 의 현재 버전으로 메시지 채우기
        [RelayCommand]
        private void FillVersionMessage()
        {
            RevisionModel current = Host.Revisions.Current;
            string changes = string.Join(", ", current.Changes.Take(3));
            CommitSummary = $"{current.VersionText}: {changes}{(current.Changes.Count > 3 ? " 외" : "")}";
            CommitBody = string.Join("\n", current.Changes.Select(c => "- " + c));
        }

        [RelayCommand]
        private Task Commit() => CommitCore(push: false);

        [RelayCommand]
        private Task CommitAndPush() => CommitCore(push: true);

        private async Task CommitCore(bool push)
        {
            string summary = CommitSummary.Trim();
            if (summary.Length == 0)
            {
                Host.Toast.Enqueue("Commit 메시지(요약)를 입력하세요");
                return;
            }
            if (Changes.Count == 0)
            {
                Host.Toast.Enqueue("Commit 할 변경이 없습니다");
                return;
            }
            if (!await EnsureLoginAsync())
                return;

            // 체크한 파일이 없으면 전부 넣을지 물어봄
            if (StagedCount == 0)
            {
                bool all = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel
                {
                    Title = "Commit All",
                    Message = $"체크한 파일이 없습니다.\n바뀐 파일 {Changes.Count}개를 모두 Commit 할까요?",
                    ConfirmText = "Commit All",
                    Icon = "SourceCommit",
                });
                if (!all || !(await Host.Git.RunAsync("Stage All", git => git.StageAll())).Ok)
                    return;
            }

            string message = CommitBody.Trim().Length > 0 ? summary + "\n\n" + CommitBody.Trim() : summary;
            GitResult committed = await Host.Git.RunAsync("Commit", git => git.Commit(message));
            if (!committed.Ok)
                return;

            CommitSummary = string.Empty;
            CommitBody = string.Empty;
            Host.Toast.Enqueue("Commit 했습니다");
            if (push)
                await Push();
        }

        // ── 원격 동기화 ────────────────────────────────────────

        [RelayCommand]
        private async Task Fetch()
        {
            if (await NeedRemote())
                await Host.Git.RunAsync("Fetch", git => git.Fetch());
        }

        [RelayCommand]
        private async Task Pull()
        {
            if (await NeedRemote() && await EnsureLoginAsync())
            {
                GitResult r = await Host.Git.RunAsync("Pull", git => git.Pull());
                if (r.Ok)
                    Host.Toast.Enqueue("Pull 했습니다 (최신 내용을 받았습니다)");
            }
        }

        [RelayCommand]
        private async Task Push()
        {
            if (!await NeedRemote() || !await EnsureLoginAsync())
                return;
            string branch = Git.Branch;
            bool hasUpstream = Git.HasUpstream;
            GitResult r = await Host.Git.RunAsync("Push", git => git.Push(branch, hasUpstream));
            if (r.Ok)
                Host.Toast.Enqueue("GitHub 에 Push 했습니다");
            else if (GitService.Explain(r)?.StartsWith("아직 Commit 이 없") == true)
                SelectedTab = Tabs.First(t => t.Tab == GitTab.Changes);   // Commit 이 없어서 실패 → Commit 하는 곳으로
        }

        // 원격(GitHub)이 없으면 연결 탭으로 안내
        private Task<bool> NeedRemote()
        {
            if (Git.HasRemote)
                return Task.FromResult(true);
            Host.Toast.Enqueue("먼저 GitHub 저장소 주소를 연결하세요");
            SelectedTab = Tabs.First(t => t.Tab == GitTab.Connect);
            return Task.FromResult(false);
        }

        // ── 브랜치 ─────────────────────────────────────────────

        [RelayCommand]
        private async Task SwitchBranch(GitBranchInfo branch)
        {
            if (branch.IsCurrent || !await EnsureLoginAsync())
                return;
            GitResult r = await Host.Git.RunAsync("Switch", git => git.Switch(branch));
            if (r.Ok)
                await LoadTabAsync();
        }

        [RelayCommand]
        private async Task CreateBranch()
        {
            string name = NewBranchName.Trim().Replace(' ', '-');
            if (name.Length == 0 || !await EnsureLoginAsync())
                return;
            GitResult r = await Host.Git.RunAsync("Create Branch", git => git.CreateBranch(name));
            if (r.Ok)
            {
                NewBranchName = string.Empty;
                Host.Toast.Enqueue($"'{name}' Branch 로 Switch 했습니다");
                await LoadTabAsync();
            }
        }

        // ── 연결 · 설정 ────────────────────────────────────────

        [RelayCommand]
        private void BrowseRepo()
        {
            var dialog = new OpenFolderDialog { Title = "형상 관리할 폴더 (솔루션 폴더)" };
            if (dialog.ShowDialog() == true)
                RepoPathInput = dialog.FolderName;
        }

        [RelayCommand]
        private async Task ApplyRepoPath()
        {
            if (!await EnsureLoginAsync())
                return;
            Host.Settings.Current.Git.RepoPath = RepoPathInput.Trim();
            Host.Settings.Save();
            Host.Git.ApplyRepoPath();
            RepoPathInput = Host.GitApi.RepoPath;
            Host.Log.Write("Git", $"저장소 폴더: {Host.GitApi.RepoPath}");
            Host.Git.RefreshNow();
        }

        // 새 저장소 (git init -b main + .gitignore)
        [RelayCommand]
        private async Task InitRepo()
        {
            if (!await EnsureLoginAsync())
                return;
            bool confirmed = await Host.Dialogs.ConfirmAsync(new ConfirmDialogModel
            {
                Title = "저장소 만들기 (Init)",
                Message = $"'{Host.GitApi.RepoPath}' 폴더를 Git 으로 형상 관리할까요?\n(bin / obj / .vs 는 .gitignore 로 제외)",
                ConfirmText = "git init",
                Icon = "SourceRepository",
            });
            if (confirmed && (await Host.Git.RunAsync("Init", git => git.Init())).Ok)
            {
                Host.Toast.Enqueue("저장소를 만들었습니다");
                SelectedTab = Tabs.First(t => t.Tab == GitTab.Connect);
            }
        }

        [RelayCommand]
        private async Task SaveUser()
        {
            if (UserName.Trim().Length == 0 || UserEmail.Trim().Length == 0)
            {
                Host.Toast.Enqueue("이름과 이메일을 모두 입력하세요");
                return;
            }
            if (!await EnsureLoginAsync())
                return;
            string name = UserName.Trim(), email = UserEmail.Trim();
            GitResult r = await Host.Git.RunAsync("사용자 저장", git =>
            {
                GitResult a = git.SetConfig("user.name", name);
                return a.Ok ? git.SetConfig("user.email", email) : a;
            });
            if (r.Ok)
                Host.Toast.Enqueue("Commit 작성자를 저장했습니다 (이 저장소만)");
        }

        [RelayCommand]
        private async Task SaveRemote()
        {
            string url = RemoteInput.Trim();
            if (url.Length == 0 || !await EnsureLoginAsync())
                return;
            if ((await Host.Git.RunAsync("Remote 연결", git => git.SetRemoteUrl(url))).Ok)
                Host.Toast.Enqueue("Remote (GitHub) 를 연결했습니다");
        }

        // Revision History 버전 = Git 태그 (v0.2.0) 만들고 올리기
        [RelayCommand]
        private async Task TagVersion()
        {
            if (!await NeedRemote() || !await EnsureLoginAsync())
                return;
            RevisionModel current = Host.Revisions.Current;
            string message = current.VersionText + "\n\n" + string.Join("\n", current.Changes.Select(c => "- " + c));
            if ((await Host.Git.RunAsync("Tag", git => git.TagVersion(VersionTag, message))).Ok)
                Host.Toast.Enqueue($"{VersionTag} Tag 를 Push 했습니다");
        }

        // ── GitHub 열기 (브라우저) ─────────────────────────────

        [RelayCommand]
        private void OpenGitHub() => OpenUrl(Git.WebUrl);

        [RelayCommand]
        private void OpenNewGitHubRepo() => OpenUrl("https://github.com/new");

        [RelayCommand]
        private void OpenCommitOnGitHub(GitCommitInfo? commit) => OpenUrl(Git.WebUrl == null || commit == null ? null : $"{Git.WebUrl}/commit/{commit.Hash}");

        // 지금 브랜치로 Pull Request 만들기 화면
        [RelayCommand]
        private void OpenPullRequest() => OpenUrl(Git.WebUrl == null ? null : $"{Git.WebUrl}/compare/{Uri.EscapeDataString(Git.Branch)}?expand=1");

        private void OpenUrl(string? url)
        {
            if (url == null)
            {
                Host.Toast.Enqueue("GitHub 주소가 연결되어 있지 않습니다");
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Host.Log.Error("Git", "브라우저 열기 실패", ex);
            }
        }

        [RelayCommand]
        private void Refresh()
        {
            Host.Git.RefreshNow();
            _ = LoadTabAsync();
        }
    }

    public enum GitTab
    {
        Changes,
        History,
        Branches,
        Connect,
    }

    public record GitTabItem(GitTab Tab, string Title);
}
