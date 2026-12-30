using MyApp.ViewModels;

namespace MyApp.Core
{
    // 화면(ViewModel)을 만드는 공장.
    // 새 화면을 추가하려면 PageKind 에 값을 하나 넣고 여기 switch 에 한 줄 추가하면 된다.
    public class PageFactory
    {
        public PageViewModelBase Create(PageRequest request)
        {
            return request.Kind switch
            {
                PageKind.Dashboard => new DashboardViewModel(),
                PageKind.TopicEntries => new EntryListViewModel(request),
                PageKind.AllEntries => new EntryListViewModel(request),
                PageKind.Search => new EntryListViewModel(request),
                PageKind.Register => new EntryEditorViewModel(request),
                PageKind.Settings => new SettingsViewModel(),
                PageKind.RevisionHistory => new RevisionHistoryViewModel(),
                PageKind.MenuManage => new MenuManageViewModel(),
                PageKind.Glossary => new GlossaryViewModel(request),
                PageKind.Model3D => new Model3DViewModel(request),
                PageKind.UiAssets => new UiAssetsViewModel(request),
                PageKind.Git => new GitViewModel(),
                PageKind.Study => new StudyViewModel(request.SearchText),
                PageKind.StudyAi => new StudyAiViewModel(request),
                PageKind.StudyManageAi => new StudyManageAiViewModel(),
                _ => new DashboardViewModel(),
            };
        }
    }
}
