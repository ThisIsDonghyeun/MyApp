using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Models;
using System.Diagnostics;
using System.IO;

namespace MyApp.ViewModels
{
    // 공부 노트 화면: 왼쪽 노트 목록, 가운데 Markdown 본문, 오른쪽 코드 패널.
    //
    // 본문의 링크를 누르면 OpenLink(url) 로 온다.
    //   src:Core/AppHost.cs#public+static+AppHost   → 코드 패널에 그 파일, 그 글자가 있는 줄로 이동 ('+' = 공백)
    //   note:04-singleton                           → 다른 노트로
    //   https://...                                 → 브라우저
    public partial class StudyViewModel : PageViewModelBase
    {
        public List<StudyNote> Notes => Host.Study.All;

        [ObservableProperty]
        private StudyNote? _selectedNote;

        [ObservableProperty]
        private string _markdown = string.Empty;

        // ── 코드 패널 ──
        [ObservableProperty]
        private bool _isCodeOpen;

        [ObservableProperty]
        private string _codeTitle = string.Empty;

        public string CodeText { get; private set; } = string.Empty;
        public string CodeFilePath { get; private set; } = string.Empty;
        public int CodeLine { get; private set; }

        // 코드를 열 때마다 (같은 줄을 다시 눌러도) View 가 내용 교체 + 줄 이동
        public event Action? CodeRequested;

        public bool HasSource => Host.Study.SourceFolder.Length > 0;

        public StudyViewModel(string? noteId)
        {
            Title = "공부 노트";
            _selectedNote = (noteId != null ? Host.Study.Find(noteId) : null) ?? Notes.FirstOrDefault();
            if (_selectedNote != null)
                _markdown = Host.Study.Read(_selectedNote);
        }

        partial void OnSelectedNoteChanged(StudyNote? value)
        {
            Markdown = value != null ? Host.Study.Read(value) : string.Empty;
            PreviousCommand.NotifyCanExecuteChanged();
            NextCommand.NotifyCanExecuteChanged();
        }

        // Markdown 본문의 링크를 눌렀을 때 (StudyView.xaml.cs 가 연결)
        public void OpenLink(string url)
        {
            if (url.StartsWith("src:", StringComparison.OrdinalIgnoreCase))
                OpenSource(url.Substring(4));
            else if (url.StartsWith("note:", StringComparison.OrdinalIgnoreCase))
                SelectedNote = Host.Study.Find(url.Substring(5)) ?? SelectedNote;
            else if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        // "Core/AppHost.cs#public+static+AppHost" → 파일 + 찾을 글자
        private void OpenSource(string spec)
        {
            string[] parts = spec.Split('#', 2);
            string relative = Uri.UnescapeDataString(parts[0]);
            string anchor = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : string.Empty;

            string? path = Host.Study.ResolveSource(relative);
            if (path == null)
            {
                Host.Toast.Enqueue(HasSource ? $"파일을 찾을 수 없습니다: {relative}" : "소스 폴더가 있는 PC 에서만 코드를 열 수 있습니다");
                return;
            }

            string[] lines = File.ReadAllLines(path);
            int index = anchor.Length == 0 ? 0 : Array.FindIndex(lines, l => l.Contains(anchor, StringComparison.Ordinal));
            if (index < 0)
            {
                Host.Toast.Enqueue($"'{anchor}' 를 찾지 못해 파일 처음을 보여줍니다");
                index = 0;
            }

            CodeFilePath = path;
            CodeText = string.Join(Environment.NewLine, lines);
            CodeLine = index + 1;
            CodeTitle = $"{relative.Replace('\\', '/')}  ·  {CodeLine}줄";
            IsCodeOpen = true;
            CodeRequested?.Invoke();
        }

        [RelayCommand]
        private void CloseCode() => IsCodeOpen = false;

        // 코드 패널의 파일을 Visual Studio 등 기본 프로그램으로
        [RelayCommand]
        private void OpenInEditor()
        {
            if (File.Exists(CodeFilePath))
                Process.Start(new ProcessStartInfo(CodeFilePath) { UseShellExecute = true });
        }

        private int Index => SelectedNote == null ? -1 : Notes.IndexOf(SelectedNote);

        [RelayCommand(CanExecute = nameof(CanPrevious))]
        private void Previous() => SelectedNote = Notes[Index - 1];

        private bool CanPrevious() => Index > 0;

        [RelayCommand(CanExecute = nameof(CanNext))]
        private void Next() => SelectedNote = Notes[Index + 1];

        private bool CanNext() => Index >= 0 && Index < Notes.Count - 1;
    }
}
