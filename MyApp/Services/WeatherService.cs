using MyApp.Models;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace MyApp.Services
{
    // 날씨 API 호출 담당 (Open-Meteo: 무료, API 키 필요 없음)
    //   https://open-meteo.com
    // 메서드는 동기 방식 → 백그라운드 스레드(WeatherUpdater, WorkThread)에서만 부른다.
    public class WeatherService
    {
        private const string ForecastUrl = "https://api.open-meteo.com/v1/forecast";
        private const string GeocodingUrl = "https://geocoding-api.open-meteo.com/v1/search";

        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        // 현재 날씨 + 오늘 포함 7일 예보
        public WeatherModel GetCurrent(WeatherLocation location)
        {
            string url = string.Format(CultureInfo.InvariantCulture,
                "{0}?latitude={1}&longitude={2}" +
                "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=7",
                ForecastUrl, location.Latitude, location.Longitude);

            using JsonDocument doc = JsonDocument.Parse(Download(url));
            JsonElement current = doc.RootElement.GetProperty("current");
            JsonElement daily = doc.RootElement.GetProperty("daily");

            var weather = new WeatherModel
            {
                LocationName = location.Name,
                Temperature = current.GetProperty("temperature_2m").GetDouble(),
                ApparentTemperature = current.GetProperty("apparent_temperature").GetDouble(),
                Humidity = current.GetProperty("relative_humidity_2m").GetInt32(),
                WindSpeed = current.GetProperty("wind_speed_10m").GetDouble(),
                WeatherCode = current.GetProperty("weather_code").GetInt32(),
                IsDay = current.GetProperty("is_day").GetInt32() == 1,
                TemperatureMax = daily.GetProperty("temperature_2m_max")[0].GetDouble(),
                TemperatureMin = daily.GetProperty("temperature_2m_min")[0].GetDouble(),
                UpdatedAt = DateTime.Now,
            };

            JsonElement days = daily.GetProperty("time");
            for (int i = 0; i < days.GetArrayLength(); i++)
            {
                JsonElement chance = daily.GetProperty("precipitation_probability_max")[i];
                weather.Daily.Add(new DailyForecast
                {
                    Date = DateTime.Parse(days[i].GetString()!, CultureInfo.InvariantCulture),
                    WeatherCode = daily.GetProperty("weather_code")[i].GetInt32(),
                    TemperatureMax = daily.GetProperty("temperature_2m_max")[i].GetDouble(),
                    TemperatureMin = daily.GetProperty("temperature_2m_min")[i].GetDouble(),
                    PrecipitationChance = chance.ValueKind == JsonValueKind.Number ? chance.GetInt32() : null,
                });
            }

            return weather;
        }

        // 지역 이름으로 검색 (영문 또는 정식 한글 이름: "Seoul", "수원시")
        public List<WeatherLocation> SearchLocations(string name)
        {
            string url = $"{GeocodingUrl}?name={Uri.EscapeDataString(name)}&count=10&language=ko&format=json";

            using JsonDocument doc = JsonDocument.Parse(Download(url));
            var list = new List<WeatherLocation>();
            if (!doc.RootElement.TryGetProperty("results", out JsonElement results))
                return list;

            foreach (JsonElement item in results.EnumerateArray())
            {
                list.Add(new WeatherLocation
                {
                    Name = item.GetProperty("name").GetString() ?? string.Empty,
                    Admin1 = item.TryGetProperty("admin1", out JsonElement admin) ? admin.GetString() ?? string.Empty : string.Empty,
                    Country = item.TryGetProperty("country", out JsonElement country) ? country.GetString() ?? string.Empty : string.Empty,
                    Latitude = item.GetProperty("latitude").GetDouble(),
                    Longitude = item.GetProperty("longitude").GetDouble(),
                });
            }
            return list;
        }

        private static string Download(string url) => Http.GetStringAsync(url).GetAwaiter().GetResult();
    }
}