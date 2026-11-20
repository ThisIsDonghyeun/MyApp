namespace MyApp.Models
{
    // 3D 뷰어 목록의 STL 파일 하나 (앱 폴더 Models3D 안의 파일)
    public class Model3DFileModel
    {
        public string Name { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime AddedAt { get; set; }

        public string SizeText => SizeBytes >= 1024 * 1024
            ? $"{SizeBytes / 1024d / 1024d:0.0} MB"
            : $"{Math.Max(1, SizeBytes / 1024)} KB";

        public string InfoText => $"{SizeText} · {AddedAt:MM-dd HH:mm}";
    }
}
