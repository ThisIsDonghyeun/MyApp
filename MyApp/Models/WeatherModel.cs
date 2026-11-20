using System.Globalization;

namespace MyApp.Models
{
    // 현재 날씨 한 건 (WeatherService 가 API 응답으로 만들어 준다)
    public class WeatherModel
    {
        public string LocationName { get; set; } = string.Empty;

        public double Temperature { get; set; }
        public double ApparentTemperature { get; set; }   // 체감 온도
        public double TemperatureMax { get; set; }        // 오늘 최고
        public double TemperatureMin { get; set; }        // 오늘 최저
        public int Humidity { get; set; }                 // 습도 %
        public double WindSpeed { get; set; }             // 바람 km/h

        // WMO 날씨 코드 (0 맑음, 61 비 ...)
        public int WeatherCode { get; set; }
        public bool IsDay { get; set; }

        public DateTime UpdatedAt { get; set; }

        // 오늘 포함 7일 예보
        public List<DailyForecast> Daily { get; set; } = new List<DailyForecast>();

        public string Description => WeatherCodeInfo.Describe(WeatherCode);
        public string IconKind => WeatherCodeInfo.Icon(WeatherCode, IsDay);

        public string TemperatureText => $"{Temperature:0}°";
        public string HighLowText => $"최고 {TemperatureMax:0}° / 최저 {TemperatureMin:0}°";
        public string FeelsLikeText => $"체감 {ApparentTemperature:0}°";
        public string HumidityText => $"습도 {Humidity}%";
        public string WindText => $"바람 {WindSpeed:0.#} km/h";
        public string UpdatedText => $"{UpdatedAt:HH:mm} 업데이트";
    }

    // 하루 예보 (7일 예보의 한 칸)
    public class DailyForecast
    {
        private static readonly CultureInfo Korean = new CultureInfo("ko-KR");

        public DateTime Date { get; set; }
        public int WeatherCode { get; set; }
        public double TemperatureMax { get; set; }
        public double TemperatureMin { get; set; }
        public int? PrecipitationChance { get; set; }   // 강수 확률 %

        public bool IsToday => Date.Date == DateTime.Today;
        public string DayText => IsToday ? "오늘" : Date.ToString("ddd", Korean);   // 오늘 / 목 / 금 ...
        public string DateText => Date.ToString("M'/'d");
        public string Description => WeatherCodeInfo.Describe(WeatherCode);
        public string IconKind => WeatherCodeInfo.Icon(WeatherCode, true);
        public string MaxText => $"{TemperatureMax:0}°";
        public string MinText => $"{TemperatureMin:0}°";
        public string PrecipitationText => PrecipitationChance is int p && p > 0 ? $"{p}%" : string.Empty;
    }

    // 날씨를 볼 지역 (설정에 저장)
    public class WeatherLocation
    {
        public string Name { get; set; } = "서울특별시";
        public string Admin1 { get; set; } = string.Empty;   // 도/시
        public string Country { get; set; } = "대한민국";
        public double Latitude { get; set; } = 37.566;
        public double Longitude { get; set; } = 126.9784;

        public string DisplayName => string.IsNullOrEmpty(Admin1) || Admin1 == Name
            ? $"{Name}, {Country}"
            : $"{Name}, {Admin1}, {Country}";

        public override string ToString() => DisplayName;
    }

    // WMO 날씨 코드 → 설명 / 아이콘 (MaterialDesign PackIcon 이름)
    public static class WeatherCodeInfo
    {
        public static string Describe(int code) => code switch
        {
            0 => "맑음",
            1 => "대체로 맑음",
            2 => "구름 조금",
            3 => "흐림",
            45 or 48 => "안개",
            51 or 53 or 55 => "이슬비",
            56 or 57 => "어는 이슬비",
            61 or 63 => "비",
            65 => "강한 비",
            66 or 67 => "어는 비",
            71 or 73 => "눈",
            75 => "많은 눈",
            77 => "싸락눈",
            80 or 81 => "소나기",
            82 => "강한 소나기",
            85 or 86 => "소낙눈",
            95 => "뇌우",
            96 or 99 => "우박을 동반한 뇌우",
            _ => "알 수 없음",
        };

        public static string Icon(int code, bool isDay) => code switch
        {
            0 or 1 => isDay ? "WeatherSunny" : "WeatherNight",
            2 => isDay ? "WeatherPartlyCloudy" : "WeatherNightPartlyCloudy",
            3 => "WeatherCloudy",
            45 or 48 => "WeatherFog",
            51 or 53 or 55 or 61 or 63 or 80 or 81 => "WeatherRainy",
            65 or 82 => "WeatherPouring",
            56 or 57 or 66 or 67 => "WeatherSnowyRainy",
            71 or 73 or 75 or 77 or 85 or 86 => "WeatherSnowy",
            95 => "WeatherLightning",
            96 or 99 => "WeatherHail",
            _ => "WeatherCloudy",
        };
    }
}