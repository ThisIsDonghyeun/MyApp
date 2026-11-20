using MyApp.Models;
using System.Net.Http;
using System.Text.Json;

namespace MyApp.Services
{
    // 미국 주식 시세 API 호출 담당 (Yahoo Finance 차트 API: API 키 필요 없음)
    // 메서드는 동기 방식 → 백그라운드 스레드(StockUpdater)에서만 부른다.
    public class StockService
    {
        // includePrePost=true → 프리마켓/애프터마켓 거래까지 포함해서 받음
        private const string ChartUrl = "https://query1.finance.yahoo.com/v8/finance/chart/";
        private const string ChartQuery = "?range=1d&interval=5m&includePrePost=true";

        private static readonly HttpClient Http = CreateClient();

        // 티커 하나의 시세 (+ 장외 가격, 정규장 5분 간격 가격). 없는 티커면 예외.
        public StockQuoteModel GetQuote(string symbol)
        {
            string json = Http.GetStringAsync(ChartUrl + Uri.EscapeDataString(symbol) + ChartQuery).GetAwaiter().GetResult();

            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement result = doc.RootElement.GetProperty("chart").GetProperty("result")[0];
            JsonElement meta = result.GetProperty("meta");

            var quote = new StockQuoteModel
            {
                Symbol = meta.GetProperty("symbol").GetString() ?? symbol,
                Name = ReadString(meta, "shortName") ?? ReadString(meta, "longName") ?? symbol,
                Currency = ReadString(meta, "currency") ?? "USD",
                Price = ReadDouble(meta, "regularMarketPrice"),
                PreviousClose = ReadDouble(meta, "chartPreviousClose", ReadDouble(meta, "previousClose")),
                DayHigh = ReadDouble(meta, "regularMarketDayHigh"),
                DayLow = ReadDouble(meta, "regularMarketDayLow"),
                MarketTime = ToLocal(meta.GetProperty("regularMarketTime").GetInt64()),
            };

            ReadCandles(result, meta, quote);
            return quote;
        }

        // 5분 봉을 시간대별로 나눈다: 정규장 → 그래프, 마지막이 장외면 → 프리/애프터 가격
        private static void ReadCandles(JsonElement result, JsonElement meta, StockQuoteModel quote)
        {
            if (!result.TryGetProperty("timestamp", out JsonElement times)
                || !result.TryGetProperty("indicators", out JsonElement indicators)
                || !indicators.GetProperty("quote")[0].TryGetProperty("close", out JsonElement closes))
                return;

            // 정규장 시작/끝 (Unix 초)
            long regularStart = long.MinValue;
            long regularEnd = long.MaxValue;
            if (meta.TryGetProperty("currentTradingPeriod", out JsonElement period)
                && period.TryGetProperty("regular", out JsonElement regular))
            {
                regularStart = regular.GetProperty("start").GetInt64();
                regularEnd = regular.GetProperty("end").GetInt64();
            }

            long lastTime = 0;
            double lastPrice = 0;
            int count = Math.Min(times.GetArrayLength(), closes.GetArrayLength());
            for (int i = 0; i < count; i++)
            {
                if (closes[i].ValueKind != JsonValueKind.Number)
                    continue;

                long time = times[i].GetInt64();
                double price = closes[i].GetDouble();

                if (time >= regularStart && time < regularEnd)
                    quote.IntradayPrices.Add(price);

                lastTime = time;
                lastPrice = price;
            }

            // 가장 최근 거래가 정규장 밖이면 장외 가격으로 표시 (지수처럼 장외 거래가 없는 종목은 제외)
            bool hasExtendedHours = meta.TryGetProperty("hasPrePostMarketData", out JsonElement flag) && flag.ValueKind == JsonValueKind.True;
            string? label = !hasExtendedHours ? null
                : lastTime >= regularEnd ? "애프터"
                : lastTime > 0 && lastTime < regularStart ? "프리"
                : null;
            if (label != null)
            {
                quote.Extended = new ExtendedSession
                {
                    Label = label,
                    Price = lastPrice,
                    BasePrice = quote.Price,
                    Time = ToLocal(lastTime),
                };
            }
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            // 브라우저 정보가 없으면 거부하는 경우가 있어 넣어 준다
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) MyApp");
            return client;
        }

        private static DateTime ToLocal(long unixSeconds) => DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime;

        private static string? ReadString(JsonElement element, string name)
            => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static double ReadDouble(JsonElement element, string name, double fallback = 0)
            => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : fallback;
    }
}