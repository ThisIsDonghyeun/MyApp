namespace MyApp.Models
{
    // 고를 수 있는 Lottie 아이콘 하나 (파일 이름 Key, 보여줄 이름, 분류)
    public record LottieIconInfo(string Key, string Name, string Category)
    {
        public string IconPath => $"pack://application:,,,/MyApp;component/Assets/Lottie/Menu/{Key}.json";
    }
}
