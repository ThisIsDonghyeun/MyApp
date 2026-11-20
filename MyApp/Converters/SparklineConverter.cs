using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace MyApp.Converters
{
    // 가격 목록(List<double>) → 작은 꺾은선 그래프 점들 (Polyline.Points)
    // Width/Height 안에 최저~최고가 꽉 차게 그린다.
    public class SparklineConverter : IValueConverter
    {
        public double Width { get; set; } = 100;
        public double Height { get; set; } = 28;

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var points = new PointCollection();
            if (value is not IList<double> prices || prices.Count < 2)
                return points;

            double min = prices.Min();
            double max = prices.Max();
            double range = max - min == 0 ? 1 : max - min;

            for (int i = 0; i < prices.Count; i++)
            {
                double x = Width * i / (prices.Count - 1);
                double y = Height - (prices[i] - min) / range * Height;   // 위쪽이 높은 값
                points.Add(new Point(x, y));
            }

            points.Freeze();
            return points;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}