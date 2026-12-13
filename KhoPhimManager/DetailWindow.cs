using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using System.Globalization;
namespace KhoPhimManager;
public sealed class DetailWindow:Window
{
    Film film; readonly Film[] films;readonly Settings settings;readonly HashSet<string> done;
    CancellationTokenSource cancel=new();
    TextBlock translatedTitle=new(), translatedIntro=new(), originalIntro=new(), notice=new(), source=new(), seasonStatus=new();
    WrapPanel seasons=new();Button refresh=null!,translate=null!;
    PageInfo? page;string intro;bool busy;
    string fullDescription="";bool descriptionExpanded;
    public DetailWindow(Film f,Film[] all,Settings s,HashSet<string> completed)
    {
        film=f;films=all;settings=s;done=completed;intro=f.Intro;
        Title="Thông tin phim";Width=1080;Height=760;MinWidth=650;MinHeight=460;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;FontFamily=new FontFamily("Segoe UI");SetResourceReference(BackgroundProperty,"Panel");SetResourceReference(ForegroundProperty,"TextBrush");
        Build(f);
        Loaded+=(_,_)=>StartAutomatic();Closed+=(_,_)=>cancel.Cancel();
    }
    void StartAutomatic(){if(settings.FetchOnline||settings.AutoTranslate)Run(settings.FetchOnline&&(page==null||string.IsNullOrWhiteSpace(page.Intro)),false);}
    void SwitchSeason(Film f){if(f.Key==film.Key)return;cancel.Cancel();cancel.Dispose();cancel=new();busy=false;Build(f);StartAutomatic();}
    void Build(Film f){
        film=f;descriptionExpanded=false;fullDescription="";intro=f.Intro;page=FilmOnline.CachedPage(f.Id);if(!string.IsNullOrWhiteSpace(page?.Intro))intro=page.Intro;
        translatedTitle=new();translatedIntro=new();originalIntro=new();notice=new();source=new();seasonStatus=new();seasons=new();
        var dock=new DockPanel{Margin=new Thickness(16)};Content=dock;
        var footer=new DockPanel{Margin=new Thickness(0,14,0,0),LastChildFill=true};DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
        var close=B("Đóng",()=>Close());DockPanel.SetDock(close,Dock.Right);footer.Children.Add(close);
        var open=B("Mở thư mục",()=>OpenLocal());DockPanel.SetDock(open,Dock.Right);footer.Children.Add(open);
        var path=T("▱  "+f.Folder,12);path.VerticalAlignment=VerticalAlignment.Center;path.TextTrimming=TextTrimming.CharacterEllipsis;path.TextWrapping=TextWrapping.NoWrap;path.ToolTip=f.Folder;footer.Children.Add(path);
        var body=new StackPanel();dock.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var top=new Grid();top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(240)});top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});body.Children.Add(top);
        var left=new StackPanel{Margin=new Thickness(0,0,20,0)};top.Children.Add(left);
        var cover=new Border{Height=330,CornerRadius=new CornerRadius(12),ClipToBounds=true};cover.SetResourceReference(Border.BackgroundProperty,"Bg");left.Children.Add(cover);
        var poster=new Image{Source=IconTools.Load(f.Poster),Stretch=Stretch.UniformToFill};
        var posterGrid=new Grid();cover.Child=posterGrid;
        if(poster.Source==null){var empty=T("Không có ảnh bìa",15);empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;posterGrid.Children.Add(empty);}else{posterGrid.Children.Add(poster);}
        cover.SizeChanged+=(_,_)=>cover.Clip=new RectangleGeometry(new Rect(0,0,cover.ActualWidth,cover.ActualHeight),12,12);
        var copyPoster=CopyButton("Sao chép ảnh bìa",()=>{try{if(IconTools.Load(f.Poster) is BitmapSource bitmap)Clipboard.SetImage(bitmap);else throw new IOException("Không đọc được ảnh bìa.");}catch(Exception ex){MessageBox.Show(this,ex.Message,"Sao chép ảnh bìa");}});
        copyPoster.HorizontalAlignment=HorizontalAlignment.Right;copyPoster.VerticalAlignment=VerticalAlignment.Bottom;copyPoster.Margin=new Thickness(6);copyPoster.IsEnabled=poster.Source!=null;posterGrid.Children.Add(copyPoster);
        var link=B("Trang phim gốc",()=>LinkTools.Open(f.Id,this));link.IsEnabled=FilmOnline.Url(f.Id)!=null;left.Children.Add(link);var copy=B("Sao chép link",()=>LinkTools.Copy(f.Id,this));copy.IsEnabled=link.IsEnabled;left.Children.Add(copy);
        var right=new StackPanel();Grid.SetColumn(right,1);top.Children.Add(right);
        Configure(translatedTitle,29*0.6,true);right.Children.Add(CopyRow(translatedTitle,()=>translatedTitle.Text,"Sao chép tên tiếng Việt"));
        var original=T(string.IsNullOrWhiteSpace(f.OriginalTitle)?"Chưa có tên tiếng Trung":f.OriginalTitle,16);var originalRow=CopyRow(original,()=>f.OriginalTitle,"Sao chép tên tiếng Trung");right.Children.Add(originalRow);
        var stats=T($"{f.EpisodeCount?.ToString()??"?"} tập phát hành    ·    {f.Release}    ·    {f.VideoCount} video    ·    {Library.Size(f.Bytes)}",15,true);stats.Margin=new Thickness(0,12,0,8);right.Children.Add(stats);
        var tags=new WrapPanel{Margin=new Thickness(0,0,0,12)};foreach(var tag in f.Tags){var chip=new Border{CornerRadius=new CornerRadius(15),Padding=new Thickness(11,5,11,5),Margin=new Thickness(0,0,6,6)};chip.SetResourceReference(Border.BackgroundProperty,"Bg");chip.Child=new TextBlock{Text=tag,FontSize=13};tags.Children.Add(chip);}right.Children.Add(tags);
        Configure(translatedIntro,15);translatedIntro.LineHeight=23;translatedIntro.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
        translatedIntro.SizeChanged+=(_,e)=>{if(e.WidthChanged)RenderDescription();};
        right.Children.Add(CopyRow(translatedIntro,()=>FilmOnline.CachedTranslation(film.OriginalTitle,intro)?.Intro??"","Sao chép mô tả phim"));
        if(f.Cast.Length>0){var cast=T("Thủ vai   "+string.Join("   ·   ",f.Cast.Select(x=>x.Name+(string.IsNullOrWhiteSpace(x.Role)?"":" ("+x.Role+")"))),14);cast.SetResourceReference(TextBlock.ForegroundProperty,"Accent");right.Children.Add(cast);}
        right.Children.Add(T("Các phần",17,true));Configure(seasonStatus,12);right.Children.Add(seasonStatus);right.Children.Add(seasons);
        var actions=new WrapPanel{Margin=new Thickness(0,10,0,0)};refresh=B("Cập nhật từ Hongguo",()=>Run(true,false));refresh.IsEnabled=link.IsEnabled;translate=B("Dịch / dịch lại",()=>Run(false,true));actions.Children.Add(refresh);actions.Children.Add(translate);right.Children.Add(actions);
        Configure(notice,12);right.Children.Add(notice);Configure(source,12);right.Children.Add(source);Configure(originalIntro,13);var exp=new Expander{Header="Xem mô tả gốc",Content=originalIntro,Margin=new Thickness(0,6,0,8)};exp.SetResourceReference(ForegroundProperty,"TextBrush");right.Children.Add(exp);
        if(f.Warning.Length>0)body.Children.Add(T(f.Warning,12));
        Render();
    }
    void OpenLocal(){try{Process.Start(new ProcessStartInfo(film.Folder){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message);}}
    static void Configure(TextBlock t,double size,bool bold=false){t.FontSize=size;t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,4,0,4);if(bold)t.FontWeight=FontWeights.SemiBold;}
    static TextBlock T(string text,double size,bool bold=false){var t=new TextBlock{Text=text};Configure(t,size,bold);return t;}
    static Button B(string text,Action action){var b=new Button{Content=text,Margin=new Thickness(0,4,8,4)};b.Click+=(_,_)=>action();return b;}
    Button CopyButton(string tip,Action action){var b=B("",action);b.Content=new TextBlock{Text="\uE8C8",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=16};b.ToolTip=tip;System.Windows.Automation.AutomationProperties.SetName(b,tip);b.Padding=new Thickness(8,5,8,5);return b;}
    FrameworkElement CopyRow(TextBlock text,Func<string> value,string tip){var p=new DockPanel();var b=CopyButton(tip,()=>{var v=value();if(!string.IsNullOrWhiteSpace(v))LinkTools.CopyText(v,this);});b.VerticalAlignment=VerticalAlignment.Top;DockPanel.SetDock(b,Dock.Right);p.Children.Add(b);p.Children.Add(text);return p;}
    void Render(){var cached=FilmOnline.CachedTranslation(film.OriginalTitle,intro);string? title=FilmNaming.Translated(film);if(settings.Names.TryGetValue(film.Key,out var pref)&&pref.ManualFolder)title=FilmNaming.Numbered(film.Name).Body;else if(FilmNaming.HasTitle(film,settings))title=FilmNaming.Format(null,FilmNaming.BaseTitle(film,settings),FilmNaming.Season(film));translatedTitle.Text=title??FilmNaming.Numbered(film.Name).Body;fullDescription=cached?.Intro??"Chưa có bản dịch mô tả. Bấm Dịch hoặc bật tự động dịch trong Cài đặt.";RenderDescription();originalIntro.Text=intro;source.Text=!string.IsNullOrWhiteSpace(page?.Intro)?"Nguồn mô tả: Hongguo (đã lưu)":"Nguồn mô tả: Series.json";RenderSeasons();}
    void RenderDescription(){
        var t=translatedIntro;var text=fullDescription;
        double width=t.ActualWidth;
        if(width<20){t.Text=text;return;}
        bool Fits(string value){
            if(value.Length==0)return true;
            var ft=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(t.FontFamily,t.FontStyle,t.FontWeight,t.FontStretch),t.FontSize,Brushes.Black,VisualTreeHelper.GetDpi(t).PixelsPerDip){MaxTextWidth=Math.Max(1,width-1),LineHeight=t.LineHeight};
            return ft.Height<=4*t.LineHeight+0.5;
        }
        bool overflow=!Fits(text);
        t.Inlines.Clear();t.MaxHeight=double.PositiveInfinity;
        void Link(string label,bool expand){var link=new Hyperlink(new Run(label));link.SetResourceReference(TextElement.ForegroundProperty,"Accent");link.Click+=(_,_)=>{descriptionExpanded=expand;RenderDescription();};t.Inlines.Add(link);}
        if(!overflow){t.Inlines.Add(new Run(text));return;}
        if(descriptionExpanded){t.Inlines.Add(new Run(text+"  "));Link("Thu gọn",false);return;}
        const string suffix="… Xem thêm";
        int[] boundaries=StringInfo.ParseCombiningCharacters(text);
        string Prefix(int count)=>count>=boundaries.Length?text.TrimEnd():text[..boundaries[count]].TrimEnd();
        int low=0,high=boundaries.Length;
        while(low<high){int mid=low+(high-low+1)/2;if(Fits(Prefix(mid)+suffix))low=mid;else high=mid-1;}
        t.Inlines.Add(new Run(Prefix(low)+"… "));Link("Xem thêm",true);
        t.MaxHeight=4*t.LineHeight;
    }
    void RenderSeasons(){seasons.Children.Clear();var local=FilmNaming.Related(film,films,settings).Where(x=>FilmNaming.Season(x).HasValue).OrderBy(x=>FilmNaming.Season(x)).ToArray();var remote=page?.Seasons??[];seasonStatus.Text=remote.Length>0?$"{remote.Length} phần nhận dạng từ trang · {local.Length} phần trong kho":"Chưa xác định tổng số phần từ Hongguo."+(local.Length>0?$" Có {local.Length} phần trong kho.":"");foreach(var r in remote){var match=films.FirstOrDefault(x=>r.Id.Length>0&&x.Id==r.Id);if(match!=null){AddLocal(match,FilmNaming.Season(match) is int n?"S"+n:r.Label);continue;}var b=B(r.Label,()=>LinkTools.Open(r.Id,this));b.ToolTip=r.Id.Length>0?"Mở trang phim gốc":"Chưa có link";b.IsEnabled=FilmOnline.Url(r.Id)!=null;seasons.Children.Add(b);}foreach(var x in local){if(remote.Any(r=>r.Id.Length>0&&r.Id==x.Id))continue;AddLocal(x,"S"+FilmNaming.Season(x));}}
    void AddLocal(Film f,string label){var b=B(label,()=>{SwitchSeason(f);});b.IsEnabled=true;b.ToolTip=f.DisplayName+" · "+(settings.Status(f) switch{1=>"Đã thực hiện",2=>"Không thực hiện",_=>"Chưa thực hiện"});if(f.Key==film.Key){b.SetResourceReference(Control.BorderBrushProperty,"Accent");b.SetResourceReference(Control.BackgroundProperty,"Accent");b.Foreground=Brushes.Black;}else b.Foreground=new SolidColorBrush(settings.Status(f)==2?Color.FromRgb(224,109,109):settings.Status(f)==1?Color.FromRgb(116,200,145):Color.FromRgb(255,147,83));seasons.Children.Add(b);}
    async void Run(bool fetch,bool force){if(busy)return;busy=true;refresh.IsEnabled=false;translate.IsEnabled=false;notice.Text="Đang xử lý…";var ct=cancel.Token;try{if(fetch&&FilmOnline.Url(film.Id)!=null){try{var result=await FilmOnline.Fetch(film.Id,ct);ct.ThrowIfCancellationRequested();if(result.Intro.Length>0||result.Seasons.Length>0){page=result;intro=result.Intro.Length>0?result.Intro:film.Intro;}else notice.Text="Trang không cung cấp dữ liệu nhận dạng được; dùng JSON địa phương.";}catch(Exception) when(!ct.IsCancellationRequested){notice.Text="Không lấy được dữ liệu Hongguo; dùng dữ liệu đã có.";}ct.ThrowIfCancellationRequested();Render();}if(force||(settings.AutoTranslate&&FilmOnline.CachedTranslation(film.OriginalTitle,intro)==null)){if(settings.TranslationProvider=="none"){notice.Text="Chọn công cụ dịch trong Cài đặt.";return;}if(string.IsNullOrWhiteSpace(film.OriginalTitle)){notice.Text="Thiếu tên phim gốc.";return;}await FilmOnline.Translate(settings.TranslationProvider,settings.TranslationModel,SecretStore.Read(settings.TranslationProvider,settings.ApiBase),film.OriginalTitle,intro,ct,settings.ApiBase);ct.ThrowIfCancellationRequested();Render();notice.Text="Đã lưu bản dịch. Tên thư mục đồng bộ sau khi đóng chi tiết.";}else if(notice.Text=="Đang xử lý…")notice.Text="Đã cập nhật.";}catch(OperationCanceledException){if(!ct.IsCancellationRequested)notice.Text="Hết thời gian chờ dịch vụ.";}catch(Exception ex){if(!ct.IsCancellationRequested)notice.Text="Không hoàn thành: "+ex.Message;}finally{if(!ct.IsCancellationRequested){busy=false;refresh.IsEnabled=FilmOnline.Url(film.Id)!=null;translate.IsEnabled=true;}}}
}
