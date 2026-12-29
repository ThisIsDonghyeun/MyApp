namespace MyApp.Models
{
    // 공부 노트 하나 (MyApp/Study/<Id>.md)
    //   Id      : 파일 이름 (예: "04-singleton")
    //   Title   : md 첫 줄의 "# 제목"
    //   Version : 이 개념이 처음 나온 버전 (revisions.json 의 "studies" 에서 찾음)
    public class StudyNote
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;

        // 목록에 보일 번호 ("04")
        public string Number => Id.Split('-')[0];

        public string VersionText => Version.Length > 0 ? $"v{Version}" : string.Empty;
    }
}
