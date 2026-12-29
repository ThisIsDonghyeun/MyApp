using MyApp.Models;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace MyApp.Services
{
    // git 명령줄(git.exe)을 실행해서 결과를 읽는다. (라이브러리 없이 Process 로 직접)
    //
    //   - 화면이 멈추지 않도록 항상 다른 스레드에서 호출한다 (GitUpdater 스레드, Task.Run)
    //   - git 명령은 한 번에 하나씩만 (lock) → 상단 바 상태 확인과 커밋이 겹쳐도 index.lock 충돌이 나지 않음
    //   - GitHub 로그인은 git 에 같이 설치되는 Git Credential Manager 가 처음 push 할 때 창을 띄워서 처리한다
    //     (이 앱은 비밀번호 / 토큰을 저장하지 않음)
    public class GitService
    {
        private readonly object _sync = new object();

        // 관리할 저장소 폴더 (GitUpdater 가 설정에서 넣어 줌)
        public string RepoPath { get; set; } = string.Empty;

        // .gitignore 기본 내용 (Visual Studio / .NET)
        public const string DefaultGitIgnore =
            "# Visual Studio / .NET (MyApp 형상 관리에서 만듦)\n" +
            ".vs/\nbin/\nobj/\n*.user\n*.suo\n*.cache\n[Dd]ebug/\n[Rr]elease/\nx64/\nTestResults/\n*.log\n";

        // ── 실행 ───────────────────────────────────────────────

        // args 예) "status --porcelain=v1 -b -z".  network=true 면 시간 제한을 길게 (push / pull / fetch)
        public GitResult Run(string args, bool network = false, string? input = null)
        {
            lock (_sync)
            {
                string command = "git " + args;
                if (string.IsNullOrEmpty(RepoPath) || !Directory.Exists(RepoPath))
                    return GitResult.Fail(command, "저장소 폴더가 없습니다.");

                var info = new ProcessStartInfo("git", "-c core.quotepath=false -c color.ui=false " + args)
                {
                    WorkingDirectory = RepoPath,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = input != null,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                };
                // 콘솔에서 비밀번호를 묻느라 멈추지 않도록 (로그인은 Credential Manager 창으로)
                info.Environment["GIT_TERMINAL_PROMPT"] = "0";
                info.Environment["LC_ALL"] = "C.UTF-8";

                try
                {
                    using Process process = Process.Start(info)!;
                    if (input != null)
                    {
                        using (var writer = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false)))
                            writer.Write(input);
                    }

                    // 출력이 많을 때 막히지 않도록 표준 출력 / 오류를 동시에 읽는다
                    Task<string> output = process.StandardOutput.ReadToEndAsync();
                    Task<string> error = process.StandardError.ReadToEndAsync();
                    int timeout = network ? 120_000 : 30_000;
                    if (!process.WaitForExit(timeout))
                    {
                        process.Kill(true);
                        return GitResult.Fail(command, $"{timeout / 1000}초 안에 끝나지 않아 중단했습니다.");
                    }
                    return new GitResult(process.ExitCode, output.Result, error.Result, command);
                }
                catch (Exception ex)
                {
                    return GitResult.Fail(command, "git 을 실행하지 못했습니다. Git 이 설치되어 있는지 확인하세요. (" + ex.Message + ")");
                }
            }
        }

        // ── 저장소 ─────────────────────────────────────────────

        public bool IsInstalled()
        {
            try
            {
                using Process? p = Process.Start(new ProcessStartInfo("git", "--version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
                p?.WaitForExit(5000);
                return p?.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        public bool IsRepo() => Run("rev-parse --is-inside-work-tree").Output.Trim() == "true";

        // 저장소 폴더 자동 찾기: 실행 파일 위쪽으로 올라가며 .git 이 있는 폴더 → 없으면 .sln 이 있는 폴더
        public static string FindDefaultRepoPath()
        {
            string? dir = AppContext.BaseDirectory;
            string? slnDir = null;
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir, ".git")))
                    return dir;
                if (slnDir == null && Directory.GetFiles(dir, "*.sln").Length > 0)
                    slnDir = dir;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            }
            return slnDir ?? string.Empty;
        }

        // 새 저장소 만들기 (+ .gitignore 가 없으면 기본값으로)
        public GitResult Init()
        {
            if (string.IsNullOrEmpty(RepoPath) || !Directory.Exists(RepoPath))
                return GitResult.Fail("git init", "저장소로 만들 폴더가 없습니다. 폴더를 먼저 정하세요.");

            string ignore = Path.Combine(RepoPath, ".gitignore");
            if (!File.Exists(ignore))
                File.WriteAllText(ignore, DefaultGitIgnore);
            return Run("init -b main");
        }

        // ── 상태 / 차이 ────────────────────────────────────────

        // git status --porcelain=v1 -b -z
        //   첫 항목: "## main...origin/main [ahead 1, behind 2]"
        //   나머지: "XY 경로" (이름 바꾼 경우 다음 항목이 원래 경로). -z: 항목 구분이 NUL 이라 공백/한글 경로도 안전
        public GitStatusModel GetStatus()
        {
            GitResult result = Run("status --porcelain=v1 -b -z -uall");
            var status = new GitStatusModel();
            if (!result.Ok)
                return status;

            string[] items = result.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i];
                if (item.StartsWith("## "))
                {
                    ParseBranchLine(item.Substring(3), status);
                    continue;
                }
                if (item.Length < 4)
                    continue;

                var file = new GitFileChange { IndexStatus = item[0], WorkStatus = item[1], Path = item.Substring(3) };
                if ((file.IndexStatus == 'R' || file.IndexStatus == 'C') && i + 1 < items.Length)
                    file.OldPath = items[++i];
                status.Files.Add(file);
            }
            return status;
        }

        private static void ParseBranchLine(string line, GitStatusModel status)
        {
            // "No commits yet on main" / "main...origin/main [ahead 1, behind 2]" / "HEAD (no branch)"
            if (line.StartsWith("No commits yet on "))
            {
                status.IsInitial = true;
                status.Branch = line.Substring("No commits yet on ".Length).Split("...")[0];
                return;
            }

            string head = line;
            int bracket = line.IndexOf(" [", StringComparison.Ordinal);
            if (bracket > 0)
            {
                string counts = line.Substring(bracket + 2).TrimEnd(']');
                foreach (string part in counts.Split(", "))
                {
                    if (part.StartsWith("ahead ")) status.Ahead = int.Parse(part.Substring(6));
                    if (part.StartsWith("behind ")) status.Behind = int.Parse(part.Substring(7));
                }
                head = line.Substring(0, bracket);
            }

            string[] names = head.Split("...");
            status.Branch = names[0];
            status.Upstream = names.Length > 1 ? names[1] : null;
        }

        // 파일 하나의 바뀐 내용 (마지막 커밋과 비교). 새 파일은 내용 전체를 "추가" 로
        public List<DiffLine> GetDiff(GitFileChange file, bool hasHead)
        {
            if (file.IsUntracked)
                return ReadNewFile(file.Path);

            GitResult result = hasHead
                ? Run($"diff HEAD -- \"{file.Path}\"")
                : Run($"diff --cached -- \"{file.Path}\"");
            return ToLines(result.Output);
        }

        private List<DiffLine> ReadNewFile(string relativePath)
        {
            string full = Path.Combine(RepoPath, relativePath);
            var lines = new List<DiffLine> { new DiffLine($"새 파일: {relativePath}", DiffLineKind.Meta) };
            try
            {
                var info = new FileInfo(full);
                if (info.Length > 512 * 1024)
                {
                    lines.Add(new DiffLine($"(큰 파일 {info.Length / 1024} KB · 내용은 생략)", DiffLineKind.Meta));
                    return lines;
                }
                byte[] bytes = File.ReadAllBytes(full);
                if (bytes.Take(8000).Contains((byte)0))
                {
                    lines.Add(new DiffLine("(바이너리 파일)", DiffLineKind.Meta));
                    return lines;
                }
                lines.AddRange(Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n").Split('\n').Take(1500).Select(l => new DiffLine("+" + l, DiffLineKind.Added)));
            }
            catch (Exception ex)
            {
                lines.Add(new DiffLine("(읽을 수 없음: " + ex.Message + ")", DiffLineKind.Meta));
            }
            return lines;
        }

        private static List<DiffLine> ToLines(string diff)
        {
            if (string.IsNullOrWhiteSpace(diff))
                return new List<DiffLine> { new DiffLine("(바뀐 내용이 없거나 바이너리 파일)", DiffLineKind.Meta) };
            return diff.Replace("\r\n", "\n").TrimEnd('\n').Split('\n').Take(3000).Select(DiffLine.Parse).ToList();
        }

        // ── 스테이지 / 커밋 ────────────────────────────────────

        public GitResult Stage(IEnumerable<string> paths) => Run("add -- " + Quote(paths));

        public GitResult StageAll() => Run("add -A");

        // 커밋 준비에서 빼기 (작업 내용은 그대로). 첫 커밋 전에는 HEAD 가 없어서 rm --cached
        public GitResult Unstage(IEnumerable<string> paths, bool hasHead) =>
            hasHead ? Run("reset -q -- " + Quote(paths)) : Run("rm --cached -q -- " + Quote(paths));

        // 변경 버리기 (되돌릴 수 없음 → 화면에서 확인 후 호출)
        public GitResult Discard(GitFileChange file)
        {
            if (file.IsUntracked)
                return Run($"clean -f -- \"{file.Path}\"");
            if (file.Kind == GitChangeKind.Added)
                return Run($"rm -f --cached -- \"{file.Path}\"");
            return Run($"restore --staged --worktree -- \"{file.Path}\"");
        }

        // 메시지는 표준 입력으로 (따옴표 / 여러 줄 / 한글 안전)
        public GitResult Commit(string message) => Run("commit -F -", input: message);

        // ── 원격 (GitHub) ──────────────────────────────────────

        public GitResult Fetch() => Run("fetch --prune", network: true);

        // 빨리 감기만 (내 커밋과 섞여야 하면 실패 → 메시지 안내)
        public GitResult Pull() => Run("pull --ff-only", network: true);

        // 커밋이 하나라도 있는지 (git init 직후에는 없음 → 브랜치도 아직 실제로 없음)
        public bool HasCommits() => Run("rev-parse --verify -q HEAD").Ok;

        // 원격 브랜치가 아직 없으면 -u 로 만들면서 연결.
        // 커밋이 없으면 git 은 "src refspec main does not match any" 로 실패하므로 미리 막고 이유를 알려 준다.
        // (화면의 상태값 대신 여기서 바로 확인 → [커밋 + 올리기] 처럼 커밋 직후 올릴 때도 정확)
        public GitResult Push(string branch, bool hasUpstream)
        {
            if (!HasCommits())
                return GitResult.Fail("git push", "아직 Commit 이 없어서 Push 할 것이 없습니다. [Changes] 탭에서 먼저 Commit 하세요.");
            return hasUpstream ? Run("push", network: true) : Run($"push -u origin \"{branch}\"", network: true);
        }

        // 자주 나오는 git 오류를 "무엇을 하면 되는지" 로 바꿔 준다. 모르는 오류면 null
        public static string? Explain(GitResult result)
        {
            if (result.Ok)
                return null;
            string text = result.Text;
            bool Has(string s) => text.Contains(s, StringComparison.OrdinalIgnoreCase);

            if (Has("src refspec") || Has("does not have any commits") || Has("아직 Commit 이 없"))
                return "아직 Commit 이 없습니다. [Changes] 탭에서 먼저 Commit 한 뒤 Push 하세요.";
            if (Has("Authentication failed") || Has("could not read Username") || Has("terminal prompts disabled") || Has("Invalid username or password"))
                return "GitHub 로그인이 되지 않았습니다. 다시 Push 를 누르고 뜨는 GitHub 로그인 창에서 로그인하세요.";
            if (Has("Repository not found"))
                return "GitHub 저장소를 찾을 수 없습니다. 주소가 맞는지, 그 저장소에 쓰기 권한이 있는 계정으로 로그인했는지 확인하세요.";
            if (Has("Permission to") && Has("denied") || Has("403"))
                return "이 GitHub 계정에는 저장소에 Push 할 권한이 없습니다. 저장소 주인 계정으로 로그인했는지 확인하세요.";
            if (Has("fetch first") || Has("non-fast-forward") || Has("[rejected]"))
                return "GitHub 에 이 PC 에 없는 Commit 이 있습니다. 먼저 [Pull] 한 뒤 다시 Push 하세요.";
            if (Has("Not possible to fast-forward") || Has("diverged"))
                return "이 PC 와 GitHub 의 Commit 이 서로 갈라졌습니다. 같은 파일을 양쪽에서 고친 경우라 직접 Merge 가 필요합니다.";
            if (Has("Could not resolve host") || Has("unable to access") || Has("Failed to connect"))
                return "GitHub 에 연결할 수 없습니다. 인터넷 연결을 확인하세요.";
            if (Has("Please tell me who you are") || Has("empty ident"))
                return "Commit 작성자가 없습니다. [Remote · 설정] 탭에서 이름과 이메일을 저장하세요.";
            if (Has("nothing to commit") || Has("no changes added to commit"))
                return "Commit 할 변경이 없습니다.";
            if (Has("No configured push destination") || Has("does not appear to be a git repository") && Has("origin"))
                return "Remote (GitHub) 가 연결되어 있지 않습니다. [Remote · 설정] 탭에서 주소를 연결하세요.";
            if (Has("index.lock"))
                return "다른 git 작업(Visual Studio 등)이 저장소를 쓰는 중입니다. 잠시 뒤 다시 시도하세요.";
            return null;
        }

        public string GetRemoteUrl() => Run("remote get-url origin").Output.Trim();

        public GitResult SetRemoteUrl(string url)
        {
            bool exists = Run("remote").Output.Split('\n').Any(r => r.Trim() == "origin");
            return exists ? Run($"remote set-url origin \"{url}\"") : Run($"remote add origin \"{url}\"");
        }

        // https://github.com/owner/repo(.git) 또는 git@github.com:owner/repo.git → https://github.com/owner/repo
        public static string? ToWebUrl(string remoteUrl)
        {
            string url = remoteUrl.Trim();
            if (url.Length == 0)
                return null;
            if (url.StartsWith("git@"))
                url = "https://" + url.Substring(4).Replace(':', '/');
            if (url.EndsWith(".git"))
                url = url.Substring(0, url.Length - 4);
            return url.StartsWith("http") ? url : null;
        }

        // ── 히스토리 / 브랜치 / 태그 ───────────────────────────

        // 필드 구분 \x1f, 커밋 구분 \x1e
        public List<GitCommitInfo> GetLog(int count = 100)
        {
            GitResult result = Run($"log -n {count} --date=iso-strict --pretty=format:%H%x1f%h%x1f%an%x1f%ad%x1f%s%x1f%D%x1e");
            var list = new List<GitCommitInfo>();
            if (!result.Ok)
                return list;

            foreach (string record in result.Output.Split('\x1e', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = record.Trim('\n', '\r').Split('\x1f');
                if (f.Length < 6)
                    continue;
                list.Add(new GitCommitInfo
                {
                    Hash = f[0],
                    ShortHash = f[1],
                    Author = f[2],
                    Date = DateTime.TryParse(f[3], out DateTime d) ? d : DateTime.MinValue,
                    Subject = f[4],
                    Refs = f[5].Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(r => r.Replace("HEAD -> ", ""))
                               .Where(r => r != "HEAD" && !r.EndsWith("/HEAD")).ToList(),
                });
            }
            return list;
        }

        // 커밋에서 바뀐 파일 목록 ("M\t경로")
        public List<GitFileChange> GetCommitFiles(string hash)
        {
            GitResult result = Run($"show --name-status --pretty=format: {hash}");
            return result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Split('\t'))
                .Where(p => p.Length >= 2)
                .Select(p => new GitFileChange { IndexStatus = p[0][0], Path = p[^1], OldPath = p.Length > 2 ? p[1] : null })
                .ToList();
        }

        public List<DiffLine> GetCommitDiff(string hash, string path) => ToLines(Run($"show --pretty=format: {hash} -- \"{path}\"").Output);

        public List<GitBranchInfo> GetBranches()
        {
            GitResult result = Run("branch -a --format=%(refname:short)%1f%(HEAD)%1f%(upstream:short)%1f%(committerdate:relative)");
            return result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Split('\x1f'))
                .Where(f => f.Length >= 4 && !f[0].EndsWith("/HEAD") && f[0] != "origin")
                .Select(f => new GitBranchInfo
                {
                    Name = f[0],
                    IsCurrent = f[1] == "*",
                    IsRemote = f[0].StartsWith("origin/"),
                    Upstream = string.IsNullOrEmpty(f[2]) ? null : f[2],
                    LastCommitText = f[3],
                })
                .ToList();
        }

        // 브랜치 바꾸기. 원격 브랜치(origin/x)면 같은 이름의 로컬 브랜치를 만들어 연결
        public GitResult Switch(GitBranchInfo branch) =>
            branch.IsRemote
                ? Run($"switch -c \"{branch.Name.Substring("origin/".Length)}\" --track \"{branch.Name}\"")
                : Run($"switch \"{branch.Name}\"");

        public GitResult CreateBranch(string name) => Run($"switch -c \"{name}\"");

        // 버전 태그 (Revision History 의 버전과 같은 이름: v0.2.0) + 원격에 올리기
        public GitResult TagVersion(string tag, string message)
        {
            GitResult created = Run($"tag -a \"{tag}\" -F -", input: message);
            return created.Ok ? Run($"push origin \"{tag}\"", network: true) : created;
        }

        public string GetConfig(string key) => Run($"config {key}").Output.Trim();

        // 이 저장소에만 적용 (--global 아님)
        public GitResult SetConfig(string key, string value) => Run($"config {key} \"{value.Replace("\"", "")}\"");

        private static string Quote(IEnumerable<string> paths) => string.Join(" ", paths.Select(p => $"\"{p}\""));
    }
}
