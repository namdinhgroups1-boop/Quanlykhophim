using System.Windows;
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
        base.OnStartup(e);
    }
    protected override void OnExit(ExitEventArgs e){if(owns)instance?.ReleaseMutex();instance?.Dispose();base.OnExit(e);}
}
