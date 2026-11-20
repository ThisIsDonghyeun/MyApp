using CommunityToolkit.Mvvm.ComponentModel;
using MyApp.Models;
using MyApp.Services;
using System.Windows.Threading;

namespace MyApp.Core
{
    // 날씨를 주기적으로 받아오는 백그라운드 스레드 (PeriodicUpdater 상속).
    // AppHost(싱글톤)가 Start() 될 때 같이 시작된다.
    public class WeatherUpdater : PeriodicUpdater
    {
        public WeatherService Service { get; }
        public SettingsStore Settings { get; }

        // 화면이 바인딩하는 날씨 상태 (UI 스레드에서만 바뀜)
        public WeatherState State { get; } = new WeatherState();

        protected override int IntervalMinutes => Settings.Current.Weather.RefreshMinutes;

        public WeatherUpdater(WeatherService service, SettingsStore settings, Dispatcher uiDispatcher)
            : base("MyApp.WeatherThread", uiDispatcher)
        {
            Service = service;
            Settings = settings;
        }

        protected override bool Update()
        {
            WeatherLocation location = Settings.Current.Weather.Location;
            Ui.BeginInvoke(() => State.IsLoading = true);

            try
            {
                WeatherModel weather = Service.GetCurrent(location);
                AppHost.Instance.Log.Write("Weather", $"날씨 업데이트: {location.Name} {weather.TemperatureText} {weather.Description}");
                Ui.BeginInvoke(() => State.Apply(weather));
                return true;
            }
            catch (Exception ex)
            {
                AppHost.Instance.Log.Error("Weather", $"날씨 업데이트 실패 ({location.Name})", ex);
                Ui.BeginInvoke(() => State.Fail("날씨를 가져오지 못했습니다. 1분 뒤 다시 시도합니다."));
                return false;
            }
        }
    }

    public partial class WeatherState : ObservableObject
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasWeather))]
        private WeatherModel? _current;

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public bool HasWeather => Current != null;

        public void Apply(WeatherModel weather)
        {
            Current = weather;
            ErrorMessage = string.Empty;
            IsLoading = false;
        }

        public void Fail(string message)
        {
            ErrorMessage = message;
            IsLoading = false;
        }
    }
}