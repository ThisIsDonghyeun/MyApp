using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;

namespace MyApp.ViewModels
{
    // 설정 화면의 "날씨" 부분: 지역 검색 → 선택 → 적용, 업데이트 간격
    public partial class WeatherSettingsEditor : ObservableObject
    {
        private static AppHost Host => AppHost.Instance;

        // 검색어 (영문 또는 정식 한글 이름: Seoul, 수원시)
        [ObservableProperty]
        private string _query = string.Empty;

        [ObservableProperty]
        private WeatherLocation? _selectedLocation;

        [ObservableProperty]
        private string _message = string.Empty;

        [ObservableProperty]
        private bool _isSearching;

        [ObservableProperty]
        private int _refreshMinutes;

        public ObservableCollection<WeatherLocation> Results { get; } = new ObservableCollection<WeatherLocation>();

        public List<int> RefreshOptions { get; } = new List<int> { 5, 10, 30, 60 };

        public string CurrentLocationText => Host.Settings.Current.Weather.Location.DisplayName;

        public WeatherSettingsEditor()
        {
            RefreshMinutes = Host.Settings.Current.Weather.RefreshMinutes;
        }

        [RelayCommand]
        private void Search()
        {
            string query = Query.Trim();
            if (query.Length == 0)
                return;

            IsSearching = true;
            Message = string.Empty;

            // API 호출은 작업 스레드에서
            Host.Worker.Run(() => Host.WeatherApi.SearchLocations(query), list =>
            {
                IsSearching = false;
                Results.Clear();
                foreach (WeatherLocation location in list)
                    Results.Add(location);

                SelectedLocation = Results.FirstOrDefault();
                if (Results.Count == 0)
                    Message = "검색 결과가 없습니다. 영문(Seoul) 또는 정식 이름(수원시)으로 찾아보세요.";
            },
            ex =>
            {
                IsSearching = false;
                Message = "검색하지 못했습니다: " + ex.Message;
            });
        }

        // 고른 지역/간격 저장 → 날씨 스레드에 바로 다시 받으라고 알림
        [RelayCommand]
        private void Apply()
        {
            string before = Host.Settings.Current.Weather.Location.DisplayName;
            if (SelectedLocation != null)
                Host.Settings.Current.Weather.Location = SelectedLocation;

            Host.Settings.Current.Weather.RefreshMinutes = RefreshMinutes;
            Host.Settings.Save();
            Host.Log.Write("Settings", $"날씨 지역 변경: {before} → {Host.Settings.Current.Weather.Location.DisplayName} (간격 {RefreshMinutes}분)");
            Host.Weather.RefreshNow();

            OnPropertyChanged(nameof(CurrentLocationText));
            Message = string.Empty;
            Host.Toast.Enqueue("날씨 설정을 저장했습니다");
        }
    }
}