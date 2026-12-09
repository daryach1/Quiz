
using System;
using System.Globalization;
using System.Windows.Data;

namespace HogwartsQuiz.Converters
{
    public class IndexConverter : IValueConverter
    {
        public object Convert(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            if (value is int index)
            {
                return (index + 1).ToString();
            }

            return string.Empty;
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}

