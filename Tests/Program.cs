using KhoPhimManager;
using System.IO;
using System.Text;
using System.Text.Json;

var temp=Path.Combine(Path.GetTempPath(),"KhoPhimTest_"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
int checks=0;
void Assert(bool condition,string name){if(!condition)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
try {
    var source=new Uri("https://example.invalid/film/");
    var links=DownloadLinks.ParseHtml("""<a download data-season="2" data-episode="3" href="e3.mp4">Tải</a><a href="stream.mp4">Xem</a>""",source);
    Assert(links.Length==1&&links[0].Season==2&&links[0].Episode==3&&links[0].Url=="https://example.invalid/film/e3.mp4","Only explicit numbered download links");
    var manifest=DownloadLinks.ParseManifest("""{"episodes":[{"season":1,"episode":2,"downloadUrl":"e2.mp4"},{"season":1,"episode":1,"downloadUrl":"e1.mp4"}]}""",source);
    Assert(manifest.Length==2&&manifest[0].Episode==1,"Manifest sorted episodes");
    Assert(DownloadLinks.ParseText("1 | 5 | https://example.invalid/e5.mp4").Single().Episode==5,"Manual link parser");
    bool duplicate=false;try{DownloadLinks.ParseText("1 | 1 | https://example.invalid/a.mp4\n1 | 1 | https://example.invalid/b.mp4");}catch(IOException){duplicate=true;}Assert(duplicate,"Reject ambiguous duplicate links");
    var baseUri=new Uri("https://hongguoduanju.com/category/comic-drama");
    var sample="""<a href="/category/comic-drama/fantasy">玄幻</a><a href="/category/comic-drama?page=2">2</a><a href="https://example.invalid/category/comic-drama/fantasy">outside</a><a href="/detail?series_id=123"><img alt="示例第一季" src="https://example.invalid/cover.jpg"/>全69集</a>""";
    Assert(PublicCatalog.Valid(baseUri)&&!PublicCatalog.Valid(new Uri("https://hongguoduanju.com.example.invalid/")),"Catalog official host only");
    Assert(PublicCatalog.Menus(sample,baseUri).Single().Label=="玄幻","Read public category link; reject page and outside host");
    var card=PublicCatalog.Parse(sample).Single();Assert(card.Id=="123"&&card.Count==69&&card.Title=="示例第一季","Public catalog card parser");
    Assert(Numbering.Part("转生日记第三季").Season==3,"Chinese season number");
    Assert(Numbering.Part("23. Nhật ký chuyển sinh S2")==("Nhật ký chuyển sinh",2),"Vietnamese numbered title");
    var root=Path.Combine(temp,"Kho phim");Directory.CreateDirectory(root);
    var dir=Directory.CreateDirectory(Path.Combine(root,"Phim 2 – tiếng Việt")).FullName;
    var json=Path.Combine(dir,"series.json");
    // Synthetic fixture follows the supplied schema, including Chinese Unicode and string ID.
    string original="""
    {"id":"7644484244676283416","title":"全民：转职后觉醒神级强化","intro":"陈默","cover":"https://example.invalid/poster","episodeCount":69,"complete":true,"tags":["玄幻","系统"],"cast":[{"name":"友和动漫剧场","role":"出品方","userId":"3705810164660012"}],"rating":null,"folderName":"old name"}
    """;
    File.WriteAllText(json,original,new UTF8Encoding(true));
    File.WriteAllBytes(Path.Combine(dir,"poster.jpg"),[1,2,3]);
    File.WriteAllBytes(Path.Combine(dir,"01.MP4"),new byte[123]);
    Directory.CreateDirectory(Path.Combine(dir,"sub"));File.WriteAllBytes(Path.Combine(dir,"sub","02.mkv"),new byte[456]);
    File.WriteAllText(Path.Combine(dir,"subtitles.srt"),"test");
    var dir2=Directory.CreateDirectory(Path.Combine(root,"Phim 10")).FullName;
    File.WriteAllText(Path.Combine(dir2,"Series.json"),"{ invalid");
    var result=Library.Scan(root,CancellationToken.None);Assert(result.Films.Length==2,"Scan immediate child folders");
    var f=result.Films.Single(x=>x.Name.StartsWith("Phim 2"));var bad=result.Films.Single(x=>x.Name=="Phim 10");
    var s1=f with {OriginalTitle="转生日记第一季", Name="22. Nhật ký chuyển sinh S1", Folder=Path.Combine(root,"22. Nhật ký chuyển sinh S1"),Key="s1"};
    var s2=f with {OriginalTitle="转生日记第二季", Name="Phim S2", Folder=Path.Combine(root,"Phim S2"),Key="s2"};
    var plan=Numbering.Plan(s2,[s1,s2],true,"Nhật ký chuyển sinh");
    Assert(Path.GetFileName(plan[1].Target)=="22. Nhật ký chuyển sinh S2","Seasons share one number");
    Assert(Path.GetFileName(Numbering.Plan(s2,[s1,s2],false,"Nhật ký chuyển sinh")[0].Target)=="Nhật ký chuyển sinh S1","Unnumber retains Vietnamese");
    Assert(f.Name=="Phim 2 – tiếng Việt"&&f.MetadataFolder=="old name","Prefer real directory name");
    Assert(f.Id=="7644484244676283416"&&f.OriginalTitle.StartsWith("全民")&&f.Intro=="陈默","Unicode and exact string ID");
    Assert(f.EpisodeCount==69&&f.VideoCount==2&&f.Bytes==579&&f.Complete==true,"Separate episode count from local videos and size");
    Assert(f.Tags.Length==2&&f.Cast.Length==1&&f.Cast[0].Role=="出品方"&&f.Rating=="","Tags cast nullable rating");
    Assert(f.Poster.EndsWith("poster.jpg")&&bad.Warning.Length>0&&bad.Poster=="","Missing poster and malformed JSON do not hide film");
    Assert(Library.Sort(result.Films,"name",false)[0].Name==f.Name,"Windows natural name ordering");
    Assert(Library.Sort(result.Films,"size",true)[0].Name==f.Name,"Size sorting");
    Assert(Library.Matches(f,"tieng viet"),"Accent insensitive search");
    Assert(ExplorerSort.Parse("prop:-System.DateModified;")==("modified",true)&&ExplorerSort.Parse("prop:System.ItemNameDisplay;")==("name",false)&&ExplorerSort.Parse("prop:System.Size;")==null,"Explorer sort parsing and fallback");
    var statePath=Path.Combine(temp,"settings.json");var settings=new Settings{Root=root,Zoom=135};settings.Done.Add(f.Key);settings.Save(statePath);
    var loaded=Settings.Load(statePath);Assert(loaded.Done.Contains(f.Key)&&loaded.Root==root&&loaded.Zoom==135,"Persist state and settings");
    var renamed=Path.Combine(root,"Đã đổi tên");Directory.Move(dir,renamed);
    var next=Library.Scan(root,CancellationToken.None).Films.Single(x=>x.Folder==renamed);
    Assert(next.Name=="Đã đổi tên"&&next.Key==f.Key&&loaded.Done.Contains(next.Key),"Preserve status through folder rename");
    Assert(File.ReadAllText(Path.Combine(renamed,"series.json"))==original,"Original JSON unchanged");
    File.WriteAllBytes(Path.Combine(renamed,"03.mp4"),new byte[42]);
    Assert(Library.Read(renamed,CancellationToken.None).VideoCount==3,"Detect new local video on rescan");
    loaded.Save(statePath);File.WriteAllText(statePath,"broken");Assert(Settings.Load(statePath).Done.Contains(f.Key),"Recover settings backup");
    Assert(Library.Scan(Path.Combine(temp,"missing"),CancellationToken.None).Warning.Length>0,"Missing root handled");
    Assert(FilmOnline.Url(f.Id)=="https://hongguoduanju.com/detail?series_id=7644484244676283416"&&FilmOnline.Url("https://bad") is null,"Safe movie link");
    var appearance=new Appearance{Radius=90,TitleSize=1,Text="bad",Spacing=double.NaN};appearance.Normalize();Assert(appearance.Radius==28&&appearance.TitleSize==10&&appearance.Text=="#F4F1EE"&&appearance.Spacing==12,"Appearance bounds");
    var legacy=Path.Combine(temp,"legacy.json");File.WriteAllText(legacy,JsonSerializer.Serialize(new{Root=root,Done=new[]{f.Key},Zoom=135}));var migrated=Settings.Load(legacy);Assert(migrated.Done.Contains(f.Key)&&migrated.Look.TitleSize==14&&migrated.TranslationProvider=="none","Read v1.0 settings without migration loss");
    migrated.Look.TitleSize=19;migrated.Save(legacy);Assert(Settings.Load(legacy).Look.TitleSize==19,"Persist appearance");
    var online=FilmOnline.ParsePage("<div>简介：陈默 &amp; 伙伴</div><a>69</a>");Assert(online.Intro=="陈默 & 伙伴"&&online.Seasons.Length==0,"Description and no guessed seasons");
    var structured=FilmOnline.ParsePage("""<script type="application/ld+json">{"@type":"TVSeries","description":"简介","containsSeason":[{"seasonNumber":2,"url":"https://hongguoduanju.com/detail?series_id=123"}]}</script>""");Assert(structured.Seasons.Length==1&&structured.Seasons[0].Id=="123","Read explicit structured season");
    Assert(FilmOnline.Key("a","bc")!=FilmOnline.Key("ab","c"),"Translation cache source identity");
    Assert(migrated.Status(f.Key)==1&&migrated.Skipped.Count==0,"Legacy done preserved, skipped empty");
    migrated.SetStatus(f.Key,2);migrated.Zoom=75;migrated.Look.ScrollWidth=4;migrated.ApiBase="https://example.invalid/v1";migrated.Save(legacy);
    var upgraded=Settings.Load(legacy);Assert(upgraded.Status(f.Key)==2&&!upgraded.Done.Contains(f.Key)&&upgraded.Zoom==75&&upgraded.Look.ScrollWidth==4&&upgraded.ApiBase=="https://example.invalid/v1","Persist skipped list mode and API settings");
    upgraded.SetStatus(f.Key,0);Assert(upgraded.Status(f.Key)==0&&!upgraded.Skipped.Contains(f.Key),"Restore skipped film to pending");
    Assert(FilmOnline.CustomBase("https://example.invalid/v1/")=="https://example.invalid/v1","Normalize custom HTTPS endpoint");
    bool rejected=false;try{FilmOnline.CustomBase("http://example.invalid/v1");}catch(IOException){rejected=true;}Assert(rejected,"Reject insecure custom endpoint");
    upgraded.Look.ScrollWidth=100;upgraded.Look.Normalize();Assert(upgraded.Look.ScrollWidth==12,"Scrollbar width bounds");
    var ff=VideoTools.Tool("","ffmpeg");var fp=VideoTools.Tool("","ffprobe");
    if(File.Exists(ff)&&File.Exists(fp)){
        var a=Path.Combine(temp,"a.mp4");var b=Path.Combine(temp,"b.mp4");var merged=Path.Combine(temp,"merged.mp4");
        await VideoTools.Run(ff,["-nostdin","-v","error","-f","lavfi","-i","color=red:s=128x128:r=25","-t","1","-c:v","mpeg4",a],CancellationToken.None);File.Copy(a,b);
        var badInput=Path.Combine(temp,"bad.mp4");File.WriteAllText(badInput,"not video");bool refused=false;try{await VideoTools.Merge("",[a,badInput],merged,true,CancellationToken.None);}catch(IOException){refused=true;}
        Assert(refused&&File.Exists(a)&&File.Exists(badInput)&&!File.Exists(merged),"Bad input never deletes source");
        await VideoTools.Merge("",[a,b],merged,true,CancellationToken.None);Assert(File.Exists(merged)&&!File.Exists(a)&&!File.Exists(b),"Valid merge then delete selected inputs");
        Assert((await VideoTools.Probe(fp,merged,CancellationToken.None)).Duration>1.9,"Merged output duration");
    }else Console.WriteLine("SKIP FFmpeg integration tests (tools not on PATH).");
    Console.WriteLine($"All {checks} checks passed.");
} finally { Directory.Delete(temp,true); }
