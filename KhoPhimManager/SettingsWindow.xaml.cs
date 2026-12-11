using System.IO;
using System.Windows;
using Microsoft.Win32;
namespace KhoPhimManager;
public partial class SettingsWindow : Window
{
    public string Root {get;private set;}="";
    public bool AutoSync {get;private set;}
    public bool FollowExplorer {get;private set;}
    public string Sort {get;private set;}="name";
    public bool Descending {get;private set;}
    public SettingsWindow(Settings s) { InitializeComponent(); RootBox.Text=s.Root; AutoBox.IsChecked=s.AutoSync; ExplorerBox.IsChecked=s.FollowExplorer; SortBox.SelectedValue=s.Sort; DescBox.IsChecked=s.Descending; }
    void Browse(object sender,RoutedEventArgs e) { var dialog=new OpenFolderDialog{Title="Chọn thư mục chứa các thư mục phim",Multiselect=false}; if(Directory.Exists(RootBox.Text)) dialog.InitialDirectory=RootBox.Text; if(dialog.ShowDialog(this)==true) RootBox.Text=dialog.FolderName; }
    void SaveClick(object sender,RoutedEventArgs e) { try { var root=Path.GetFullPath(RootBox.Text.Trim()); if(!Directory.Exists(root)) throw new IOException("Thư mục không tồn tại."); Root=root; } catch(Exception ex) { MessageBox.Show(this,ex.Message,"Kiểm tra đường dẫn",MessageBoxButton.OK,MessageBoxImage.Warning); return; } AutoSync=AutoBox.IsChecked==true; FollowExplorer=ExplorerBox.IsChecked==true; Sort=SortBox.SelectedValue as string??"name"; Descending=DescBox.IsChecked==true; DialogResult=true; }
}
