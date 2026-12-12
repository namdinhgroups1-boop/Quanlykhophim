using System.ComponentModel;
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
    bool ready,closing,scanning,pending,full;
    int activeTab;
    CatalogView? catalog;
    readonly CancellationTokenSource lifetime=new();
    bool translating,renaming;
    readonly SemaphoreSlim translationGate=new(1);
    bool ListMode=>settings.Zoom<=75;
    WindowState beforeFull;
    (string Sort,bool Descending)? explorerSort;
    int lastColumns;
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
        sortPoll.Tick+=(_,_)=>ReadExplorerSort();
        saveTimer.Tick+=(_,_)=>{saveTimer.Stop(); SaveSettings();};
    }
    void WindowLoaded(object sender,RoutedEventArgs e)
    {
        Width=double.IsFinite(settings.Width)?Math.Clamp(settings.Width,MinWidth,Math.Max(MinWidth,SystemParameters.WorkArea.Width)):1250;
        Height=double.IsFinite(settings.Height)?Math.Clamp(settings.Height,MinHeight,Math.Max(MinHeight,SystemParameters.WorkArea.Height)):800;
        if(settings.Maximized) WindowState=WindowState.Maximized;
        ApplyAppearance(); ZoomSlider.Value=settings.Zoom; ready=true; ApplySidebar(); ApplyZoom();
        PathText.Text=string.IsNullOrWhiteSpace(settings.Root)?"Chưa chọn thư mục kho phim":settings.Root;
        StartWatcher(); poll.Start(); sortPoll.Start(); ReadExplorerSort(); RequestScan();
    }
    void WindowClosing(object? sender,CancelEventArgs e)
    {
        closing=true; catalog?.DisposeView(); lifetime.Cancel(); debounce.Stop(); layoutTimer.Stop(); poll.Stop(); sortPoll.Stop(); saveTimer.Stop(); scanCancel?.Cancel(); StopWatcher();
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
        if(old!=null&&old.Key.StartsWith("path:",StringComparison.Ordinal)&&settings.Status(old.Key)!=0){
            int status=settings.Status(old.Key);settings.SetStatus(old.Key,0);settings.SetStatus("path:"+Path.GetFullPath(e.FullPath).ToUpperInvariant(),status);ScheduleSave();
        }
        QueueScan();
    }));
    void QueueScan(){if(closing)return;debounce.Stop();debounce.Start();}
    async void RequestScan()
    {
        if(closing||!ready)return;
        if(scanning||renaming){pending=true;return;}
        scanning=true;pending=false;
        string root=settings.Root;using var cts=new CancellationTokenSource();scanCancel=cts;
        StatusText.Text="Đang đọc kho phim…";
        try {
            var result=await Task.Run(()=>Library.Scan(root,cts.Token),cts.Token);
            if(closing||cts.IsCancellationRequested||!string.Equals(root,settings.Root,StringComparison.OrdinalIgnoreCase))return;
            var next=result.Films.OrderBy(f=>f.Folder,StringComparer.OrdinalIgnoreCase).ToArray();
            bool changed=!Equivalent(films,next);films=next;
            UpdateStats(result); StartTranslation(); if(changed||FilmList.ItemsSource is null)Rebuild(true);
            EmptyText.Text=films.Length==0?(string.IsNullOrEmpty(result.Warning)?"Chưa có thư mục phim.":result.Warning):"Không có phim phù hợp trong mục này.";
            StatusText.Text=string.IsNullOrEmpty(result.Warning)?$"{films.Length} phim · Cập nhật {DateTime.Now:HH:mm:ss} · {(settings.AutoSync?"Tự đồng bộ bật":"Tự đồng bộ tắt")}":result.Warning;
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing)StatusText.Text="Lỗi đọc kho phim: "+ex.Message;}
        finally {scanCancel=null;scanning=false;if(pending&&!closing)RequestScan();}
    }
    static bool Equivalent(Film[] a,Film[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++){var x=a[i];var y=b[i];if((x with{Tags=y.Tags,Cast=y.Cast})!=y||!x.Tags.SequenceEqual(y.Tags)||!x.Cast.SequenceEqual(y.Cast))return false;}return true;}
    void ReadExplorerSort(){if(!ready||closing)return;var next=settings.FollowExplorer?ExplorerSort.Read(settings.Root):null;if(next!=explorerSort){explorerSort=next;Rebuild(true);}else UpdateSortLabel();}
    void UpdateSortLabel(){var s=explorerSort??(settings.Sort,settings.Descending);string label=s.Item1 switch{"created"=>"Ngày tạo","modified"=>"Ngày sửa đổi","size"=>"Dung lượng",_=>"Tên thư mục"};SortLabel.Text=$"{(explorerSort.HasValue?"Explorer · ":"")}{label} {(s.Item2?"↓":"↑")}";}
    void UpdateStats(ScanResult? result=null){int done=films.Count(f=>settings.Status(f.Key)==1), skipped=films.Count(f=>settings.Status(f.Key)==2);DownloadedCount.Text=films.Length.ToString();DoneCount.Text=done.ToString();SkippedCount.Text=skipped.ToString();UndoneCount.Text=(films.Length-done-skipped).ToString();TotalsText.Text=$"{films.Length} phim  ·  {Library.Size(films.Sum(f=>f.Bytes))}";if(result!=null){DiskText.Text=result.Available.HasValue?$"{Library.Size(result.Available.Value)} trống":"Dung lượng ổ đĩa: —";DiskBar.Value=result.Total is >0 && result.Available.HasValue?Math.Clamp((1-(double)result.Available.Value/result.Total.Value)*100,0,100):0;}}
    void Rebuild(bool preserveScroll)
    {
        if(!ready||closing)return;
        var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.Look.Panel));
        bool online=CatalogHost.Visibility==Visibility.Visible;CatalogTab.Background=online?brush:Brushes.Transparent;UndoneTab.Background=!online&&activeTab==0?brush:Brushes.Transparent;DoneTab.Background=!online&&activeTab==1?brush:Brushes.Transparent;SkippedTab.Background=!online&&activeTab==2?brush:Brushes.Transparent;DownloadedTab.Background=!online&&activeTab==3?brush:Brushes.Transparent;
        string[] labels=["Phim chưa thực hiện","Phim đã thực hiện","Phim không thực hiện","Phim đã tải"]; Heading.Text=labels[activeTab];QuickTab.Content=labels[(activeTab+1)%4];
        var s=explorerSort??(settings.Sort,settings.Descending);UpdateSortLabel();UpdateStats();
        var list=Library.Sort(films.Where(f=>(activeTab==3||settings.Status(f.Key)==activeTab)&&Library.Matches(f,SearchBox.Text)),s.Item1,s.Item2);
        var sv=FindVisual<ScrollViewer>(FilmList);double offset=preserveScroll?(sv?.VerticalOffset??0):0;
        double available=Math.Max(CardWidth,FilmList.ActualWidth-20);lastColumns=Math.Max(1,(int)Math.Floor(available/(CardWidth+settings.Look.Spacing)));
        FilmList.ItemTemplate=(DataTemplate)FindResource(ListMode?"FilmRow":"FilmGridRow");
        FilmList.ItemsSource=ListMode?(System.Collections.IEnumerable)list:list.Chunk(lastColumns).ToArray();
        EmptyPanel.Visibility=list.Length==0?Visibility.Visible:Visibility.Collapsed;
        if(list.Length==0)EmptyText.Text=string.IsNullOrWhiteSpace(settings.Root)?"Chọn thư mục trong Cài đặt để bắt đầu.":"Không có phim phù hợp trong mục này.";
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>FindVisual<ScrollViewer>(FilmList)?.ScrollToVerticalOffset(offset)));
    }
    static T? FindVisual<T>(DependencyObject parent) where T:DependencyObject {for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var c=VisualTreeHelper.GetChild(parent,i);if(c is T t)return t;var nested=FindVisual<T>(c);if(nested!=null)return nested;}return null;}
    void ListSizeChanged(object sender,SizeChangedEventArgs e){if(!ready)return;int n=Math.Max(1,(int)Math.Floor(Math.Max(CardWidth,e.NewSize.Width-20)/(CardWidth+settings.Look.Spacing)));if(n!=lastColumns){layoutTimer.Stop();layoutTimer.Start();}}
    void SearchChanged(object sender,TextChangedEventArgs e){if(ready)Rebuild(false);}
    void ShowUndone(object sender,RoutedEventArgs e){ShowLocal(0);}
    void ShowDone(object sender,RoutedEventArgs e){ShowLocal(1);}
    void ShowSkipped(object sender,RoutedEventArgs e){ShowLocal(2);}
    void ShowDownloaded(object sender,RoutedEventArgs e){ShowLocal(3);}
    void ShowLocal(int tab){activeTab=tab;CatalogHost.Visibility=Visibility.Collapsed;LocalContent.Visibility=Visibility.Visible;Rebuild(false);}
    void OpenCatalog(object sender,RoutedEventArgs e){if(renaming)return;if(catalog==null){catalog=new CatalogView(settings,ScheduleSave,()=>ShowLocal(activeTab));CatalogHost.Child=catalog;}LocalContent.Visibility=Visibility.Collapsed;CatalogHost.Visibility=Visibility.Visible;Rebuild(false);}
    void OpenDownloads(object sender,RoutedEventArgs e){if(renaming)return;new DownloadWindow(settings){Owner=this}.ShowDialog();RequestScan();}
    async void StartTranslation(){
        if(translating||!settings.TranslateOnStartup||settings.TranslationProvider=="none"||closing)return;
        var provider=settings.TranslationProvider;var model=settings.TranslationModel;var apiBase=settings.ApiBase;var key=SecretStore.Read(provider,apiBase);if(key.Length==0)return;
        translating=true;var ct=lifetime.Token;try{foreach(var f in films.ToArray()){
            ct.ThrowIfCancellationRequested();if(!settings.TranslateOnStartup||provider!=settings.TranslationProvider||model!=settings.TranslationModel||apiBase!=settings.ApiBase)break;
            if(f.OriginalTitle.Length==0||(!Numbering.HasChinese(f.OriginalTitle)&&!Numbering.HasChinese(f.Intro))||Numbering.Cached(f)!=null)continue;
            await translationGate.WaitAsync(ct);try{if(Numbering.Cached(f)==null)await FilmOnline.Translate(provider,model,key,f.OriginalTitle,f.Intro,ct,apiBase);}finally{translationGate.Release();}
            await Task.Delay(700,ct);
        }}catch(OperationCanceledException){}catch(Exception ex){if(!closing)StatusText.Text="Dịch tự động tạm dừng: "+ex.Message;}finally{translating=false;}
    }
    void FilmMenu(object sender,MouseButtonEventArgs e){if(e.Handled||sender is not FrameworkElement{DataContext:Film f} el)return;
        var menu=new ContextMenu();menu.SetResourceReference(Control.BackgroundProperty,"Panel");menu.SetResourceReference(Control.ForegroundProperty,"TextBrush");
        void Add(string name,Action action){var item=new MenuItem{Header=name};item.SetResourceReference(Control.ForegroundProperty,"TextBrush");item.Click+=(_,_)=>action();menu.Items.Add(item);}
        Add("Lấy số",()=>RenameGroup(f,true));Add("Bỏ lấy số",()=>RenameGroup(f,false));menu.PlacementTarget=el;menu.IsOpen=true;e.Handled=true;
    }
    async void RenameGroup(Film f,bool take){if(renaming||scanning){MessageBox.Show(this,"Kho phim đang cập nhật. Hãy thử lại.");return;}renaming=true;try{
        var root=settings.Root;var current=(await Task.Run(()=>Library.Scan(root,lifetime.Token),lifetime.Token)).Films;var selected=current.FirstOrDefault(x=>x.Key==f.Key&&x.Folder==f.Folder)??throw new IOException("Thư mục đã thay đổi.");
        var group=current.Where(x=>Numbering.Group(x)==Numbering.Group(selected)).ToArray();
        var existing=group.FirstOrDefault(x=>Numbering.Number(x.Name)>0&&!Numbering.HasChinese(x.Name));
        var translation=Numbering.Cached(selected);string title=existing!=null?Numbering.Part(existing.Name).Base:translation?.Title??"";
        if(title.Length==0&&!Numbering.HasChinese(selected.Name)&&Numbering.Part(selected.Name).Season>0)title=Numbering.Part(selected.Name).Base;
        if(title.Length==0){if(settings.TranslationProvider=="none"||selected.OriginalTitle.Length==0)throw new IOException("Chưa có tên dịch. Cấu hình API hoặc dịch phim trước.");await translationGate.WaitAsync(lifetime.Token);try{title=(Numbering.Cached(selected)??await FilmOnline.Translate(settings.TranslationProvider,settings.TranslationModel,SecretStore.Read(settings.TranslationProvider,settings.ApiBase),selected.OriginalTitle,selected.Intro,lifetime.Token,settings.ApiBase)).Title;}finally{translationGate.Release();}}
        var plan=Numbering.Plan(selected,current,take,title).Where(x=>!x.Film.Folder.Equals(x.Target,StringComparison.OrdinalIgnoreCase)).ToArray();if(plan.Length==0)return;
        if(MessageBox.Show(this,string.Join("\n",plan.Select(x=>x.Film.Name+" → "+Path.GetFileName(x.Target)))+"\n\nĐổi tên các thư mục này?","Xác nhận đổi tên",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        var doneBefore=settings.Done.ToArray();var skippedBefore=settings.Skipped.ToArray();var moved=new List<(Film Film,string Target)>();try{foreach(var p in plan){Directory.Move(p.Film.Folder,p.Target);moved.Add(p);}foreach(var p in moved){var next=Library.Read(p.Target,CancellationToken.None);if(next.Key!=p.Film.Key){var status=settings.Status(p.Film.Key);settings.SetStatus(next.Key,status);settings.SetStatus(p.Film.Key,0);}}settings.Save();}
        catch(Exception ex){settings.Done=new(doneBefore,StringComparer.Ordinal);settings.Skipped=new(skippedBefore,StringComparer.Ordinal);var failed=new List<string>();foreach(var p in moved.AsEnumerable().Reverse())try{Directory.Move(p.Target,p.Film.Folder);}catch{failed.Add(p.Target);}throw new IOException(ex.Message+(failed.Count>0?"; không thể hoàn tác: "+string.Join(", ",failed):"; đã hoàn tác các thư mục đã chuyển."));}
    }catch(Exception ex){if(!closing)MessageBox.Show(this,ex.Message,"Lấy số / Bỏ lấy số",MessageBoxButton.OK,MessageBoxImage.Warning);}finally{renaming=false;RequestScan();}}
    void SwitchTab(object sender,RoutedEventArgs e){activeTab=(activeTab+1)%4;Rebuild(false); }
    void OpenSettings(object sender,RoutedEventArgs e)
    {
        if(renaming)return;var d=new SettingsWindow(settings){Owner=this};if(d.ShowDialog()!=true)return;
        bool rootChanged=!string.Equals(settings.Root,d.Root,StringComparison.OrdinalIgnoreCase);
        settings.Root=d.Root;settings.AutoSync=d.AutoSync;settings.FollowExplorer=d.FollowExplorer;settings.Sort=d.Sort;settings.Descending=d.Descending;settings.Look=d.Look;settings.IconPath=d.IconPath;settings.TranslationProvider=d.Provider;settings.TranslationModel=d.Model;settings.ApiBase=d.ApiBase;settings.AutoTranslate=d.AutoTranslate;settings.FetchOnline=d.FetchOnline;settings.TranslateOnStartup=d.TranslateOnStartup;settings.MergeAfterDownload=d.MergeAfterDownload;settings.DeleteAfterMerge=d.DeleteAfterMerge;settings.FfmpegPath=d.FfmpegPath;settings.EpisodeNaming=d.EpisodeNaming;settings.ParallelEpisodes=d.ParallelEpisodes;ApplyAppearance();ApplySidebar();
        if(rootChanged){scanCancel?.Cancel();films=[];PathText.Text=settings.Root;explorerSort=null;Rebuild(false);}
        SaveSettings(true);StartWatcher();ReadExplorerSort();Rebuild(true);RequestScan();
    }
    void RefreshClick(object sender,RoutedEventArgs e){if(watcher is null)StartWatcher();ReadExplorerSort();RequestScan();}
    void OpenRoot(object sender,RoutedEventArgs e){if(string.IsNullOrWhiteSpace(settings.Root)){OpenSettings(sender,e);return;}OpenFolder(settings.Root);}
    void OpenFilm(object sender,RoutedEventArgs e){if(sender is FrameworkElement{DataContext:Film f})OpenFolder(f.Folder);}
    void OpenFolder(string path){try{if(!Directory.Exists(path))throw new DirectoryNotFoundException("Thư mục đã đổi tên hoặc không còn tồn tại.");Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Mở thư mục",MessageBoxButton.OK,MessageBoxImage.Warning);RequestScan();}}
    void MarkDone(object sender,RoutedEventArgs e)=>Mark(sender,1);
    void MarkUndone(object sender,RoutedEventArgs e)=>Mark(sender,0);
    void MarkSkipped(object sender,RoutedEventArgs e)=>Mark(sender,2);
    void Mark(object sender,int value){if(sender is not FrameworkElement{DataContext:Film f})return;int before=settings.Status(f.Key);if(before==value)return;settings.SetStatus(f.Key,value);if(!SaveSettings(true)){settings.SetStatus(f.Key,before);return;}Rebuild(true);}
    void ApplyAppearance(){
        settings.Look.Normalize(); var a=settings.Look;
        foreach(var pair in new[]{("Bg",a.Background),("Panel",a.Panel),("Accent",a.Accent),("TextBrush",a.Text),("TipBg",a.TipBackground),("TipFg",a.TipText)})
            Application.Current.Resources[pair.Item1]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Item2));
        foreach(var prop in new[]{nameof(LookRadius),nameof(PosterRadius),nameof(CardMargin),nameof(TabWidth),nameof(TitleSize),nameof(TitleHeight),nameof(InfoSize),nameof(CountVisibility),nameof(SizeVisibility),nameof(ReleaseVisibility),nameof(HoverBrush)}) PropertyChanged?.Invoke(this,new(prop));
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
        new DetailWindow(f,films,settings,settings.Done){Owner=this}.ShowDialog();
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
    void WindowKeyDown(object sender,KeyEventArgs e){if(e.Key==Key.F11||(e.Key==Key.Escape&&full)){ToggleFull();e.Handled=true;}else if(e.Key==Key.F5){if(CatalogHost.Visibility==Visibility.Visible)catalog?.Refresh();else RefreshClick(sender,e);e.Handled=true;}else if(e.Key==Key.F&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){if(CatalogHost.Visibility==Visibility.Visible)catalog?.FocusSearch();else{SearchBox.Focus();SearchBox.SelectAll();}e.Handled=true;}}
    void PosterLoaded(object sender,RoutedEventArgs e){if(sender is Image image)LoadPoster(image);}
    void PosterUnloaded(object sender,RoutedEventArgs e){if(sender is Image image){image.Tag=null;image.Source=null;}}
    void PosterChanged(object sender,DependencyPropertyChangedEventArgs e){if(sender is Image image&&image.IsLoaded)LoadPoster(image);}
    async void LoadPoster(Image image)
    {
        image.Source=null;var token=new object();image.Tag=token;
        if(image.DataContext is not Film f||string.IsNullOrEmpty(f.Poster))return;
        await imageSlots.WaitAsync();
        try {
            if(closing||!image.IsLoaded||!ReferenceEquals(image.Tag,token))return;
            var bitmap=await Task.Run(()=>Decode(f.Poster));
            if(!closing&&image.IsLoaded&&ReferenceEquals(image.Tag,token))image.Source=bitmap;
        }catch{}finally{imageSlots.Release();}
    }
    static BitmapImage? Decode(string path){try{using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=400;b.StreamSource=stream;b.EndInit();b.Freeze();return b;}catch{return null;}}
}
