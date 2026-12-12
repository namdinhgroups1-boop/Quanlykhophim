using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace KhoPhimManager;
public partial class App : Application
{
    Mutex? instance;
    bool owns;
    protected override void OnStartup(StartupEventArgs e)
    {
        instance=new Mutex(true,"Local\\KhoPhimManager_v1_single_instance",out owns);
        if(!owns){MessageBox.Show("Kho Phim Manager đang mở.","Kho Phim Manager");Shutdown();return;}
        Resources["ScrollWidth"]=4d;
        // Apply even to scroll bars instantiated inside Windows control templates.
        EventManager.RegisterClassHandler(typeof(ScrollBar),FrameworkElement.LoadedEvent,new RoutedEventHandler(ApplyThinBar),true);
        base.OnStartup(e);
    }
    static void ApplyThinBar(object sender,RoutedEventArgs e){
        if(sender is not ScrollBar bar||!ReferenceEquals(e.OriginalSource,bar))return;
        bar.SetResourceReference(FrameworkElement.StyleProperty,"ThinScrollBar");
        bar.MinWidth=0;bar.MinHeight=0;bar.Margin=new Thickness(0);
        if(bar.Orientation==Orientation.Vertical){bar.SetResourceReference(FrameworkElement.WidthProperty,"ScrollWidth");bar.Height=double.NaN;}
        else{bar.SetResourceReference(FrameworkElement.HeightProperty,"ScrollWidth");bar.Width=double.NaN;}
    }
    protected override void OnExit(ExitEventArgs e){if(owns)instance?.ReleaseMutex();instance?.Dispose();base.OnExit(e);}
}
