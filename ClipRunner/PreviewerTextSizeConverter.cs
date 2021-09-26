using System;
using System.Globalization;
using System.Linq;
using System.Windows.Data;

namespace Mooseware.ClipRunner
{
    class PreviewerTextSizeConverter : IMultiValueConverter
    {
        object IMultiValueConverter.Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            double result = 10.0;
            if (values.Length == 2)
            {
                if (double.TryParse(values[0].ToString(), out double windowHeight))
                { 
                    if (double.TryParse(values[1].ToString(), out double nominalFontSize))
                    {
                        result = (windowHeight / 450) * nominalFontSize;
                    }
                }
            }
            return result;
        }

        object[] IMultiValueConverter.ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
