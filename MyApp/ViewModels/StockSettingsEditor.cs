using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyApp.Core;
using System.Text.RegularExpressions;

namespace MyApp.ViewModels
{
    // 설정 화면의 "미국 주식" 부분: 티커 목록, 업데이트 간격
    public partial class StockSettingsEditor : ObservableObject
    {
        public const int MaxSymbols = 10;

        // 티커 모양: 영문/숫자와 . - ^ (예: AAPL, BRK-B, ^GSPC)
        private static readonly Regex SymbolPattern = new Regex(@"^[A-Z0-9\.\-\^=]{1,12}$");

        private static AppHost Host => AppHost.Instance;

        // 쉼표나 띄어쓰기로 구분해서 입력 (AAPL, MSFT, NVDA)
        [ObservableProperty]
        private string _symbolsText = string.Empty;

        [ObservableProperty]
        private int _refreshMinutes;

        [ObservableProperty]
        private string _message = string.Empty;

        public List<int> RefreshOptions { get; } = new List<int> { 1, 5, 10, 30 };

        // 가져오지 못한 티커 등 실제 조회 결과 (주식 스레드가 갱신)
        public StockState Status => Host.Stocks.State;

        public StockSettingsEditor()
        {
            SymbolsText = string.Join(", ", Host.Settings.Current.Stocks.Symbols);
            RefreshMinutes = Host.Settings.Current.Stocks.RefreshMinutes;
        }

        [RelayCommand]
        private void Apply()
        {
            List<string> symbols = SymbolsText
                .Split(new[] { ',', ' ', ';', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();

            List<string> wrong = symbols.Where(s => !SymbolPattern.IsMatch(s)).ToList();
            if (wrong.Count > 0)
            {
                Message = $"티커 형식이 아닙니다: {string.Join(", ", wrong)}";
                return;
            }
            if (symbols.Count > MaxSymbols)
            {
                Message = $"티커는 {MaxSymbols}개까지 넣을 수 있습니다.";
                return;
            }

            Host.Settings.Current.Stocks.Symbols = symbols;
            Host.Settings.Current.Stocks.RefreshMinutes = RefreshMinutes;
            Host.Settings.Save();
            Host.Log.Write("Settings", $"주식 티커 변경: {string.Join(", ", symbols)} (간격 {RefreshMinutes}분)");
            Host.Stocks.RefreshNow();

            SymbolsText = string.Join(", ", symbols);
            Message = string.Empty;
            Host.Toast.Enqueue("주식 설정을 저장했습니다");
        }
    }
}