using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MyApp.Converters
{
    // "값이 있으면 보이기"
    //   bool → true, 숫자 → 0 아님, 문자열 → 비어있지 않음, 목록 → 1개 이상, 그 외 → null 아님
    // Invert="True" 로 만들면 반대 (값이 없을 때 보이기)
    public class HasValueToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool hasValue = value switch
            {
                null => false,
                bool b => b,
                int i => i != 0,
                long l => l != 0,
                double d => d != 0,
                string s => !string.IsNullOrWhiteSpace(s),
                ICollection c => c.Count > 0,
                _ => true,
            };

            if (Invert)
                hasValue = !hasValue;

            return hasValue ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
