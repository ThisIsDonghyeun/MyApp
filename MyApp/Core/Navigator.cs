using MyApp.ViewModels;

namespace MyApp.Core
{
    // 화면 전환 담당. 어디서든 AppHost.Instance.Navigator.Go(...) 로 화면을 바꾼다.
    public class Navigator
    {
        public PageViewModelBase? Current { get; private set; }

        // MainWindowViewModel 이 듣고 있다가 화면을 바꿔 끼운다
        public event Action<PageViewModelBase>? Navigated;

        public void Go(PageRequest request)
        {
            Current?.OnLeave();

            PageViewModelBase page = AppHost.Instance.Pages.Create(request);
            Current = page;
            AppHost.Instance.Log.Write("Page", $"화면 이동: {page.Title}");
            Navigated?.Invoke(page);
            page.Load();
        }
    }

    // 여러 화면이 같이 알아야 하는 변화 알림
    public class AppEvents
    {
        // 항목이 추가되거나 기록 수가 바뀜 → 메뉴/대시보드 새로고침
        public event Action? TopicsChanged;

        public void RaiseTopicsChanged() => TopicsChanged?.Invoke();

        // 용어 사전이 바뀜 → 검색창 바로 찾기 새로고침
        public event Action? GlossaryChanged;

        public void RaiseGlossaryChanged() => GlossaryChanged?.Invoke();
    }
}
