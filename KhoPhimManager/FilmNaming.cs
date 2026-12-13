using System.IO;
using System.Text.RegularExpressions;
namespace KhoPhimManager;

public sealed record NamePreference(string? ManualTitle=null,string? QueueTitle=null,string? UnqueuedTitle=null,string? LastFolderName=null,bool ManualFolder=false);
public sealed class RenameTransactionException : IOException
{
    public bool RollbackSucceeded {get;}
    public bool AccessIssue {get;}
    public RenameTransactionException(string message,Exception inner,bool restored,bool access):base(message,inner){RollbackSucceeded=restored;AccessIssue=access;}
}
public static class FilmNaming
{
    public static (int? Number,string Body) Numbered(string name)
    {
        name=Regex.Replace(name.Trim(),@"^[XY]\s*-\s*","",RegexOptions.IgnoreCase);
        var m=Regex.Match(name.Trim(),@"^(\d+)\s*[._]\s*(.+)$");
        return m.Success&&int.TryParse(m.Groups[1].Value,out var n)&&n>0?(n,m.Groups[2].Value.Trim()):(null,name.Trim());
    }
    public static (string Base,int? Season) Split(string title,bool legacy=false)
    {
        title=Numbered(title).Body;
        var m=Regex.Match(title,@"^(.*?)[\s:：—–\-]*第([一二三四五六七八九十两0-9]+)[季部]\s*$");
        if(!m.Success)m=Regex.Match(title,@"^(.*?)[\s:：—–\-]+(?:Phần|Mùa|Season|S)\s*([0-9]+)\s*$",RegexOptions.IgnoreCase);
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
        var explicitSeason=Split(f.Name).Season??Split(f.OriginalTitle).Season??Split(f.MetadataFolder).Season??Split(Translated(f)??"").Season;
        if(explicitSeason.HasValue)return explicitSeason;
        var legacy=Split(f.Name,true).Season;
        // Old names may end in a bare part number; exclude year-like large numbers.
        if(legacy is not (>0 and <=20))return null;
        var translated=Translated(f);
        if(!string.IsNullOrWhiteSpace(translated)&&string.Equals(Numbered(f.Name).Body,translated.Trim(),StringComparison.OrdinalIgnoreCase)&&!Numbered(f.Name).Number.HasValue)return null;
        return legacy;
    }
    static string GroupBase(Film f)=>!string.IsNullOrWhiteSpace(f.OriginalTitle)?Split(f.OriginalTitle,Season(f).HasValue).Base:Split(f.Name,Season(f).HasValue).Base;
    public static Film[] Related(Film selected,IEnumerable<Film> all,Settings? settings=null)=>Groups(all.ToArray(),settings).FirstOrDefault(g=>g.Any(f=>f.Folder.Equals(selected.Folder,StringComparison.OrdinalIgnoreCase)))??[selected];
    public static string? Translated(Film f)=>FilmOnline.CachedTitle(f.OriginalTitle,f.Intro,f.Id);
    public static string BaseTitle(Film f,Settings s,bool queue=true)
    {
        s.Names.TryGetValue(f.Key,out var pref);
        if(!string.IsNullOrWhiteSpace(pref?.ManualTitle))return pref.ManualTitle;
        if(queue&&!string.IsNullOrWhiteSpace(pref?.QueueTitle))return pref.QueueTitle;
        var title=Translated(f);
        if(!string.IsNullOrWhiteSpace(title)){
            var parsed=Split(title,Season(f).HasValue);return parsed.Base;
        }
        if(!queue&&!string.IsNullOrWhiteSpace(pref?.UnqueuedTitle))return pref.UnqueuedTitle;
        return Split(f.Name,Season(f).HasValue).Base;
    }
    public static bool HasTitle(Film f,Settings s)=>(s.Names.TryGetValue(f.Key,out var p)&&(!string.IsNullOrWhiteSpace(p.ManualTitle)||!string.IsNullOrWhiteSpace(p.QueueTitle)))||!string.IsNullOrWhiteSpace(Translated(f));
    public static string Format(int? number,string title,int? season)=>SafeName((number.HasValue?$"{number}. ":"")+title+(season.HasValue?$" S{season}":""));
    public static string Desired(Film f,Settings s){
        int status=s.Status(f);
        var number=Numbered(f.Name).Number;
        bool matching=(NameStatus(f.Name)??0)==status;
        // Old done folders lack Y. Add just the marker, retaining their number and title.
        if(!matching)return TabName(f.Name,number,status);
        if(s.Names.TryGetValue(f.Key,out var pref)&&pref.ManualFolder&&pref.LastFolderName==f.Name)return f.Name;
        if(!HasTitle(f,s))return f.Name;
        return SafeName(TabPrefix(status)+Format(number,BaseTitle(f,s,status!=2),Season(f)));
    }
    // LastFolderName is the committed on-disk name, not the API translation.
    public static bool ObserveName(Film f,Settings s){
        s.Names.TryGetValue(f.Key,out var pref);
        if(pref?.LastFolderName==f.Name){
            if(!pref.ManualFolder&&IsLocalName(f)){
                s.Names[f.Key]=new NamePreference(LocalBase(f),null,null,f.Name,true);return true;
            }
            return false;
        }
        bool external=pref?.LastFolderName!=null;
        // Migrate existing user overrides conservatively if the actual folder disagrees.
        if(!external&&pref!=null&&(!string.IsNullOrWhiteSpace(pref.ManualTitle)||!string.IsNullOrWhiteSpace(pref.QueueTitle)))external=Desired(f,s)!=f.Name;
        if(external){
            s.Names[f.Key]=new NamePreference(Split(f.Name,Season(f).HasValue).Base,null,null,f.Name,true);
        }else {
            // On migration/new observation, protect already named Vietnamese folders even if
            // the old settings did not record a rename. Raw Chinese downloads still auto-translate.
            if(pref==null&&IsLocalName(f))s.Names[f.Key]=new NamePreference(Split(f.Name,Season(f).HasValue).Base,null,null,f.Name,true);
            else s.Names[f.Key]=(pref??new()) with{LastFolderName=f.Name};
        }
        return true;
    }
    static bool IsLocalName(Film f){var body=Numbered(f.Name).Body;return body.Any(char.IsLetter)&&!Regex.IsMatch(body,@"[\u3400-\u9FFF\uF900-\uFAFF]")&&Regex.IsMatch(f.OriginalTitle,@"[\u3400-\u9FFF\uF900-\uFAFF]");}
    public static void RememberName(Film f,string name,Settings s,NamePreference? pref=null){
        if(pref==null)s.Names.TryGetValue(f.Key,out pref);
        s.Names[f.Key]=(pref??new()) with{LastFolderName=name};
    }
    // Legacy helpers retained for older tests; tab-aware operations below are prefix-only.
    public static string PrefixName(string existing,int? number,bool skipped=false){
        var body=Numbered(existing).Body;
        var prefix=skipped?"X - ":number.HasValue?$"{number}. ":"";
        return SafeName(prefix+body);
    }
    public static (Film Film,string Name)[] QueuePlan(Film selected,Film[] all,Settings settings,bool remove){
        var group=QueueMembers(selected,all,settings,remove);if(group.Length==0)return [];
        var current=Numbered(selected.Name).Number;
        int status=settings.Status(selected);
        int? number=remove?null:QueueNumber(group,all.Where(f=>settings.Status(f)==status),selected:selected);
        if(!remove&&current.HasValue&&number==current)return [];
        return group.Where(f=>Numbered(f.Name).Number!=number)
            .Select(f=>(Film:f,Name:TabName(f.Name,number,status))).ToArray();
    }
    public static string Retitle(Film f,string title){
        var prefix=Regex.Match(f.Name,@"^(?:[XY]\s*-\s*)?(?:\d+\s*[._]\s*)?",RegexOptions.IgnoreCase).Value;
        var suffix=Regex.Match(Numbered(f.Name).Body,@"[\s:：—–\-]+S\s*\d+\s*$",RegexOptions.IgnoreCase);
        return SafeName(prefix+title+(suffix.Success?suffix.Value:Season(f) is int n?$" S{n}":""));
    }
    public static int? NameStatus(string name)=>Regex.IsMatch(name.Trim(),@"^X\s*-\s*",RegexOptions.IgnoreCase)?2:Regex.IsMatch(name.Trim(),@"^Y\s*-\s*",RegexOptions.IgnoreCase)?1:null;
    public static bool IsSkippedName(string name)=>NameStatus(name)==2;
    public static string TabPrefix(int status)=>status switch{1=>"Y - ",2=>"X - ",_=>""};
    public static string TabName(string existing,int? number,int status)=>SafeName(TabPrefix(status)+(number.HasValue?$"{number}. ":"")+Numbered(existing).Body);
    public static int NextNumber(IEnumerable<Film> films)=>checked(films.Select(f=>Numbered(f.Name).Number??0).DefaultIfEmpty(0).Max()+1);
    // The destination receives one new number for all related parts; independent tab namespaces.
    public static (Film Film,string Name)[] TransferPlan(Film selected,Film[] all,Settings settings,int target){
        var group=Related(selected,all,settings);
        if(group.All(f=>settings.Status(f)==target))return [];
        var n=NextNumber(all.Where(f=>settings.Status(f)==target));
        return group.Select(f=>(f,TabName(f.Name,n,target))).ToArray();
    }
    // Each step is a single numbered group. Lower numbers are filled first, so no
    // occupied number is overwritten and unnumbered downloads remain unnumbered.
    public static (Film Film,string Name)[][] CompactPlans(Film[] all,Settings settings,int status){
        return all.Where(f=>settings.Status(f)==status&&Numbered(f.Name).Number.HasValue)
            .GroupBy(f=>Numbered(f.Name).Number!.Value).OrderBy(g=>g.Key)
            .Select((g,i)=>g.Key==i+1?Array.Empty<(Film Film,string Name)>():g.Select(f=>(f,TabName(f.Name,i+1,status))).ToArray())
            .Where(g=>g.Length>0).ToArray();
    }
    public static string StatusName(bool skipped,int? number,string title,int? season)=>SafeName((skipped?"X - ":"")+Format(skipped?null:number,title,season));
    public static string VideoTitle(string name)=>SafeName(Numbered(name).Body);
    // Build groups by the same original series title/ID and cached season links. No network calls.
    public static Film[][] Groups(Film[] all,Settings? settings=null){
        int[] parent=Enumerable.Range(0,all.Length).ToArray();
        int Find(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
        void Union(int a,int b){a=Find(a);b=Find(b);if(a!=b)parent[b]=a;}
        var numbers=new Dictionary<(int Tab,int Number),int>();var ids=new Dictionary<string,int>(StringComparer.Ordinal);var bases=new Dictionary<string,List<int>>(StringComparer.OrdinalIgnoreCase);
        var season=all.Select(Season).ToArray();
        for(int i=0;i<all.Length;i++){
            var f=all[i];if(Numbered(f.Name).Number is int n){var slot=(settings?.Status(f)??NameStatus(f.Name)??0,n);if(numbers.TryGetValue(slot,out int previous))Union(i,previous);else numbers[slot]=i;}if(f.Id.Length>0){if(ids.TryGetValue(f.Id,out int prev))Union(i,prev);else ids[f.Id]=i;}
            var key=Split(string.IsNullOrWhiteSpace(f.OriginalTitle)?f.Name:f.OriginalTitle,season[i].HasValue).Base;
            if(key.Length>0){if(!bases.TryGetValue(key,out var members))bases[key]=members=new();members.Add(i);}
        }
        foreach(var members in bases.Values)if(members.Any(i=>season[i].HasValue))foreach(var i in members)Union(members[0],i);
        // For old folders without metadata, match the local base only when at least one side lacks the original title.
        var localNames=Enumerable.Range(0,all.Length).GroupBy(i=>Split(all[i].Name,season[i].HasValue).Base,StringComparer.OrdinalIgnoreCase);
        foreach(var g in localNames){var members=g.ToArray();if(!members.Any(i=>season[i].HasValue))continue;var unknown=members.Where(i=>string.IsNullOrWhiteSpace(all[i].OriginalTitle)).ToArray();
            var knownRoots=members.Where(i=>!string.IsNullOrWhiteSpace(all[i].OriginalTitle)).Select(Find).Distinct().ToArray();
            if(unknown.Length>0&&knownRoots.Length<=1){foreach(var i in unknown)Union(unknown[0],i);if(knownRoots.Length==1)Union(unknown[0],knownRoots[0]);}}
        for(int i=0;i<all.Length;i++){var f=all[i];if(f.Id.Length==0)continue;foreach(var r in FilmOnline.CachedPage(f.Id)?.Seasons??[]){if(r.Id.Length==0)continue;if(ids.TryGetValue(r.Id,out int j))Union(i,j);else ids[r.Id]=i;}}
        return Enumerable.Range(0,all.Length).GroupBy(Find).Select(g=>g.OrderBy(i=>season[i]??0).ThenBy(i=>all[i].Name,StringComparer.OrdinalIgnoreCase).Select(i=>all[i]).ToArray()).ToArray();
    }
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
    public static string LocalBase(Film f)=>Split(f.Name,Season(f).HasValue).Base;
    public static (Film Film,string Name)[] SyncNamePlan(Film selected,IEnumerable<Film> all,Settings? settings=null){
        var title=LocalBase(selected);
        if(string.IsNullOrWhiteSpace(title))throw new IOException("Không xác định được tên phim chuẩn.");
        return Related(selected,all,settings).Select(f=>{
            // Keep the selected folder exactly as it is; preserve the actual prefix of every part.
            if(f.Folder.Equals(selected.Folder,StringComparison.OrdinalIgnoreCase))return (Film:f,Name:f.Name);
            var prefix=Regex.Match(f.Name,@"^(?:[XY]\s*-\s*)?(?:\d+\s*[._]\s*)?",RegexOptions.IgnoreCase).Value;
            var suffix=Regex.Match(Numbered(f.Name).Body,@"[\s:：—–\-]+S\s*\d+\s*$",RegexOptions.IgnoreCase);
            var season=Season(f);
            return (Film:f,Name:SafeName(prefix+title+(suffix.Success?suffix.Value:season.HasValue?$" S{season}":"")));
        }).ToArray();
    }
    public static int FirstFree(IEnumerable<Film> all){
        var used=all.Select(f=>Numbered(f.Name).Number).OfType<int>().ToHashSet();
        int n=1;while(used.Contains(n))n=checked(n+1);return n;
    }
    public static Film[] QueueMembers(Film selected,IEnumerable<Film> all,Settings s,bool remove){
        var eligible=Related(selected,all,s).Where(f=>s.Status(f)==s.Status(selected)).ToArray();
        var current=Numbered(selected.Name).Number;
        // Selecting an already numbered part must not automatically add freshly downloaded parts.
        if(current.HasValue)return eligible.Where(f=>Numbered(f.Name).Number==current).ToArray();
        if(remove)return [];
        var numbers=eligible.Select(f=>Numbered(f.Name).Number).OfType<int>().Distinct().ToArray();
        if(numbers.Length>1)throw new IOException("Bộ phim có nhiều số khác nhau; hãy kiểm tra trước khi xếp hàng phần mới.");
        return eligible;
    }
    public static int QueueNumber(Film[] group,IEnumerable<Film> all,IEnumerable<int>? released=null,Film? selected=null)
    {
        var nums=group.Select(f=>Numbered(f.Name).Number).OfType<int>().Distinct().ToArray();
        if(nums.Length>1)throw new IOException("Các phần đang có nhiều số thứ tự khác nhau.");
        var snapshot=all.ToArray();var free=FirstFree(snapshot);
        if(nums.Length==1){
            var n=nums[0];
            if(snapshot.Any(f=>!group.Any(g=>g.Folder.Equals(f.Folder,StringComparison.OrdinalIgnoreCase))&&Numbered(f.Name).Number==n))throw new IOException("Số thứ tự đang được phần phim khác sử dụng.");
            // New part joins the existing number; a deliberate requeue uses an existing gap, not the new tail number.
            return selected!=null&&Numbered(selected.Name).Number.HasValue&&free<=snapshot.Select(f=>Numbered(f.Name).Number??0).DefaultIfEmpty(0).Max()?free:n;
        }
        return free;
    }
    // Preflight all destinations; rename videos first, then directories. Roll back in reverse order on failure.
    public static bool NeedsVideoRename(Film f,string name)=>VideoPlan(f,name,f.Mp4Paths).Count>0;
    static string[] FindMp4(string root){
        var result=new List<string>();var dirs=new Stack<string>();dirs.Push(root);
        var options=new EnumerationOptions{AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
        while(dirs.TryPop(out var dir)){result.AddRange(Directory.EnumerateFiles(dir,"*",options).Where(x=>Path.GetExtension(x).Equals(".mp4",StringComparison.OrdinalIgnoreCase)));foreach(var sub in Directory.EnumerateDirectories(dir,"*",options))dirs.Push(sub);}
        return result.ToArray();
    }
    static List<(string Old,string New,bool Directory)> VideoPlan(Film f,string name,IEnumerable<string> mp4){
        var result=new List<(string Old,string New,bool Directory)>();var files=mp4.ToArray();
        var title=VideoTitle(name);var oldTitle=VideoTitle(f.Name);
        foreach(var file in files){
            var stem=Path.GetFileNameWithoutExtension(file);string target;
            bool episodeOnly=f.EpisodeCount is >1&&Regex.IsMatch(stem,@"^(?:Tập\s*|EP\s*)?\d+$",RegexOptions.IgnoreCase);
            if(files.Length==1&&f.VideoCount<=1&&!episodeOnly)target=title;
            else { // Multiple episodes: preserve individual identifiers, remove matching queue prefixes.
                var parsed=Numbered(stem);var oldNumber=Numbered(f.Name).Number;
                target=oldNumber.HasValue&&parsed.Number==oldNumber?parsed.Body:stem;
                if(NameStatus(target).HasValue)target=Numbered(target).Body;
                if(!oldTitle.Equals(title,StringComparison.OrdinalIgnoreCase)&&target.StartsWith(oldTitle,StringComparison.OrdinalIgnoreCase)&&target.Length>oldTitle.Length&&" -_–—.".Contains(target[oldTitle.Length]))target=title+target[oldTitle.Length..];
                // Bare episode filenames (01, 02, ...) are deliberately left alone.
            }
            if(string.Equals(stem,target,StringComparison.Ordinal))continue;
            var next=Path.Combine(Path.GetDirectoryName(file)!,SafeName(target)+Path.GetExtension(file));
            if(!string.Equals(file,next,StringComparison.Ordinal))result.Add((file,next,false));
        }
        return result;
    }
    public static void Move(IReadOnlyList<(Film Film,string Name)> plan,bool retry=true,bool skipUnchangedVideoTitles=false)=>Library.WriteDisk(()=>MoveCore(plan,retry,skipUnchangedVideoTitles));
    static void MoveCore(IReadOnlyList<(Film Film,string Name)> plan,bool retry,bool skipUnchangedVideoTitles)
    {
        var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var moves=new List<(string Old,string New,bool Directory)>();
        foreach(var item in plan){var old=item.Film.Folder;var next=Path.Combine(Path.GetDirectoryName(old)!,item.Name==item.Film.Name?item.Name:SafeName(item.Name));
            if(!targets.Add(next))throw new IOException("Hai phần có cùng tên đích: "+next);
            if(!Directory.Exists(old))throw new DirectoryNotFoundException(old);
            // A pure queue/status prefix change should not inspect or touch the MP4 files.
            if(!skipUnchangedVideoTitles||!string.Equals(VideoTitle(item.Film.Name),VideoTitle(item.Name),StringComparison.Ordinal))
                foreach(var video in VideoPlan(item.Film,item.Name,FindMp4(old)))moves.Add(video);
            if(!string.Equals(old,next,StringComparison.Ordinal))moves.Add((old,next,true));
        }
        var destinations=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var movingDirectories=moves.Where(m=>m.Directory).Select(m=>m.Old).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var m in moves){if(!destinations.Add(m.New)||(!string.Equals(m.Old,m.New,StringComparison.OrdinalIgnoreCase)&&(Directory.Exists(m.New)||File.Exists(m.New))&&!(m.Directory&&movingDirectories.Contains(m.New)&&Directory.Exists(m.New))))throw new IOException("Đã tồn tại thư mục/tệp: "+m.New);
            }
        var completed=new List<(string Old,string New,bool Directory)>();
        void Execute(string old,string next,bool dir){Rename(old,next,dir,retry);completed.Add((old,next,dir));}
        try{
            foreach(var m in moves.Where(m=>!m.Directory)){
                if(OperatingSystem.IsWindows()&&m.Old.Equals(m.New,StringComparison.OrdinalIgnoreCase)){
                    var temp=Path.Combine(Path.GetDirectoryName(m.Old)!,".kpm-rename-"+Guid.NewGuid().ToString("N"));
                    Execute(m.Old,temp,false);Execute(temp,m.New,false);
                }else Execute(m.Old,m.New,false);
            }
            var staged=new List<(string Temp,string Target)>();
            // Stage only when another planned directory occupies a destination.
            // Otherwise normal renames keep the original fast path.
            bool overlap=moves.Any(m=>m.Directory&&movingDirectories.Contains(m.New)&&(OperatingSystem.IsWindows()||!m.Old.Equals(m.New,StringComparison.OrdinalIgnoreCase)));
            foreach(var m in moves.Where(m=>m.Directory)){
                if(!overlap){Execute(m.Old,m.New,true);continue;}
                var temp=Path.Combine(Path.GetDirectoryName(m.Old)!,".kpm-rename-"+Guid.NewGuid().ToString("N"));Execute(m.Old,temp,true);staged.Add((temp,m.New));
            }
            foreach(var m in staged)Execute(m.Temp,m.Target,true);
        }
        catch(Exception ex){var errors=new List<string>();foreach(var move in completed.AsEnumerable().Reverse())try{Rename(move.New,move.Old,move.Directory,retry);}catch(Exception rollback){errors.Add(rollback.Message);}throw new RenameTransactionException(ex.Message+(errors.Count>0?" | Không khôi phục được một số tên: "+string.Join("; ",errors):" | Các thay đổi đã thực hiện được hoàn tác."),ex,errors.Count==0,IsAccessIssue(ex));}
    }
    static bool IsAccessIssue(Exception ex)=>ex is UnauthorizedAccessException||(ex is IOException&&((ex.HResult&0xFFFF) is 5 or 32 or 33))||(ex.InnerException!=null&&IsAccessIssue(ex.InnerException));
    static void Rename(string old,string next,bool directory,bool retry){
        void MovePath(string a,string b){
            int[] delays=[100,250,500,1000,1500];
            for(int attempt=0;;attempt++){
                try{if(directory)Directory.Move(a,b);else File.Move(a,b);return;}
                catch(Exception ex) when(retry&&attempt<delays.Length&&IsAccessIssue(ex)){Thread.Sleep(delays[attempt]);}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
                    var code=ex.HResult&0xFFFF;
                    throw new IOException($"Không đổi được {(directory?"thư mục":"tệp")}: {a} → {b} (mã Windows {code}). {ex.Message}"+(IsAccessIssue(ex)?" | Đóng video/Explorer đang mở thư mục này, kiểm tra quyền đổi tên và thử lại.":""),ex);
                }
            }
        }
        MovePath(old,next);
    }
}
