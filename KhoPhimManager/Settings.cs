using System.IO;
using System.Text.Json;
namespace KhoPhimManager;
public sealed class Settings
{
    public MergeOptions Merge {get;set;}=new();
    public int MergeSettingsVersion {get;set;}
    public int LayoutVersion {get;set;}
    public Dictionary<string,double> MediaColumnWidths {get;set;}=new();
    public string MediaSort {get;set;}="no";
    public bool MediaDescending {get;set;}
    public HashSet<int> ReleasedNumbers {get;set;}=new();
    public Dictionary<string,NamePreference> Names {get;set;}=new(StringComparer.Ordinal);
    public Appearance Look {get;set;}=new();
    public string IconPath {get;set;}="";
    public string TranslationProvider {get;set;}="none";
    public string ApiBase {get;set;}="";
    public string TranslationModel {get;set;}="gemini-2.5-flash";
    public bool AutoTranslate {get;set;}
    public bool FetchOnline {get;set;}
    public string Root {get;set;}="";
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
    public int Status(Film film){
        if(FilmNaming.NameStatus(film.Name) is int marker)return marker;
        // Removing a previously committed status marker (including recovery after a
        // rename before settings were saved) means pending. Legacy unmarked Done
        // still uses its saved status until the marker migration is committed.
        if(Names.TryGetValue(film.Key,out var pref)&&pref.LastFolderName is string prior&&FilmNaming.NameStatus(prior).HasValue)return 0;
        return Status(film.Key);
    }
    public void SetStatus(string key,int status){Done.Remove(key);Skipped.Remove(key);if(status==1)Done.Add(key);else if(status==2)Skipped.Add(key);}
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KhoPhimManager");
    public static string FilePath => Path.Combine(DataDirectory,"settings.json");
    public static Settings Load(string? file=null) {
        file??=FilePath;
        foreach(string candidate in new[]{file,file+".bak"}) try {
            if(!File.Exists(candidate)) continue;
            var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(candidate))??new Settings();
            s.Merge??=new(); if(s.MergeSettingsVersion<1){s.Merge=s.Merge with{Mode="copy"};s.MergeSettingsVersion=1;} s.ReleasedNumbers=new(); s.MediaColumnWidths??=new(); if(!MediaInventory.IsSortKey(s.MediaSort))s.MediaSort="no"; s.Names??=new(); s.Look??=new(); s.Look.Normalize(); s.IconPath??=""; s.TranslationModel??="gemini-2.5-flash"; s.TranslationProvider??="none"; s.Root??=""; s.Done??=new(); s.Skipped??=new(); s.Skipped.ExceptWith(s.Done); s.ApiBase??=""; s.Zoom=double.IsFinite(s.Zoom)?Math.Clamp(s.Zoom,75,270):180;
            if(s.LayoutVersion<22){s.Look.ScrollWidth=Math.Min(s.Look.ScrollWidth,4);if(s.Look.TitleSize==14)s.Look.TitleSize=13;s.LayoutVersion=22;}
            if(s.LayoutVersion<23){s.Look.ScrollWidth=4;s.LayoutVersion=23;}
            if(s.Sort is not ("name" or "modified" or "created" or "size")) s.Sort="name";
            return s;
        } catch(IOException) { } catch(UnauthorizedAccessException) { } catch(JsonException) { }
        return new(){MergeSettingsVersion=1};
    }
    public void Save(string? file=null) {
        MergeSettingsVersion=1; file??=FilePath; Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        string temp=file+".tmp"; File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
        if(File.Exists(file)) File.Replace(temp,file,file+".bak",true); else File.Move(temp,file);
    }
}
