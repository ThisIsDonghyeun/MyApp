namespace MyApp.Models
{
    // 오른쪽 탭 메뉴 하나 (WPF, HTR, 통계, 설정 ...)
    public class MenuGroupModel
    {
        public string Title { get; set; } = string.Empty;

        // Lottie 아이콘 파일 이름 (Assets/Lottie/Menu/<Icon>.json). 비어 있으면 아이콘 없음
        public string Icon { get; set; } = string.Empty;

        public string? IconPath => string.IsNullOrEmpty(Icon)
            ? null
            : $"pack://application:,,,/MyApp;component/Assets/Lottie/Menu/{Icon}.json";

        public bool HasIcon => !string.IsNullOrEmpty(Icon);

        public List<MenuItemModel> Items { get; set; } = new List<MenuItemModel>();
    }

    // 탭을 눌렀을 때 펼쳐지는 서브 메뉴 버튼 하나
    public class MenuItemModel
    {
        public string Title { get; set; } = string.Empty;
        public string SubTitle { get; set; } = string.Empty;
        public MenuAction Action { get; set; }

        // Action 이 OpenTopic 일 때 열 항목
        public TopicModel? Topic { get; set; }

        // Action 이 Register 일 때 미리 선택해 둘 그룹
        public string? GroupName { get; set; }

        // Action 이 UiAssets 일 때 열 구역
        public UiAssetSection Section { get; set; }
    }

    // UI Assets 탭의 구역 (디자인 카탈로그)
    public enum UiAssetSection
    {
        Lottie,
        LottieKit,
        Motion,
        Buttons,
        Selection,
        Inputs,
        Progress,
        Feedback,
        Cards,
    }

    public enum MenuAction
    {
        OpenTopic,
        Register,
        Dashboard,
        AllEntries,
        ByDate,
        Settings,
        RevisionHistory,
        MenuManage,
        Model3D,
        UiAssets,
        Git,
        Study,
        StudyPlan,
        StudyAi,
        StudyManageAi,
        Quit,
    }
}
