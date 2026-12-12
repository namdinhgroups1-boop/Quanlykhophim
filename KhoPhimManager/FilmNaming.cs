using System.IO;
using System.Text.RegularExpressions;
namespace KhoPhimManager;

public sealed record NamePreference(string? ManualTitle=null,string? QueueTitle=null,string? UnqueuedTitle=null);
public static class FilmNaming
{
    public static (int? Number,string Body) Numbered(string name)
    {
        var m=Regex.Match(name.Trim(),@"^(\d+)\s*[._]\s*(.+)$");
        return m.Success&&int.TryParse(m.Groups[1].Value,out var n)&&n>0?(n,m.Groups[2].Value.Trim()):(null,name.Trim());
    }
    public static (string Base,int? Season) Split(string title,bool legacy=false)
    {
        title=Numbered(title).Body;
        var m=Regex.Match(title,@"^(.*?)[\s:：\-]*第([一二三四五六七八九十两0-9]+)[季部]\s*$");
        if(!m.Success)m=Regex.Match(title,@"^(.*?)[\s:：\-]+(?:Phần|Mùa|Season|S)\s*([0-9]+)\s*$",RegexOptions.IgnoreCase);
        if(!m.Success&&legacy)m=Regex.Match(title,@"^(.*?)\s+([0-9]+)\s*$");
        if(!m.Success||string.IsNullOrWhiteSpace(m.Groups[1].Value))return (title,null);
        var val=m.Groups[2].Value;
        if(!int.TryParse(val,out int n)){
            const string digits="零一二三四五六七八九";val=val.Replace('两','二');var bits=val.Split('十');
            n=bits.Length==2?(bits[0].Length==0?10:bits[0].Length==1?digits.IndexOf(bits[0][0])*10:-100)+(bits[1].Length==0?0:bits[1].Length==1?digits.IndexOf(bits[1][0]):-100):val.Length==1?digits.IndexOf(val[0]):0;
        }
        return n>0?(m.Groups[1].Value.Trim(),n):(title,null);
    }
    public static int? Season(Film f){
        var explicitSeason=Split(f.OriginalTitle).Season??Split(f.Name).Season??Split(f.MetadataFolder).Season??Split(Translated(f)??"").Season;
        if(explicitSeason.HasValue)return explicitSeason;
        var legacy=Split(f.Name,true).Season;
        // Old names may end in a bare part number; exclude year-like large numbers.
        if(legacy is not (>0 and <=20))return null;
        var translated=Translated(f);
        if(!string.IsNullOrWhiteSpace(translated)&&string.Equals(Numbered(f.Name).Body,translated.Trim(),StringComparison.OrdinalIgnoreCase)&&!Numbered(f.Name).Number.HasValue)return null;
        return legacy;
    }
    static string GroupBase(Film f)=>!string.IsNullOrWhiteSpace(f.OriginalTitle)?Split(f.OriginalTitle,Season(f).HasValue).Base:Split(f.Name,Season(f).HasValue).Base;
    public static Film[] Related(Film selected,IEnumerable<Film> all)
    {
        var list=all.ToArray();var group=new HashSet<string>(StringComparer.OrdinalIgnoreCase){selected.Folder};
        var ids=new HashSet<string>(StringComparer.Ordinal);if(selected.Id.Length>0)ids.Add(selected.Id);
        bool changed;do{
            changed=false;
            foreach(var f in list){
                bool same=group.Contains(f.Folder)|| (f.Id.Length>0&&ids.Contains(f.Id)) ||
                    ((Season(selected).HasValue||Season(f).HasValue)&&GroupBase(selected).Length>0&&
                    (string.Equals(GroupBase(selected),GroupBase(f),StringComparison.OrdinalIgnoreCase)||
                    ((string.IsNullOrWhiteSpace(selected.OriginalTitle)||string.IsNullOrWhiteSpace(f.OriginalTitle))&&string.Equals(Split(selected.Name,true).Base,Split(f.Name,true).Base,StringComparison.OrdinalIgnoreCase))));
                if(!same)continue;
                changed|=group.Add(f.Folder);if(f.Id.Length>0)changed|=ids.Add(f.Id);
                foreach(var s in FilmOnline.CachedPage(f.Id)?.Seasons??[])if(s.Id.Length>0)changed|=ids.Add(s.Id);
            }
        }while(changed);
        return list.Where(f=>group.Contains(f.Folder)).ToArray();
    }
    public static string? Translated(Film f)=>FilmOnline.CachedTitle(f.OriginalTitle,f.Intro,f.Id);
    public static string BaseTitle(Film f,Settings s,bool queue=true)
    {
        s.Names.TryGetValue(f.Key,out var pref);
        if(queue&&!string.IsNullOrWhiteSpace(pref?.QueueTitle))return pref.QueueTitle;
        if(!string.IsNullOrWhiteSpace(pref?.ManualTitle))return pref.ManualTitle;
        var title=Translated(f);
        if(!string.IsNullOrWhiteSpace(title)){
            var parsed=Split(title,Season(f).HasValue);return parsed.Base;
        }
        if(!queue&&!string.IsNullOrWhiteSpace(pref?.UnqueuedTitle))return pref.UnqueuedTitle;
        return Split(f.Name,Season(f).HasValue).Base;
    }
    public static bool HasTitle(Film f,Settings s)=>(s.Names.TryGetValue(f.Key,out var p)&&(!string.IsNullOrWhiteSpace(p.ManualTitle)||!string.IsNullOrWhiteSpace(p.QueueTitle)))||!string.IsNullOrWhiteSpace(Translated(f));
    public static string Format(int? number,string title,int? season)=>SafeName((number.HasValue?$"{number}. ":"")+title+(season.HasValue?$" S{season}":""));
    public static string Desired(Film f,Settings s)=>HasTitle(f,s)?Format(Numbered(f.Name).Number,BaseTitle(f,s),Season(f)):f.Name;
    public static string SafeName(string text)
    {
        var invalid=Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").ToHashSet();
        string result=new string(text.Select(c=>char.IsControl(c)||invalid.Contains(c)?' ':c).ToArray());
        result=Regex.Replace(result,@"\s+"," ").Trim().TrimEnd('.',' ');
        if(result.Length==0||result is "." or "..")throw new IOException("Tên phim không hợp lệ.");
        if(Regex.IsMatch(result,@"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",RegexOptions.IgnoreCase))result="_"+result;
        if(result.Length>200)throw new IOException("Tên thư mục quá dài (tối đa 200 ký tự).");
        return result;
    }
    public static int QueueNumber(Film[] group,IEnumerable<Film> all)
    {
        var nums=group.Select(f=>Numbered(f.Name).Number).Where(n=>n.HasValue).Select(n=>n!.Value).Distinct().ToArray();
        if(nums.Length>1)throw new IOException("Các phần đang có nhiều số thứ tự khác nhau. Hãy thống nhất số trước khi xếp hàng.");
        if(nums.Length==1){if(all.Any(f=>!group.Any(g=>g.Folder.Equals(f.Folder,StringComparison.OrdinalIgnoreCase))&&Numbered(f.Name).Number==nums[0]))throw new IOException("Số thứ tự đã được dùng bởi bộ phim khác; hãy kiểm tra lại kho.");return nums[0];}
        return checked(all.Select(f=>Numbered(f.Name).Number??0).DefaultIfEmpty().Max()+1);
    }
    // Validate every destination first; do not overwrite any existing file/folder. Roll back completed moves if a move fails.
    public static void Move(IReadOnlyList<(Film Film,string Name)> plan)
    {
        var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var moves=new List<(string Old,string New)>();
        foreach(var item in plan){var old=item.Film.Folder;var next=Path.Combine(Path.GetDirectoryName(old)!,SafeName(item.Name));
            if(!targets.Add(next))throw new IOException("Hai phần có cùng tên đích: "+next);
            if(!Directory.Exists(old))throw new DirectoryNotFoundException(old);
            if(string.Equals(old,next,StringComparison.Ordinal))continue;
            if(!string.Equals(old,next,StringComparison.OrdinalIgnoreCase)&&(Directory.Exists(next)||File.Exists(next)))throw new IOException("Đã tồn tại thư mục/tệp: "+next);
            moves.Add((old,next));
        }
        var completed=new List<(string Old,string New)>();
        try{foreach(var move in moves){Rename(move.Old,move.New);completed.Add(move);}}
        catch(Exception ex){var errors=new List<string>();foreach(var move in completed.AsEnumerable().Reverse())try{Rename(move.New,move.Old);}catch(Exception rollback){errors.Add(rollback.Message);}throw new IOException(ex.Message+(errors.Count>0?" | Không khôi phục được một số thư mục: "+string.Join("; ",errors):" | Các thay đổi đã thực hiện được hoàn tác."),ex);}
    }
    static void Rename(string old,string next){if(OperatingSystem.IsWindows()&&string.Equals(old,next,StringComparison.OrdinalIgnoreCase)){var temp=Path.Combine(Path.GetDirectoryName(old)!,".kpm-rename-"+Guid.NewGuid().ToString("N"));Directory.Move(old,temp);try{Directory.Move(temp,next);}catch{Directory.Move(temp,old);throw;}}else Directory.Move(old,next);}
}
