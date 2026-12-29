namespace MyApp.Models
{
    // 버전 하나의 변경 이력 (Assets/revisions.json 의 한 항목)
    public class RevisionModel
    {
        public string Version { get; set; } = string.Empty;

        // 적용 일시 "yyyy-MM-dd HH:mm"
        public string AppliedAt { get; set; } = string.Empty;

        // 변경 내용 (짧은 태그 형태: "Lottie 디자인 추가" 등)
        public List<string> Changes { get; set; } = new List<string>();

        // 이 버전에서 처음 나온 개념의 공부 노트 Id ("04-singleton" 등, MyApp/Study/<Id>.md)
        public List<string> Studies { get; set; } = new List<string>();

        // 위 Id 로 찾은 노트 (화면 표시용, 불러올 때 채움)
        [System.Text.Json.Serialization.JsonIgnore]
        public List<StudyNote> StudyNotes { get; set; } = new List<StudyNote>();

        // 지금 실행 중인 버전이면 true (불러올 때 채움)
        public bool IsCurrent { get; set; }

        public string VersionText => $"v{Version}";
    }
}