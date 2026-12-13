using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace KhoPhimManager;
public partial class SettingsWindow : UserControl
{
    public event EventHandler? Saved, Cancelled;
    void CancelClick(object sender,RoutedEventArgs e)=>Cancelled?.Invoke(this,EventArgs.Empty);
    public MergeOptions Merge {get;private set;}=new();
    public Appearance Look {get;private set;}=new();
    public string IconPath {get;private set;}="";
    public string Provider {get;private set;}="none";
    public string ApiBase {get;private set;}="";
    public string Model {get;private set;}="gemini-2.5-flash";
    public bool AutoTranslate {get;private set;}
    public bool FetchOnline {get;private set;}
    string? pendingKey;
    bool shortcut;
    public string Root {get;private set;}="";
    public bool AutoSync {get;private set;}
    public bool FollowExplorer {get;private set;}
    public string Sort {get;private set;}="name";
    public bool Descending {get;private set;}
    public SettingsWindow(Settings s) { InitializeComponent(); Look=s.Look;IconPath=s.IconPath;Provider=s.TranslationProvider;Model=s.TranslationModel;ApiBase=s.ApiBase;AutoTranslate=s.AutoTranslate;FetchOnline=s.FetchOnline;RootBox.Text=s.Root; AutoBox.IsChecked=s.AutoSync; ExplorerBox.IsChecked=s.FollowExplorer; SortBox.SelectedValue=s.Sort; DescBox.IsChecked=s.Descending; MergeFolder.Text=s.Merge.ToolFolder; MergeMode.SelectedValue=s.Merge.Mode; MergeCodec.SelectedValue=s.Merge.Codec; MergeEncoder.SelectedValue=s.Merge.Encoder; MergeDelete.IsChecked=s.Merge.DeleteParts; }
    void Customize(object sender,RoutedEventArgs e){
        var d=new CustomizeWindow(Look,IconPath,Provider,Model,AutoTranslate,FetchOnline,pendingKey,shortcut,ApiBase);
        MainSettings.Visibility=Visibility.Collapsed;CustomizeHost.Content=d;CustomizeHost.Visibility=Visibility.Visible;
        void Back(){CustomizeHost.Content=null;CustomizeHost.Visibility=Visibility.Collapsed;MainSettings.Visibility=Visibility.Visible;}
        d.Cancelled+=(_,_)=>Back();d.Applied+=(_,_)=>{Look=d.Look;IconPath=d.IconPath;Provider=d.Provider;Model=d.Model;ApiBase=d.ApiBase;AutoTranslate=d.AutoTranslate;FetchOnline=d.FetchOnline;pendingKey=d.Key;shortcut=d.MakeShortcut;Back();};
    }
    void Browse(object sender,RoutedEventArgs e) { var dialog=new OpenFolderDialog{Title="Chọn thư mục chứa các thư mục phim",Multiselect=false}; if(Directory.Exists(RootBox.Text)) dialog.InitialDirectory=RootBox.Text; if(dialog.ShowDialog(Window.GetWindow(this))==true) RootBox.Text=dialog.FolderName; }
    void BrowseMerge(object sender,RoutedEventArgs e){var d=new OpenFolderDialog{Title="Chọn thư mục FFmpeg hoặc bin",Multiselect=false};if(Directory.Exists(MergeFolder.Text))d.InitialDirectory=MergeFolder.Text;if(d.ShowDialog(Window.GetWindow(this))==true)MergeFolder.Text=d.FolderName;}
    void SaveClick(object sender,RoutedEventArgs e) { try { var root=string.IsNullOrWhiteSpace(RootBox.Text)?"":Path.GetFullPath(RootBox.Text.Trim()); if(root.Length>0&&!Directory.Exists(root)) throw new IOException("Thư mục không tồn tại."); Root=root; } catch(Exception ex) { MessageBox.Show(Window.GetWindow(this),ex.Message,"Kiểm tra đường dẫn",MessageBoxButton.OK,MessageBoxImage.Warning); return; } Merge=new(MergeFolder.Text.Trim(),MergeMode.SelectedValue as string??"copy",MergeCodec.SelectedValue as string??"h264",MergeEncoder.SelectedValue as string??"auto",MergeDelete.IsChecked==true); AutoSync=AutoBox.IsChecked==true; FollowExplorer=ExplorerBox.IsChecked==true; Sort=SortBox.SelectedValue as string??"name"; Descending=DescBox.IsChecked==true; try{if(pendingKey!=null&&Provider!="none")SecretStore.Save(Provider,pendingKey,ApiBase);if(shortcut)IconTools.Shortcut(IconPath);}catch(Exception ex){MessageBox.Show(Window.GetWindow(this),"Không lưu được API Key hoặc shortcut: "+ex.Message);return;} Saved?.Invoke(this,EventArgs.Empty); }
}
