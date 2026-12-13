using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace KhoPhimManager;

public sealed record MergeOptions(string ToolFolder="",string Mode="copy",string Codec="h264",string Encoder="auto",bool DeleteParts=false);
public sealed record MergeProgress(string Text,double Percent);
public sealed record MergeResult(string Output,string Warning);
public static class VideoMerge
{
    public const string PinnedBuild="2026-12-10-git-3166f4523b";
    public static string[] Encoders(string codec)=>codec=="hevc"?["hevc_nvenc","hevc_qsv","hevc_amf","libx265"]:["h264_nvenc","h264_qsv","h264_amf","libx264"];
    public static (string Ffmpeg,string Ffprobe) Tools(string folder){
        var dir=string.IsNullOrWhiteSpace(folder)?Path.Combine(AppContext.BaseDirectory,"tools","ffmpeg-3166f4523b","bin"):Path.GetFullPath(folder.Trim());
        if(!File.Exists(Path.Combine(dir,"ffmpeg.exe"))&&Directory.Exists(Path.Combine(dir,"bin")))dir=Path.Combine(dir,"bin");
        var ff=Path.Combine(dir,"ffmpeg.exe");var probe=Path.Combine(dir,"ffprobe.exe");
        if(!File.Exists(ff)||!File.Exists(probe))throw new IOException("Chưa có FFmpeg 3166f4523b. Chạy Cai-FFmpeg.cmd cạnh ứng dụng hoặc chọn đúng thư mục bin trong Cài đặt.");
        return (ff,probe);
    }
    public static string[] Inputs(string folder)=>Directory.EnumerateFiles(folder,"*",new EnumerationOptions{AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false})
        .Where(p=>Path.GetExtension(p).Equals(".mp4",StringComparison.OrdinalIgnoreCase)).OrderBy(p=>Path.GetFileName(p),Comparer<string>.Create(Library.CompareName)).ToArray();
    public static string OutputPath(string folder)=>Path.Combine(folder,FilmNaming.VideoTitle(Path.GetFileName(folder))+".mp4");
    public static string ConcatLine(string path){if(path.Contains('\r')||path.Contains('\n'))throw new IOException("Đường dẫn không hợp lệ cho concat.");return "file '"+path.Replace('\\','/').Replace("'","'\\''")+"'";}
    sealed record Probe(double Duration,string Signature,int Width,int Height,string Fps,bool Audio,
        string[] Order,Dictionary<string,string> Video,Dictionary<string,string>? Sound,long FrameCount);
    // Keep strict checks for incompatible codecs/audio/layout. AVC can carry changing SPS/PPS in-band.
    static readonly string[] VideoCore=["codec_name","width","height","pix_fmt","sample_aspect_ratio","field_order","color_range","color_space","color_transfer","color_primaries","profile","side_data_list"];
    static readonly string[] AudioCore=["codec_name","sample_rate","channels","channel_layout","sample_fmt","profile","extradata_hash","side_data_list"];
    static string? CoreDifference(Probe first,Probe next){
        if(first.Audio!=next.Audio)return "số luồng âm thanh";
        bool avc=first.Video["codec_name"]=="h264"&&next.Video["codec_name"]=="h264";
        foreach(var key in VideoCore){
            // H.264 dimensions/profile may change between independently encoded episodes.
            // Permit an avc3 attempt; verify every decoded frame before publication.
            if(avc&&key is ("width" or "height" or "profile"))continue;
            if(first.Video[key]!=next.Video[key])return $"video {key}: {first.Video[key]} / {next.Video[key]}";
        }
        // AVC can carry parameter sets in-band (avc3); for other codecs require identical decoder configuration.
        if(first.Video["codec_name"]!="h264"&&first.Video["extradata_hash"]!=next.Video["extradata_hash"])return "video extradata_hash";
        if(first.Sound!=null&&next.Sound!=null)foreach(var key in AudioCore)if(first.Sound[key]!=next.Sound[key])return $"audio {key}: {first.Sound[key]} / {next.Sound[key]}";
        return null;
    }
    static bool NeedsRemux(Probe a,Probe b)=>!a.Order.SequenceEqual(b.Order)||a.Video["time_base"]!=b.Video["time_base"]||a.Video["codec_tag_string"]!=b.Video["codec_tag_string"]||a.Sound?.GetValueOrDefault("time_base")!=b.Sound?.GetValueOrDefault("time_base")||a.Sound?.GetValueOrDefault("codec_tag_string")!=b.Sound?.GetValueOrDefault("codec_tag_string");
    sealed record Source(string Path,long Length,DateTime Stamp);
    sealed record ProcessResult(int Code,string Output,string Error);
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static async Task<ProcessResult> Run(string exe,IEnumerable<string> args,CancellationToken ct,Action<double>? progress=null,bool capture=true,Action<string>? stdoutLine=null){
        ct.ThrowIfCancellationRequested();
        var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        foreach(var arg in args)info.ArgumentList.Add(arg);
        using var p=new Process{StartInfo=info};if(!p.Start())throw new IOException("Không khởi động được "+Path.GetFileName(exe));
        try{p.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
        using var cancel=ct.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch{}});
        var output=new StringBuilder();var error=new StringBuilder();
        async Task Read(StreamReader reader,StringBuilder buffer,bool stdout){
            while(await reader.ReadLineAsync() is string line){
                if(stdout)stdoutLine?.Invoke(line);
                if(stdout&&progress!=null&&line.StartsWith("out_time_us=",StringComparison.Ordinal)&&long.TryParse(line.AsSpan(12),out long us))progress(Math.Max(0,us/1_000_000d));
                if(!stdout||capture){if(buffer.Length>1_000_000)buffer.Remove(0,buffer.Length-500_000);buffer.AppendLine(line);}
            }
        }
        var o=Read(p.StandardOutput,output,true);var e=Read(p.StandardError,error,false);
        await p.WaitForExitAsync();await Task.WhenAll(o,e);ct.ThrowIfCancellationRequested();
        return new(p.ExitCode,output.ToString(),error.ToString());
    }
    static void Check(ProcessResult r,string operation){if(r.Code!=0)throw new IOException(operation+": "+(r.Error.Length>1800?r.Error[^1800..]:r.Error.Trim()));}
    static async Task<Probe> Inspect(string probe,string path,CancellationToken ct){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(TimeSpan.FromSeconds(45));
        var r=await Run(probe,["-v","error","-show_streams","-show_format","-show_data_hash","sha256","-of","json",path],limit.Token);Check(r,"FFprobe "+Path.GetFileName(path));
        using var doc=JsonDocument.Parse(r.Output);var streams=doc.RootElement.GetProperty("streams").EnumerateArray().ToArray();
        string Get(JsonElement j,string key)=>j.TryGetProperty(key,out var v)?v.ToString():"";
        var video=streams.Where(x=>Get(x,"codec_type")=="video").ToArray();var audio=streams.Where(x=>Get(x,"codec_type")=="audio").ToArray();
        if(video.Length!=1||audio.Length>1||streams.Length!=video.Length+audio.Length)throw new IOException("Chỉ ghép MP4 có một luồng hình và tối đa một luồng tiếng: "+Path.GetFileName(path));
        if(video[0].TryGetProperty("disposition",out var disp)&&Get(disp,"attached_pic")=="1")throw new IOException("File không có video chuyển động: "+path);
        if(!double.TryParse(Get(doc.RootElement.GetProperty("format"),"duration"),NumberStyles.Float,Inv,out double duration)||!double.IsFinite(duration)||duration<=0)throw new IOException("Không xác định được thời lượng: "+path);
        string[] keys=["codec_type","codec_name","codec_tag_string","profile","level","width","height","pix_fmt","sample_aspect_ratio","field_order","color_range","color_space","color_transfer","color_primaries","r_frame_rate","time_base","sample_fmt","sample_rate","channels","channel_layout","extradata_hash","side_data_list"];
        string signature=string.Join(";",streams.Select(s=>string.Join("|",keys.Select(k=>Get(s,k)))));
        int width=video[0].GetProperty("width").GetInt32(),height=video[0].GetProperty("height").GetInt32();
        string fps=Get(video[0],"avg_frame_rate");var pieces=fps.Split('/');if(pieces.Length!=2||!double.TryParse(pieces[0],NumberStyles.Float,Inv,out double n)||!double.TryParse(pieces[1],NumberStyles.Float,Inv,out double d)||d<=0||n/d<1||n/d>120)fps="30";
        Dictionary<string,string> Fields(JsonElement stream)=>keys.ToDictionary(k=>k,k=>Get(stream,k));
        return new(duration,signature,width,height,fps,audio.Length==1,streams.Select(x=>Get(x,"codec_type")).ToArray(),Fields(video[0]),audio.Length==1?Fields(audio[0]):null,long.TryParse(Get(video[0],"nb_frames"),out long frames)?frames:0);
    }
    static async Task<string> ChooseEncoder(string ff,MergeOptions opt,CancellationToken ct){
        var list=Encoders(opt.Codec);string[] candidates=opt.Encoder switch{"auto"=>list,"cpu"=>[list[3]],"nvidia"=>[list[0]],"intel"=>[list[1]],"amd"=>[list[2]],_=>throw new IOException("Encoder không hợp lệ.")};
        foreach(var encoder in candidates){
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(TimeSpan.FromSeconds(25));
            try{var r=await Run(ff,["-hide_banner","-loglevel","error","-f","lavfi","-i","color=s=128x128:r=25","-frames:v","3","-pix_fmt","yuv420p","-c:v",encoder,"-f","null","-"],limit.Token);if(r.Code==0)return encoder;}catch(OperationCanceledException) when(!ct.IsCancellationRequested){}
        }
        throw new IOException("Không khởi tạo được encoder đã chọn. Kiểm tra driver GPU hoặc chọn CPU.");
    }
    static void VerifyDuration(Probe p,double expected,int count,bool audio){
        if(p.Audio!=audio||Math.Abs(p.Duration-expected)>Math.Min(Math.Max(0.15,expected*0.08),Math.Max(0.35,count*0.08+0.15)))throw new IOException($"File đầu ra không đạt kiểm tra: {p.Duration:0.00}s / {expected:0.00}s hoặc luồng tiếng không đúng.");
    }
    static bool MixedGeometry(Probe[] inputs)=>inputs.Any(x=>x.Width!=inputs[0].Width||x.Height!=inputs[0].Height);
    static void VerifyCopyOutput(Probe output,Probe[] inputs){
        VerifyDuration(output,inputs.Sum(x=>x.Duration),inputs.Length,inputs[0].Audio);
        bool mixed=MixedGeometry(inputs);
        if(output.Video["codec_name"]!=inputs[0].Video["codec_name"]||
            output.Sound?.GetValueOrDefault("codec_name")!=inputs[0].Sound?.GetValueOrDefault("codec_name"))throw new IOException("Codec đầu ra khác nguồn.");
        if(mixed){
            if(output.Video["codec_name"]!="h264"||output.Video["codec_tag_string"]!="avc3"||!inputs.Any(x=>x.Width==output.Width&&x.Height==output.Height))throw new IOException("MP4 không giữ được cấu hình H.264 thay đổi kích thước.");
        }else if(output.Width!=inputs[0].Width||output.Height!=inputs[0].Height)throw new IOException("Độ phân giải đầu ra khác nguồn.");
        if(output.FrameCount>0&&inputs.All(x=>x.FrameCount>0)&&output.FrameCount!=inputs.Sum(x=>x.FrameCount))throw new IOException("Số khung hình đầu ra không bằng tổng nguồn; giữ nguyên video lẻ.");
    }
    // Full decode via ffprobe, streaming frame metadata instead of buffering a film's worth of JSON.
    // Check geometry in presentation order, not just the single width/height in the MP4 header.
    static async Task VerifyMixedFrames(string probe,string path,Probe[] inputs,CancellationToken ct,Action<double> progress){
        var expected=new List<(int W,int H,long Count)>();var actual=new List<(int W,int H,long Count)>();
        static void Add(List<(int W,int H,long Count)> runs,int w,int h,long count){
            if(runs.Count>0&&runs[^1].W==w&&runs[^1].H==h){var last=runs[^1];runs[^1]=(w,h,last.Count+count);}
            else runs.Add((w,h,count));
        }
        foreach(var input in inputs)Add(expected,input.Width,input.Height,input.FrameCount);
        bool known=inputs.All(x=>x.FrameCount>0),invalid=false;long count=0,audioFrames=0,total=inputs.Sum(x=>x.FrameCount);
        var result=await Run(probe,["-v","error","-show_frames","-show_entries","frame=media_type,width,height","-of","compact=p=0:nk=0",path],ct,capture:false,stdoutLine:line=>{
            // No per-frame allocation of a dictionary and no retained frame list.
            if(line.StartsWith("media_type=audio",StringComparison.Ordinal)){audioFrames++;return;}
            if(!line.StartsWith("media_type=video",StringComparison.Ordinal))return;
            int w=0,h=0;foreach(var item in line.Split('|')){
                if(item.StartsWith("width=",StringComparison.Ordinal))int.TryParse(item.AsSpan(6),out w);
                else if(item.StartsWith("height=",StringComparison.Ordinal))int.TryParse(item.AsSpan(7),out h);
            }
            if(w<=0||h<=0){invalid=true;return;}
            count++;Add(actual,w,h,1);
            // Cap memory if the decoder reports unexpected alternating sizes.
            if(actual.Count>expected.Count){invalid=true;actual.RemoveAt(actual.Count-1);}
            if(known&&count%25==0)progress(Math.Min(1d,(double)count/total));
        });
        Check(result,"Kiểm tra giải mã thay đổi độ phân giải");
        if(!string.IsNullOrWhiteSpace(result.Error)||invalid||count==0||inputs[0].Audio&&audioFrames==0||actual.Count!=expected.Count||
            actual.Where((x,i)=>x.W!=expected[i].W||x.H!=expected[i].H||(known&&x.Count!=expected[i].Count)).Any())
            throw new IOException("Không xác minh được toàn bộ khung hình/âm thanh khi đổi độ phân giải; giữ nguyên nguồn."+(string.IsNullOrWhiteSpace(result.Error)?"":" "+result.Error.Trim()));
    }
    static void VerifySources(Source[] sources,string folder){
        var now=Inputs(folder);if(!now.SequenceEqual(sources.Select(x=>x.Path),StringComparer.OrdinalIgnoreCase))throw new IOException("Danh sách MP4 thay đổi trong lúc ghép. Giữ nguyên nguồn.");
        foreach(var s in sources){var i=new FileInfo(s.Path);if(!i.Exists||i.Length!=s.Length||i.LastWriteTimeUtc!=s.Stamp)throw new IOException("Video nguồn đã thay đổi: "+s.Path);}
    }
    public static async Task<MergeResult> Merge(string folder,MergeOptions opt,Action<MergeProgress> report,CancellationToken ct){
        ct.ThrowIfCancellationRequested();var (ff,probe)=Tools(opt.ToolFolder);
        foreach(var tool in new[]{ff,probe}){using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(TimeSpan.FromSeconds(20));var version=await Run(tool,["-version"],limit.Token);Check(version,"Kiểm tra phiên bản");if(!version.Output.Contains(PinnedBuild,StringComparison.OrdinalIgnoreCase)||!version.Output.Contains("--enable-gpl",StringComparison.OrdinalIgnoreCase))throw new IOException("Cần đúng FFmpeg/FFprobe GPL "+PinnedBuild+". Chọn thư mục bin đúng hoặc chạy Cai-FFmpeg.cmd.");}
        var paths=Inputs(folder);if(paths.Length<2)throw new IOException("Cần ít nhất hai MP4 trong cùng thư mục (không lấy file ở thư mục con).");
        var output=OutputPath(folder);if(File.Exists(output)||Directory.Exists(output))throw new IOException("Đã có file MP4 đích. Không ghi đè: "+output);
        var sources=paths.Select(p=>{var i=new FileInfo(p);return new Source(p,i.Length,i.LastWriteTimeUtc);}).ToArray();
        string stage=Path.Combine(folder,".kpm-merge-"+Guid.NewGuid().ToString("N")),temp=Path.Combine(stage,"output.tmp"),list=Path.Combine(stage,"concat.txt");
        var handles=new List<FileStream>();bool preserveStage=false;long lastReport=0;double highestPercent=0;
        void Notify(string text,double percent,bool force=false){long now=Environment.TickCount64;if(force||now-lastReport>=250){lastReport=now;highestPercent=Math.Max(highestPercent,Math.Clamp(percent,0,text=="Đã ghép xong"?100:99));report(new(text,highestPercent));}}
        async Task EncodeConcat(string[] files,double duration,double start,double span,bool avc3=false,bool strict=true){
            File.WriteAllLines(list,new[]{"ffconcat version 1.0"}.Concat(files.Select(ConcatLine)),new UTF8Encoding(false));
            var args=new List<string>{"-hide_banner","-nostdin","-loglevel",strict?"warning":"error"};
            if(strict)args.Add("-xerror");
            args.AddRange(["-n","-f","concat","-safe","0","-auto_convert","1","-i",list,"-map","0:v:0","-map","0:a:0?","-c","copy"]);
            if(avc3)args.AddRange(["-tag:v","avc3"]);
            args.AddRange(["-progress","pipe:1","-nostats","-f","mp4",temp]);
            var result=await Run(ff,args,ct,s=>Notify("Đang ghép video…",start+span*s/duration),false);Check(result,"Ghép video");
            if(strict?(result.Error.Contains("non-monoton",StringComparison.OrdinalIgnoreCase)||result.Error.Contains("invalid",StringComparison.OrdinalIgnoreCase)):!string.IsNullOrWhiteSpace(result.Error))throw new IOException("Timestamp/luồng không hợp lệ: "+result.Error.Trim());
        }
        try{
            foreach(var s in sources)handles.Add(new FileStream(s.Path,FileMode.Open,FileAccess.Read,FileShare.Read));
            VerifySources(sources,folder);Directory.CreateDirectory(stage);
            // A small bounded probe pool avoids one process-start delay per episode in series with hundreds of files.
            // Retain per-file validation; do not guess compatibility from the first clip.
            var probes=new Probe[paths.Length];int inspected=0;var reportLock=new object();
            await Parallel.ForEachAsync(Enumerable.Range(0,paths.Length),new ParallelOptions{MaxDegreeOfParallelism=3,CancellationToken=ct},async (i,token)=>{
                probes[i]=await Inspect(probe,paths[i],token);
                lock(reportLock){inspected++;Notify($"Đang kiểm tra tập {inspected}/{paths.Length}…",10d*inspected/paths.Length);}
            });
            double duration=probes.Sum(x=>x.Duration);bool audio=probes.Any(x=>x.Audio);bool copy=opt.Mode!="encode";
            bool relaxed=false;bool mixedGeometry=copy&&MixedGeometry(probes);Probe? verifiedOutput=null;
            if(copy)for(int i=1;i<probes.Length;i++){var difference=CoreDifference(probes[0],probes[i]);if(difference!=null)throw new IOException($"{Path.GetFileName(paths[i])} khác {Path.GetFileName(paths[0])}: {difference}. Không mã hóa lại; giữ nguyên nguồn.");}
            var drive=new DriveInfo(Path.GetPathRoot(folder)!);long total=sources.Sum(x=>x.Length);
            if(drive.AvailableFreeSpace<total+64L*1024*1024)throw new IOException("Không đủ dung lượng trống để ghép an toàn.");
            if(copy){
                relaxed=probes.Any(x=>x.Signature!=probes[0].Signature);
                bool avc3=probes[0].Video["codec_name"]=="h264"&&(mixedGeometry||probes.Any(x=>x.Video["extradata_hash"]!=probes[0].Video["extradata_hash"]||x.Video["profile"]!=probes[0].Video["profile"]));
                bool remux=probes.Any(x=>NeedsRemux(probes[0],x));
                async Task RemuxConcat(){
                    if(new DriveInfo(Path.GetPathRoot(folder)!).AvailableFreeSpace<2d*total+128L*1024*1024)throw new IOException("Không đủ dung lượng tạm để chuẩn hóa container không mã hóa.");
                    var normalized=new string[paths.Length];double elapsed=0;Probe? firstNormalized=null;
                    for(int i=0;i<paths.Length;i++){
                        ct.ThrowIfCancellationRequested();string part=Path.Combine(stage,$"remux-{i:D6}.tmp");normalized[i]=part;
                        var args=new List<string>{"-hide_banner","-nostdin","-loglevel","error","-xerror","-n","-fflags","+genpts","-i",paths[i],"-map","0:v:0","-map","0:a:0?","-c","copy","-video_track_timescale","90000","-avoid_negative_ts","make_zero"};
                        if(avc3)args.AddRange(["-tag:v","avc3"]);
                        args.AddRange(["-f","mp4",part]);
                        Check(await Run(ff,args,ct),"Chuẩn hóa "+Path.GetFileName(paths[i]));
                        var normalizedProbe=await Inspect(probe,part,ct);VerifyCopyOutput(normalizedProbe,[probes[i]]);
                        if(firstNormalized!=null&&NeedsRemux(firstNormalized,normalizedProbe))throw new IOException("Không thể đồng nhất time base/luồng: "+Path.GetFileName(paths[i]));
                        firstNormalized??=normalizedProbe;elapsed+=probes[i].Duration;Notify($"Chuẩn hóa container {i+1}/{paths.Length} (không mã hóa)…",10+35*elapsed/duration);
                    }
                    await EncodeConcat(normalized,duration,45,45,avc3);
                }
                async Task<Probe> VerifyCandidate(){
                    var candidate=await Inspect(probe,temp,ct);VerifyCopyOutput(candidate,probes);
                    if(mixedGeometry){
                        Notify("Kiểm tra các khung hình khác độ phân giải…",92,true);
                        await VerifyMixedFrames(probe,temp,probes,ct,f=>Notify("Kiểm tra các khung hình khác độ phân giải…",92+6*f));
                    }
                    return candidate;
                }
                if(remux){relaxed=true;await RemuxConcat();verifiedOutput=await VerifyCandidate();}
                else{
                    try{await EncodeConcat(paths,duration,10,80,avc3,strict:relaxed);verifiedOutput=await VerifyCandidate();}
                    catch(IOException ex){if(File.Exists(temp))File.Delete(temp);relaxed=true;Notify("Thử chuẩn hóa container: "+ex.Message,10,true);await RemuxConcat();verifiedOutput=await VerifyCandidate();}
                }
                if(new FileInfo(temp).Length>total+Math.Max(2L*1024*1024,total/20))throw new IOException("Dung lượng ghép vượt nguồn bất thường; giữ nguyên video lẻ.");
            }
            if(!copy){
                if(drive.AvailableFreeSpace<2d*total+128L*1024*1024)throw new IOException("Không đủ dung lượng dự phòng cho mã hóa và ghép.");
                string selectedEncoder=await ChooseEncoder(ff,opt,ct);int w=Math.Max(2,probes[0].Width/2*2),h=Math.Max(2,probes[0].Height/2*2);string fps=probes[0].Fps;
                var normalized=new string[paths.Length];
                // Shared target across segments keeps encoder configuration consistent for concat.
                long sourceRate=(long)Math.Clamp(total*8d/duration,80_000,200_000_000);
                long audioRate=audio?Math.Clamp(sourceRate/10,32_000,128_000):0;
                long videoRate=Math.Max(48_000,sourceRate-audioRate);
                async Task Normalize(string encoder){double elapsed=0;
                for(int i=0;i<paths.Length;i++){
                    ct.ThrowIfCancellationRequested();var p=probes[i];string part=Path.Combine(stage,$"part-{i:D6}.tmp");normalized[i]=part;
                    var args=new List<string>{"-hide_banner","-nostdin","-loglevel","error","-xerror","-n","-i",paths[i]};
                    if(audio&&!p.Audio)args.AddRange(["-f","lavfi","-i","anullsrc=r=48000:cl=stereo"]);
                    args.AddRange(["-map","0:v:0","-vf",$"scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2,pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1,fps={fps},format=yuv420p","-c:v",encoder,"-pix_fmt","yuv420p"]);
                    // Explicit encode only: target source-average bitrate instead of a fixed 5 Mbps.
                    if(encoder is "libx264" or "libx265")args.AddRange(["-preset","fast"]);
                    args.AddRange(["-b:v",videoRate.ToString(Inv),"-maxrate",(videoRate*3/2).ToString(Inv),"-bufsize",(videoRate*2).ToString(Inv)]);
                    if(audio)args.AddRange(["-map",p.Audio?"0:a:0":"1:a:0","-af","aresample=48000,apad","-c:a","aac","-b:a",audioRate.ToString(Inv),"-ar","48000","-ac","2"]);else args.Add("-an");
                    args.AddRange(["-t",p.Duration.ToString("0.######",Inv),"-progress","pipe:1","-nostats","-f","mp4",part]);
                    double before=elapsed;int index=i;Check(await Run(ff,args,ct,s=>Notify($"Mã hóa {index+1}/{paths.Length} ({encoder})…",10+70*(before+Math.Min(s,p.Duration))/duration),false),"Mã hóa "+Path.GetFileName(paths[i]));elapsed+=p.Duration;
                    VerifyDuration(await Inspect(probe,part,ct),p.Duration,1,audio);
                }
                }
                try{await Normalize(selectedEncoder); }
                catch(IOException) when(opt.Encoder=="auto"&&selectedEncoder is not ("libx264" or "libx265")){
                    // Restart only the temporary encodes, not the source files.
                    foreach(var part in normalized)if(part!=null&&File.Exists(part))File.Delete(part);
                    Notify("Encoder GPU gặp lỗi; thử CPU…",10,true);
                    selectedEncoder=await ChooseEncoder(ff,opt with{Encoder="cpu"},ct);await Normalize(selectedEncoder);
                }
                await EncodeConcat(normalized,duration,80,10,strict:false);
            }
            Notify("Đang kiểm tra file hoàn chỉnh…",92,true);var finalProbe=verifiedOutput??await Inspect(probe,temp,ct);if(copy)VerifyCopyOutput(finalProbe,probes);else VerifyDuration(finalProbe,duration,paths.Length,audio);
            // Before deleting anything, decode the entire result, not just its header.
            if(!mixedGeometry&&(opt.DeleteParts||relaxed))Check(await Run(ff,["-hide_banner","-nostdin","-v","error","-xerror","-i",temp,"-map","0:v:0","-map","0:a:0?","-progress","pipe:1","-nostats","-f","null","-"],ct,s=>Notify("Đang kiểm tra toàn bộ video…",92+6*s/duration),false),"Kiểm tra giải mã");
            ct.ThrowIfCancellationRequested();VerifySources(sources,folder);
            // Non-overwriting atomic publication. No cancellation inside final commit.
            foreach(var h in handles)h.Dispose();handles.Clear();
            string warning="";
            Library.WriteDisk(()=>{
                VerifySources(sources,folder);File.Move(temp,output,false);
                if(!opt.DeleteParts)return;
                if(mixedGeometry&&probes.Any(x=>x.FrameCount<=0)){
                    warning="Đã ghép khác độ phân giải; giữ video nguồn vì thiếu số khung hình để xác minh trước khi xóa.";return;
                }
                var moved=new List<(string Original,string Backup)>();preserveStage=true;
                try{
                    foreach(var s in sources){
                        var before=new FileInfo(s.Path);if(!before.Exists||before.Length!=s.Length||before.LastWriteTimeUtc!=s.Stamp)throw new IOException("Video nguồn thay đổi: "+s.Path);
                        var backup=Path.Combine(stage,Path.GetFileName(s.Path)+".source");File.Move(s.Path,backup,false);moved.Add((s.Path,backup));
                        var after=new FileInfo(backup);if(after.Length!=s.Length||after.LastWriteTimeUtc!=s.Stamp)throw new IOException("Video nguồn thay đổi khi di chuyển: "+s.Path);
                    }
                }catch(Exception ex){
                    preserveStage=false;foreach(var m in moved.AsEnumerable().Reverse())try{File.Move(m.Backup,m.Original,false);}catch{preserveStage=true;}
                    warning="Đã ghép, chưa dọn video nguồn: "+ex.Message+(preserveStage?" · Video phục hồi tại "+stage:"");return;
                }
                preserveStage=false;foreach(var m in moved)try{File.Delete(m.Backup);}catch(Exception ex){preserveStage=true;warning="Đã ghép; còn bản nguồn tại "+stage+": "+ex.Message;}
            });
            Notify("Đã ghép xong",100,true);return new(output,warning);
        }finally{
            foreach(var h in handles)h.Dispose();
            if(!preserveStage&&Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}
        }
    }
}
