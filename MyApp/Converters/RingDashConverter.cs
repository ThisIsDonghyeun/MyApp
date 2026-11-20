using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MyApp.Converters
{
    // 원형 진행 표시(RingProgress)의 호 길이.
    // 원 테두리를 점선(StrokeDashArray)으로 그리면서 "선 길이 = 둘레 × 비율" 로 만든다.
    //   값: [Value, Maximum, 지름(ActualWidth), 선 두께]
    //   StrokeDashArray 의 단위는 픽셀이 아니라 "선 두께" 라서 두께로 나눈다.
    public class RingDashConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 4 || values.Any(v => v is not double))
                return new DoubleCollection { 0, 1000 };

            double value = (double)values[0];
            double maximum = (double)values[1];
            double diameter = (double)values[2];
            double thickness = Math.Max(0.1, (double)values[3]);

            double ratio = maximum > 0 ? Math.Clamp(value / maximum, 0, 1) : 0;
            double circumference = Math.PI * Math.Max(0, diameter - thickness);
            double dash = circumference * ratio / thickness;

            return new DoubleCollection { dash, 1000 };
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
