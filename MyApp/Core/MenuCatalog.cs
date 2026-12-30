using MyApp.Models;

namespace MyApp.Core
{
    // 메뉴 구성. 메뉴 이름을 바꾸거나 그룹을 추가하려면 여기만 고치면 된다.
    public static class MenuCatalog
    {
        // DB 를 처음 만들 때 넣는 기본 그룹 (이후에는 DB MenuGroups 에서 읽고, [설정 → 메뉴 관리]에서 이름 변경)
        public static readonly string[] StudyGroups =
        {
            "WPF", "HTR", "ARC", "HW(Peripherals)", "일반(knowledge)", "Private",
        };

        // DB 를 처음 만들 때 WPF 그룹에 넣어 둘 기본 항목
        public static readonly string[] DefaultWpfTopics =
        {
            "SOLID", "MVVM", "WPF", "개발론", "Tips", "OOP", "3D", "Image", "B",
        };

        // 기본 그룹의 탭 메뉴 Lottie 아이콘 (Assets/Lottie/Menu 폴더의 파일 이름)
        public static readonly Dictionary<string, string> GroupIcons = new Dictionary<string, string>
        {
            ["WPF"] = "wpf",
            ["HTR"] = "htr",
            ["ARC"] = "arc",
            ["HW(Peripherals)"] = "hw",
            ["일반(knowledge)"] = "knowledge",
            ["Private"] = "private",
        };

        // 다른 그룹에 처음 넣어 둘 항목
        public const string DefaultTopicName = "기본";

        // 이 이름의 항목은 기록 목록 대신 3D 뷰어(STL)를 연다. (뷰어 화면에서 그 항목의 기록으로 넘어갈 수 있음)
        public const string Model3DTopicName = "3D";

        // 이 이름의 그룹(탭)에는 디자인 카탈로그 메뉴를 고정으로 넣는다
        public const string UiAssetsGroupName = "UI Assets";

        // UI Assets 탭의 고정 메뉴 (제목, 부제목, 구역)
        public static readonly (string Title, string SubTitle, UiAssetSection Section)[] UiAssetItems =
        {
            ("Lottie", "애니메이션 갤러리", UiAssetSection.Lottie),
            ("Lottie Kit", "Lottie 부품", UiAssetSection.LottieKit),
            ("Motion", "Storyboard 효과", UiAssetSection.Motion),
            ("Buttons", "버튼", UiAssetSection.Buttons),
            ("Selection", "스위치 · 체크 · 칩", UiAssetSection.Selection),
            ("Inputs", "입력칸", UiAssetSection.Inputs),
            ("Progress", "슬라이더 · 진행", UiAssetSection.Progress),
            ("Feedback", "알림 · 배지 · 상태", UiAssetSection.Feedback),
            ("Cards", "카드", UiAssetSection.Cards),
        };

        public static List<MenuGroupModel> Build(IReadOnlyList<StudyGroupModel> studyGroups, IReadOnlyList<TopicModel> topics)
        {
            var groups = new List<MenuGroupModel>();

            foreach (StudyGroupModel studyGroup in studyGroups)
            {
                string groupName = studyGroup.Name;
                var group = new MenuGroupModel { Title = groupName, Icon = studyGroup.Icon };

                // UI Assets 탭: 디자인 카탈로그 메뉴를 앞에 고정
                if (groupName.Equals(UiAssetsGroupName, StringComparison.OrdinalIgnoreCase))
                {
                    foreach ((string title, string subTitle, UiAssetSection section) in UiAssetItems)
                        group.Items.Add(new MenuItemModel { Title = title, SubTitle = subTitle, Action = MenuAction.UiAssets, Section = section });
                }

                foreach (TopicModel topic in topics.Where(t => t.GroupName == groupName))
                {
                    bool is3D = topic.Name.Equals(Model3DTopicName, StringComparison.OrdinalIgnoreCase);
                    group.Items.Add(new MenuItemModel
                    {
                        Title = topic.Name,
                        SubTitle = is3D ? "STL 뷰어" : $"{topic.EntryCount}개",
                        Action = is3D ? MenuAction.Model3D : MenuAction.OpenTopic,
                        Topic = topic,
                    });
                }

                group.Items.Add(new MenuItemModel
                {
                    Title = "＋ 기록",
                    SubTitle = "새로 등록",
                    Action = MenuAction.Register,
                    GroupName = groupName,
                });

                groups.Add(group);
            }

            groups.Add(new MenuGroupModel
            {
                Title = "통계",
                Icon = "stats",
                Items =
                {
                    new MenuItemModel { Title = "Dashboard", SubTitle = "위젯 보기", Action = MenuAction.Dashboard },
                    new MenuItemModel { Title = "전체 기록", SubTitle = $"{topics.Sum(t => t.EntryCount)}개", Action = MenuAction.AllEntries },
                    new MenuItemModel { Title = "날짜별 조회", SubTitle = "오늘부터", Action = MenuAction.ByDate },
                    // AI 는 역할별로 따로 (모델은 같이 씀. Core/AiManagePrompts.cs 맨 위 설명)
                    //  ① 공부 도움형: 내 기록을 자연어로 찾고 요약 · 재설명 · 복습 문제 …
                    new MenuItemModel { Title = "AI 공부 도우미", SubTitle = "찾기 · 요약 · 복습", Action = MenuAction.StudyAi },
                    //  ② 공부 관리형: 파일을 넣으면 정리해서 알맞은 항목에 기록으로 (새 항목 제안)
                    new MenuItemModel { Title = "AI 공부 관리", SubTitle = "파일 → 기록 정리", Action = MenuAction.StudyManageAi },
                    //  ③ 앱 관리형: 계획 중
                },
            });

            groups.Add(new MenuGroupModel
            {
                Title = "설정",
                Icon = "settings",
                Items =
                {
                    new MenuItemModel { Title = "색상", SubTitle = "테마 변경", Action = MenuAction.Settings },
                    new MenuItemModel { Title = "메뉴 관리", SubTitle = "이름 변경 · 삭제", Action = MenuAction.MenuManage },
                    new MenuItemModel { Title = "형상 관리", SubTitle = "Git · GitHub", Action = MenuAction.Git },
                    new MenuItemModel { Title = "Revision", SubTitle = "버전 이력", Action = MenuAction.RevisionHistory },
                    new MenuItemModel { Title = "공부 노트", SubTitle = "버전별 개념", Action = MenuAction.Study },
                    // 공부 계획: 공부 노트 화면에서 00-study-plan 노트를 바로 연다
                    new MenuItemModel { Title = "공부 계획", SubTitle = "순서 · 방법 · 기준", Action = MenuAction.StudyPlan },
                },
            });

            // Quit 은 탭이 아니라 메뉴 맨 아래 고정 버튼 (MainWindow, QuitCommand)

            return groups;
        }
    }
}
