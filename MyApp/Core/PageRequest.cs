using MyApp.Models;

namespace MyApp.Core
{
    public enum PageKind
    {
        Dashboard,
        TopicEntries,
        AllEntries,
        Search,
        Register,
        Settings,
        RevisionHistory,
        MenuManage,
        Glossary,
        Model3D,
        UiAssets,
        Git,
        Study,
        StudyAi,
        StudyManageAi,
    }

    // "어떤 화면을 어떤 내용으로 열어줘" 라는 요청 한 건.
    // PageFactory 가 이걸 보고 화면(ViewModel)을 만든다.
    public class PageRequest
    {
        public PageKind Kind { get; init; }
        public TopicModel? Topic { get; init; }
        public EntryModel? Entry { get; init; }
        public string? GroupName { get; init; }
        public string? SearchText { get; init; }

        // 기록 목록을 이 날짜로 걸러서 열기 (날짜별 조회)
        public DateTime? Date { get; init; }

        // UI Assets 화면에서 보여줄 구역 (Lottie, Animation, Buttons, Controls)
        public UiAssetSection Section { get; init; }

        public static PageRequest Dashboard() => new PageRequest { Kind = PageKind.Dashboard };

        // select: 열자마자 선택해 둘 기록 (AI 도우미의 [기록 보기])
        public static PageRequest TopicEntries(TopicModel topic, EntryModel? select = null) =>
            new PageRequest { Kind = PageKind.TopicEntries, Topic = topic, Entry = select };

        public static PageRequest AllEntries() => new PageRequest { Kind = PageKind.AllEntries };

        public static PageRequest ByDate(DateTime date) => new PageRequest { Kind = PageKind.AllEntries, Date = date };

        public static PageRequest Search(string text) => new PageRequest { Kind = PageKind.Search, SearchText = text };

        public static PageRequest Register(TopicModel? topic = null, string? groupName = null) =>
            new PageRequest { Kind = PageKind.Register, Topic = topic, GroupName = groupName };

        public static PageRequest Edit(EntryModel entry) => new PageRequest { Kind = PageKind.Register, Entry = entry };

        public static PageRequest Settings() => new PageRequest { Kind = PageKind.Settings };

        public static PageRequest RevisionHistory() => new PageRequest { Kind = PageKind.RevisionHistory };

        public static PageRequest MenuManage() => new PageRequest { Kind = PageKind.MenuManage };

        // 용어 사전. focusTerm 을 주면 그 용어를 찾아서 보여준다
        public static PageRequest Glossary(string? focusTerm = null) => new PageRequest { Kind = PageKind.Glossary, SearchText = focusTerm };

        // 3D 뷰어 (STL). topic: 메뉴의 "3D" 항목 (그 항목의 기록 보기로 넘어갈 때 사용)
        public static PageRequest Model3D(TopicModel? topic = null) => new PageRequest { Kind = PageKind.Model3D, Topic = topic };

        // UI Assets 디자인 카탈로그
        public static PageRequest UiAssets(UiAssetSection section) => new PageRequest { Kind = PageKind.UiAssets, Section = section };

        // 형상 관리 (Git / GitHub)
        public static PageRequest Git() => new PageRequest { Kind = PageKind.Git };

        // 공부 노트. noteId 를 주면 그 노트를 열어서 시작 (Revision History 칩)
        public static PageRequest Study(string? noteId = null) => new PageRequest { Kind = PageKind.Study, SearchText = noteId };

        // AI 공부 도우미. entry 를 주면 그 기록을 골라 둔 채로 시작 (기록 화면의 AI 버튼)
        public static PageRequest StudyAi(EntryModel? entry = null) => new PageRequest { Kind = PageKind.StudyAi, Entry = entry };

        // AI 공부 관리 (파일 → AI 정리 → 기록)
        public static PageRequest StudyManageAi() => new PageRequest { Kind = PageKind.StudyManageAi };
    }
}
