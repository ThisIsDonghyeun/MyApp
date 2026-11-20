using CommunityToolkit.Mvvm.ComponentModel;
using MyApp.Models;
using MyApp.Services;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace MyApp.Core
{
    // 설정한 티커들의 시세를 주기적으로 받아오는 백그라운드 스레드 (PeriodicUpdater 상속).
    // AppHost(싱글톤)가 Start() 될 때 같이 시작된다.
    public class StockUpdater : PeriodicUpdater
    {
        public StockService Service { get; }
        public SettingsStore Settings { get; }

        // 화면이 바인딩하는 시세 상태 (UI 스레드에서만 바뀜)
        public StockState State { get; } = new StockState();

        protected override int IntervalMinutes => Settings.Current.Stocks.RefreshMinutes;

        public StockUpdater(StockService service, SettingsStore settings, Dispatcher uiDispatcher)
            : base("MyApp.StockThread", uiDispatcher)
        {
            Service = service;
            Settings = settings;
        }

        protected override bool Update()
        {
            List<string> symbols = Settings.Current.Stocks.Symbols.ToList();
            Ui.BeginInvoke(() => State.IsLoading = true);

            var quotes = new List<StockQuoteModel>();
            var failed = new List<string>();
            foreach (string symbol in symbols)
            {
                try
                {
                    quotes.Add(Service.GetQuote(symbol));
                }
                catch
                {
                    // 없는 티커 / 네트워크 오류 → 이 종목만 건너뜀
                    failed.Add(symbol);
                }
            }

            AppHost.Instance.Log.Write("Stock", failed.Count == 0
                ? $"시세 업데이트: {string.Join(", ", quotes.Select(q => $"{q.Symbol} {q.PriceText}"))}"
                : $"시세 업데이트: 성공 {quotes.Count}개, 실패 {string.Join(", ", failed)}");
            Ui.BeginInvoke(() => State.Apply(quotes, failed));

            // 전부 실패(네트워크 등)면 재시도. 일부 티커만 없는 경우는 정상으로 봄
            return symbols.Count == 0 || quotes.Count > 0;
        }
    }

    public partial class StockState : ObservableObject
    {
        public ObservableCollection<StockQuoteModel> Quotes { get; } = new ObservableCollection<StockQuoteModel>();

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        [ObservableProperty]
        private string _updatedText = string.Empty;

        [ObservableProperty]
        private bool _hasQuotes;

        public void Apply(List<StockQuoteModel> quotes, List<string> failedSymbols)
        {
            Quotes.Clear();
            foreach (StockQuoteModel quote in quotes)
                Quotes.Add(quote);

            HasQuotes = Quotes.Count > 0;
            ErrorMessage = failedSymbols.Count > 0 ? $"가져오지 못한 티커: {string.Join(", ", failedSymbols)}" : string.Empty;
            UpdatedText = $"{DateTime.Now:HH:mm} 업데이트";
            IsLoading = false;
        }
    }
}