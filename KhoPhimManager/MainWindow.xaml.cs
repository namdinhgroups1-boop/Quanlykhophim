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
    Task<ScanResult>? scanWork;
    TaskCompletionSource<bool>? scanIdle;
    bool retryingTitle,normalizingNames,forceVideoCheck;
    string? autoTitleInFlight;
    bool ready,closing,scanning,pending,full,translating,mutatingNames,recoveryRequired;
    int detailDepth;
    readonly CancellationTokenSource translationStop=new();
    readonly HashSet<string> translationFailures=new(StringComparer.Ordinal);
    readonly Dictionary<string,string> renameFailures=new(StringComparer.OrdinalIgnoreCase);
    int activeTab;
    bool fileDragging;
    readonly MergeQueue mergeQueue=new();
    readonly HashSet<Border> mergeOverlays=new();
    readonly Dictionary<string,string> mergeErrors=new(StringComparer.OrdinalIgnoreCase);
    sealed record MergeSidebarRow(string Folder,string Name,string Status,bool Failed){
        public Visibility RetryVisibility=>Failed?Visibility.Visible:Visibility.Collapsed;
        public Brush Color=>Failed?Brushes.Salmon:Brushes.Gold;
    }
    MergeSidebarRow[] sidebarRows=[];
    CancellationTokenSource? mergeCancel;
    MergeProgress? activeMergeProgress;
    bool InMerge(string path)=>mergeQueue.Owns(path);
    bool ActiveInMerge(string path)=>mergeQueue.ActiveOwns(path);
    Point fileDragStart;
    LocalMedia[]? fileDragSelection;
    DataGridCellInfo? deferredMediaClick;
    MediaRow[] visibleFiles=[];
    MediaRow[] mediaInventory=[];
    Film[]? mediaSource;
    string? mediaQuery, appliedMediaSort;
    bool appliedMediaDescending;
    bool FileTab=>activeTab==3;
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
        InitializeComponent(); DataContext=this; RestoreMediaColumns();
        debounce.Tick+=(_,_)=>{debounce.Stop(); RequestScan();};
        layoutTimer.Tick+=(_,_)=>{layoutTimer.Stop(); Rebuild(true);};
        poll.Tick+=(_,_)=>{if(settings.AutoSync&&!mutatingNames){if(watcher is null) StartWatcher(); RequestScan();}};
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
        if(mergeCancel!=null){e.Cancel=true;mergeQueue.ClearPending();mergeCancel.Cancel();UpdateMergeOverlays();MergeLabel.Text="Đang hủy ghép; đóng lại sau khi tác vụ kết thúc.";return;}
        if(mutatingNames||normalizingNames||fileDragging){e.Cancel=true;StatusText.Text="Đang cập nhật thư mục; không thể đóng giữa giao dịch.";return;}
        closing=true; translationStop.Cancel(); debounce.Stop(); layoutTimer.Stop(); poll.Stop(); sortPoll.Stop(); saveTimer.Stop(); scanCancel?.Cancel(); StopWatcher();
        settings.Maximized=full?beforeFull==WindowState.Maximized:WindowState==WindowState.Maximized;
        if(!full&&WindowState==WindowState.Normal){settings.Width=Width;settings.Height=Height;}
        SaveSettings();
    }
    bool SaveSettings(bool showError=false) {try {CaptureMediaColumns();settings.Save();return true;} catch(Exception ex){if(!closing){StatusText.Text="Không lưu được cài đặt: "+ex.Message;if(showError)MessageBox.Show(this,ex.Message,"Không lưu được",MessageBoxButton.OK,MessageBoxImage.Warning);}return false;}}
    void ScheduleSave(){saveTimer.Stop();saveTimer.Start();}
    void StopWatcher(){if(watcher!=null){watcher.EnableRaisingEvents=false;watcher.Dispose();watcher=null;}}
    void StartWatcher()
    {
        StopWatcher();
        if(closing||mutatingNames||!settings.AutoSync||!Directory.Exists(settings.Root))return;
        try {
            var w=new FileSystemWatcher(settings.Root){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.CreationTime,InternalBufferSize=32768};
            w.Created+=WatchChange;w.Changed+=WatchChange;w.Deleted+=WatchChange;w.Renamed+=WatchRename;
            w.Error+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(closing||!ReferenceEquals(watcher,w))return;StopWatcher();QueueScan();}));
            watcher=w;w.EnableRaisingEvents=true;
        }catch(Exception ex){StopWatcher();StatusText.Text="Theo dõi trực tiếp chưa khả dụng; sẽ quét định kỳ: "+ex.Message;}
    }
    void WatchChange(object sender,FileSystemEventArgs e)=>Dispatcher.BeginInvoke(new Action(()=>{if(!closing&&ReferenceEquals(sender,watcher)&&!ActiveInMerge(e.FullPath))QueueScan();}));
    void WatchRename(object sender,RenamedEventArgs e)=>Dispatcher.BeginInvoke(new Action(()=>{
        if(closing||!ReferenceEquals(sender,watcher))return;
        // Fallback for file systems without stable directory IDs and without metadata ID.
        var old=films.FirstOrDefault(f=>f.Folder.Equals(e.OldFullPath,StringComparison.OrdinalIgnoreCase));
        if(old!=null&&old.Key.StartsWith("path:",StringComparison.Ordinal)&&!Directory.Exists(e.OldFullPath)&&Directory.Exists(e.FullPath)){
            int status=settings.Status(old);settings.SetStatus(old.Key,0);var key="path:"+Path.GetFullPath(e.FullPath).ToUpperInvariant();settings.SetStatus(key,status);if(settings.Names.Remove(old.Key,out var pref))settings.Names[key]=pref;ScheduleSave();
        }
        if(!ActiveInMerge(e.FullPath)||!ActiveInMerge(e.OldFullPath))QueueScan();
    }));
    void QueueScan(){if(closing)return;debounce.Stop();debounce.Start();}
    async void RequestScan()
    {
        if(closing||!ready)return;
        if(mutatingNames){pending=true;return;}
        if(scanning){pending=true;return;}
        scanning=true;pending=false;
        var idle=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);scanIdle=idle;
        string root=settings.Root;using var cts=new CancellationTokenSource();scanCancel=cts;
        StatusText.Text="Đang đọc kho phim…";
        try {
            scanWork=Task.Run(()=>Library.Scan(root,cts.Token),cts.Token);
            var result=await scanWork;
            if(closing||cts.IsCancellationRequested||!string.Equals(root,settings.Root,StringComparison.OrdinalIgnoreCase))return;
            // A scan taken before a rename must not overwrite the committed name.
            if(await Task.Run(()=>result.Films.Any(f=>!Directory.Exists(f.Folder)))){pending=true;return;}
            if(closing||cts.IsCancellationRequested||mutatingNames||!string.Equals(root,settings.Root,StringComparison.OrdinalIgnoreCase)){if(mutatingNames)pending=true;return;}
            var next=(recoveryRequired||result.Warning.Contains("thư mục tạm",StringComparison.OrdinalIgnoreCase)?result.Films:await NormalizeNames(result.Films)).OrderBy(f=>f.Folder,StringComparer.OrdinalIgnoreCase).ToArray();
            bool changed=!Equivalent(films,next);if(changed)films=next;
            UpdateStats(result);if(changed||FilmList.ItemsSource is null||groupedSource is null)Rebuild(true);
            if(!FileTab)EmptyText.Text=films.Length==0?(string.IsNullOrEmpty(result.Warning)?"Chưa có thư mục phim.":result.Warning):"Không có phim phù hợp trong mục này.";
            StatusText.Text=string.IsNullOrEmpty(result.Warning)?$"{films.Length} phim · Cập nhật {DateTime.Now:HH:mm:ss} · {(settings.AutoSync?"Tự đồng bộ bật":"Tự đồng bộ tắt")}":result.Warning;
            if(recoveryRequired)StatusText.Text+=" · Đổi tên chưa được khôi phục hoàn toàn; kiểm tra thư mục trước khi thao tác tiếp.";
            if(renameFailures.Count>0)StatusText.Text+=" · "+renameFailures.Values.First();
            if(translationFailures.Count>0)StatusText.Text+=$" · {translationFailures.Count} phim lỗi dịch (F5 thử lại)";
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing)StatusText.Text="Lỗi đọc kho phim: "+ex.Message;}
        finally {scanCancel=null;scanWork=null;scanning=false;scanIdle=null;idle.TrySetResult(true);if(!mutatingNames){if(pending&&!closing)QueueScan();else if(!closing)TranslateMissing();}}
    }
    // Reuse the scanned metadata and poster rather than re-enumerating a folder on the UI thread.
    static Film RemapFilm(Film f,string name){
        var folder=Path.Combine(Path.GetDirectoryName(f.Folder)!,name);
        var key=f.Key.StartsWith("path:",StringComparison.Ordinal)?"path:"+Path.GetFullPath(folder).ToUpperInvariant():f.Key;
        string Remap(string path)=>path.Length==0?"":Path.Combine(folder,Path.GetRelativePath(f.Folder,path));
        return f with{Key=key,Folder=folder,Name=name,Poster=Remap(f.Poster),Mp4Paths=f.Mp4Paths.Select(Remap).ToArray(),Media=f.Media.Select(m=>m with{FullPath=Remap(m.FullPath)}).ToArray(),DisplayOverride=null};
    }
    static Film RefreshFilm(Film f,string name){
        var next=RemapFilm(f,name);
        try{return Library.ReadDisk(()=>Library.Read(next.Folder,CancellationToken.None)) with{Key=next.Key};}catch{return next;}
    }
    void TransferPoster(Film old,Film next){
        if(old.Poster.Length>0&&next.Poster.Length>0&&old.PosterStamp==next.PosterStamp&&old.Poster!=next.Poster&&posterCache.Remove((old.Poster,old.PosterStamp),out var bitmap))posterCache[(next.Poster,next.PosterStamp)]=bitmap;
    }
    async Task<Film[]> NormalizeNames(Film[] source){
        if(detailDepth>0||settingsOpen||fileDragging)return source;
        var previous=films.GroupBy(f=>f.Key).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);
        var updated=new List<Film>();bool stateChanged=false;bool force=forceVideoCheck;forceVideoCheck=false;
        // Stop after the current atomic rename if a user command needs the disk.
        foreach(var f in source){
            if(mutatingNames||closing||detailDepth>0||settingsOpen||fileDragging||InMerge(f.Folder)){updated.Add(f);continue;}
            try{
                int observedStatus=settings.Status(f);if(settings.Status(f.Key)!=observedStatus){settings.SetStatus(f.Key,observedStatus);stateChanged=true;}
                bool observed=FilmNaming.ObserveName(f,settings);
                if(observed){stateChanged=true;renameFailures.Remove(f.Folder);}
                string name=FilmNaming.Desired(f,settings);
                if(settings.Status(f)==2&&settings.Names.TryGetValue(f.Key,out var pref)&&pref.QueueTitle!=null){settings.Names[f.Key]=pref with{QueueTitle=null};stateChanged=true;}
                if(renameFailures.ContainsKey(f.Folder)){updated.Add(f);continue;}
                // Only check the already-scanned MP4 paths; never walk the disk on the UI thread.
                bool changedOnDisk=force||observed||!previous.TryGetValue(f.Key,out var old)||old.Folder!=f.Folder||!old.Mp4Paths.SequenceEqual(f.Mp4Paths,StringComparer.Ordinal);
                bool videoChange=changedOnDisk&&(FilmNaming.HasTitle(f,settings)||FilmNaming.Numbered(f.Name).Number.HasValue||settings.Status(f)==2)&&FilmNaming.NeedsVideoRename(f,name);
                if(name!=f.Name||videoChange){
                    Film next;normalizingNames=true;
                    bool markerOnly=name!=f.Name&&FilmNaming.NameStatus(f.Name)!=FilmNaming.NameStatus(name)&&FilmNaming.Numbered(f.Name).Body==FilmNaming.Numbered(name).Body;
                    try{next=await Task.Run(()=>{FilmNaming.Move(new[]{(f,name)},retry:false,skipUnchangedVideoTitles:markerOnly);return markerOnly?RemapFilm(f,name):RefreshFilm(f,name);});}
                    finally{normalizingNames=false;}
                    TransferPoster(f,next);
                    if(next.Key!=f.Key){int status=settings.Status(f);settings.SetStatus(f.Key,0);settings.SetStatus(next.Key,status);if(settings.Names.Remove(f.Key,out var oldPref))settings.Names[next.Key]=oldPref;}
                    FilmNaming.RememberName(next,name,settings);stateChanged=true;updated.Add(next);
                }else updated.Add(f);
            }catch(Exception ex){renameFailures[f.Folder]=f.Name+": "+ex.Message;updated.Add(f);if(ex is RenameTransactionException{RollbackSucceeded:false}){recoveryRequired=true;updated.AddRange(source.Skip(updated.Count));break;}}
        }
        if(stateChanged)SaveSettings();
        return updated.ToArray();
    }
    async void TranslateMissing()
    {
        if(translating||mutatingNames||retryingTitle||detailDepth>0||!settings.AutoTranslate||settings.TranslationProvider=="none"||closing)return;
        var provider=settings.TranslationProvider;var model=settings.TranslationModel;var api=settings.ApiBase;var root=settings.Root;
        var key=SecretStore.Read(provider,api);if(string.IsNullOrWhiteSpace(key))return;
        translating=true;
        try{
            foreach(var f in films.ToArray()){
                if(closing||mutatingNames||retryingTitle||detailDepth>0||!settings.AutoTranslate||root!=settings.Root||provider!=settings.TranslationProvider||model!=settings.TranslationModel||api!=settings.ApiBase)break;
                if(string.IsNullOrWhiteSpace(f.OriginalTitle)||!string.IsNullOrWhiteSpace(FilmNaming.Translated(f))||translationFailures.Contains(f.Key))continue;
                try{autoTitleInFlight=f.OriginalTitle;StatusText.Text="Đang dịch: "+f.Name;await FilmOnline.Translate(provider,model,key,f.OriginalTitle,f.Intro,translationStop.Token,api);if(!closing)QueueScan();}
                catch(OperationCanceledException) when(closing){break;}
                catch(Exception ex){translationFailures.Add(f.Key);if(!closing)StatusText.Text="Không dịch được "+f.Name+": "+ex.Message;}
            }
        }finally{autoTitleInFlight=null;translating=false;}
    }
    ContextMenu TextMenu(FrameworkElement target){
        var menu=new ContextMenu{PlacementTarget=target,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,Template=(ControlTemplate)FindResource("PlainContextMenu")};
        menu.SetResourceReference(Control.BackgroundProperty,"Panel");menu.SetResourceReference(Control.ForegroundProperty,"TextBrush");return menu;
    }
    void AddMenu(ContextMenu menu,string text,Action action,bool enabled=true){
        var item=new MenuItem{Header=text,Template=(ControlTemplate)FindResource("PlainMenuItem"),IsEnabled=enabled};item.SetResourceReference(Control.ForegroundProperty,"TextBrush");item.Click+=(_,_)=>action();menu.Items.Add(item);
    }
    void PosterMenu(object sender,MouseButtonEventArgs e){
        if(mutatingNames||e.Handled||sender is not FrameworkElement{DataContext:Film f} target)return;
        for(DependencyObject? p=e.OriginalSource as DependencyObject;p!=null&&p!=sender;p=p is Visual?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p))if(p is Button)return;
        e.Handled=true;var menu=TextMenu(target);
        AddMenu(menu,"Xếp hàng",()=>QueueFilm(f,false));
        AddMenu(menu,"Bỏ xếp hàng",()=>QueueFilm(f,true));
        AddMenu(menu,"Đồng bộ name",()=>SyncNames(f));
        AddMenu(menu,"Dịch lại tên phim",()=>RetranslateTitle(f),!retryingTitle&&!string.IsNullOrWhiteSpace(f.OriginalTitle));
        AddMergeMenu(menu,f.Folder);menu.IsOpen=true;
    }
    // Keep the gallery enabled. Only commands that mutate folders/settings are guarded.
    async Task RunNameAction(Func<Task> action,string caption){
        if(mutatingNames||closing||fileDragging)return;
        if(recoveryRequired){StatusText.Text="Có thao tác đổi tên chưa hoàn tác hoàn toàn. Kiểm tra thư mục rồi mở lại phần mềm.";return;}
        mutatingNames=true;
        // Cancel only a scan which is still reading. If normalization has started,
        // let its current rename commit and wait for its entire UI continuation.
        var running=scanIdle?.Task;
        if(scanWork is {IsCompleted:false}){pending=true;scanCancel?.Cancel();}
        bool queued=debounce.IsEnabled;debounce.Stop();StopWatcher();
        try{
            if(running!=null)await running;
            if(recoveryRequired)throw new IOException("Có giao dịch chưa hoàn tác đầy đủ; cần kiểm tra kho phim.");
            StatusText.Text="Đang cập nhật kho phim…";
            await action();
            renameFailures.Remove("<action>");
            StatusText.Text=$"{films.Length} phim · Sẵn sàng";
        }catch(Exception ex){
            if(ex is RenameTransactionException{RollbackSucceeded:false})recoveryRequired=true;
            renameFailures["<action>"]=caption+": "+ex.Message;
            StatusText.Text=renameFailures["<action>"];
        }finally{
            mutatingNames=false;StartWatcher();
            // No unconditional full rescan after a local transaction. Preserve an
            // already requested scan and let the normal watcher/poll catch external changes.
            if((pending||queued)&&!closing)QueueScan();else if(!closing)TranslateMissing();
        }
    }
    async Task<Film[]> CurrentLibrary(){
        // Number allocation must include new folders not yet seen by the watcher.
        // Compare only immediate directory names; reuse all existing film records.
        var root=settings.Root;var snapshot=films;
        return await Task.Run(()=>Library.ReadDisk(()=>{
            var known=snapshot.ToDictionary(f=>f.Folder,StringComparer.OrdinalIgnoreCase);
            var result=new List<Film>();
            var options=new EnumerationOptions{AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
            foreach(var path in Directory.EnumerateDirectories(root,"*",options)){
                if(Path.GetFileName(path).StartsWith(".kpm-rename-",StringComparison.OrdinalIgnoreCase))throw new IOException("Có thư mục tạm chưa được khôi phục: "+path);
                result.Add(known.TryGetValue(path,out var item)?item:Library.Read(path,CancellationToken.None));
            }
            return result.ToArray();
        }));
    }
    static Film Resolve(Film selected,Film[] all)=>all.FirstOrDefault(x=>x.Key==selected.Key&&x.Folder.Equals(selected.Folder,StringComparison.OrdinalIgnoreCase))??all.FirstOrDefault(x=>x.Key==selected.Key)??throw new IOException("Thư mục đã thay đổi; bấm F5.");
    async void QueueFilm(Film selected,bool remove){
        await RunNameAction(async ()=>{
            var all=await CurrentLibrary();var f=Resolve(selected,all);
            var plan=FilmNaming.QueuePlan(f,all,settings,remove);
            if(plan.Length==0)return;
            await CommitNames(all,plan,x=>NameAfterQueue(x,FilmNaming.LocalBase(x)),prefixOnly:true);
        },"Không đổi được số");
    }
    NamePreference NameAfterQueue(Film f,string title){
        bool pinned=(settings.Names.TryGetValue(f.Key,out var p)&&p.ManualFolder)||
            !System.Text.RegularExpressions.Regex.IsMatch(title,@"[\u3400-\u9FFF\uF900-\uFAFF]");
        return pinned?new NamePreference(title,null,null,null,true):new NamePreference();
    }
    async void SyncNames(Film selected){
        await RunNameAction(async ()=>{
            var all=await CurrentLibrary();var f=Resolve(selected,all);
            var plan=FilmNaming.SyncNamePlan(f,all,settings);var title=FilmNaming.LocalBase(f);
            await CommitNames(all,plan,_=>new NamePreference(title,null,null,null,true));
        },"Không đồng bộ được tên");
    }
    async void RetranslateTitle(Film selected){
        if(closing||mutatingNames||retryingTitle)return;
        if(string.IsNullOrWhiteSpace(selected.OriginalTitle)){StatusText.Text="Thiếu tên phim tiếng Trung gốc.";return;}
        if(autoTitleInFlight==selected.OriginalTitle&&translating){StatusText.Text="Phim này đang được dịch tự động; thử lại sau khi hoàn tất.";return;}
        var provider=settings.TranslationProvider;var model=settings.TranslationModel;var api=settings.ApiBase;var root=settings.Root;
        var key=SecretStore.Read(provider,api);
        if(provider=="none"||string.IsNullOrWhiteSpace(key)){StatusText.Text="Chọn công cụ dịch và nhập API Key trong Cài đặt.";return;}
        retryingTitle=true;
        try{
            StatusText.Text="Đang dịch lại tên: "+selected.Name;
            // Empty intro and cache=false: never overwrite the existing description.
            var t=await FilmOnline.Translate(provider,model,key,selected.OriginalTitle,"",translationStop.Token,api,cache:false,titleOnly:true);
            if(closing)return;
            if(root!=settings.Root)throw new IOException("Kho phim đã thay đổi trong lúc dịch; tên cũ được giữ nguyên.");
            if(mutatingNames||detailDepth>0)throw new IOException("Đang có thao tác khác trên kho phim; tên cũ được giữ nguyên. Hãy thử dịch lại.");
            await RunNameAction(async ()=>{
                var all=films;var f=Resolve(selected,all);
                if(f.Name!=selected.Name||f.OriginalTitle!=selected.OriginalTitle)throw new IOException("Tên phim đã thay đổi trong lúc dịch; không ghi đè tên mới.");
                var title=FilmNaming.Split(t.Title,FilmNaming.Season(f).HasValue).Base;
                var name=FilmNaming.Retitle(f,title);
                await CommitNames(all,new[]{(f,name)},_=>new NamePreference(title,null,null,null,true));
                await Task.Run(()=>FilmOnline.SaveTitle(f.OriginalTitle,t.Title));
                translationFailures.Remove(f.Key);
            },"Không cập nhật được bản dịch tên");
        }catch(Exception ex){if(!closing){renameFailures["<action>"]="Không dịch lại được tên: "+ex.Message;StatusText.Text=renameFailures["<action>"];}}
        finally{retryingTitle=false;if(!closing)TranslateMissing();}
    }
    sealed record CommittedName(Film Film,string Name,int Status,NamePreference Pref);
    Film[] ApplyCommitted(IEnumerable<Film> all,CommittedName[] committed,Film[] refreshed){
        var replacements=new Dictionary<string,Film>(StringComparer.OrdinalIgnoreCase);
        foreach(var x in committed){settings.SetStatus(x.Film.Key,0);settings.Names.Remove(x.Film.Key);}
        for(int i=0;i<committed.Length;i++){
            var x=committed[i];var next=refreshed[i];
            TransferPoster(x.Film,next);
            settings.SetStatus(next.Key,x.Status);settings.Names[next.Key]=x.Pref with{LastFolderName=x.Name};replacements[x.Film.Folder]=next;
            renameFailures.Remove(x.Film.Folder);renameFailures.Remove(next.Folder);
        }
        return all.Select(f=>replacements.TryGetValue(f.Folder,out var next)?next:f).OrderBy(f=>f.Folder,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    async Task CommitNames(Film[] all,(Film Film,string Name)[] plan,Func<Film,NamePreference?> preference,int? status=null,bool prefixOnly=false,bool rebuild=true){
        if(plan.Any(x=>InMerge(x.Film.Folder)))throw new IOException("Phim đang ghép video; thử lại sau khi hoàn tất.");
        var committed=plan.Select(x=>new CommittedName(x.Film,x.Name,status??settings.Status(x.Film),preference(x.Film)??new NamePreference())).ToArray();
        var refreshed=await Task.Run(()=>{
            FilmNaming.Move(plan,skipUnchangedVideoTitles:prefixOnly);
            return committed.Select(x=>prefixOnly?RemapFilm(x.Film,x.Name):RefreshFilm(x.Film,x.Name)).ToArray();
        });
        films=ApplyCommitted(all,committed,refreshed);
        bool saved=SaveSettings();if(rebuild||!saved)Rebuild(true);
        if(!saved)throw new IOException("Đã đổi tên trên ổ đĩa nhưng chưa lưu được trạng thái. Kiểm tra quyền ghi cài đặt.");
    }
    static bool Equivalent(Film[] a,Film[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++){var x=a[i];var y=b[i];if((x with{Tags=y.Tags,Cast=y.Cast,Mp4Paths=y.Mp4Paths,Media=y.Media})!=y||!x.Tags.SequenceEqual(y.Tags)||!x.Cast.SequenceEqual(y.Cast)||!x.Mp4Paths.SequenceEqual(y.Mp4Paths)||!x.Media.SequenceEqual(y.Media))return false;}return true;}
    void ReadExplorerSort(){if(!ready||closing)return;var next=settings.FollowExplorer?ExplorerSort.Read(settings.Root):null;if(next!=explorerSort){explorerSort=next;Rebuild(true);}else UpdateSortLabel();}
    void UpdateSortLabel(){SortLabel.Text="Theo bộ phim · Số ↑ · Ngày tải ↓";SortLabel.ToolTip=null;}
    void UpdateStats(ScanResult? result=null){int done=films.Count(f=>settings.Status(f)==1), skipped=films.Count(f=>settings.Status(f)==2);DoneCount.Text=done.ToString();SkippedCount.Text=skipped.ToString();UndoneCount.Text=(films.Length-done-skipped).ToString();TotalsText.Text=$"{films.Length} phim  ·  {Library.Size(films.Sum(f=>f.Bytes))}";if(result!=null){DiskText.Text=result.Available.HasValue?$"{Library.Size(result.Available.Value)} trống":"Dung lượng ổ đĩa: —";DiskBar.Value=result.Total is >0 && result.Available.HasValue?Math.Clamp((1-(double)result.Available.Value/result.Total.Value)*100,0,100):0;}}
    void Rebuild(bool preserveScroll)
    {
        if(!ready||closing)return;
        var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.Look.Panel));
        UndoneTab.Background=!settingsOpen&&activeTab==0?brush:Brushes.Transparent;DoneTab.Background=!settingsOpen&&activeTab==1?brush:Brushes.Transparent;SkippedTab.Background=!settingsOpen&&activeTab==2?brush:Brushes.Transparent;
        SettingsTab.Background=settingsOpen?brush:Brushes.Transparent;
        VideoTab.Background=!settingsOpen&&activeTab==3?brush:Brushes.Transparent;
        string[] labels=["Phim chưa thực hiện","Phim đã thực hiện","Phim không thực hiện","Video"]; Heading.Text=labels[activeTab];QuickTab.Content=labels[(activeTab+1)%labels.Length];
        UpdateSortLabel();UpdateStats();if(settingsOpen)return;
        FilmList.Visibility=FileTab?Visibility.Collapsed:Visibility.Visible;
        MediaList.Visibility=FileTab?Visibility.Visible:Visibility.Collapsed;
        ZoomControls.Visibility=FileTab?Visibility.Collapsed:Visibility.Visible;
        SearchHint.Text=FileTab?"Tìm tên tệp...":"Tìm kiếm tên phim...";
        if(FileTab){RebuildMedia();return;}
        if(!ReferenceEquals(groupedSource,films)){groupedFilms=FilmNaming.Groups(films,settings);groupedSource=films;}
        var groups=(groupedFilms??[]).Select(g=>g.Where(f=>settings.Status(f)==activeTab).ToArray()).Where(g=>g.Length>0&&g.Any(f=>Library.Matches(f,SearchBox.Text)))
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
        if(ListMode)return groups.SelectMany((g,i)=>g.Select((f,j)=>new[]{f with{GroupGap=i>0&&j==0}})).ToArray();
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
    public double GroupGapWidth=>2*settings.Look.Spacing;
    public Thickness GroupStarMargin=>new(-settings.Look.Spacing,0,0,0);
    public double GroupStarSize=>Math.Min(18,Math.Max(5,GroupGapWidth-2));
    void ListSizeChanged(object sender,SizeChangedEventArgs e){if(!ready||!e.WidthChanged)return;layoutTimer.Stop();layoutTimer.Start();}
    void RowMouseWheel(object sender,MouseWheelEventArgs e){if(e.Handled)return;var sv=FindVisual<ScrollViewer>(FilmList);if(sv!=null){sv.ScrollToVerticalOffset(sv.VerticalOffset-e.Delta/120.0*80);e.Handled=true;}}
    void SearchChanged(object sender,TextChangedEventArgs e){if(ready)Rebuild(false);}
    void ShowUndone(object sender,RoutedEventArgs e){CloseSettings();activeTab=0;Rebuild(false);}
    void ShowDone(object sender,RoutedEventArgs e){CloseSettings();activeTab=1;Rebuild(false);}
    void ShowSkipped(object sender,RoutedEventArgs e){CloseSettings();activeTab=2;Rebuild(false);}
    void ShowVideos(object sender,RoutedEventArgs e){CloseSettings();activeTab=3;Rebuild(false);}
    void SwitchTab(object sender,RoutedEventArgs e){CloseSettings();activeTab=(activeTab+1)%4;Rebuild(false); }
    void OpenSettings(object sender,RoutedEventArgs e)
    {
        if(mutatingNames||normalizingNames||settingsOpen||mergeCancel!=null)return;
        var d=new SettingsWindow(settings);settingsOpen=true;SettingsHost.Content=d;SettingsHost.Visibility=Visibility.Visible;LibraryPanel.Visibility=Visibility.Collapsed;
        d.Cancelled+=(_,_)=>{CloseSettings();Rebuild(false);};d.Saved+=(_,_)=>ApplySettings(d);Rebuild(false);
    }
    void CloseSettings(){if(!settingsOpen)return;settingsOpen=false;SettingsHost.Content=null;SettingsHost.Visibility=Visibility.Collapsed;LibraryPanel.Visibility=Visibility.Visible;}
    void ApplySettings(SettingsWindow d)
    {
        if(mutatingNames)return;
        CloseSettings();
        translationFailures.Clear();renameFailures.Clear();
        bool rootChanged=!string.Equals(settings.Root,d.Root,StringComparison.OrdinalIgnoreCase);
        settings.Root=d.Root;settings.AutoSync=d.AutoSync;settings.FollowExplorer=d.FollowExplorer;settings.Sort=d.Sort;settings.Descending=d.Descending;settings.Look=d.Look;settings.IconPath=d.IconPath;settings.TranslationProvider=d.Provider;settings.TranslationModel=d.Model;settings.ApiBase=d.ApiBase;settings.AutoTranslate=d.AutoTranslate;settings.FetchOnline=d.FetchOnline;settings.Merge=d.Merge;ApplyAppearance();ApplySidebar();
        if(rootChanged){settings.ReleasedNumbers.Clear();scanCancel?.Cancel();films=[];PathText.Text=settings.Root;explorerSort=null;Rebuild(false);}
        SaveSettings(true);StartWatcher();ReadExplorerSort();Rebuild(true);RequestScan();
    }
    void RefreshClick(object sender,RoutedEventArgs e){if(mutatingNames)return;forceVideoCheck=true;translationFailures.Clear();renameFailures.Clear();if(watcher is null)StartWatcher();ReadExplorerSort();RequestScan();}
    void OpenRoot(object sender,RoutedEventArgs e){if(string.IsNullOrWhiteSpace(settings.Root)){OpenSettings(sender,e);return;}OpenFolder(settings.Root);}
    void OpenFilm(object sender,RoutedEventArgs e){if(sender is FrameworkElement{DataContext:Film f})OpenFolder(f.Folder);}
    void OpenFolder(string path){try{if(!Directory.Exists(path))throw new DirectoryNotFoundException("Thư mục đã đổi tên hoặc không còn tồn tại.");Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Mở thư mục",MessageBoxButton.OK,MessageBoxImage.Warning);RequestScan();}}
    void MarkDone(object sender,RoutedEventArgs e)=>Mark(sender,1);
    void MarkUndone(object sender,RoutedEventArgs e)=>Mark(sender,0);
    void MarkSkipped(object sender,RoutedEventArgs e)=>Mark(sender,2);
    async void Mark(object sender,int value){
        if(mutatingNames||sender is not FrameworkElement{DataContext:Film selected})return;
        await RunNameAction(async ()=>{
            var all=await CurrentLibrary();var f=Resolve(selected,all);
            var plan=FilmNaming.TransferPlan(f,all,settings,value);
            if(plan.Length==0)return;
            var sourceTabs=plan.Where(x=>settings.Status(x.Film)!=value&&FilmNaming.Numbered(x.Film.Name).Number.HasValue)
                .Select(x=>settings.Status(x.Film)).Distinct().ToArray();
            // The transfer is committed as a group; unrelated films are not part of it.
            await CommitNames(all,plan,x=>NameAfterQueue(x,FilmNaming.LocalBase(x)),value,prefixOnly:true);
            // Compact the old tabs one numbered group at a time on a worker. Save each
            // committed step and throttle UI refreshes; never block the gallery.
            var clock=Stopwatch.StartNew();
            try{
                foreach(int source in sourceTabs){
                    var steps=FilmNaming.CompactPlans(films,settings,source);
                    foreach(var step in steps){
                        StatusText.Text=$"Đã chuyển phim · Đang cập nhật số tại {(source==0?"Chưa thực hiện":source==1?"Đã thực hiện":"Không thực hiện")}…";
                        await CommitNames(films,step,x=>NameAfterQueue(x,FilmNaming.LocalBase(x)),prefixOnly:true,rebuild:false);
                        if(clock.ElapsedMilliseconds>=180){Rebuild(true);clock.Restart();}
                        await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
                    }
                }
            }catch(RenameTransactionException ex){throw new RenameTransactionException("Đã chuyển phim; dồn số tab cũ chưa hoàn tất: "+ex.Message,ex,ex.RollbackSucceeded,ex.AccessIssue);}
            catch(Exception ex){throw new IOException("Đã chuyển phim. Chưa dồn hết số tab cũ: "+ex.Message,ex);}
            finally{Rebuild(true);}
        },"Không hoàn tất thao tác chuyển tab");
    }

    void RestoreMediaColumns(){
        foreach(var col in MediaList.Columns){
            if(settings.MediaColumnWidths.TryGetValue(col.SortMemberPath,out double width)&&double.IsFinite(width))
                col.Width=new DataGridLength(Math.Clamp(width,40,1800));
            col.SortDirection=col.SortMemberPath==settings.MediaSort?(settings.MediaDescending?ListSortDirection.Descending:ListSortDirection.Ascending):null;
        }
    }
    void CaptureMediaColumns(){
        if(!ready||MediaList is null)return;
        foreach(var col in MediaList.Columns){
            double width=col.Width.IsAbsolute?col.Width.Value:col.ActualWidth;
            if(double.IsFinite(width)&&width>=40)settings.MediaColumnWidths[col.SortMemberPath]=Math.Clamp(width,40,1800);
        }
    }
    void RebuildMedia(){
        if(fileDragging)return;
        string query=SearchBox.Text.Trim();
        bool inventoryChanged=!ReferenceEquals(mediaSource,films)||mediaQuery!=query;
        if(inventoryChanged){
            mediaInventory=MediaInventory.Build(films,settings,query);mediaSource=films;mediaQuery=query;
        }
        bool sortChanged=appliedMediaSort!=settings.MediaSort||appliedMediaDescending!=settings.MediaDescending;
        var next=inventoryChanged||sortChanged?MediaInventory.Sort(mediaInventory,settings.MediaSort,settings.MediaDescending):visibleFiles;
        appliedMediaSort=settings.MediaSort;appliedMediaDescending=settings.MediaDescending;
        if(!visibleFiles.SequenceEqual(next)||MediaList.ItemsSource is null){
            var selection=MediaSelection().Select(m=>m.FullPath).ToHashSet(StringComparer.Ordinal);
            var current=FileFromCell(MediaList.CurrentCell)?.FullPath;
            MediaList.UnselectAllCells();visibleFiles=next;MediaList.ItemsSource=visibleFiles;
            if(selection.Count>0||current!=null){
                var fileColumns=MediaList.Columns.Where(c=>IsFileColumn(c.SortMemberPath)).ToArray();
                foreach(var row in next)foreach(var col in fileColumns){
                    var file=row.FileAt(col.SortMemberPath);if(file==null)continue;
                    var cell=new DataGridCellInfo(row,col);
                    if(selection.Contains(file.FullPath)&&!MediaList.SelectedCells.Contains(cell))MediaList.SelectedCells.Add(cell);
                    if(string.Equals(current,file.FullPath,StringComparison.Ordinal))MediaList.CurrentCell=cell;
                }
            }
        }
        foreach(var col in MediaList.Columns)col.SortDirection=col.SortMemberPath==settings.MediaSort?(settings.MediaDescending?ListSortDirection.Descending:ListSortDirection.Ascending):null;
        EmptyPanel.Visibility=next.Length==0?Visibility.Visible:Visibility.Collapsed;
        EmptyText.Text="Không có file MP4, MP3 hoặc SRT phù hợp.";
        SortLabel.Text=$"{next.Length} dòng · Phim chưa thực hiện";
        SortLabel.ToolTip="Chọn ô Video, Mp3 hoặc SRT. Ctrl+A chọn tất cả file ở cột hiện tại; Ctrl+C hoặc kéo thả để sao chép.";
    }
    void MediaSorting(object sender,DataGridSortingEventArgs e){
        e.Handled=true;string key=e.Column.SortMemberPath;if(!MediaInventory.IsSortKey(key))return;
        settings.MediaDescending=settings.MediaSort==key&&!settings.MediaDescending;settings.MediaSort=key;
        RebuildMedia();ScheduleSave();
    }
    static bool IsFileColumn(string key)=>key is "video" or "mp3" or "srt";
    static LocalMedia? FileFromCell(DataGridCellInfo cell)=>cell.IsValid&&cell.Item is MediaRow row?row.FileAt(cell.Column.SortMemberPath):null;
    DataGridCellInfo? MediaAt(object source){
        for(DependencyObject? p=source as DependencyObject;p!=null&&p!=MediaList;p=p is Visual?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p))
            if(p is DataGridCell cell&&cell.DataContext is MediaRow row)return new DataGridCellInfo(row,cell.Column);
        return null;
    }
    LocalMedia[] MediaSelection()=>MediaList.SelectedCells.Select(FileFromCell).OfType<LocalMedia>().DistinctBy(m=>m.FullPath,StringComparer.Ordinal).ToArray();
    bool CanUseMedia(){if(mutatingNames||normalizingNames){StatusText.Text="Đang cập nhật đường dẫn; thử lại sau khi hoàn tất.";return false;}return !closing;}
    string[] MediaPaths(LocalMedia[] items){
        var paths=items.Select(m=>m.FullPath).Distinct(StringComparer.Ordinal).ToArray();
        if(paths.Any(ActiveInMerge))throw new IOException("File thuộc phim đang ghép; thử lại sau khi hoàn tất.");
        if(paths.Any(p=>!File.Exists(p)))throw new IOException("Một số tệp đã thay đổi hoặc không còn tồn tại. Cập nhật kho phim và chọn lại.");
        return paths;
    }
    void CopyMedia(){
        if(!CanUseMedia())return;
        try{var paths=MediaPaths(MediaSelection());if(paths.Length==0)return;
            var filesToCopy=new System.Collections.Specialized.StringCollection();filesToCopy.AddRange(paths);Clipboard.SetFileDropList(filesToCopy);
        }catch(Exception ex){StatusText.Text="Không sao chép được tệp: "+ex.Message;}
    }
    void MediaKeyDown(object sender,KeyEventArgs e){
        if((Keyboard.Modifiers&ModifierKeys.Control)==0)return;
        if(e.Key==Key.A){
            e.Handled=true;var current=MediaList.CurrentCell;
            if(!current.IsValid||!IsFileColumn(current.Column.SortMemberPath)){StatusText.Text="Chọn một ô Video, Mp3 hoặc SRT rồi nhấn Ctrl+A để chọn tất cả tệp cùng loại.";return;}
            MediaList.UnselectAllCells();foreach(var row in visibleFiles)if(row.FileAt(current.Column.SortMemberPath)!=null){var cell=new DataGridCellInfo(row,current.Column);if(!MediaList.SelectedCells.Contains(cell))MediaList.SelectedCells.Add(cell);}
        }else if(e.Key==Key.C){CopyMedia();e.Handled=true;}
    }
    void MediaMouseDown(object sender,MouseButtonEventArgs e){
        fileDragSelection=null;deferredMediaClick=null;var hit=MediaAt(e.OriginalSource);
        if(hit is not DataGridCellInfo cell||FileFromCell(cell) is not LocalMedia item||Keyboard.Modifiers!=ModifierKeys.None)return;
        fileDragStart=e.GetPosition(MediaList);
        if(MediaList.SelectedCells.Contains(cell)){
            var selected=MediaSelection();fileDragSelection=selected.Length>0?selected:[item];
            if(MediaList.SelectedCells.Count>1){deferredMediaClick=cell;MediaList.Focus();e.Handled=true;}
        }else fileDragSelection=[item];
    }
    void MediaMouseMove(object sender,MouseEventArgs e){
        if(e.LeftButton!=MouseButtonState.Pressed){fileDragSelection=null;deferredMediaClick=null;return;}if(fileDragSelection==null||fileDragging)return;
        var point=e.GetPosition(MediaList);
        if(Math.Abs(point.X-fileDragStart.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(point.Y-fileDragStart.Y)<SystemParameters.MinimumVerticalDragDistance)return;
        var selection=fileDragSelection;fileDragSelection=null;deferredMediaClick=null;if(!CanUseMedia())return;
        try{var paths=MediaPaths(selection);if(paths.Length==0)return;
            fileDragging=true;var data=new DataObject(DataFormats.FileDrop,paths);DragDrop.DoDragDrop(MediaList,data,DragDropEffects.Copy);
        }catch(Exception ex){StatusText.Text="Không kéo được tệp: "+ex.Message;}
        finally{fileDragging=false;if(FileTab&&!closing)RebuildMedia();}
    }
    void SelectMediaCell(DataGridCellInfo cell){
        if(!cell.IsValid||!MediaList.Items.Contains(cell.Item))return;
        MediaList.UnselectAllCells();MediaList.CurrentCell=cell;if(!MediaList.SelectedCells.Contains(cell))MediaList.SelectedCells.Add(cell);
    }
    void MediaMouseUp(object sender,MouseButtonEventArgs e){
        if(deferredMediaClick is DataGridCellInfo cell){SelectMediaCell(cell);e.Handled=true;}
        deferredMediaClick=null;fileDragSelection=null;
    }
    void MediaDoubleClick(object sender,MouseButtonEventArgs e){
        var hit=MediaAt(e.OriginalSource);if(hit is not DataGridCellInfo cell||!CanUseMedia())return;
        try{
            if(FileFromCell(cell) is LocalMedia file){var paths=MediaPaths([file]);Process.Start(new ProcessStartInfo(paths[0]){UseShellExecute=true});}
            else if(cell.Column.SortMemberPath=="path"&&cell.Item is MediaRow row)OpenFolder(row.Folder);
        }catch(Exception ex){StatusText.Text="Không mở được tệp: "+ex.Message;}
    }
    void MediaMenu(object sender,MouseButtonEventArgs e){
        var hit=MediaAt(e.OriginalSource);if(hit is not DataGridCellInfo cell||cell.Item is not MediaRow row)return;e.Handled=true;
        if(!MediaList.SelectedCells.Contains(cell))SelectMediaCell(cell);
        var menu=TextMenu(MediaList);AddMenu(menu,"Sao chép tệp",CopyMedia,MediaSelection().Length>0);
        AddMenu(menu,"Mở thư mục chứa tệp",()=>{if(CanUseMedia())OpenFolder(row.Folder);});
        AddMergeMenu(menu,row.Folder);menu.IsOpen=true;
    }

    static bool SamePath(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    bool CanStartMerge(string folder)=>!mergeQueue.Contains(folder)&&!mutatingNames&&!normalizingNames&&!closing&&!settingsOpen&&!recoveryRequired&&!fileDragging&&
        films.SelectMany(f=>f.Mp4Paths).Count(p=>SamePath(Path.GetDirectoryName(p)??"",folder))>=2;
    void AddMergeMenu(ContextMenu menu,string folder){
        if(mergeQueue.Active is { } active&&SamePath(active.Folder,folder))AddMenu(menu,"Hủy ghép video",()=>CancelCurrentMerge(),mergeCancel is {IsCancellationRequested:false}&&MergeCancelButton.IsEnabled);
        else if(mergeQueue.Contains(folder))AddMenu(menu,"Bỏ khỏi hàng chờ",()=>{mergeQueue.Remove(folder);UpdateMergeOverlays();});
        else {bool failed=mergeErrors.TryGetValue(folder,out var error);AddMenu(menu,failed?"Ghép lại":"Ghép video",()=>StartMerge(folder),CanStartMerge(folder));if(failed&&menu.Items[menu.Items.Count-1] is MenuItem item)item.ToolTip=error;}
    }
    void StartMerge(string folder){
        if(!CanStartMerge(folder))return;
        var owner=films.FirstOrDefault(f=>SamePath(folder,f.Folder)||folder.StartsWith(f.Folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
        if(owner==null)return;
        // Snapshot settings per job and keep all jobs on the dispatcher-owned queue.
        if(!mergeQueue.Enqueue(new MergeJob(folder,owner.Folder,owner.Key,settings.Merge)))return;
        mergeErrors.Remove(folder);UpdateMergeOverlays();
        if(mergeQueue.Active==null)PumpMergeQueue();
    }
    void MergeOverlayLoaded(object sender,RoutedEventArgs e){if(sender is Border b){mergeOverlays.Add(b);UpdateMergeOverlay(b);}}
    void MergeOverlayUnloaded(object sender,RoutedEventArgs e){if(sender is Border b)mergeOverlays.Remove(b);}
    void MergeOverlayChanged(object sender,DependencyPropertyChangedEventArgs e){if(sender is Border b)UpdateMergeOverlay(b);}
    void UpdateMergeOverlays(){foreach(var b in mergeOverlays.ToArray())UpdateMergeOverlay(b);UpdateMergeSidebar();}
    void UpdateMergeSidebar(){
        if(MergeWaitingList==null)return;
        var next=mergeQueue.Pending.Select((j,i)=>new MergeSidebarRow(j.Folder,Path.GetFileName(j.Folder),$"Đang chờ #{i+1}",false))
            .Concat(mergeErrors.Where(e=>!mergeQueue.Contains(e.Key)).Select(e=>new MergeSidebarRow(e.Key,Path.GetFileName(e.Key),"Lỗi: "+e.Value,true))).ToArray();
        if(!next.SequenceEqual(sidebarRows)){sidebarRows=next;MergeWaitingList.ItemsSource=sidebarRows;}
        MergeQueueCount.Text=(mergeQueue.Pending.Count+(mergeQueue.Active==null?0:1)).ToString();
        MergePercent.Text=$"{activeMergeProgress?.Percent??0:0}%";
    }
    void RemoveMergeRow(object sender,RoutedEventArgs e){if(sender is FrameworkElement{DataContext:MergeSidebarRow row}){if(row.Failed)mergeErrors.Remove(row.Folder);else mergeQueue.Remove(row.Folder);UpdateMergeOverlays();}}
    void RetryMergeRow(object sender,RoutedEventArgs e){if(sender is FrameworkElement{DataContext:MergeSidebarRow row}&&row.Failed){if(CanStartMerge(row.Folder))StartMerge(row.Folder);else MergeNotice.Text="Không thể thêm lại tác vụ; kiểm tra thư mục và các thao tác đang chạy.";}}
    void UpdateMergeOverlay(Border b){
        if(b.Child is not Viewbox {Child:TextBlock text}||b.DataContext is not Film f){b.Visibility=Visibility.Collapsed;return;}
        string label="";Brush brush=Brushes.White;int position=mergeQueue.PositionForOwner(f.Folder);
        if(mergeQueue.Active is { } active&&SamePath(active.OwnerFolder,f.Folder)){
            label=mergeCancel?.IsCancellationRequested==true?"Đang hủy":$"{activeMergeProgress?.Percent??0:0}%\nĐang ghép";
        }else if(position>0){label=$"Đang chờ\n#{position}";brush=Brushes.Gold;}
        else if(mergeErrors.Keys.Any(path=>SamePath(path,f.Folder)||path.StartsWith(f.Folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))){label="Lỗi ghép";brush=Brushes.Salmon;}
        if(label.Length==0){b.Visibility=Visibility.Collapsed;return;}
        if(text.Text!=label)text.Text=label;
        text.Foreground=brush;b.Visibility=Visibility.Visible;
    }
    async Task RefreshMergedFilm(MergeJob job){
        // Wait for a scan already in flight; it might have captured the pre-merge inventory.
        var running=scanIdle?.Task;if(running!=null)await running;
        if(closing||mutatingNames||scanning){QueueScan();return;}
        try{
            var updated=await Task.Run(()=>Library.ReadDisk(()=>Library.Read(job.OwnerFolder,CancellationToken.None)));
            if(closing||mutatingNames||scanning){QueueScan();return;}
            int index=Array.FindIndex(films,f=>SamePath(f.Folder,job.OwnerFolder)&&f.Key==job.OwnerKey);
            if(index<0||updated.Key!=job.OwnerKey){QueueScan();return;}
            var copy=films.ToArray();copy[index]=updated;films=copy;Rebuild(true);
        }catch(Exception){if(!closing)QueueScan();}
    }
    async void PumpMergeQueue(){
        while(!closing&&mergeQueue.Take() is MergeJob job){
            using var cts=new CancellationTokenSource();mergeCancel=cts;activeMergeProgress=new("Chuẩn bị ghép",0);
            MergePanel.Visibility=Visibility.Visible;MergeCancelButton.Visibility=Visibility.Visible;MergeCancelButton.IsEnabled=true;MergeBar.Value=0;
            MergeTitle.Text=Path.GetFileName(job.Folder);MergeLabel.Text="Chuẩn bị ghép…";UpdateMergeOverlays();
            bool acceptProgress=true;
            var progress=new Progress<MergeProgress>(p=>{if(acceptProgress&&ReferenceEquals(mergeCancel,cts)&&!cts.IsCancellationRequested){activeMergeProgress=p;MergeLabel.Text=p.Text;MergeBar.Value=p.Percent;MergePercent.Text=$"{p.Percent:0}%";foreach(var b in mergeOverlays.ToArray())UpdateMergeOverlay(b);}});
            try{
                var result=await Task.Run(async ()=>{
                    // Never process a replacement folder under the old queue entry.
                    var currentKey=Library.ReadDisk(()=>Identity.Get(job.OwnerFolder)??Library.Read(job.OwnerFolder,cts.Token).Key);
                    if(currentKey!=job.OwnerKey)throw new IOException("Thư mục phim đã thay đổi; thêm lại vào hàng chờ.");
                    return await VideoMerge.Merge(job.Folder,job.Options,p=>((IProgress<MergeProgress>)progress).Report(p),cts.Token);
                },cts.Token);
                acceptProgress=false;MergeCancelButton.IsEnabled=false;MergeBar.Value=100;activeMergeProgress=new("Đã ghép xong",100);UpdateMergeOverlays();MergeLabel.Text="Đã ghép xong";if(result.Warning.Length>0)MergeNotice.Text=Path.GetFileName(job.Folder)+": "+result.Warning;
                mergeErrors.Remove(job.Folder);
            }catch(OperationCanceledException){acceptProgress=false;MergeLabel.Text="Đã hủy hoặc hết thời gian kiểm tra FFmpeg; video nguồn được giữ nguyên.";MergeBar.Value=0;if(!cts.IsCancellationRequested)mergeErrors[job.Folder]=MergeLabel.Text;}
            catch(Exception ex){acceptProgress=false;MergeLabel.Text="Không ghép được: "+ex.Message;MergeBar.Value=0;mergeErrors[job.Folder]=ex.Message;}
            finally{
                // Keep the owner reserved until its local inventory has been updated.
                MergeCancelButton.IsEnabled=false;
                await RefreshMergedFilm(job);
                mergeCancel=null;activeMergeProgress=null;mergeQueue.Complete();MergeCancelButton.Visibility=Visibility.Collapsed;MergePanel.Visibility=Visibility.Collapsed;UpdateMergeOverlays();
            }
        }
    }
    void CancelCurrentMerge(){if(mergeCancel==null||!MergeCancelButton.IsEnabled)return;MergeCancelButton.IsEnabled=false;mergeCancel.Cancel();MergeLabel.Text="Đang hủy ghép…";UpdateMergeOverlays();}
    void CancelMerge(object sender,RoutedEventArgs e)=>CancelCurrentMerge();

    void ApplyAppearance(){
        settings.Look.Normalize(); var a=settings.Look;
        foreach(var pair in new[]{("Bg",a.Background),("Panel",a.Panel),("Accent",a.Accent),("TextBrush",a.Text),("TipBg",a.TipBackground),("TipFg",a.TipText)})
            Application.Current.Resources[pair.Item1]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Item2));
        foreach(var prop in new[]{nameof(LookRadius),nameof(PosterRadius),nameof(CardMargin),nameof(GroupGapWidth),nameof(GroupStarSize),nameof(GroupStarMargin),nameof(TabWidth),nameof(TitleSize),nameof(TitleHeight),nameof(InfoSize),nameof(CountVisibility),nameof(SizeVisibility),nameof(ReleaseVisibility),nameof(HoverBrush)}) PropertyChanged?.Invoke(this,new(prop));
        Application.Current.Resources["ScrollWidth"]=a.ScrollWidth;
        Icon=IconTools.Load(settings.IconPath)??IconTools.DefaultIcon();
    }
    void OpenLink(object sender,RoutedEventArgs e){if(sender is FrameworkElement{DataContext:Film f})LinkTools.Open(f.Id,this);e.Handled=true;}
    void CopyLink(object sender,MouseButtonEventArgs e){if(sender is FrameworkElement{DataContext:Film f})LinkTools.Copy(f.Id,this);e.Handled=true;}
    void ShowDetails(object sender,MouseButtonEventArgs e)
    {
        if(mutatingNames||normalizingNames||e.Handled||sender is not FrameworkElement{DataContext:Film f})return;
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
        var token=new object();image.Tag=token;
        if(image.DataContext is not Film f||string.IsNullOrEmpty(f.Poster)){image.Source=null;return;}
        var cacheKey=(f.Poster,f.PosterStamp);if(posterCache.TryGetValue(cacheKey,out var cached)){image.Source=cached;return;}
        image.Source=null;await imageSlots.WaitAsync();
        try {
            if(closing||!image.IsLoaded||!ReferenceEquals(image.Tag,token))return;
            if(posterCache.TryGetValue(cacheKey,out cached)){image.Source=cached;return;}
            var bitmap=await Task.Run(()=>Library.ReadDisk(()=>Decode(f.Poster)));
            if(bitmap!=null){if(posterCache.Count>=96)posterCache.Remove(posterCache.Keys.First());posterCache[cacheKey]=bitmap;}
            if(!closing&&image.IsLoaded&&ReferenceEquals(image.Tag,token))image.Source=bitmap;
        }catch{}finally{imageSlots.Release();}
    }
    static BitmapImage? Decode(string path){try{using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=400;b.StreamSource=stream;b.EndInit();b.Freeze();return b;}catch{return null;}}
}
