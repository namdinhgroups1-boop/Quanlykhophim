using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
namespace KhoPhimManager;
public sealed class LinkVisibilityConverter:IValueConverter{
    public static LinkVisibilityConverter Instance {get;}=new();
    public object Convert(object value,Type t,object p,CultureInfo c)=>FilmOnline.Url(value as string)==null?Visibility.Collapsed:Visibility.Visible;
    public object ConvertBack(object v,Type t,object p,CultureInfo c)=>throw new NotSupportedException();
}
public static class LinkTools{
    public static void Open(string id,Window owner){var url=FilmOnline.Url(id);if(url==null)return;try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(owner,ex.Message);}}
    public static void Copy(string id,Window owner){var url=FilmOnline.Url(id);if(url!=null)CopyText(url,owner);}
    public static void CopyText(string text,Window owner){try{Clipboard.SetText(text);}catch(Exception ex){MessageBox.Show(owner,ex.Message);}}
}
