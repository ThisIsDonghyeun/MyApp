using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;

namespace MyApp.ViewModels
{
    // Lite Mode 전용 화면 (Views/LiteShellView)
    //  - 탭 두 개: Upload Assistant (AI 공부 관리: 파일 → 기록) / Answering Assistant (AI 공부 도우미: 찾기 · 답)
    //  - 두 화면은 Lite Mode 를 켤 때 한 번 만들어 두고 탭을 오가도 그대로 둔다 (쓰던 답 · 넣던 파일 유지)
    //  - 그 밖의 화면으로 가면(예: [기록 보기]) "자세히" 화면으로 위에 밀려 들어오고, [뒤로] 로 닫는다
    // 탭이 바뀌는 미끄러짐 애니메이션은 View(LiteShellView.xaml.cs) 의 일
    public partial class LiteShellViewModel : ObservableObject
    {
        public const int UploadTab = 0;
        public const int AnswerTab = 1;

        [ObservableProperty]
        private PageViewModelBase? _upload;

        [ObservableProperty]
        private PageViewModelBase? _answer;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsUploadSelected), nameof(IsAnswerSelected))]
        private int _selectedTab = UploadTab;

        // 탭 버튼(RadioButton) 의 IsChecked 와 묶인다
        public bool IsUploadSelected
        {
            get => SelectedTab == UploadTab;
            set { if (value) SelectedTab = UploadTab; }
        }

        public bool IsAnswerSelected
        {
            get => SelectedTab == AnswerTab;
            set { if (value) SelectedTab = AnswerTab; }
        }

        // 위에 덮이는 "자세히" 화면 (없으면 null)
        [ObservableProperty]
        private PageViewModelBase? _detail;

        private static AppHost Host => AppHost.Instance;

        // Lite Mode 를 켤 때: 두 화면을 새로 만든다 (페이지의 IsLite 가 이때 true 로 읽힌다)
        public void Open()
        {
            Close();
            Upload = Host.Pages.Create(PageRequest.StudyManageAi());
            Answer = Host.Pages.Create(PageRequest.StudyAi());
            Upload.Load();
            Answer.Load();
            SelectedTab = UploadTab;
        }

        // Lite Mode 를 끌 때: 하던 일(AI 답 쓰기 등) 멈추고 비운다
        public void Close()
        {
            Upload?.OnLeave();
            Answer?.OnLeave();
            Upload = null;
            Answer = null;
            Detail = null;
        }

        public void ShowDetail(PageViewModelBase page) => Detail = page;

        // [뒤로]: View 가 밀어내는 애니메이션을 끝낸 뒤 부른다
        [RelayCommand]
        private void CloseDetail()
        {
            Detail?.OnLeave();
            Detail = null;
        }
    }
}
