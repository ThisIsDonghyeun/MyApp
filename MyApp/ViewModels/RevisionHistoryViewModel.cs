using MyApp.Models;

namespace MyApp.ViewModels
{
    // 버전 이력 화면 (최신 버전이 맨 위)
    public class RevisionHistoryViewModel : PageViewModelBase
    {
        public List<RevisionModel> Revisions => Host.Revisions.All;

        public string CurrentVersionText => Host.Revisions.Current.VersionText;

        public RevisionHistoryViewModel()
        {
            Title = "Revision History";
        }
    }
}