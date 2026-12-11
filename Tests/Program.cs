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
    Console.WriteLine($"All {checks} checks passed.");
} finally { Directory.Delete(temp,true); }
