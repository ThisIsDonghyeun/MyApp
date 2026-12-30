using System.IO;

namespace MyApp.Core
{
    // 앱 데이터가 저장되는 폴더/파일 위치
    // (기본: C:\Users\<사용자>\AppData\Local\MyApp)
    public class AppPaths
    {
        public string RootFolder { get; }
        public string ImageFolder { get; }
        public string DatabaseFile { get; }
        public string SettingsFile { get; }
        public string LogFolder { get; }

        // 3D 뷰어에 올린 STL 파일
        public string ModelFolder { get; }

        // AI 공부 도우미가 쓰는 언어 모델 파일(GGUF, 수 GB)
        public string AiModelFolder { get; }

        public AppPaths()
        {
            RootFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyApp");
            ImageFolder = Path.Combine(RootFolder, "Images");
            DatabaseFile = Path.Combine(RootFolder, "myapp.db");
            SettingsFile = Path.Combine(RootFolder, "settings.json");
            LogFolder = Path.Combine(RootFolder, "Logs");
            ModelFolder = Path.Combine(RootFolder, "Models3D");
            AiModelFolder = Path.Combine(RootFolder, "AiModels");

            Directory.CreateDirectory(ImageFolder);
        }
    }
}
