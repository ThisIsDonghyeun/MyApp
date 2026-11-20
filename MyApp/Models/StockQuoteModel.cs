namespace MyApp.Models
{
    // 미국 주식 시세 한 종목 (StockService 가 API 응답으로 만들어 준다)
    public class StockQuoteModel
    {
        public string Symbol { get; set; } = string.Empty;   // 티커 (AAPL)
        public string Name { get; set; } = string.Empty;     // 회사 이름 (Apple Inc.)
        public string Currency { get; set; } = "USD";

        public double Price { get; set; }            // 정규장 가격
        public double PreviousClose { get; set; }    // 전일 종가
        public double DayHigh { get; set; }
        public double DayLow { get; set; }

        // 정규장 시세 기준 시각 (내 PC 시간대)
        public DateTime MarketTime { get; set; }

        // 오늘 정규장 5분 간격 가격 (작은 그래프용)
        public List<double> IntradayPrices { get; set; } = new List<double>();

        // 장외 거래 (정규장 시작 전 = 프리마켓, 끝난 뒤 = 애프터마켓). 없으면 null
        public ExtendedSession? Extended { get; set; }

        public bool HasExtended => Extended != null;

        public double Change => Price - PreviousClose;
        public double ChangePercent => PreviousClose == 0 ? 0 : Change / PreviousClose * 100;
        public bool IsUp => Change >= 0;

        public string PriceText => $"${Price:#,0.00}";
        public string ChangeText => $"{(IsUp ? "▲" : "▼")} {Math.Abs(Change):0.00}";
        public string ChangePercentText => $"{(IsUp ? "+" : "")}{ChangePercent:0.00}%";
        public string DayRangeText => $"고 {DayHigh:0.00} / 저 {DayLow:0.00}";
        public string MarketTimeText => $"{MarketTime:MM'/'dd HH:mm} 기준";

        // 마우스를 올렸을 때 보여줄 설명
        public string DetailText
        {
            get
            {
                string text = $"{DayRangeText}\n정규장 {MarketTimeText}";
                if (Extended != null)
                    text += $"\n{Extended.Label} {Extended.Time:MM'/'dd HH:mm} 기준";
                return text;
            }
        }
    }

    // 프리마켓 / 애프터마켓 가격 (정규장 가격 대비 등락)
    public class ExtendedSession
    {
        public string Label { get; set; } = string.Empty;   // "프리" / "애프터"
        public double Price { get; set; }
        public double BasePrice { get; set; }                // 비교 기준 = 정규장 가격
        public DateTime Time { get; set; }

        public double Change => Price - BasePrice;
        public double ChangePercent => BasePrice == 0 ? 0 : Change / BasePrice * 100;
        public bool IsUp => Change >= 0;

        // 예) 애프터 $348.91 +0.11%
        public string Text => $"{Label} ${Price:#,0.00} {(IsUp ? "+" : "")}{ChangePercent:0.00}%";
    }
}