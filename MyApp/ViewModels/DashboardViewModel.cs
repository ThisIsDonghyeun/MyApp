using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using MyApp.Models;
using System.Collections.ObjectModel;

namespace MyApp.ViewModels
{
    // 대시보드: 내가 고른 항목들을 위젯 카드로 보여준다.
    // [편집] 모드에서 위젯 추가/삭제, 순서 이동, 크기(1칸/2칸) 변경.
    public partial class DashboardViewModel : PageViewModelBase
    {
        // 아래쪽 영역: 작업물(공부 항목) 위젯
        public ObservableCollection<WidgetViewModel> Widgets { get; } = new ObservableCollection<WidgetViewModel>();

        // 상단 오른쪽 영역: API 서비스로 받는 위젯 (날씨, 주식)
        public ObservableCollection<WidgetViewModel> ApiWidgets { get; } = new ObservableCollection<WidgetViewModel>();

        // 위젯으로 추가할 수 있는 항목 목록 (편집 모드 콤보박스)
        public ObservableCollection<TopicModel> AvailableTopics { get; } = new ObservableCollection<TopicModel>();

        // 상단 요약 숫자
        public DashboardSummary Summary { get; } = new DashboardSummary();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EditButtonText))]
        private bool _isEditMode;

        [ObservableProperty]
        private TopicModel? _topicToAdd;

        [ObservableProperty]
        private bool _isEmpty;

        [ObservableProperty]
        private bool _hasApiWidgets;

        public string EditButtonText => IsEditMode ? "완료" : "편집";

        public DashboardViewModel()
        {
            Title = "Dashboard";
        }

        public override void Load()
        {
            Host.Worker.Run(DashboardData.Load, data =>
            {
                Widgets.Clear();
                ApiWidgets.Clear();
                foreach (WidgetViewModel widget in data.Widgets)
                    (widget.IsApiWidget ? ApiWidgets : Widgets).Add(widget);
                HasApiWidgets = ApiWidgets.Count > 0;

                AvailableTopics.Clear();
                foreach (TopicModel topic in data.Topics)
                    AvailableTopics.Add(topic);

                Summary.Apply(data);
                IsEmpty = Widgets.Count == 0;
            });
        }

        [RelayCommand]
        private void ToggleEdit()
        {
            IsEditMode = !IsEditMode;
        }

        [RelayCommand]
        private void AddWidget()
        {
            if (TopicToAdd == null)
                return;

            long topicId = TopicToAdd.Id;
            string topicName = TopicToAdd.FullName;
            Host.Worker.Run(() => Host.Widgets.Add(topicId), added =>
            {
                if (added)
                    Host.Log.Write("Widget", $"위젯 추가: {topicName}");
                else
                    Host.Toast.Enqueue("이미 대시보드에 있는 항목입니다");
                TopicToAdd = null;
                Load();
            });
        }

        // 날씨 위젯 추가 (하나만 가능)
        [RelayCommand]
        private void AddWeatherWidget()
        {
            Host.Worker.Run(() => Host.Widgets.AddWeather(), added =>
            {
                if (added)
                    Host.Log.Write("Widget", "위젯 추가: 날씨");
                else
                    Host.Toast.Enqueue("날씨 위젯은 이미 있습니다");
                Load();
            });
        }

        // 미국 주식 위젯 추가 (하나만 가능)
        [RelayCommand]
        private void AddStocksWidget()
        {
            Host.Worker.Run(() => Host.Widgets.AddStocks(), added =>
            {
                if (added)
                    Host.Log.Write("Widget", "위젯 추가: 미국 주식");
                else
                    Host.Toast.Enqueue("주식 위젯은 이미 있습니다");
                Load();
            });
        }

        [RelayCommand]
        private void RemoveWidget(WidgetViewModel widget)
        {
            Widgets.Remove(widget);
            ApiWidgets.Remove(widget);
            IsEmpty = Widgets.Count == 0;
            HasApiWidgets = ApiWidgets.Count > 0;
            Host.Log.Write("Widget", $"위젯 삭제: {DescribeWidget(widget)}");
            Host.Worker.Run(() => Host.Widgets.Remove(widget.Widget.Id));
        }

        [RelayCommand]
        private void MoveLeft(WidgetViewModel widget) => Move(widget, -1);

        [RelayCommand]
        private void MoveRight(WidgetViewModel widget) => Move(widget, +1);

        [RelayCommand]
        private void ToggleSize(WidgetViewModel widget)
        {
            widget.ToggleSize();
            Host.Log.Write("Widget", $"위젯 크기 변경: {DescribeWidget(widget)} → {(widget.IsWide ? "2칸" : "1칸")}");
            SaveLayout();
        }

        [RelayCommand]
        private void OpenWidget(WidgetViewModel widget)
        {
            if (widget is TopicWidgetViewModel topicWidget)
                Host.Navigator.Go(PageRequest.TopicEntries(topicWidget.Topic));
        }

        private void Move(WidgetViewModel widget, int step)
        {
            // 위젯이 들어 있는 영역 안에서만 순서 이동
            ObservableCollection<WidgetViewModel> area = widget.IsApiWidget ? ApiWidgets : Widgets;
            int from = area.IndexOf(widget);
            int to = from + step;
            if (from < 0 || to < 0 || to >= area.Count)
                return;

            area.Move(from, to);
            Host.Log.Write("Widget", $"위젯 순서 변경: {DescribeWidget(widget)} {from + 1} → {to + 1}번째");
            SaveLayout();
        }

        private static string DescribeWidget(WidgetViewModel widget) => widget switch
        {
            TopicWidgetViewModel topic => topic.Topic.FullName,
            WeatherWidgetViewModel => "날씨",
            StockWidgetViewModel => "미국 주식",
            _ => widget.Widget.Kind.ToString(),
        };

        private void SaveLayout()
        {
            // 저장 순서: API 위젯 → 작업물 위젯 (영역별로 다시 나눠 읽으므로 각 영역 안의 순서만 의미 있음)
            List<WidgetModel> layout = ApiWidgets.Concat(Widgets).Select(w => w.Widget).ToList();
            Host.Worker.Run(() => Host.Widgets.SaveLayout(layout));
        }
    }

    // 대시보드를 그리는 데 필요한 데이터 묶음 (작업 스레드에서 한 번에 읽어 온다)
    public class DashboardData
    {
        public List<WidgetViewModel> Widgets { get; } = new List<WidgetViewModel>();
        public List<TopicModel> Topics { get; private set; } = new List<TopicModel>();
        public long WeekCount { get; private set; }

        public static DashboardData Load()
        {
            AppHost host = AppHost.Instance;
            var data = new DashboardData
            {
                Topics = host.Topics.GetAll(),
                WeekCount = host.Entries.CountSince(DateTime.Today.AddDays(-7)),
            };

            foreach (WidgetModel widget in host.Widgets.GetAll())
            {
                if (widget.Kind == WidgetKind.Weather)
                {
                    data.Widgets.Add(new WeatherWidgetViewModel(widget));
                    continue;
                }

                if (widget.Kind == WidgetKind.Stocks)
                {
                    data.Widgets.Add(new StockWidgetViewModel(widget));
                    continue;
                }

                TopicModel? topic = data.Topics.FirstOrDefault(t => t.Id == widget.TopicId);
                if (topic == null)
                    continue;

                List<EntryModel> recent = host.Entries.GetRecentByTopic(topic.Id, 3);
                data.Widgets.Add(new TopicWidgetViewModel(widget, topic, recent));
            }

            return data;
        }
    }

    // 대시보드 상단 요약 카드 숫자
    public partial class DashboardSummary : ObservableObject
    {
        [ObservableProperty]
        private int _totalEntries;

        [ObservableProperty]
        private int _topicCount;

        [ObservableProperty]
        private long _weekEntries;

        public void Apply(DashboardData data)
        {
            TotalEntries = data.Topics.Sum(t => t.EntryCount);
            TopicCount = data.Topics.Count;
            WeekEntries = data.WeekCount;
        }
    }
}
