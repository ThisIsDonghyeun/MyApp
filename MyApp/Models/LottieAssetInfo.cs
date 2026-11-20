namespace MyApp.Models
{
    // Lottie 애니메이션 하나 (LottieLibrary).
    //   ResourceKey: XAML 에서 {StaticResource 키} 로 쓸 수 있는 이름 (없으면 경로를 직접)
    //   OnColor: 흰 선 아이콘이라 색 바탕 위에 보여야 함 (메뉴 아이콘)
    public record LottieAssetInfo(string Key, string Name, string Category, string Hint, string Path, string? ResourceKey, bool OnColor)
    {
        public string FileName => Path.Substring(Path.IndexOf("Assets/", StringComparison.Ordinal));

        // 복사용 XAML
        public string Xaml => ResourceKey != null
            ? $"<lottie:LottieAnimationView Style=\"{{StaticResource LottieLoop}}\" Width=\"64\" Height=\"64\"\n    ResourcePath=\"{{StaticResource {ResourceKey}}}\" />"
            : $"<lottie:LottieAnimationView Style=\"{{StaticResource LottieLoop}}\" Width=\"48\" Height=\"48\"\n    ResourcePath=\"{Path}\" />";
    }
}
