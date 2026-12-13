using System.IO;

namespace KhoPhimManager;

// Each actual directory uses max(MP4, MP3, SRT) rows. Names are only a pairing preference.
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
                var video=ByExtension(folder,".mp4");var mp3=ByExtension(folder,".mp3");var srt=ByExtension(folder,".srt");
                int count=Math.Max(video.Length,Math.Max(mp3.Length,srt.Length));
                var slots=new LocalMedia?[count,3];
                for(int i=0;i<video.Length;i++)slots[i,0]=video[i];
                Place(mp3,1);Place(srt,2);
                for(int i=0;i<count;i++){
                    var v=slots[i,0];var a=slots[i,1];var t=slots[i,2];
                    if(!filmMatch&&!new[]{v,a,t}.OfType<LocalMedia>().Any(m=>m.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)||m.Folder.Contains(query,StringComparison.CurrentCultureIgnoreCase)))continue;
                    rows.Add(new(number,season,f.Created,folder.Key,(i+1).ToString("D8"),v,a,t));
                }
                void Place(LocalMedia[] files,int column){
                    var remaining=new List<LocalMedia>();
                    var matchRows=new Dictionary<string,Queue<int>>(StringComparer.OrdinalIgnoreCase);
                    // Reserve matching stems first using an index, then fill free positions.
                    for(int i=0;i<count;i++)for(int j=0;j<column;j++)if(slots[i,j] is LocalMedia prior){
                        string stem=Path.GetFileNameWithoutExtension(prior.Name);
                        if(!matchRows.TryGetValue(stem,out var queue))matchRows[stem]=queue=new Queue<int>();
                        queue.Enqueue(i);
                    }
                    foreach(var file in files){
                        int match=-1;
                        if(matchRows.TryGetValue(Path.GetFileNameWithoutExtension(file.Name),out var queue))
                            while(queue.TryDequeue(out int i))if(slots[i,column]==null){match=i;break;}
                        if(match>=0)slots[match,column]=file;else remaining.Add(file);
                    }
                    int next=0;foreach(var file in remaining){while(slots[next,column]!=null)next++;slots[next++,column]=file;}
                }
            }
        }
        return rows.ToArray();
    }
    static bool IsMedia(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mp3" or ".srt";
    static LocalMedia[] ByExtension(IEnumerable<LocalMedia> files,string extension)=>files.Where(m=>Path.GetExtension(m.FullPath).Equals(extension,StringComparison.OrdinalIgnoreCase)).OrderBy(m=>m.Name,Comparer<string>.Create(Library.CompareName)).ThenBy(m=>m.FullPath,StringComparer.Ordinal).ToArray();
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
