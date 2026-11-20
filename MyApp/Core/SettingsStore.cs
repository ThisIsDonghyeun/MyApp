using System.IO;
using MyApp.Models;
using System.Text.Json;

namespace MyApp.Core
{
    // settings.json 읽기/쓰기
    public class SettingsStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { WriteIndented = true };

        public string FilePath { get; }
        public AppSettings Current { get; private set; } = new AppSettings();

        public SettingsStore(string filePath)
        {
            FilePath = filePath;
        }

        public void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
            catch
            {
                // 파일이 깨졌으면 기본값으로 시작
                Current = new AppSettings();
            }
        }

        public void Save()
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
        }
    }
}
