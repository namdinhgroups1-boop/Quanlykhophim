using System;
using System.Globalization;
using System.Windows.Data;
namespace KhoPhimManager;
public sealed class MultiVideoConverter:IValueConverter {
    public static MultiVideoConverter Instance {get;}=new();
    public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>value is int n&&n>1;
    public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
}
