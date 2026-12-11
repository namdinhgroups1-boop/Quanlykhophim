using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace KhoPhimManager;
public sealed class CustomizeWindow:Window
{
    public Appearance Look {get;private set;}
    public string IconPath {get;private set;}
    public string Provider {get;private set;}
    public string Model {get;private set;}
    public bool AutoTranslate {get;private set;}
    public bool FetchOnline {get;private set;}
    public string? Key {get;private set;}
    public bool MakeShortcut {get;private set;}
    readonly StackPanel appearance=new(){Margin=new Thickness(16)};
    readonly Dictionary<string,TextBox> values=new();
    readonly CheckBox count=new(){Content="Hiện số video"},size=new(){Content="Hiện dung lượng"},release=new(){Content="Hiện trạng thái phát hành"};
    readonly Image icon=new(){Width=72,Height=72,Margin=new Thickness(0,8,0,8),HorizontalAlignment=HorizontalAlignment.Left};
    readonly ComboBox provider=new(){Margin=new Thickness(0,5,0,8)};
    readonly TextBox model=new(); readonly PasswordBox password=new(){Margin=new Thickness(0,5,0,8),Padding=new Thickness(8)};
    readonly CheckBox auto=new(){Content="Tự dịch khi mở phim chưa có bản dịch"},online=new(){Content="Tự lấy mô tả và phần phim từ Hongguo khi mở chi tiết"},shortcut=new(){Content="Tạo / cập nhật shortcut Kho Phim Manager trên Desktop khi lưu"};
    bool starting=true;string currentProvider;
    public CustomizeWindow(Appearance a,string iconPath,string p,string m,bool at,bool fo,string? key,bool makeShortcut){
        Look=JsonSerializer.Deserialize<Appearance>(JsonSerializer.Serialize(a))??new();Look.Normalize();IconPath=iconPath;Provider=p;Model=m;AutoTranslate=at;FetchOnline=fo;Key=key;MakeShortcut=makeShortcut;currentProvider=p;
        Title="Tùy chỉnh giao diện và dịch thuật";Width=690;Height=700;MinWidth=480;MinHeight=430;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;SetResourceReference(BackgroundProperty,"Bg");SetResourceReference(ForegroundProperty,"TextBrush");
        var dock=new DockPanel{Margin=new Thickness(14)};var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(footer,Dock.Bottom);footer.Children.Add(B("Hủy",()=>{DialogResult=false;}));footer.Children.Add(B("Áp dụng",Save));dock.Children.Add(footer);
        var tabs=new TabControl();dock.Children.Add(tabs);Content=dock;
        tabs.Items.Add(new TabItem{Header="Giao diện",Content=new ScrollViewer{Content=appearance,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});BuildAppearance();
        var icons=new StackPanel{Margin=new Thickness(16)};icons.Children.Add(T("Biểu tượng cửa sổ và shortcut",18));icons.Children.Add(icon);icon.Source=IconTools.Load(IconPath)??IconTools.DefaultIcon();icons.Children.Add(B("Chọn ICO / PNG / JPG…",()=>{var dlg=new OpenFileDialog{Filter="Ảnh biểu tượng|*.ico;*.png;*.jpg;*.jpeg"};if(dlg.ShowDialog(this)==true)try{IconPath=IconTools.Import(dlg.FileName);icon.Source=IconTools.Load(IconPath);}catch(Exception ex){MessageBox.Show(this,ex.Message);}}));icons.Children.Add(B("Khôi phục icon mặc định",()=>{IconPath="";icon.Source=IconTools.DefaultIcon();}));shortcut.IsChecked=MakeShortcut;icons.Children.Add(shortcut);icons.Children.Add(T("Icon cửa sổ được cập nhật khi lưu. Icon Taskbar có thể theo shortcut đã ghim; hãy bỏ ghim và ghim lại nếu cần. Icon nhúng EXE chỉ đổi khi build lại.",13));tabs.Items.Add(new TabItem{Header="Biểu tượng",Content=new ScrollViewer{Content=icons}});
        var tr=new StackPanel{Margin=new Thickness(16)};tr.Children.Add(T("Công cụ dịch (chỉ gọi mạng khi được bật hoặc nhấn dịch)",15));provider.Items.Add(new ComboBoxItem{Content="Không dịch tự động",Tag="none"});provider.Items.Add(new ComboBoxItem{Content="Gemini API",Tag="gemini"});provider.Items.Add(new ComboBoxItem{Content="OpenAI API",Tag="openai"});provider.SelectedValuePath="Tag";provider.SelectedValue=p; if(provider.SelectedIndex<0)provider.SelectedIndex=0;tr.Children.Add(provider);tr.Children.Add(T("Tên model (tùy tài khoản và model còn khả dụng)",13));model.Text=m;tr.Children.Add(model);tr.Children.Add(T("API Key (mã hóa Windows DPAPI theo tài khoản hiện tại)",13));password.Password=key??(p=="none"?"":SecretStore.Read(p));tr.Children.Add(password);auto.IsChecked=at;online.IsChecked=fo;tr.Children.Add(auto);tr.Children.Add(online);tr.Children.Add(T("Bản dịch và mô tả tải được lưu riêng để dùng offline. Chỉ gửi tên gốc và mô tả tới nhà cung cấp dịch khi dịch; có thể phát sinh chi phí. Không gửi đường dẫn, video hoặc API key lên GitHub.",13));tabs.Items.Add(new TabItem{Header="Dịch thuật",Content=new ScrollViewer{Content=tr}});
        provider.SelectionChanged+=(_,_)=>{if(starting)return;var np=provider.SelectedValue as string??"none";if(np==currentProvider)return;currentProvider=np;model.Text=np=="openai"?"gpt-4.1-mini":"gemini-2.5-flash";password.Password=np=="none"?"":SecretStore.Read(np);};starting=false;
    }
    static TextBlock T(string text,double font=13){var b=new TextBlock{Text=text,FontSize=font,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,4)};return b;}
    static Button B(string text,Action act){var b=new Button{Content=text,Margin=new Thickness(0,3,8,3)};b.Click+=(_,_)=>act();return b;}
    void Field(string key,string label,string value){var row=new DockPanel{Margin=new Thickness(0,3,0,3)};var b=new TextBox{Text=value,Width=135};DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);row.Children.Add(T(label));appearance.Children.Add(row);values[key]=b;}
    void BuildAppearance(){appearance.Children.Clear();values.Clear();appearance.Children.Add(T("Màu sắc (#RRGGBB)",18));Field("bg","Màu nền",Look.Background);Field("panel","Màu vùng nội dung",Look.Panel);Field("accent","Màu điểm nhấn",Look.Accent);Field("text","Màu chữ",Look.Text);Field("tipbg","Màu nền chú thích",Look.TipBackground);Field("tipfg","Màu chữ chú thích",Look.TipText);appearance.Children.Add(T("Kích thước và bố cục (DIP)",18));string N(double x)=>x.ToString(CultureInfo.InvariantCulture);Field("sidebar","Chiều rộng thanh bên (200–420)",N(Look.SidebarWidth));Field("radius","Bo góc poster (0–28)",N(Look.Radius));Field("spacing","Khoảng cách poster (2–36)",N(Look.Spacing));Field("title","Cỡ chữ tên phim (10–26)",N(Look.TitleSize));Field("info","Cỡ chữ thông tin (9–22)",N(Look.InfoSize));Field("lines","Số dòng tên phim (1–5)",N(Look.TitleLines));Field("hover","Độ tối khi rê chuột (%)",N(Look.HoverOpacity*100));count.IsChecked=Look.ShowCount;size.IsChecked=Look.ShowSize;release.IsChecked=Look.ShowRelease;appearance.Children.Add(count);appearance.Children.Add(size);appearance.Children.Add(release);appearance.Children.Add(B("Khôi phục giao diện mặc định",()=>{Look=new();BuildAppearance();}));}
    void Save(){try{string S(string k)=>values[k].Text.Trim();double N(string k){if(!double.TryParse(S(k).Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out var x)||!double.IsFinite(x))throw new FormatException("Thông số số không hợp lệ: "+k);return x;}string C(string k){var s=S(k);if(Appearance.Color(s,"")=="")throw new FormatException("Màu phải theo dạng #RRGGBB: "+k);return s;}
        var a=new Appearance{Background=C("bg"),Panel=C("panel"),Accent=C("accent"),Text=C("text"),TipBackground=C("tipbg"),TipText=C("tipfg"),SidebarWidth=N("sidebar"),Radius=N("radius"),Spacing=N("spacing"),TitleSize=N("title"),InfoSize=N("info"),TitleLines=(int)Math.Clamp(N("lines"),1,5),HoverOpacity=N("hover")/100,ShowCount=count.IsChecked==true,ShowSize=size.IsChecked==true,ShowRelease=release.IsChecked==true};a.Normalize();Look=a;Provider=provider.SelectedValue as string??"none";Model=model.Text.Trim();Key=Provider=="none"?null:password.Password;AutoTranslate=auto.IsChecked==true;FetchOnline=online.IsChecked==true;MakeShortcut=shortcut.IsChecked==true;DialogResult=true;
    }catch(Exception ex){MessageBox.Show(this,ex.Message,"Kiểm tra cài đặt");}}
}
