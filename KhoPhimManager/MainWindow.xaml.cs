using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KhoPhimManager;
public partial class MainWindow : Window, INotifyPropertyChanged
{
    readonly Settings settings=Settings.Load();
    Film[] films=[];
    readonly DispatcherTimer debounce=new(){Interval=TimeSpan.FromMilliseconds(650)};
    readonly DispatcherTimer layoutTimer=new(){Interval=TimeSpan.FromMilliseconds(130)};
    readonly DispatcherTimer poll=new(){Interval=TimeSpan.FromSeconds(30)};
    readonly DispatcherTimer sortPoll=new(){Interval=TimeSpan.FromSeconds(3)};
    readonly DispatcherTimer saveTimer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    readonly SemaphoreSlim imageSlots=new(4);
    FileSystemWatcher? watcher;
    CancellationTokenSource? scanCancel;
    bool ready,closing,scanning,pending,full,translating,editingName;
    int detailDepth;
    readonly CancellationTokenSource translationStop=new();
    readonly HashSet<string> translationFailures=new(StringComparer.Ordinal);
    readonly Dictionary<string,string> renameFailures=new(StringComparer.OrdinalIgnoreCase);
    int activeTab;
    bool ListMode=>settings.Zoom<=75;
    WindowState beforeFull;
    (string Sort,bool Descending)? explorerSort;
    bool settingsOpen;
    readonly ObservableCollection<Film[]> rows=new();
    Film[][]? groupedFilms;
    Film[]? groupedSource;
    readonly Dictionary<(string,long),BitmapImage> posterCache=new();
    public double LookRadius=>settings.Look.Radius;
    public CornerRadius PosterRadius=>new(LookRadius);
    public Thickness CardMargin=>new(0,0,settings.Look.Spacing,settings.Look.Spacing+8);
    public double TabWidth=>Math.Max(150,settings.Look.SidebarWidth-50);
    public double TitleSize=>settings.Look.TitleSize;
    public double TitleHeight=>Math.Ceiling(TitleSize*1.35)*settings.Look.TitleLines;
    public double InfoSize=>settings.Look.InfoSize;
    public Visibility CountVisibility=>settings.Look.ShowCount?Visibility.Visible:Visibility.Collapsed;
    public Visibility SizeVisibility=>settings.Look.ShowSize?Visibility.Visible:Visibility.Collapsed;
    public Visibility ReleaseVisibility=>settings.Look.ShowRelease?Visibility.Visible:Visibility.Collapsed;
    public Brush HoverBrush=>new SolidColorBrush(Color.FromArgb((byte)(settings.Look.HoverOpacity*255),0,0,0));
    public double CardWidth=>settings.Zoom;
    public double CoverHeight=>settings.Zoom*1.5;
    public event PropertyChangedEventHandler? PropertyChanged;
    public MainWindow()
    {
        InitializeComponent(); DataContext=this;
        debounce.Tick+=(_,_)=>{debounce.Stop(); RequestScan();};
        layoutTimer.Tick+=(_,_)=>{layoutTimer.Stop(); Rebuild(true);};
        poll.Tick+=(_,_)=>{if(settings.AutoSync){if(watcher is null) StartWatcher(); RequestScan();}};
        sortPoll.Tick+=(_,_)=>{};
        saveTimer.Tick+=(_,_)=>{saveTimer.Stop(); SaveSettings();};
    }
    void WindowLoaded(object sender,RoutedEventArgs e)
    {
        Width=double.IsFinite(settings.Width)?Math.Clamp(settings.Width,MinWidth,Math.Max(MinWidth,SystemParameters.WorkArea.Width)):1250;
        Height=double.IsFinite(settings.Height)?Math.Clamp(settings.Height,MinHeight,Math.Max(MinHeight,SystemParameters.WorkArea.Height)):800;
        if(settings.Maximized) WindowState=WindowState.Maximized;
        ApplyAppearance(); ZoomSlider.Value=settings.Zoom; ready=true; ApplySidebar(); ApplyZoom();
        PathText.Text=string.IsNullOrWhiteSpace(settings.Root)?"Chưa chọn thư mục kho phim":settings.Root;
        StartWatcher(); poll.Start(); ReadExplorerSort(); RequestScan();
    }
    void WindowClosing(object? sender,CancelEventArgs e)
    {
        closing=true; translationStop.Cancel(); debounce.Stop(); layoutTimer.Stop(); poll.Stop(); sortPoll.Stop(); saveTimer.Stop(); scanCancel?.Cancel(); StopWatcher();
        settings.Maximized=full?beforeFull==WindowState.Maximized:WindowState==WindowState.Maximized;
        if(!full&&WindowState==WindowState.Normal){settings.Width=Width;settings.Height=Height;}
        SaveSettings();
    }
    bool SaveSettings(bool showError=false) {try {settings.Save();return true;} catch(Exception ex){if(!closing){StatusText.Text="Không lưu được cài đặt: "+ex.Message;if(showError)MessageBox.Show(this,ex.Message,"Không lưu được",MessageBoxButton.OK,MessageBoxImage.Warning);}return false;}}
    void ScheduleSave(){saveTimer.Stop();saveTimer.Start();}
    void StopWatcher(){if(watcher!=null){watcher.EnableRaisingEvents=false;watcher.Dispose();watcher=null;}}
    void StartWatcher()
    {
        StopWatcher();
        if(!settings.AutoSync||!Directory.Exists(settings.Root))return;
        try {
            var w=new FileSystemWatcher(settings.Root){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.CreationTime,InternalBufferSize=32768};
            w.Created+=WatchChange;w.Changed+=WatchChange;w.Deleted+=WatchChange;w.Renamed+=WatchRename;
            w.Error+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(closing||!ReferenceEquals(watcher,w))return;StopWatcher();QueueScan();}));
            watcher=w;w.EnableRaisingEvents=true;
        }catch(Exception ex){StopWatcher();StatusText.Text="Theo dõi trực tiếp chưa khả dụng; sẽ quét định kỳ: "+ex.Message;}
    }
    void WatchChange(object sender,FileSystemEventArgs e)=>Dispatcher.BeginInvoke(new Action(()=>{if(!closing&&ReferenceEquals(sender,watcher))QueueScan();}));
    void WatchRename(object sender,RenamedEventArgs e)=>Dispatcher.BeginInvoke(new Action(()=>{
        if(closing||!ReferenceEquals(sender,watcher))return;
        // Fallback for file systems without stable directory IDs and without metadata ID.
        var old=films.FirstOrDefault(f=>f.Folder.Equals(e.OldFullPath,StringComparison.OrdinalIgnoreCase));
        if(old!=null&&old.Key.StartsWith("path:",StringComparison.Ordinal)&&!Directory.Exists(e.OldFullPath)&&Directory.Exists(e.FullPath)){
            int status=settings.Status(old.Key);settings.SetStatus(old.Key,0);var key="path:"+Path.GetFullPath(e.FullPath).ToUpperInvariant();settings.SetStatus(key,status);if(settings.Names.Remove(old.Key,out var pref))settings.Names[key]=pref;ScheduleSave();
        }
        QueueScan();
    }));
    void QueueScan(){if(closing)return;debounce.Stop();debounce.Start();}
    async void RequestScan()
    {
        if(closing||!ready||editingName)return;
        if(scanning){pending=true;return;}
        scanning=true;pending=false;
        string root=settings.Root;using var cts=new CancellationTokenSource();scanCancel=cts;
        StatusText.Text="Đang đọc kho phim…";
        try {
            var result=await Task.Run(()=>Library.Scan(root,cts.Token),cts.Token);
            if(closing||cts.IsCancellationRequested||!string.Equals(root,settings.Root,StringComparison.OrdinalIgnoreCase))return;
            // A scan taken before a rename must not overwrite the committed name.
            if(result.Films.Any(f=>!Directory.Exists(f.Folder))){pending=true;return;}
            var next=NormalizeNames(result.Films,result.Warning.Length==0).OrderBy(f=>f.Folder,StringComparer.OrdinalIgnoreCase).ToArray();
            bool changed=!Equivalent(films,next);if(changed)films=next;
            UpdateStats(result);if(changed||FilmList.ItemsSource is null||groupedSource is null)Rebuild(true);
            EmptyText.Text=films.Length==0?(string.IsNullOrEmpty(result.Warning)?"Chưa có thư mục phim.":result.Warning):"Không có phim phù hợp trong mục này.";
            StatusText.Text=string.IsNullOrEmpty(result.Warning)?$"{films.Length} phim · Cập nhật {DateTime.Now:HH:mm:ss} · {(settings.AutoSync?"Tự đồng bộ bật":"Tự đồng bộ tắt")}":result.Warning;
            if(renameFailures.Count>0)StatusText.Text+=" · Không đổi được tên: "+renameFailures.Values.First();
            if(translationFailures.Count>0)StatusText.Text+=$" · {translationFailures.Count} phim lỗi dịch (F5 thử lại)";
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing)StatusText.Text="Lỗi đọc kho phim: "+ex.Message;}
        finally {scanCancel=null;scanning=false;if(pending&&!closing)RequestScan();else if(!closing)TranslateMissing();}
    }
    Film UpdatePath(Film f,string name)
    {
        var folder=Path.Combine(Path.GetDirectoryName(f.Folder)!,name);
        if(string.Equals(folder,f.Folder,StringComparison.Ordinal))return RefreshFilm(f,folder,name,f.Key);
        string key=f.Key.StartsWith("path:",StringComparison.Ordinal)?"path:"+Path.GetFullPath(folder).ToUpperInvariant():f.Key;
        if(key!=f.Key){int status=settings.Status(f.Key);settings.SetStatus(f.Key,0);settings.SetStatus(key,status);if(settings.Names.Remove(f.Key,out var pref))settings.Names[key]=pref;ScheduleSave();}
        return RefreshFilm(f,folder,name,key);
    }
    static Film RefreshFilm(Film f,string folder,string name,string key){try{return Library.Read(folder,CancellationToken.None) with{Key=key};}catch{return f with{Key=key,Folder=folder,Name=name,Poster=f.Poster.Length==0?"":Path.Combine(folder,Path.GetFileName(f.Poster)),DisplayOverride=null};}}
    Film[] NormalizeNames(Film[] source,bool completeScan)
    {
        if(detailDepth>0)return source;
        var updated=new List<Film>();bool stateChanged=false;
        foreach(var f in source){
            string name=f.Name;
            try{
                if(FilmNaming.ObserveName(f,settings)){stateChanged=true;renameFailures.Remove(f.Folder);}
                name=FilmNaming.Desired(f,settings);
                if(settings.Status(f.Key)==2&&settings.Names.TryGetValue(f.Key,out var pref)&&pref.QueueTitle!=null){settings.Names[f.Key]=pref with{QueueTitle=null};stateChanged=true;}
                if(renameFailures.ContainsKey(f.Folder)){updated.Add(f with{DisplayOverride=name==f.Name?null:name});continue;}
                if(name!=f.Name||((FilmNaming.HasTitle(f,settings)||FilmNaming.Numbered(f.Name).Number.HasValue||settings.Status(f.Key)==2)&&FilmNaming.NeedsVideoRename(f,name))){
                    FilmNaming.Move(new[]{(f,name)});
                    if(FilmNaming.Numbered(f.Name).Number is int n&&FilmNaming.Numbered(name).Number==null){settings.ReleasedNumbers.Add(n);stateChanged=true;}
                    
                    var next=UpdatePath(f,name);FilmNaming.RememberName(next,name,settings);stateChanged=true;updated.Add(next);
                }else{renameFailures.Remove(f.Folder);updated.Add(f);}
            }catch(Exception ex){renameFailures[f.Folder]=f.Name+": "+ex.Message;updated.Add(f);}
        }
        // Compact old V2.1 released numbers as well as numbers freed by auto-sync.
        if(completeScan&&settings.ReleasedNumbers.Count>0){try{
            var compact=FilmNaming.CompactPlan(updated,Array.Empty<(Film Film,string Name)>(),settings.ReleasedNumbers);
            if(compact.Length>0){FilmNaming.Move(compact);var changed=new Dictionary<string,Film>(StringComparer.OrdinalIgnoreCase);
                foreach(var x in compact){var next=UpdatePath(x.Film,x.Name);FilmNaming.RememberName(next,x.Name,settings);changed[x.Film.Folder]=next;}
                updated=updated.Select(f=>changed.TryGetValue(f.Folder,out var next)?next:f).ToList();}
            settings.ReleasedNumbers.Clear();renameFailures.Remove("<queue>");stateChanged=true;
        }catch(Exception ex){StatusText.Text="Không dồn được số: "+ex.Message;renameFailures["<queue>"]=ex.Message;}}
        if(stateChanged)SaveSettings();
        return updated.ToArray();
    }
    async void TranslateMissing()
    {
        if(translating||editingName||detailDepth>0||!settings.AutoTranslate||settings.TranslationProvider=="none"||closing)return;
        var provider=settings.TranslationProvider;var model=settings.TranslationModel;var api=settings.ApiBase;var root=settings.Root;
        var key=SecretStore.Read(provider,api);if(string.IsNullOrWhiteSpace(key))return;
        translating=true;
        try{
            foreach(var f in films.ToArray()){
                if(closing||editingName||detailDepth>0||!settings.AutoTranslate||root!=settings.Root||provider!=settings.TranslationProvider||model!=settings.TranslationModel||api!=settings.ApiBase)break;
                if(string.IsNullOrWhiteSpace(f.OriginalTitle)||!string.IsNullOrWhiteSpace(FilmNaming.Translated(f))||translationFailures.Contains(f.Key))continue;
                try{StatusText.Text="Đang dịch: "+f.Name;await FilmOnline.Translate(provider,model,key,f.OriginalTitle,f.Intro,translationStop.Token,api);if(!closing)RequestScan();}
                catch(OperationCanceledException) when(closing){break;}
                catch(Exception ex){translationFailures.Add(f.Key);if(!closing)StatusText.Text="Không dịch được "+f.Name+": "+ex.Message;}
            }
        }finally{translating=false;}
    }
    void PosterMenu(object sender,MouseButtonEventArgs e)
    {
        if(e.Handled||sender is not FrameworkElement{DataContext:Film f})return;
        // Keep the existing right-click copy-link action on its own button.
        for(DependencyObject? p=e.OriginalSource as DependencyObject;p!=null&&p!=sender;p=p is Visual?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p))if(p is Button)return;
        e.Handled=true;var menu=new ContextMenu{PlacementTarget=(FrameworkElement)sender,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
        menu.Template=(ControlTemplate)FindResource("PlainContextMenu");menu.SetResourceReference(Control.BackgroundProperty,"Panel");menu.SetResourceReference(Control.ForegroundProperty,"TextBrush");
        void Add(string text,Action action){var item=new MenuItem{Header=text,Template=(ControlTemplate)FindResource("PlainMenuItem")};item.SetResourceReference(Control.ForegroundProperty,"TextBrush");item.Click+=(_,_)=>action();menu.Items.Add(item);}
        Add("Xếp hàng",()=>QueueFilm(f,false));((MenuItem)menu.Items[0]).IsEnabled=settings.Status(f.Key)!=2;Add("Bỏ xếp hàng",()=>QueueFilm(f,true));menu.IsOpen=true;
    }
    void QueueFilm(Film selected,bool remove)
    {
        try{
            // Re-read the full library so the maximum number and related seasons include all tabs.
            var snapshot=Library.Scan(settings.Root,CancellationToken.None);if(snapshot.Warning.Length>0)throw new IOException(snapshot.Warning);
            var all=snapshot.Films;var f=all.FirstOrDefault(x=>x.Folder.Equals(selected.Folder,StringComparison.OrdinalIgnoreCase))??throw new IOException("Thư mục đã thay đổi; bấm F5.");
            var group=FilmNaming.Related(f,all).Where(x=>settings.Status(x.Key)!=2).ToArray();if(group.Length==0||settings.Status(f.Key)==2)return;
            var number=remove?(int?)null:FilmNaming.QueueNumber(group,all);
            string common=FilmNaming.BaseTitle(f,settings,false);
            var plan=group.Select(x=>(Film:x,Name:FilmNaming.Format(number,remove?FilmNaming.BaseTitle(x,settings,false):common,FilmNaming.Season(x)))).ToArray();
            string preview=string.Join("\n",plan.Take(12).Select(x=>x.Film.Name+" → "+x.Name));if(plan.Length>12)preview+=$"\n… và {plan.Length-12} phần khác";
            detailDepth++;try{if(MessageBox.Show(this,preview,remove?"Bỏ xếp hàng":"Xếp hàng",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;}finally{detailDepth--;}
            CommitNames(plan,x=>{settings.Names.TryGetValue(x.Key,out var old);var manual=old?.ManualTitle==null?null:remove?old.ManualTitle:common;return new NamePreference(manual,remove?null:common,remove?null:old?.UnqueuedTitle??FilmNaming.BaseTitle(x,settings,false),null,manual!=null);});
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Không đổi được tên",MessageBoxButton.OK,MessageBoxImage.Warning);RequestScan();}
    }
    void CommitNames((Film Film,string Name)[] plan,Func<Film,NamePreference?> preference,int? status=null)
    {
        scanCancel?.Cancel();renameFailures.Clear();
        var primary=plan.ToDictionary(x=>x.Film.Folder,x=>x,StringComparer.OrdinalIgnoreCase);
        var snapshot=Library.Scan(settings.Root,CancellationToken.None);if(snapshot.Warning.Length>0)throw new IOException(snapshot.Warning);
        // Use the actual current names; never rename a stale folder from an old view.
        foreach(var x in plan)if(!snapshot.Films.Any(f=>f.Folder==x.Film.Folder&&f.Key==x.Film.Key))throw new IOException("Thư mục đã thay đổi; bấm F5.");
        foreach(var current in snapshot.Films)FilmNaming.ObserveName(current,settings);
        var prefs=plan.ToDictionary(x=>x.Film.Folder,x=>preference(x.Film),StringComparer.OrdinalIgnoreCase);
        var expanded=FilmNaming.CompactPlan(snapshot.Films,plan,settings.ReleasedNumbers);
        FilmNaming.Move(expanded);
        var replacements=new Dictionary<string,Film>(StringComparer.OrdinalIgnoreCase);
        foreach(var x in expanded){
            if(primary.ContainsKey(x.Film.Folder)){
                if(status.HasValue)settings.SetStatus(x.Film.Key,status.Value);
                var pref=prefs[x.Film.Folder];settings.Names[x.Film.Key]=(pref??new()) with{LastFolderName=x.Name};
            }else FilmNaming.RememberName(x.Film,x.Name,settings);
            var next=UpdatePath(x.Film,x.Name);FilmNaming.RememberName(next,x.Name,settings);replacements[x.Film.Folder]=next;
        }
        settings.ReleasedNumbers.Clear();
        films=films.Select(f=>replacements.TryGetValue(f.Folder,out var next)?next:f).ToArray();SaveSettings(true);Rebuild(true);RequestScan();
    }
    void EditName(object sender,RoutedEventArgs e)
    {
        if(sender is not Button {DataContext:Film f,Parent:DockPanel panel})return;
        var label=panel.Children.OfType<TextBlock>().FirstOrDefault();if(label==null)return;
        var button=(Button)sender;var box=new TextBox{Text=FilmNaming.BaseTitle(f,settings),MinWidth=30,ToolTip="Sửa tên phim · Enter lưu, Esc hủy"};
        editingName=true;scanCancel?.Cancel();
        label.Visibility=Visibility.Collapsed;button.Visibility=Visibility.Collapsed;panel.Children.Add(box);box.Focus();box.SelectAll();
        bool finished=false;
        void Finish(bool save){if(finished)return;finished=true;editingName=false;var text=box.Text.Trim();panel.Children.Remove(box);label.Visibility=Visibility.Visible;button.Visibility=Visibility.Visible;if(!save){RequestScan();return;}
            try{if(text.Length==0)throw new IOException("Tên phim không được để trống.");var current=films.FirstOrDefault(x=>x.Folder.Equals(f.Folder,StringComparison.OrdinalIgnoreCase))??throw new IOException("Thư mục đã thay đổi; bấm F5.");
                string title=FilmNaming.SafeName(text);string name=FilmNaming.StatusName(settings.Status(current.Key)==2,FilmNaming.Numbered(current.Name).Number,title,FilmNaming.Season(current));
                CommitNames(new[]{(current,name)},_=>new NamePreference(title,null,null,name,true));
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"Không đổi được tên",MessageBoxButton.OK,MessageBoxImage.Warning);RequestScan();}}
        box.PreviewKeyDown+=(_,args)=>{if(args.Key==Key.Enter||args.Key==Key.Escape){args.Handled=true;Finish(args.Key==Key.Enter);}};
        box.LostKeyboardFocus+=(_,_)=>Finish(false);
    }
    static bool Equivalent(Film[] a,Film[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++){var x=a[i];var y=b[i];if((x with{Tags=y.Tags,Cast=y.Cast,Mp4Paths=y.Mp4Paths})!=y||!x.Tags.SequenceEqual(y.Tags)||!x.Cast.SequenceEqual(y.Cast)||!x.Mp4Paths.SequenceEqual(y.Mp4Paths))return false;}return true;}
    void ReadExplorerSort(){if(!ready||closing)return;var next=settings.FollowExplorer?ExplorerSort.Read(settings.Root):null;if(next!=explorerSort){explorerSort=next;Rebuild(true);}else UpdateSortLabel();}
    void UpdateSortLabel(){SortLabel.Text="Theo bộ phim · Số ↑ · Ngày tải ↓";}
    void UpdateStats(ScanResult? result=null){int done=films.Count(f=>settings.Status(f.Key)==1), skipped=films.Count(f=>settings.Status(f.Key)==2);DoneCount.Text=done.ToString();SkippedCount.Text=skipped.ToString();UndoneCount.Text=(films.Length-done-skipped).ToString();TotalsText.Text=$"{films.Length} phim  ·  {Library.Size(films.Sum(f=>f.Bytes))}";if(result!=null){DiskText.Text=result.Available.HasValue?$"{Library.Size(result.Available.Value)} trống":"Dung lượng ổ đĩa: —";DiskBar.Value=result.Total is >0 && result.Available.HasValue?Math.Clamp((1-(double)result.Available.Value/result.Total.Value)*100,0,100):0;}}
    void Rebuild(bool preserveScroll)
    {
        if(!ready||closing)return;
        var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.Look.Panel));
        UndoneTab.Background=!settingsOpen&&activeTab==0?brush:Brushes.Transparent;DoneTab.Background=!settingsOpen&&activeTab==1?brush:Brushes.Transparent;SkippedTab.Background=!settingsOpen&&activeTab==2?brush:Brushes.Transparent;
        SettingsTab.Background=settingsOpen?brush:Brushes.Transparent;
        string[] labels=["Phim chưa thực hiện","Phim đã thực hiện","Phim không thực hiện"]; Heading.Text=labels[activeTab];QuickTab.Content=labels[(activeTab+1)%3];
        UpdateSortLabel();UpdateStats();if(settingsOpen)return;
        if(!ReferenceEquals(groupedSource,films)){groupedFilms=FilmNaming.Groups(films);groupedSource=films;}
        var groups=(groupedFilms??[]).Select(g=>g.Where(f=>settings.Status(f.Key)==activeTab).ToArray()).Where(g=>g.Length>0&&g.Any(f=>Library.Matches(f,SearchBox.Text)))
            .OrderBy(g=>g.Select(f=>FilmNaming.Numbered(f.Name).Number??int.MaxValue).Min())
            .ThenByDescending(g=>g.Min(f=>f.Created)).ThenBy(g=>g[0].Name,StringComparer.OrdinalIgnoreCase).ToArray();
        var sv=FindVisual<ScrollViewer>(FilmList);double offset=preserveScroll?(sv?.VerticalOffset??0):0;
        groups=PackRows(groups);
        var template=(DataTemplate)FindResource(ListMode?"FilmListGroup":"FilmGridRow");if(FilmList.ItemTemplate!=template)FilmList.ItemTemplate=template;
        if(FilmList.ItemsSource!=rows)FilmList.ItemsSource=rows;
        // Preserve unchanged rows and recycled visual containers during rename/translation.
        var desired=groups.Select(g=>g[0].Key).ToHashSet(StringComparer.Ordinal);
        for(int i=rows.Count-1;i>=0;i--)if(!desired.Contains(rows[i][0].Key))rows.RemoveAt(i);
        for(int i=0;i<groups.Length;i++){
            var g=groups[i];int at=-1;for(int j=i;j<rows.Count;j++)if(rows[j][0].Key==g[0].Key){at=j;break;}
            if(at<0)rows.Insert(i,g);else{if(at!=i)rows.Move(at,i);if(!Equivalent(rows[i],g))rows[i]=g;}
        }
        while(rows.Count>groups.Length)rows.RemoveAt(rows.Count-1);
        EmptyPanel.Visibility=groups.Length==0?Visibility.Visible:Visibility.Collapsed;
        if(groups.Length==0)EmptyText.Text=string.IsNullOrWhiteSpace(settings.Root)?"Chọn thư mục trong Cài đặt để bắt đầu.":"Không có phim phù hợp trong mục này.";
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>FindVisual<ScrollViewer>(FilmList)?.ScrollToVerticalOffset(offset)));
    }
    static T? FindVisual<T>(DependencyObject parent) where T:DependencyObject {for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var c=VisualTreeHelper.GetChild(parent,i);if(c is T t)return t;var nested=FindVisual<T>(c);if(nested!=null)return nested;}return null;}
    Film[][] PackRows(Film[][] groups){
        if(ListMode)return groups.SelectMany(g=>g).Select(f=>new[]{f}).ToArray();
        double available=Math.Max(CardWidth+settings.Look.Spacing,FilmList.ActualWidth-settings.Look.ScrollWidth-4);
        double card=CardWidth+settings.Look.Spacing,extra=2*settings.Look.Spacing;
        var packed=new List<Film[]>();var row=new List<Film>();double used=0;
        foreach(var group in groups){bool first=true;foreach(var f in group){
            bool gap=first&&row.Count>0;
            if(row.Count>0&&used+card+(gap?extra:0)>available){packed.Add(row.ToArray());row.Clear();used=0;gap=false;}
            row.Add(f with{GroupGap=gap});used+=card+(gap?extra:0);first=false;
        }}
        if(row.Count>0)packed.Add(row.ToArray());return packed.ToArray();
    }
    public Thickness GroupGapMargin=>new(2*settings.Look.Spacing,0,0,0);
    void ListSizeChanged(object sender,SizeChangedEventArgs e){if(!ready||!e.WidthChanged)return;layoutTimer.Stop();layoutTimer.Start();}
    void RowMouseWheel(object sender,MouseWheelEventArgs e){if(e.Handled)return;var sv=FindVisual<ScrollViewer>(FilmList);if(sv!=null){sv.ScrollToVerticalOffset(sv.VerticalOffset-e.Delta/120.0*80);e.Handled=true;}}
    void SearchChanged(object sender,TextChangedEventArgs e){if(ready)Rebuild(false);}
    void ShowUndone(object sender,RoutedEventArgs e){CloseSettings();activeTab=0;Rebuild(false);}
    void ShowDone(object sender,RoutedEventArgs e){CloseSettings();activeTab=1;Rebuild(false);}
    void ShowSkipped(object sender,RoutedEventArgs e){CloseSettings();activeTab=2;Rebuild(false);}
    void SwitchTab(object sender,RoutedEventArgs e){CloseSettings();activeTab=(activeTab+1)%3;Rebuild(false); }
    void OpenSettings(object sender,RoutedEventArgs e)
    {
        if(settingsOpen)return;
        var d=new SettingsWindow(settings);settingsOpen=true;SettingsHost.Content=d;SettingsHost.Visibility=Visibility.Visible;LibraryPanel.Visibility=Visibility.Collapsed;
        d.Cancelled+=(_,_)=>{CloseSettings();Rebuild(false);};d.Saved+=(_,_)=>ApplySettings(d);Rebuild(false);
    }
    void CloseSettings(){if(!settingsOpen)return;settingsOpen=false;SettingsHost.Content=null;SettingsHost.Visibility=Visibility.Collapsed;LibraryPanel.Visibility=Visibility.Visible;}
    void ApplySettings(SettingsWindow d)
    {
        CloseSettings();
        translationFailures.Clear();renameFailures.Clear();
        bool rootChanged=!string.Equals(settings.Root,d.Root,StringComparison.OrdinalIgnoreCase);
        settings.Root=d.Root;settings.AutoSync=d.AutoSync;settings.FollowExplorer=d.FollowExplorer;settings.Sort=d.Sort;settings.Descending=d.Descending;settings.Look=d.Look;settings.IconPath=d.IconPath;settings.TranslationProvider=d.Provider;settings.TranslationModel=d.Model;settings.ApiBase=d.ApiBase;settings.AutoTranslate=d.AutoTranslate;settings.FetchOnline=d.FetchOnline;ApplyAppearance();ApplySidebar();
        if(rootChanged){settings.ReleasedNumbers.Clear();scanCancel?.Cancel();films=[];PathText.Text=settings.Root;explorerSort=null;Rebuild(false);}
        SaveSettings(true);StartWatcher();ReadExplorerSort();Rebuild(true);RequestScan();
    }
    void RefreshClick(object sender,RoutedEventArgs e){translationFailures.Clear();renameFailures.Clear();if(watcher is null)StartWatcher();ReadExplorerSort();RequestScan();}
    void OpenRoot(object sender,RoutedEventArgs e){if(string.IsNullOrWhiteSpace(settings.Root)){OpenSettings(sender,e);return;}OpenFolder(settings.Root);}
    void OpenFilm(object sender,RoutedEventArgs e){if(sender is FrameworkElement{DataContext:Film f})OpenFolder(f.Folder);}
    void OpenFolder(string path){try{if(!Directory.Exists(path))throw new DirectoryNotFoundException("Thư mục đã đổi tên hoặc không còn tồn tại.");Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Mở thư mục",MessageBoxButton.OK,MessageBoxImage.Warning);RequestScan();}}
    void MarkDone(object sender,RoutedEventArgs e)=>Mark(sender,1);
    void MarkUndone(object sender,RoutedEventArgs e)=>Mark(sender,0);
    void MarkSkipped(object sender,RoutedEventArgs e)=>Mark(sender,2);
    void Mark(object sender,int value){if(sender is not FrameworkElement{DataContext:Film f})return;int before=settings.Status(f.Key);if(before==value)return;
        if(value==2||before==2){try{
            string title=FilmNaming.BaseTitle(f,settings,false);var name=FilmNaming.StatusName(value==2,null,title,FilmNaming.Season(f));
            CommitNames(new[]{(f,name)},x=>{settings.Names.TryGetValue(x.Key,out var pref);return pref==null?null:pref with{QueueTitle=null};},value);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Không đổi được trạng thái",MessageBoxButton.OK,MessageBoxImage.Warning);RequestScan();}return;}
        settings.SetStatus(f.Key,value);if(!SaveSettings(true)){settings.SetStatus(f.Key,before);return;}Rebuild(true);}

    void ApplyAppearance(){
        settings.Look.Normalize(); var a=settings.Look;
        foreach(var pair in new[]{("Bg",a.Background),("Panel",a.Panel),("Accent",a.Accent),("TextBrush",a.Text),("TipBg",a.TipBackground),("TipFg",a.TipText)})
            Application.Current.Resources[pair.Item1]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Item2));
        foreach(var prop in new[]{nameof(LookRadius),nameof(PosterRadius),nameof(CardMargin),nameof(GroupGapMargin),nameof(TabWidth),nameof(TitleSize),nameof(TitleHeight),nameof(InfoSize),nameof(CountVisibility),nameof(SizeVisibility),nameof(ReleaseVisibility),nameof(HoverBrush)}) PropertyChanged?.Invoke(this,new(prop));
        Application.Current.Resources["ScrollWidth"]=a.ScrollWidth;
        Icon=IconTools.Load(settings.IconPath)??IconTools.DefaultIcon();
    }
    void OpenLink(object sender,RoutedEventArgs e){if(sender is FrameworkElement{DataContext:Film f})LinkTools.Open(f.Id,this);e.Handled=true;}
    void CopyLink(object sender,MouseButtonEventArgs e){if(sender is FrameworkElement{DataContext:Film f})LinkTools.Copy(f.Id,this);e.Handled=true;}
    void ShowDetails(object sender,MouseButtonEventArgs e)
    {
        if(e.Handled||sender is not FrameworkElement{DataContext:Film f})return;
        for(DependencyObject? p=e.OriginalSource as DependencyObject;p!=null&&p!=sender;p=p is Visual?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p)) if(p is Button)return;
        e.Handled=true;
        detailDepth++;try{new DetailWindow(f,films,settings,settings.Done){Owner=this}.ShowDialog();}finally{detailDepth--;groupedSource=null;RequestScan();}
    }
    void ApplyZoom(){PropertyChanged?.Invoke(this,new(nameof(CardWidth)));PropertyChanged?.Invoke(this,new(nameof(CoverHeight)));ZoomText.Text=ListMode?"Danh sách":$"{Math.Round(settings.Zoom/180*100)}%";Rebuild(true);}
    void ZoomChanged(object sender,RoutedPropertyChangedEventArgs<double> e){if(!ready)return;settings.Zoom=e.NewValue;ApplyZoom();ScheduleSave();}
    void ZoomOut(object sender,RoutedEventArgs e)=>ZoomSlider.Value=Math.Max(75,ZoomSlider.Value-15);
    void ZoomIn(object sender,RoutedEventArgs e)=>ZoomSlider.Value=Math.Min(270,ZoomSlider.Value+15);
    void ListMouseWheel(object sender,MouseWheelEventArgs e){if((Keyboard.Modifiers&ModifierKeys.Control)==0)return;ZoomSlider.Value=Math.Clamp(ZoomSlider.Value+Math.Sign(e.Delta)*15,75,270);e.Handled=true;}
    void ToggleSidebar(object sender,RoutedEventArgs e){settings.SidebarHidden=!settings.SidebarHidden;ApplySidebar();ScheduleSave();}
    void ApplySidebar(){bool hide=full||settings.SidebarHidden;Sidebar.Visibility=hide?Visibility.Collapsed:Visibility.Visible;SidebarColumn.Width=new GridLength(hide?0:settings.Look.SidebarWidth);QuickTab.Visibility=hide?Visibility.Visible:Visibility.Collapsed;}
    void FullClick(object sender,RoutedEventArgs e)=>ToggleFull();
    void ToggleFull(){if(!full){beforeFull=WindowState;full=true;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;FullButton.Content="⤢";}else{full=false;WindowState=WindowState.Normal;ResizeMode=ResizeMode.CanResize;WindowStyle=WindowStyle.SingleBorderWindow;WindowState=beforeFull;FullButton.Content="⛶";}ApplySidebar();}
    void WindowKeyDown(object sender,KeyEventArgs e){if(e.Key==Key.F11||(e.Key==Key.Escape&&full)){ToggleFull();e.Handled=true;}else if(e.Key==Key.F5){RefreshClick(sender,e);e.Handled=true;}else if(e.Key==Key.F&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){SearchBox.Focus();SearchBox.SelectAll();e.Handled=true;}}
    void PosterLoaded(object sender,RoutedEventArgs e){if(sender is Image image)LoadPoster(image);}
    void PosterUnloaded(object sender,RoutedEventArgs e){if(sender is Image image){image.Tag=null;image.Source=null;}}
    void PosterChanged(object sender,DependencyPropertyChangedEventArgs e){if(sender is Image image&&image.IsLoaded)LoadPoster(image);}
    async void LoadPoster(Image image)
    {
        image.Source=null;var token=new object();image.Tag=token;
        if(image.DataContext is not Film f||string.IsNullOrEmpty(f.Poster))return;
        var cacheKey=(f.Poster,f.PosterStamp);if(posterCache.TryGetValue(cacheKey,out var cached)){image.Source=cached;return;}
        await imageSlots.WaitAsync();
        try {
            if(closing||!image.IsLoaded||!ReferenceEquals(image.Tag,token))return;
            if(posterCache.TryGetValue(cacheKey,out cached)){image.Source=cached;return;}
            var bitmap=await Task.Run(()=>Decode(f.Poster));
            if(bitmap!=null){if(posterCache.Count>=96)posterCache.Remove(posterCache.Keys.First());posterCache[cacheKey]=bitmap;}
            if(!closing&&image.IsLoaded&&ReferenceEquals(image.Tag,token))image.Source=bitmap;
        }catch{}finally{imageSlots.Release();}
    }
    static BitmapImage? Decode(string path){try{using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=400;b.StreamSource=stream;b.EndInit();b.Freeze();return b;}catch{return null;}}
}
