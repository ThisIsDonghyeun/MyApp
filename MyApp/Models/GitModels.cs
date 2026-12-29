namespace MyApp.Models
{
    // git 명령 하나의 결과 (종료 코드 + 출력)
    public record GitResult(int ExitCode, string Output, string Error, string Command)
    {
        public bool Ok => ExitCode == 0;

        // 화면 / 로그에 보여줄 한 덩어리
        public string Text => string.Join("\n", new[] { Output.Trim(), Error.Trim() }.Where(s => s.Length > 0));

        public static GitResult Fail(string command, string message) => new GitResult(-1, string.Empty, message, command);
    }

    // git status 결과 (브랜치 + 바뀐 파일)
    public class GitStatusModel
    {
        public string Branch { get; set; } = string.Empty;
        public string? Upstream { get; set; }
        public int Ahead { get; set; }
        public int Behind { get; set; }

        // 아직 커밋이 하나도 없음 (git init 직후)
        public bool IsInitial { get; set; }

        public List<GitFileChange> Files { get; set; } = new List<GitFileChange>();
    }

    public enum GitChangeKind
    {
        Modified,
        Added,
        Deleted,
        Renamed,
        Untracked,
        Conflict,
    }

    // 바뀐 파일 하나. X = 스테이지(커밋 준비) 상태, Y = 작업 폴더 상태 (git status 두 글자)
    public class GitFileChange
    {
        public string Path { get; set; } = string.Empty;
        public string? OldPath { get; set; }
        public char IndexStatus { get; set; } = ' ';
        public char WorkStatus { get; set; } = ' ';

        public bool IsUntracked => IndexStatus == '?';
        public bool IsStaged => IndexStatus != ' ' && IndexStatus != '?';
        public bool HasUnstaged => WorkStatus != ' ' && !IsUntracked;

        public GitChangeKind Kind
        {
            get
            {
                if (IsUntracked) return GitChangeKind.Untracked;
                if (IndexStatus == 'U' || WorkStatus == 'U') return GitChangeKind.Conflict;
                char c = IndexStatus != ' ' ? IndexStatus : WorkStatus;
                return c switch
                {
                    'A' => GitChangeKind.Added,
                    'D' => GitChangeKind.Deleted,
                    'R' or 'C' => GitChangeKind.Renamed,
                    _ => GitChangeKind.Modified,
                };
            }
        }

        public string KindText => Kind switch
        {
            GitChangeKind.Added => "Added",
            GitChangeKind.Deleted => "Deleted",
            GitChangeKind.Renamed => "Renamed",
            GitChangeKind.Untracked => "Untracked",
            GitChangeKind.Conflict => "Conflict",
            _ => "Modified",
        };

        public string FileName => System.IO.Path.GetFileName(Path);

        public string Folder
        {
            get
            {
                string? dir = System.IO.Path.GetDirectoryName(Path);
                return string.IsNullOrEmpty(dir) ? string.Empty : dir.Replace('\\', '/') + "/";
            }
        }
    }

    // 커밋 하나 (히스토리)
    public class GitCommitInfo
    {
        public string Hash { get; set; } = string.Empty;
        public string ShortHash { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string Subject { get; set; } = string.Empty;

        // 이 커밋을 가리키는 브랜치 / 태그 (HEAD -> main, origin/main, tag: v0.2.0)
        public List<string> Refs { get; set; } = new List<string>();

        public string DateText => Date.Date == DateTime.Today ? $"오늘 {Date:HH:mm}" : $"{Date:yyyy-MM-dd HH:mm}";
    }

    // 브랜치 하나
    public class GitBranchInfo
    {
        public string Name { get; set; } = string.Empty;
        public bool IsCurrent { get; set; }
        public bool IsRemote { get; set; }
        public string? Upstream { get; set; }
        public string LastCommitText { get; set; } = string.Empty;
    }

    public enum DiffLineKind
    {
        Context,
        Added,
        Removed,
        Hunk,
        Meta,
    }

    // diff 한 줄 (색칠용)
    public record DiffLine(string Text, DiffLineKind Kind)
    {
        public static DiffLine Parse(string line)
        {
            if (line.StartsWith("+++") || line.StartsWith("---") || line.StartsWith("diff ") || line.StartsWith("index ")
                || line.StartsWith("new file") || line.StartsWith("deleted file") || line.StartsWith("similarity") || line.StartsWith("rename "))
                return new DiffLine(line, DiffLineKind.Meta);
            if (line.StartsWith("@@")) return new DiffLine(line, DiffLineKind.Hunk);
            if (line.StartsWith('+')) return new DiffLine(line, DiffLineKind.Added);
            if (line.StartsWith('-')) return new DiffLine(line, DiffLineKind.Removed);
            return new DiffLine(line, DiffLineKind.Context);
        }
    }
}
