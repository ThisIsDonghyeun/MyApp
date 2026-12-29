using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;

namespace MyApp.ViewModels
{
    // 상단 바 Git 칩을 누르면 열리는 작은 창 (Git 모듈의 빠른 동작).
    //   - 지금 브랜치 / 바뀐 파일 / 앞섬·뒤처짐
    //   - 메시지 한 줄 → [모두 커밋 + 올리기]
    //   - [당겨오기] [올리기] [형상 관리 화면]
    // 자세한 작업(파일 골라 커밋, 차이 보기, 브랜치)은 형상 관리 화면에서.
    public partial class GitQuickPanel : ObservableObject
    {
        private static AppHost Host => AppHost.Instance;

        public GitState Git => Host.Git.State;

        [ObservableProperty]
        private bool _isOpen;

        [ObservableProperty]
        private string _message = string.Empty;

        [RelayCommand]
        private void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen)
                Host.Git.RefreshNow();
        }

        [RelayCommand]
        private void OpenPage()
        {
            IsOpen = false;
            Host.Navigator.Go(PageRequest.Git());
        }

        // Revision History 현재 버전으로 메시지 채우기
        [RelayCommand]
        private void FillVersion()
        {
            RevisionModel current = Host.Revisions.Current;
            Message = $"{current.VersionText}: {string.Join(", ", current.Changes.Take(3))}";
        }

        // 바뀐 파일 전부 커밋 → 원격이 있으면 올리기
        [RelayCommand]
        private async Task CommitAll()
        {
            string message = Message.Trim();
            if (message.Length == 0)
            {
                Host.Toast.Enqueue("Commit 메시지를 입력하세요");
                return;
            }
            if (!Git.IsDirty)
            {
                Host.Toast.Enqueue("Commit 할 변경이 없습니다");
                return;
            }

            IsOpen = false;    // 로그인 팝업이 뜰 수 있으므로 먼저 닫기
            if (!await Host.Auth.EnsureLoggedInAsync())
                return;

            GitResult staged = await Host.Git.RunAsync("Stage All", git => git.StageAll());
            if (!staged.Ok || !(await Host.Git.RunAsync("Commit", git => git.Commit(message))).Ok)
                return;

            Message = string.Empty;
            if (!Git.HasRemote)
            {
                Host.Toast.Enqueue("Commit 했습니다 (Remote 연결 전이라 Push 하지 않음)");
                return;
            }

            string branch = Git.Branch;
            bool hasUpstream = Git.HasUpstream;
            if ((await Host.Git.RunAsync("Push", git => git.Push(branch, hasUpstream))).Ok)
                Host.Toast.Enqueue("Commit 하고 GitHub 에 Push 했습니다");
        }

        [RelayCommand]
        private async Task Pull()
        {
            IsOpen = false;
            if (Git.HasRemote && await Host.Auth.EnsureLoggedInAsync())
            {
                if ((await Host.Git.RunAsync("Pull", git => git.Pull())).Ok)
                    Host.Toast.Enqueue("Pull 했습니다 (최신 내용을 받았습니다)");
            }
        }

        [RelayCommand]
        private async Task Push()
        {
            IsOpen = false;
            if (Git.HasRemote && await Host.Auth.EnsureLoggedInAsync())
            {
                string branch = Git.Branch;
                bool hasUpstream = Git.HasUpstream;
                if ((await Host.Git.RunAsync("Push", git => git.Push(branch, hasUpstream))).Ok)
                    Host.Toast.Enqueue("GitHub 에 Push 했습니다");
            }
        }
    }
}
