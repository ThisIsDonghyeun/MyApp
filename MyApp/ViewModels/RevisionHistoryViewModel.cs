using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;

namespace MyApp.ViewModels
{
    // 버전 이력 화면 (최신 버전이 맨 위).
    // 각 버전 카드 아래의 공부 노트 칩을 누르면 그 개념 설명으로 이동한다.
    public partial class RevisionHistoryViewModel : PageViewModelBase
    {
        public List<RevisionModel> Revisions => Host.Revisions.All;

        public string CurrentVersionText => Host.Revisions.Current.VersionText;

        public RevisionHistoryViewModel()
        {
            Title = "Revision History";
        }

        [RelayCommand]
        private void OpenStudy(StudyNote note) => Host.Navigator.Go(PageRequest.Study(note.Id));
    }
}
