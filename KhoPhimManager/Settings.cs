using System.IO;
using System.Text.Json;
namespace KhoPhimManager;
public sealed class Settings
{
    public Appearance Look {get;set;}=new();
    public string IconPath {get;set;}="";
    public string TranslationProvider {get;set;}="none";
    public string ApiBase {get;set;}="";
    public string TranslationModel {get;set;}="gemini-2.5-flash";
    public bool AutoTranslate {get;set;}
    public bool TranslateOnStartup {get;set;}=true;
    public bool MergeAfterDownload {get;set;}=true;
    public bool DeleteAfterMerge {get;set;}=true;
    public string FfmpegPath {get;set;}="";
    public string PreferredQuality {get;set;}="1080p";
    public string EpisodeNaming {get;set;}="S01E001";
    public int ParallelEpisodes {get;set;}=4;
    public bool FetchOnline {get;set;}
    public string Root {get;set;}="";
    public string CatalogUrl {get;set;}="https://hongguoduanju.com/category/comic-drama";
    public double CatalogZoom {get;set;}=126;
    public double CatalogGap {get;set;}=14;
    public bool CatalogShowTitle {get;set;}=true;
    public bool CatalogShowCount {get;set;}=true;
    public bool CatalogShowPart {get;set;}=true;
    public double Zoom {get;set;}=180;
    public string Sort {get;set;}="name";
    public bool Descending {get;set;}
    public bool FollowExplorer {get;set;}=true;
    public bool AutoSync {get;set;}=true;
    public bool SidebarHidden {get;set;}
    public bool Maximized {get;set;}=true;
    public double Width {get;set;}=1250;
    public double Height {get;set;}=800;
    public HashSet<string> Done {get;set;}=new(StringComparer.Ordinal);
    public HashSet<string> Skipped {get;set;}=new(StringComparer.Ordinal);
    public int Status(string key)=>Done.Contains(key)?1:Skipped.Contains(key)?2:0;
    public void SetStatus(string key,int status){Done.Remove(key);Skipped.Remove(key);if(status==1)Done.Add(key);else if(status==2)Skipped.Add(key);}
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KhoPhimManager");
    public static string FilePath => Path.Combine(DataDirectory,"settings.json");
    public static Settings Load(string? file=null) {
        file??=FilePath;
        foreach(string candidate in new[]{file,file+".bak"}) try {
            if(!File.Exists(candidate)) continue;
            var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(candidate))??new Settings();
            s.Look??=new(); s.Look.Normalize(); s.IconPath??=""; s.TranslationModel??="gemini-2.5-flash"; s.TranslationProvider??="none"; s.Root??=""; s.Done??=new(); s.Skipped??=new(); s.Skipped.ExceptWith(s.Done); s.ApiBase??=""; s.Zoom=double.IsFinite(s.Zoom)?Math.Clamp(s.Zoom,75,270):180;
            s.CatalogUrl??="https://hongguoduanju.com/category/comic-drama";s.CatalogZoom=double.IsFinite(s.CatalogZoom)?Math.Clamp(s.CatalogZoom,90,240):126;s.CatalogGap=double.IsFinite(s.CatalogGap)?Math.Clamp(s.CatalogGap,4,28):14;
            if(s.Sort is not ("name" or "modified" or "created" or "size")) s.Sort="name";
            return s;
        } catch(IOException) { } catch(UnauthorizedAccessException) { } catch(JsonException) { }
        return new();
    }
    public void Save(string? file=null) {
        file??=FilePath; Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        string temp=file+".tmp"; File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
        if(File.Exists(file)) File.Replace(temp,file,file+".bak",true); else File.Move(temp,file);
    }
}
