using System.IO;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace MyApp.Converters
{
    // 파일 경로(string) → 화면에 그릴 이미지.
    // 파일을 잠그지 않도록 메모리로 읽어 들인다. (나중에 지우거나 바꿀 수 있게)
    public class ImagePathConverter : IValueConverter
    {
        // 0 이면 원본 크기, 아니면 이 폭으로 줄여서 읽음 (썸네일용, 메모리 절약)
        public int DecodeWidth { get; set; }

        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not string path || !File.Exists(path))
                return null;

            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                image.UriSource = new Uri(path);
                if (DecodeWidth > 0)
                    image.DecodePixelWidth = DecodeWidth;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
