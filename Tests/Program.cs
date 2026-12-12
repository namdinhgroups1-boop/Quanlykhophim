using KhoPhimManager;
using System.IO;
using System.Text;
using System.Text.Json;

var temp=Path.Combine(Path.GetTempPath(),"KhoPhimTest_"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
int checks=0;
void Assert(bool condition,string name){if(!condition)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
try {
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
    var queueRoot=Directory.CreateDirectory(Path.Combine(temp,"queue")).FullName;
    Film Make(string name,string title,string id){var d=Directory.CreateDirectory(Path.Combine(queueRoot,name)).FullName;File.WriteAllText(Path.Combine(d,"Series.json"),JsonSerializer.Serialize(new{title,id}));File.WriteAllText(Path.Combine(d,"01.mp4"),"video");return Library.Read(d,CancellationToken.None);}
    var a=Make("15. Ngũ linh căn tu tiên 1","五灵根修仙第一季","901");
    var b=Make("Ngũ linh căn tu tiên 2","五灵根修仙第二季","902");
    var c=Make("Ngũ linh căn tu tiên 3","五灵根修仙第三季","903");
    var other=Make("23. Phim khác","其他影片","904");
    Film[] all=[a,b,c,other];var group=FilmNaming.Related(b,all);
    Assert(group.Length==3&&FilmNaming.Season(a)==1&&FilmNaming.Season(c)==3,"Identify related seasons using original title, not episode count");
    Assert(FilmNaming.QueueNumber(group,all)==15,"Retain existing number from any related season");
    var plan=group.Select(x=>(Film:x,Name:FilmNaming.Format(15,"Ngũ linh căn tu tiên",FilmNaming.Season(x)))).ToArray();
    FilmNaming.Move(plan);
    var queued=Library.Scan(queueRoot,CancellationToken.None).Films;
    Assert(queued.Count(x=>x.Name.StartsWith("15. Ngũ linh căn tu tiên S"))==3,"Rename all related folders");
    Assert(queued.Where(x=>x.Name.StartsWith("15.")).All(x=>File.Exists(Path.Combine(x.Folder,FilmNaming.VideoTitle(x.Name)+".mp4"))),"Rename single MP4 without queue prefix");
    var restored=queued.Where(x=>x.Name.StartsWith("15.")).Select(x=>(Film:x,Name:FilmNaming.Format(null,"Ngũ linh căn tu tiên",FilmNaming.Season(x)))).ToArray();
    FilmNaming.Move(restored);
    var unqueued=Library.Scan(queueRoot,CancellationToken.None).Films;
    var ungroup=FilmNaming.Related(unqueued.Single(x=>x.Id=="901"),unqueued);
    Assert(FilmNaming.QueueNumber(ungroup,unqueued)==24,"New queue number after largest existing number");
    var edit=ungroup.Single(x=>x.Id=="901");
    upgraded.Names[edit.Key]=new NamePreference("Tu tiên từ ngũ linh căn");
    Assert(FilmNaming.Desired(edit,upgraded)=="Tu tiên từ ngũ linh căn S1","Manual title preserves season");
    upgraded.Save(legacy);Assert(Settings.Load(legacy).Names[edit.Key].ManualTitle=="Tu tiên từ ngũ linh căn","Persist manual title");
    bool collision=false;try{FilmNaming.Move(new[]{(edit,other.Name)});}catch(IOException){collision=true;}
    Assert(collision&&Directory.Exists(edit.Folder)&&Directory.Exists(other.Folder),"Reject existing destination without deleting data");
    Assert(FilmNaming.SafeName("A: B / C") == "A B C"&&FilmNaming.SafeName("CON")=="_CON","Sanitize Windows names");
    Assert(FilmNaming.Format(24,"Phim lẻ",null)=="24. Phim lẻ","No fabricated season for unnumbered single film");
    Assert(FilmNaming.Groups(unqueued).Length==2,"One row per series with related seasons");
    Assert(FilmNaming.QueueNumber(ungroup,unqueued,new[]{15,23})==15,"Reuse released number but not occupied number");
    var skipName=FilmNaming.StatusName(true,15,"Ngũ linh căn tu tiên",1);
    Assert(skipName=="X - Ngũ linh căn tu tiên S1"&&FilmNaming.VideoTitle(skipName)=="Ngũ linh căn tu tiên S1","Skipped folder prefix is not included in MP4");
    FilmNaming.Move(new[]{(edit,skipName)});
    var skip=Library.Read(Path.Combine(queueRoot,skipName),CancellationToken.None);
    Assert(File.Exists(Path.Combine(skip.Folder,"Ngũ linh căn tu tiên S1.mp4")),"MP4 remains unnumbered on skip");
    upgraded.SetStatus(skip.Key,2);upgraded.ReleasedNumbers.Add(15);upgraded.Save(legacy);
    Assert(Settings.Load(legacy).ReleasedNumbers.Contains(15),"Persist released number");
    Assert(FilmNaming.Desired(skip,upgraded).StartsWith("X - "),"Retain skip marker during normalization");
    var multi=Make("26. Nhiều tập","多集","905");File.WriteAllText(Path.Combine(multi.Folder,"02.mp4"),"episode2");
    multi=Library.Read(multi.Folder,CancellationToken.None);FilmNaming.Move(new[]{(multi,"26. Nhiều tập mới")});
    var multiNew=Path.Combine(queueRoot,"26. Nhiều tập mới");Assert(File.Exists(Path.Combine(multiNew,"01.mp4"))&&File.Exists(Path.Combine(multiNew,"02.mp4")),"Keep unique episode names with multiple MP4s");
    var blocked=Make("Phim khóa","锁","906");Directory.CreateDirectory(Path.Combine(blocked.Folder,"Tên mới.mp4"));
    bool mp4Collision=false;try{FilmNaming.Move(new[]{(blocked,"Tên mới")});}catch(IOException){mp4Collision=true;}
    Assert(mp4Collision&&File.Exists(Path.Combine(blocked.Folder,"01.mp4")),"Reject MP4 destination collision before moving");
    Console.WriteLine($"All {checks} checks passed.");
} finally { Directory.Delete(temp,true); }
