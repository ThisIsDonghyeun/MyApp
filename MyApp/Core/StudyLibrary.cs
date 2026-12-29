using MyApp.Data;
using MyApp.Models;
using MyApp.Services;
using System.IO;

namespace MyApp.Core
{
    // 공부 노트 목록 + 노트 안 코드 링크가 가리키는 소스 파일 찾기.
    //
    //   노트 파일 : 실행 폴더의 Study\*.md (MyApp.csproj 가 MyApp/Study 를 복사)
    //   버전 연결 : Assets/revisions.json 각 버전의 "studies": ["04-singleton", ...]
    //   코드 링크 : 노트 본문의 src:Core/AppHost.cs#찾을+글자  → 소스 폴더(MyApp 프로젝트)의 그 파일
    public class StudyLibrary
    {
        public string NotesFolder { get; } = Path.Combine(AppContext.BaseDirectory, "Study");

        // MyApp 프로젝트 폴더 (MyApp.csproj 가 있는 곳). 소스가 없는 곳에서 실행하면 빈 문자열.
        // 코드 링크 경로는 이 폴더 기준 ("Core/AppHost.cs", 솔루션 쪽은 "../tools/...")
        public string SourceFolder { get; }

        // 솔루션 폴더 (이 안의 파일만 연다)
        private readonly string _repoFolder;

        public List<StudyNote> All { get; } = new List<StudyNote>();

        public StudyLibrary(RevisionStore revisions)
        {
            string root = GitService.FindDefaultRepoPath();     // 실행 파일 위쪽의 솔루션 폴더
            string project = Path.Combine(root, "MyApp");
            SourceFolder = File.Exists(Path.Combine(project, "MyApp.csproj")) ? project : string.Empty;
            _repoFolder = SourceFolder.Length > 0 ? Path.GetFullPath(root) : string.Empty;

            if (!Directory.Exists(NotesFolder))
                return;

            // 노트 Id → 처음 나온 버전
            var versionOf = new Dictionary<string, string>();
            foreach (RevisionModel revision in revisions.All)
                foreach (string id in revision.Studies)
                    versionOf[id] = revision.Version;

            foreach (string file in Directory.GetFiles(NotesFolder, "*.md").OrderBy(f => f))
            {
                string id = Path.GetFileNameWithoutExtension(file);
                string title = File.ReadLines(file).FirstOrDefault(l => l.StartsWith("# "))?.Substring(2).Trim() ?? id;
                All.Add(new StudyNote
                {
                    Id = id,
                    Title = title,
                    Version = versionOf.GetValueOrDefault(id, string.Empty),
                    FilePath = file,
                });
            }

            // Revision History 화면에 노트 칩을 붙일 수 있게
            foreach (RevisionModel revision in revisions.All)
                revision.StudyNotes = revision.Studies.Select(Find).OfType<StudyNote>().ToList();
        }

        public StudyNote? Find(string id) => All.FirstOrDefault(n => n.Id == id);

        public string Read(StudyNote note) => File.ReadAllText(note.FilePath);

        // "Core/AppHost.cs" → 실제 파일 경로 (없으면 null)
        public string? ResolveSource(string relativePath)
        {
            if (SourceFolder.Length == 0)
                return null;
            string full = Path.GetFullPath(Path.Combine(SourceFolder, relativePath.Replace('/', Path.DirectorySeparatorChar)));
            // 솔루션 폴더 밖은 열지 않음
            return full.StartsWith(_repoFolder, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
        }
    }
}
