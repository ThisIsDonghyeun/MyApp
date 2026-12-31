using CommunityToolkit.Mvvm.ComponentModel;
using MyApp.Core;

namespace MyApp.ViewModels
{
    // 메인 화면 가운데에 들어가는 페이지들의 공통 부모
    public abstract partial class PageViewModelBase : ObservableObject
    {
        [ObservableProperty]
        private string _title = string.Empty;

        protected static AppHost Host => AppHost.Instance;

        // Lite Mode (작은 창) 로 열린 화면인지. 모드를 바꾸면 화면을 새로 만들어 열기 때문에 만들 때 한 번만 읽으면 된다
        // → 화면(XAML)에서 넓은 줄 · 편집 버튼을 숨기는 데 쓴다
        public bool IsLite { get; } = AppHost.Instance.Settings.Current.Window.CompactMode;

        // 입력/수정/삭제 전에 호출: 로그인되어 있지 않으면 로그인 팝업
        protected static Task<bool> EnsureLoginAsync() => Host.Auth.EnsureLoggedInAsync();

        // 화면이 열린 직후 호출 (데이터 불러오기)
        public virtual void Load() { }

        // 다른 화면으로 넘어가기 직전 호출
        public virtual void OnLeave() { }
    }
}
