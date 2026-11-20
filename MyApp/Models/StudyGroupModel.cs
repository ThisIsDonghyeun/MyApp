namespace MyApp.Models
{
    // 공부 기록 그룹 (오른쪽 탭 메뉴 하나: WPF, HTR ...). DB MenuGroups 테이블의 한 줄
    public class StudyGroupModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;

        // Lottie 아이콘 파일 이름 (Assets/Lottie/Menu/<Icon>.json)
        public string Icon { get; set; } = string.Empty;

        public int SortOrder { get; set; }

        public override string ToString() => Name;
    }
}