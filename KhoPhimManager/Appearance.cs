namespace KhoPhimManager;
public sealed class Appearance
{
    public string Background {get;set;}="#201C19";
    public string Panel {get;set;}="#29241F";
    public string Accent {get;set;}="#FF851B";
    public string Text {get;set;}="#F4F1EE";
    public string TipBackground {get;set;}="#151515";
    public string TipText {get;set;}="#FFFFFF";
    public double ScrollWidth {get;set;}=4;
    public double SidebarWidth {get;set;}=230;
    public double Radius {get;set;}=10;
    public double Spacing {get;set;}=12;
    public double TitleSize {get;set;}=13;
    public double InfoSize {get;set;}=12;
    public int TitleLines {get;set;}=2;
    public double HoverOpacity {get;set;}=.4;
    public bool ShowCount {get;set;}=true;
    public bool ShowSize {get;set;}=true;
    public bool ShowRelease {get;set;}=true;
    public void Normalize(){
        ScrollWidth=Clamp(ScrollWidth,3,12,4); SidebarWidth=Clamp(SidebarWidth,200,420,230); Radius=Clamp(Radius,0,28,10); Spacing=Clamp(Spacing,2,36,12);
        TitleSize=Clamp(TitleSize,10,26,13); InfoSize=Clamp(InfoSize,9,22,12); TitleLines=Math.Clamp(TitleLines,1,5); HoverOpacity=Clamp(HoverOpacity,0,.85,.4);
        Background=Color(Background,"#201C19"); Panel=Color(Panel,"#29241F"); Accent=Color(Accent,"#FF851B"); Text=Color(Text,"#F4F1EE"); TipBackground=Color(TipBackground,"#151515"); TipText=Color(TipText,"#FFFFFF");
    }
    static double Clamp(double x,double min,double max,double fallback)=>double.IsFinite(x)?Math.Clamp(x,min,max):fallback;
    public static string Color(string? s,string fallback)=>s!=null&&System.Text.RegularExpressions.Regex.IsMatch(s,"^#[0-9a-fA-F]{6}$")?s:fallback;
}
