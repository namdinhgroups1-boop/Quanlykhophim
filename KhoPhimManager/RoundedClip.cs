using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
namespace KhoPhimManager;
public sealed class RoundedClip : IMultiValueConverter
{
    public static RoundedClip Instance {get;}=new();
    public object Convert(object[] values,Type targetType,object parameter,CultureInfo culture) => values.Length>=2&&values[0] is double w&&values[1] is double h&&w>0&&h>0 ? new RectangleGeometry(new Rect(0,0,w,h),values.Length>2&&values[2] is double r?r:10,values.Length>2&&values[2] is double r2?r2:10) : Geometry.Empty;
    public object[] ConvertBack(object value,Type[] targetTypes,object parameter,CultureInfo culture)=>throw new NotSupportedException();
}
