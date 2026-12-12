using System.IO;
using System.Windows;
using Microsoft.Win32;
namespace KhoPhimManager;
public partial class SettingsWindow : Window
{
    public Appearance Look {get;private set;}=new();
    public string IconPath {get;private set;}="";
    public string Provider {get;private set;}="none";
    public string ApiBase {get;private set;}="";
    public string Model {get;private set;}="gemini-2.5-flash";
    public bool AutoTranslate {get;private set;}
    public bool FetchOnline {get;private set;}
    public bool TranslateOnStartup {get;private set;}
    public bool MergeAfterDownload {get;private set;}
    public bool DeleteAfterMerge {get;private set;}
    public string FfmpegPath {get;private set;}="";
    public string EpisodeNaming {get;private set;}="S01E001";
    public int ParallelEpisodes {get;private set;}=4;
    string? pendingKey;
    bool shortcut;
    public string Root {get;private set;}="";
    public bool AutoSync {get;private set;}
    public bool FollowExplorer {get;private set;}
    public string Sort {get;private set;}="name";
    public bool Descending {get;private set;}
    public SettingsWindow(Settings s) { InitializeComponent(); Look=s.Look;IconPath=s.IconPath;Provider=s.TranslationProvider;Model=s.TranslationModel;ApiBase=s.ApiBase;AutoTranslate=s.AutoTranslate;FetchOnline=s.FetchOnline;RootBox.Text=s.Root; AutoBox.IsChecked=s.AutoSync; ExplorerBox.IsChecked=s.FollowExplorer; SortBox.SelectedValue=s.Sort; DescBox.IsChecked=s.Descending; StartupBox.IsChecked=s.TranslateOnStartup;MergeBox.IsChecked=s.MergeAfterDownload;DeleteBox.IsChecked=s.DeleteAfterMerge;FfmpegBox.Text=s.FfmpegPath;NamingBox.SelectedValue=s.EpisodeNaming;ParallelBox.SelectedIndex=Math.Clamp(s.ParallelEpisodes,1,8)-1; }
    void Customize(object sender,RoutedEventArgs e){var d=new CustomizeWindow(Look,IconPath,Provider,Model,AutoTranslate,FetchOnline,pendingKey,shortcut,ApiBase){Owner=this};if(d.ShowDialog()!=true)return;Look=d.Look;IconPath=d.IconPath;Provider=d.Provider;Model=d.Model;ApiBase=d.ApiBase;AutoTranslate=d.AutoTranslate;FetchOnline=d.FetchOnline;pendingKey=d.Key;shortcut=d.MakeShortcut;}
    void Browse(object sender,RoutedEventArgs e) { var dialog=new OpenFolderDialog{Title="Chọn thư mục chứa các thư mục phim",Multiselect=false}; if(Directory.Exists(RootBox.Text)) dialog.InitialDirectory=RootBox.Text; if(dialog.ShowDialog(this)==true) RootBox.Text=dialog.FolderName; }
    void BrowseFfmpeg(object sender,RoutedEventArgs e){var dialog=new OpenFolderDialog{Title="Chọn thư mục chứa ffmpeg.exe và ffprobe.exe"};if(dialog.ShowDialog(this)==true)FfmpegBox.Text=dialog.FolderName;}
    void SaveClick(object sender,RoutedEventArgs e) { try { var root=string.IsNullOrWhiteSpace(RootBox.Text)?"":Path.GetFullPath(RootBox.Text.Trim()); if(root.Length>0&&!Directory.Exists(root)) throw new IOException("Thư mục không tồn tại."); Root=root; } catch(Exception ex) { MessageBox.Show(this,ex.Message,"Kiểm tra đường dẫn",MessageBoxButton.OK,MessageBoxImage.Warning); return; } AutoSync=AutoBox.IsChecked==true; FollowExplorer=ExplorerBox.IsChecked==true; Sort=SortBox.SelectedValue as string??"name"; Descending=DescBox.IsChecked==true; try{if(pendingKey!=null&&Provider!="none")SecretStore.Save(Provider,pendingKey,ApiBase);if(shortcut)IconTools.Shortcut(IconPath);}catch(Exception ex){MessageBox.Show(this,"Không lưu được API Key hoặc shortcut: "+ex.Message);return;} TranslateOnStartup=StartupBox.IsChecked==true;MergeAfterDownload=MergeBox.IsChecked==true;DeleteAfterMerge=DeleteBox.IsChecked==true;FfmpegPath=FfmpegBox.Text.Trim();EpisodeNaming=NamingBox.SelectedValue as string??"S01E001";ParallelEpisodes=Math.Clamp(ParallelBox.SelectedIndex+1,1,8);DialogResult=true; }
}
