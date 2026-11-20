using System.IO;

namespace MyApp.Data
{
    // 업로드한 이미지를 앱 폴더(Images)로 복사해서 보관한다.
    // 원본 파일을 옮기거나 지워도 기록의 이미지는 남아 있도록.
    public class ImageStore
    {
        public string Folder { get; }

        public ImageStore(string folder)
        {
            Folder = folder;
        }

        // 복사한 파일의 전체 경로를 돌려준다
        public string Import(string sourceFile)
        {
            string fileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}".Substring(0, 24) + Path.GetExtension(sourceFile);
            string target = Path.Combine(Folder, fileName);
            File.Copy(sourceFile, target);
            return target;
        }

        // 앱 폴더 안의 파일만 지운다 (다른 곳의 원본은 건드리지 않음)
        public void Delete(string? path)
        {
            if (string.IsNullOrEmpty(path))
                return;

            string full = Path.GetFullPath(path);
            if (full.StartsWith(Path.GetFullPath(Folder), StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                File.Delete(full);
        }
    }
}
