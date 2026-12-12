using System.IO;
using System.Text.RegularExpressions;
namespace KhoPhimManager;
public static class Numbering
{
    public static int Number(string name)=>int.TryParse(Regex.Match(name,@"^([0-9]+)\.\s+").Groups[1].Value,out var n)?n:0;
    public static string Strip(string name)=>Regex.Replace(name,@"^[0-9]+\.\s+","");
    public static (string Base,int Season) Part(string title)
    {
        title=Strip(title.Trim());
        var m=Regex.Match(title,@"^(.*?)[\s:：\-]*(?:第([一二三四五六七八九十两0-9]+)[季部]|\s+(?:S|Season|Phần|Mùa|Quý)\s*([0-9]+))\s*$",RegexOptions.IgnoreCase);
        if(!m.Success)return(title,0);
        var v=m.Groups[2].Success?m.Groups[2].Value:m.Groups[3].Value;
        if(!int.TryParse(v,out var n)) { const string digits="零一二三四五六七八九"; v=v.Replace('两','二');var p=v.Split('十');n=p.Length==2?(p[0].Length==0?10:digits.IndexOf(p[0][0])*10)+(p[1].Length==0?0:digits.IndexOf(p[1][0])):v.Length==1?digits.IndexOf(v[0]):0; }
        return n>0?(m.Groups[1].Value.Trim(),n):(title,0);
    }
    public static string Group(Film f)=>!string.IsNullOrWhiteSpace(f.OriginalTitle)?Part(f.OriginalTitle).Base:!string.IsNullOrWhiteSpace(f.Id)?"id:"+f.Id:"key:"+f.Key;
    public static int Season(Film f){int n=Part(f.OriginalTitle).Season;if(n==0)n=Part(f.Name).Season;return n>0?n:1;}
    public static string Safe(string name){foreach(var c in Path.GetInvalidFileNameChars())name=name.Replace(c,'-');name=Regex.Replace(name,@"\s+"," ").Trim().TrimEnd('.');if(name.Length==0||name.Length>160||Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)",RegexOptions.IgnoreCase))throw new IOException("Tên thư mục không hợp lệ hoặc quá dài.");return name;}
    public static bool HasChinese(string value)=>Regex.IsMatch(value,@"[\u3400-\u9fff\uf900-\ufaff]");
    public static Translation? Cached(Film f){var intro=FilmOnline.CachedPage(f.Id)?.Intro;return (!string.IsNullOrWhiteSpace(intro)?FilmOnline.CachedTranslation(f.OriginalTitle,intro):null)??FilmOnline.CachedTranslation(f.OriginalTitle,f.Intro);}
    public static (Film Film,string Target)[] Plan(Film selected,Film[] all,bool take,string translated)
    {
        var group=all.Where(f=>Group(f)==Group(selected)).ToArray();
        if(group.Length==0)throw new IOException("Không tìm thấy bộ phim.");
        var nums=group.Select(f=>Number(f.Name)).Where(n=>n>0).Distinct().ToArray();
        if(nums.Length>1&&take)throw new IOException("Các phần đang có số khác nhau. Hãy bỏ lấy số trước.");
        int number=0;
        if(take){number=nums.Length==1?nums[0]:checked(all.Select(f=>Number(f.Name)).DefaultIfEmpty(0).Max()+1);if(all.Any(f=>Group(f)!=Group(selected)&&Number(f.Name)==number))throw new IOException("Số đã thuộc phim khác.");}
        if(group.GroupBy(Season).Any(g=>g.Count()>1))throw new IOException("Không xác định duy nhất các phần. Kiểm tra tên gốc và số phần.");
        var title=Part(translated).Base;if(string.IsNullOrWhiteSpace(title)||HasChinese(title))throw new IOException("Cần tên tiếng Việt đã dịch.");
        if(take&&nums.Length==1){var existing=group.First(f=>Number(f.Name)==number);var old=Part(existing.Name).Base;if(!HasChinese(old))title=old;}
        var plan=group.OrderBy(Season).Select(f=>(Film:f,Target:Path.Combine(Path.GetDirectoryName(f.Folder)!,Safe((take?$"{number}. ":"")+title+" S"+Season(f))))).ToArray();
        foreach(var p in plan)if(!p.Film.Folder.Equals(p.Target,StringComparison.OrdinalIgnoreCase)&&(Directory.Exists(p.Target)||File.Exists(p.Target)))throw new IOException("Trùng tên: "+p.Target);
        return plan;
    }
}
