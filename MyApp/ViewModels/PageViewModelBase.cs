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

        // 입력/수정/삭제 전에 호출: 로그인되어 있지 않으면 로그인 팝업
        protected static Task<bool> EnsureLoginAsync() => Host.Auth.EnsureLoggedInAsync();

        // 화면이 열린 직후 호출 (데이터 불러오기)
        public virtual void Load() { }

        // 다른 화면으로 넘어가기 직전 호출
        public virtual void OnLeave() { }
    }
}
