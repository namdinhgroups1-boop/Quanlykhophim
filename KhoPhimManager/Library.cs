using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace KhoPhimManager;

public sealed record LocalMedia(string FullPath,long Bytes)
{
    public string Name=>Path.GetFileName(FullPath);
    public string Folder=>Path.GetDirectoryName(FullPath)??"";
    public string SizeLabel=>Library.Size(Bytes);
}
public sealed record CastMember(string Name, string Role, string UserId);
public sealed record Film(string Key, string Folder, string Name, string Poster, long PosterStamp, string Id, string OriginalTitle, string Intro, int? EpisodeCount, bool? Complete, string[] Tags, CastMember[] Cast, string Rating, string MetadataFolder, string CoverUrl, int VideoCount, long Bytes, DateTime Created, DateTime Modified, string Warning)
{
    public string[] Mp4Paths {get;init;}=[];
    public LocalMedia[] Media {get;init;}=[];
    public string? DisplayOverride {get;init;}
    public bool GroupGap {get;init;}
    public string DisplayName => DisplayOverride??Name;
    public string Release => Complete switch { true => "Hoàn thành", false => "Đang ra", _ => "Chưa rõ" };
    public string ReleaseColor => Complete switch { true => "#387F55", false => "#CE6408", _ => "#5C5752" };
    public string Summary => $"{VideoCount} video  ·  {Library.Size(Bytes)}";
    public string SizeLabel => Library.Size(Bytes);
    public string CountLabel => $"{VideoCount} video";
    public string SeasonLabel => FilmNaming.Season(this) is int n?$"S{n}":"";
}
public sealed record ScanResult(Film[] Films, string Warning, long? Available, long? Total);
public static class Library
{
    static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".ts", ".flv", ".mpeg", ".mpg", ".m2ts", ".3gp" };
    static readonly EnumerationOptions SafeOptions = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint, RecurseSubdirectories = false };
    public static string Size(long bytes) { double b = bytes; string[] units = ["B", "KB", "MB", "GB", "TB"]; int i = 0; while (b >= 1024 && i < units.Length-1) { b /= 1024; i++; } return $"{b:0.#} {units[i]}"; }
    // All internal folder scans and image reads share this gate with rename transactions.
    // Concurrent readers are allowed; a writer waits until every reader has closed its handles.
    static readonly ReaderWriterLockSlim DiskGate=new(LockRecursionPolicy.SupportsRecursion);
    public static T ReadDisk<T>(Func<T> read){DiskGate.EnterReadLock();try{return read();}finally{DiskGate.ExitReadLock();}}
    public static void WriteDisk(Action write){DiskGate.EnterWriteLock();try{write();}finally{DiskGate.ExitWriteLock();}}
    public static ScanResult Scan(string root,CancellationToken ct)=>ReadDisk(()=>ScanCore(root,ct));
    static ScanResult ScanCore(string root, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(root)) return new([], "Chưa chọn thư mục kho phim.", null, null);
        if (!Directory.Exists(root)) return new([], "Không tìm thấy thư mục. Kiểm tra ổ đĩa hoặc đường dẫn.", null, null);
        var films = new List<Film>(); int errors = 0, staged = 0;
        try { foreach (var folder in Directory.EnumerateDirectories(root, "*", SafeOptions)) { ct.ThrowIfCancellationRequested(); if(Path.GetFileName(folder).StartsWith(".kpm-rename-",StringComparison.OrdinalIgnoreCase)){staged++;continue;} try { films.Add(Read(folder, ct)); } catch (IOException) { errors++; } catch (UnauthorizedAccessException) { errors++; } } }
        catch (IOException ex) { return new([], "Không đọc được thư mục: " + ex.Message, null, null); }
        catch (UnauthorizedAccessException ex) { return new([], "Không có quyền đọc: " + ex.Message, null, null); }
        long? free = null, total = null;
        try { var drive = new DriveInfo(Path.GetPathRoot(root)!); free = drive.AvailableFreeSpace; total = drive.TotalSize; } catch { }
        return new(films.ToArray(), (errors == 0 ? "" : $"{errors} thư mục không đọc được. ")+(staged==0?"":$"Có {staged} thư mục tạm .kpm-rename- cần kiểm tra/khôi phục trước khi đổi tên tiếp."), free, total);
    }
    static string Text(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    public static Film Read(string folder, CancellationToken ct)
    {
        var info = new DirectoryInfo(folder);
        string id="", title="", intro="", rating="", metadataFolder="", cover="", warning=""; int? episodes=null; bool? complete=null; string[] tags=[]; CastMember[] cast=[];
        string poster = Path.Combine(folder, "poster.jpg"), json = Path.Combine(folder, "Series.json");
        try {
            // Windows paths are case insensitive; also accept casing variations on other file systems.
            foreach(var file in Directory.EnumerateFiles(folder,"*",SafeOptions)) {
                if (Path.GetFileName(file).Equals("poster.jpg",StringComparison.OrdinalIgnoreCase)) poster=file;
                if (Path.GetFileName(file).Equals("series.json",StringComparison.OrdinalIgnoreCase)) json=file;
            }
            if (File.Exists(json)) {
                using var stream = new FileStream(json, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (stream.Length > 8 * 1024 * 1024) throw new IOException("JSON quá lớn");
                using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks:true);
                using var doc = JsonDocument.Parse(reader.ReadToEnd(), new JsonDocumentOptions { AllowTrailingCommas=true, CommentHandling=JsonCommentHandling.Skip });
                var e=doc.RootElement;
                if(e.ValueKind!=JsonValueKind.Object) throw new JsonException("JSON không phải object");
                id=Text(e,"id"); if(id.Length==0 && e.TryGetProperty("id",out var num) && num.ValueKind==JsonValueKind.Number) id=num.GetRawText();
                title=Text(e,"title"); intro=Text(e,"intro"); metadataFolder=Text(e,"folderName"); cover=Text(e,"cover");
                if(e.TryGetProperty("episodeCount",out var count) && count.ValueKind==JsonValueKind.Number && count.TryGetInt32(out var n) && n>=0) episodes=n;
                if(e.TryGetProperty("complete",out var c) && c.ValueKind is JsonValueKind.True or JsonValueKind.False) complete=c.GetBoolean();
                if(e.TryGetProperty("tags",out var t) && t.ValueKind==JsonValueKind.Array) tags=t.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()??"").ToArray();
                if(e.TryGetProperty("cast",out var a) && a.ValueKind==JsonValueKind.Array) cast=a.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.Object).Select(x=>new CastMember(Text(x,"name"),Text(x,"role"),Text(x,"userId"))).ToArray();
                if(e.TryGetProperty("rating",out var r) && r.ValueKind!=JsonValueKind.Null) rating=r.ValueKind==JsonValueKind.String ? r.GetString()??"" : r.GetRawText();
            } else warning="Thiếu Series.json";
        } catch (Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) { warning="Không đọc được Series.json: "+ex.Message; }
        long bytes=0; int videos=0;var mp4=new List<string>();var media=new List<LocalMedia>();
        var dirs=new Stack<string>(); dirs.Push(folder);
        while(dirs.TryPop(out var dir)) {
            ct.ThrowIfCancellationRequested();
            try {
                foreach(var file in Directory.EnumerateFiles(dir,"*",SafeOptions)) {
                    ct.ThrowIfCancellationRequested();var ext=Path.GetExtension(file);
                    bool video=Extensions.Contains(ext), isMp4=ext.Equals(".mp4",StringComparison.OrdinalIgnoreCase), isSrt=ext.Equals(".srt",StringComparison.OrdinalIgnoreCase), isMp3=ext.Equals(".mp3",StringComparison.OrdinalIgnoreCase);
                    if(!video&&!isSrt&&!isMp3)continue;
                    try {long length=new FileInfo(file).Length;if(video){bytes+=length;videos++;}if(isMp4)mp4.Add(file);if(isMp4||isSrt||isMp3)media.Add(new LocalMedia(file,length));} catch(IOException) { } catch(UnauthorizedAccessException) { }
                }
                foreach(var sub in Directory.EnumerateDirectories(dir,"*",SafeOptions)) if(!Path.GetFileName(sub).StartsWith(".kpm-merge-",StringComparison.OrdinalIgnoreCase))dirs.Push(sub);
            } catch(IOException) { } catch(UnauthorizedAccessException) { }
        }
        long stamp=0; if(File.Exists(poster)) { try { stamp=File.GetLastWriteTimeUtc(poster).Ticks; } catch { } } else poster="";
        string key=Identity.Get(folder) ?? (!string.IsNullOrWhiteSpace(id) ? "series:"+id : "path:"+Path.GetFullPath(folder).ToUpperInvariant());
        return new(key,folder,info.Name,poster,stamp,id,title,intro,episodes,complete,tags,cast,rating,metadataFolder,cover,videos,bytes,info.CreationTime,info.LastWriteTime,warning){Mp4Paths=mp4.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray(),Media=media.OrderBy(x=>x.FullPath,StringComparer.OrdinalIgnoreCase).ToArray()};
    }
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int StrCmpLogicalW(string a,string b);
    public static int CompareName(string a,string b) { int result=OperatingSystem.IsWindows()?StrCmpLogicalW(a,b):StringComparer.CurrentCultureIgnoreCase.Compare(a,b); return result!=0?result:StringComparer.Ordinal.Compare(a,b); }
    public static Film[] Sort(IEnumerable<Film> films,string sort,bool descending) {
        var nameComparer=Comparer<string>.Create(CompareName);
        IOrderedEnumerable<Film> ordered=sort switch {
            "modified"=>descending?films.OrderByDescending(f=>f.Modified):films.OrderBy(f=>f.Modified),
            "created"=>descending?films.OrderByDescending(f=>f.Created):films.OrderBy(f=>f.Created),
            "size"=>descending?films.OrderByDescending(f=>f.Bytes):films.OrderBy(f=>f.Bytes),
            _=>descending?films.OrderByDescending(f=>f.Name,nameComparer):films.OrderBy(f=>f.Name,nameComparer)
        }; return ordered.ThenBy(f=>f.Name,nameComparer).ThenBy(f=>f.Folder,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private static string NormalizeSearch(string value)
    {
        var result = new System.Text.StringBuilder();
        foreach (char c in value.Normalize(System.Text.NormalizationForm.FormD))
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark ||
                category == UnicodeCategory.SpacingCombiningMark ||
                category == UnicodeCategory.EnclosingMark) continue;
            result.Append(c == 'đ' ? 'd' : c == 'Đ' ? 'D' : c);
        }
        return result.ToString().Normalize(System.Text.NormalizationForm.FormC);
    }

    // Reuse the scan inventory; no additional directory walk for either file tab.
    public static LocalMedia[] MediaFor(IEnumerable<Film> films,Settings settings,string extension,string query){
        query=query.Trim();
        return films.Where(f=>settings.Status(f)==0)
            .OrderBy(f=>FilmNaming.Numbered(f.Name).Number??int.MaxValue)
            .ThenByDescending(f=>FilmNaming.Numbered(f.Name).Number.HasValue?DateTime.MinValue:f.Created)
            .ThenBy(f=>FilmNaming.Season(f)??0).ThenBy(f=>f.Name,StringComparer.OrdinalIgnoreCase)
            .SelectMany(f=>f.Media.Where(m=>Path.GetExtension(m.FullPath).Equals(extension,StringComparison.OrdinalIgnoreCase)
                &&(query.Length==0||m.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)||Matches(f,query)))
                .OrderBy(m=>m.Name,Comparer<string>.Create(CompareName)))
            .DistinctBy(m=>m.FullPath,StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static bool Matches(Film f, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;
        string query = NormalizeSearch(text.Trim());
        if (query.Length == 0) return false;
        return NormalizeSearch(f.Name).Contains(query, StringComparison.OrdinalIgnoreCase)
            || NormalizeSearch(f.DisplayName).Contains(query, StringComparison.OrdinalIgnoreCase)
            || NormalizeSearch(f.OriginalTitle).Contains(query, StringComparison.OrdinalIgnoreCase);
    }
}
static class Identity
{
    [StructLayout(LayoutKind.Sequential)] struct FileInfoNative { public uint Attributes, CreationLow, CreationHigh, AccessLow, AccessHigh, WriteLow, WriteHigh, Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow; }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileInfoNative info);
    public static string? Get(string path) {
        if(!OperatingSystem.IsWindows()) return null;
        try { using var h=CreateFileW(path,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero); if(!h.IsInvalid&&GetFileInformationByHandle(h,out var i)&&(i.IndexHigh!=0||i.IndexLow!=0)) return $"fs:{i.Volume:X8}:{i.IndexHigh:X8}{i.IndexLow:X8}:{i.CreationHigh:X8}{i.CreationLow:X8}"; } catch { } return null;
    }
}
