using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;

namespace MyApp.ViewModels
{
    // 대시보드 위젯 카드의 공통 부분 (크기, 순서). 모양은 Themes/Widgets.xaml
    public abstract class WidgetViewModel : ObservableObject
    {
        public const double SmallWidth = 280;
        public const double WideWidth = 576;   // 작은 카드 2장 + 사이 여백

        public WidgetModel Widget { get; }

        public double CardWidth => Widget.IsWide ? WideWidth : SmallWidth;
        public bool IsWide => Widget.IsWide;

        // API 위젯(날씨/주식)은 상단 오른쪽 영역에 고정 크기로 표시 → 크기 변경 없음
        public virtual bool IsApiWidget => false;
        public bool CanResize => !IsApiWidget;

        protected WidgetViewModel(WidgetModel widget)
        {
            Widget = widget;
        }

        public void ToggleSize()
        {
            Widget.IsWide = !Widget.IsWide;
            OnPropertyChanged(nameof(CardWidth));
            OnPropertyChanged(nameof(IsWide));
            OnSizeChanged();
        }

        protected virtual void OnSizeChanged() { }
    }

    // 공부 항목 위젯: 최근 기록 3개
    public class TopicWidgetViewModel : WidgetViewModel
    {
        public TopicModel Topic { get; }
        public List<EntryModel> RecentEntries { get; }

        public bool HasRecent => RecentEntries.Count > 0;

        // 최근 기록 중 첫 번째 이미지 (넓은 카드일 때 오른쪽에 보여줌)
        public string? LatestImagePath => RecentEntries.FirstOrDefault(e => e.HasImage)?.ImagePath;

        public bool ShowImage => Widget.IsWide && LatestImagePath != null;

        public TopicWidgetViewModel(WidgetModel widget, TopicModel topic, List<EntryModel> recentEntries)
            : base(widget)
        {
            Topic = topic;
            RecentEntries = recentEntries;
        }

        protected override void OnSizeChanged() => OnPropertyChanged(nameof(ShowImage));
    }

    // 미국 주식 위젯: StockUpdater 스레드가 갱신하는 State 를 그대로 보여준다
    public partial class StockWidgetViewModel : WidgetViewModel
    {
        public StockState Stocks => AppHost.Instance.Stocks.State;

        public StockWidgetViewModel(WidgetModel widget)
            : base(widget)
        {
        }

        public override bool IsApiWidget => true;

        [RelayCommand]
        private void Refresh() => AppHost.Instance.Stocks.RefreshNow();
    }

    // 날씨 위젯: WeatherUpdater 스레드가 갱신하는 State 를 그대로 보여준다
    public partial class WeatherWidgetViewModel : WidgetViewModel
    {
        public WeatherState Weather => AppHost.Instance.Weather.State;

        // 카드에는 짧은 이름(천안시), 툴팁에는 전체(천안시, 충청남도, 대한민국)
        public string LocationName => AppHost.Instance.Settings.Current.Weather.Location.Name;
        public string LocationFullName => AppHost.Instance.Settings.Current.Weather.Location.DisplayName;

        public WeatherWidgetViewModel(WidgetModel widget)
            : base(widget)
        {
        }

        public override bool IsApiWidget => true;

        [RelayCommand]
        private void Refresh() => AppHost.Instance.Weather.RefreshNow();
    }
}