using System.IO;

namespace KhoPhimManager;

// A row pairs only identical file stems in the same actual directory.
// Unmatched files remain visible; neither their names nor their contents are changed.
public sealed record MediaRow(int? Number,int Season,DateTime Created,string Folder,string Stem,
    LocalMedia? Video,LocalMedia? Mp3,LocalMedia? Srt)
{
    public string NoLabel=>Number?.ToString()??"";
    public string VideoName=>Video?.Name??"";
    public string VideoSize=>Video?.SizeLabel??"";
    public string Mp3Name=>Mp3?.Name??"";
    public string Mp3Size=>Mp3?.SizeLabel??"";
    public string SrtName=>Srt?.Name??"";
    public LocalMedia? FileAt(string key)=>key switch{"video"=>Video,"mp3"=>Mp3,"srt"=>Srt,_=>null};
}
public static class MediaInventory
{
    public static MediaRow[] Build(IEnumerable<Film> films,Settings settings,string query)
    {
        query=query.Trim();
        var rows=new List<MediaRow>();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var f in films.Where(f=>settings.Status(f)==0)){
            int? number=FilmNaming.Numbered(f.Name).Number;
            int season=FilmNaming.Season(f)??0;
            bool filmMatch=query.Length==0||Library.Matches(f,query);
            foreach(var folder in f.Media.Where(m=>IsMedia(m.FullPath)&&seen.Add(m.FullPath))
                .GroupBy(m=>m.Folder,StringComparer.Ordinal)){
                foreach(var group in folder.GroupBy(m=>Path.GetFileNameWithoutExtension(m.Name),StringComparer.OrdinalIgnoreCase)){
                    if(!filmMatch&&!group.Any(m=>m.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)||m.Folder.Contains(query,StringComparison.CurrentCultureIgnoreCase)))continue;
                    // Ordinarily Windows permits only one file per stem/extension.
                    // Keep every entry even on case-sensitive volumes or unusual input.
                    var video=ByExtension(group,".mp4");var mp3=ByExtension(group,".mp3");var srt=ByExtension(group,".srt");
                    if(video.Length>1||mp3.Length>1||srt.Length>1){
                        // Ambiguous case-sensitive names: never guess which file belongs to which.
                        foreach(var m in video)rows.Add(new(number,season,f.Created,folder.Key,group.Key,m,null,null));
                        foreach(var m in mp3)rows.Add(new(number,season,f.Created,folder.Key,group.Key,null,m,null));
                        foreach(var m in srt)rows.Add(new(number,season,f.Created,folder.Key,group.Key,null,null,m));
                    }else rows.Add(new(number,season,f.Created,folder.Key,group.Key,video.FirstOrDefault(),mp3.FirstOrDefault(),srt.FirstOrDefault()));
                }
            }
        }
        return rows.ToArray();
    }
    static bool IsMedia(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mp3" or ".srt";
    static LocalMedia[] ByExtension(IEnumerable<LocalMedia> files,string extension)=>files.Where(m=>Path.GetExtension(m.FullPath).Equals(extension,StringComparison.OrdinalIgnoreCase)).OrderBy(m=>m.FullPath,StringComparer.Ordinal).ToArray();
    public static bool IsSortKey(string? key)=>key is "no" or "video" or "videoSize" or "mp3" or "mp3Size" or "srt" or "path";
    // Missing numbers/files always stay last. Numeric values are compared as numbers, not formatted strings.
    public static MediaRow[] Sort(IEnumerable<MediaRow> source,string key,bool descending)
    {
        var names=Comparer<string>.Create(Library.CompareName);
        int CompareOptional<T>(T? a,T? b) where T:struct,IComparable<T> =>
            !a.HasValue?(b.HasValue?1:0):!b.HasValue?-1:descending?b.Value.CompareTo(a.Value):a.Value.CompareTo(b.Value);
        int CompareText(string? a,string? b)=>string.IsNullOrEmpty(a)?(string.IsNullOrEmpty(b)?0:1):string.IsNullOrEmpty(b)?-1:descending?names.Compare(b,a):names.Compare(a,b);
        int Compare(MediaRow a,MediaRow b){
            int result=key switch{
                "video"=>CompareText(a.Video?.Name,b.Video?.Name),"videoSize"=>CompareOptional(a.Video?.Bytes,b.Video?.Bytes),
                "mp3"=>CompareText(a.Mp3?.Name,b.Mp3?.Name),"mp3Size"=>CompareOptional(a.Mp3?.Bytes,b.Mp3?.Bytes),
                "srt"=>CompareText(a.Srt?.Name,b.Srt?.Name),"path"=>CompareText(a.Folder,b.Folder),
                _=>CompareOptional(a.Number,b.Number)};
            if(result!=0)return result;
            result=(a.Number??int.MaxValue).CompareTo(b.Number??int.MaxValue);if(result!=0)return result;
            if(!a.Number.HasValue&&!b.Number.HasValue){result=b.Created.CompareTo(a.Created);if(result!=0)return result;}
            result=a.Season.CompareTo(b.Season);if(result!=0)return result;
            result=names.Compare(a.Folder,b.Folder);if(result!=0)return result;
            result=names.Compare(a.Stem,b.Stem);if(result!=0)return result;
            return StringComparer.Ordinal.Compare(a.Video?.FullPath??a.Mp3?.FullPath??a.Srt?.FullPath,b.Video?.FullPath??b.Mp3?.FullPath??b.Srt?.FullPath);
        }
        return source.OrderBy(x=>x,Comparer<MediaRow>.Create(Compare)).ToArray();
    }
}
