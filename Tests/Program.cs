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
    var legacy=Path.Combine(temp,"legacy.json");File.WriteAllText(legacy,JsonSerializer.Serialize(new{Root=root,Done=new[]{f.Key},Zoom=135}));var migrated=Settings.Load(legacy);Assert(migrated.Done.Contains(f.Key)&&migrated.Look.TitleSize==13&&migrated.TranslationProvider=="none","Read v1.0 settings without migration loss");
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
    Assert(FilmNaming.QueueNumber(ungroup,unqueued)==1,"New film fills first free number");
    var edit=ungroup.Single(x=>x.Id=="901");
    upgraded.Names[edit.Key]=new NamePreference("Tu tiên từ ngũ linh căn");
    Assert(FilmNaming.Desired(edit,upgraded)=="Tu tiên từ ngũ linh căn S1","Manual title preserves season");
    upgraded.Save(legacy);Assert(Settings.Load(legacy).Names[edit.Key].ManualTitle=="Tu tiên từ ngũ linh căn","Persist manual title");
    bool collision=false;try{FilmNaming.Move(new[]{(edit,other.Name)});}catch(IOException){collision=true;}
    Assert(collision&&Directory.Exists(edit.Folder)&&Directory.Exists(other.Folder),"Reject existing destination without deleting data");
    Assert(FilmNaming.SafeName("A: B / C") == "A B C"&&FilmNaming.SafeName("CON")=="_CON","Sanitize Windows names");
    Assert(FilmNaming.Format(24,"Phim lẻ",null)=="24. Phim lẻ","No fabricated season for unnumbered single film");
    Assert(FilmNaming.Groups(unqueued).Length==2,"One row per series with related seasons");
    Assert(FilmNaming.QueueNumber(ungroup,unqueued,new[]{15,23})==1,"Find existing free number before appending");
    var skipName=FilmNaming.StatusName(true,15,"Ngũ linh căn tu tiên",1);
    Assert(skipName=="X - Ngũ linh căn tu tiên S1"&&FilmNaming.VideoTitle(skipName)=="Ngũ linh căn tu tiên S1","Skipped folder prefix is not included in MP4");
    FilmNaming.Move(new[]{(edit,skipName)});
    var skip=Library.Read(Path.Combine(queueRoot,skipName),CancellationToken.None);
    Assert(File.Exists(Path.Combine(skip.Folder,"Ngũ linh căn tu tiên S1.mp4")),"MP4 remains unnumbered on skip");
    upgraded.SetStatus(skip.Key,2);upgraded.ReleasedNumbers.Add(15);upgraded.Save(legacy);
    Assert(Settings.Load(legacy).ReleasedNumbers.Count==0,"Ignore legacy pending compaction on migration");
    Assert(FilmNaming.Desired(skip,upgraded).StartsWith("X - "),"Retain skip marker during normalization");
    var multi=Make("26. Nhiều tập","多集","905");File.WriteAllText(Path.Combine(multi.Folder,"02.mp4"),"episode2");
    multi=Library.Read(multi.Folder,CancellationToken.None);FilmNaming.Move(new[]{(multi,"26. Nhiều tập mới")});
    var multiNew=Path.Combine(queueRoot,"26. Nhiều tập mới");Assert(File.Exists(Path.Combine(multiNew,"01.mp4"))&&File.Exists(Path.Combine(multiNew,"02.mp4")),"Keep unique episode names with multiple MP4s");
    var blocked=Make("Phim khóa","锁","906");Directory.CreateDirectory(Path.Combine(blocked.Folder,"Tên mới.mp4"));
    bool mp4Collision=false;try{FilmNaming.Move(new[]{(blocked,"Tên mới")});}catch(IOException){mp4Collision=true;}
    Assert(mp4Collision&&File.Exists(Path.Combine(blocked.Folder,"01.mp4")),"Reject MP4 destination collision before moving");
    // V2.2: external rename is remembered, and no cached/manual old title can overwrite it.
    var renameSettings=new Settings();
    var manual=Make("30. Tên trước S1","手工标题第一季","9901");
    renameSettings.Names[manual.Key]=new NamePreference("Tên trước",null,null,manual.Name,true);
    var externalName="30. Tên mới trong Windows S1";
    Directory.Move(manual.Folder,Path.Combine(queueRoot,externalName));
    var external=Library.Read(Path.Combine(queueRoot,externalName),CancellationToken.None);
    Assert(FilmNaming.ObserveName(external,renameSettings),"Recognize externally renamed folder");
    Assert(FilmNaming.Desired(external,renameSettings)==externalName&&renameSettings.Names[external.Key].ManualTitle=="Tên mới trong Windows","External name overrides prior preference");
    FilmNaming.Move(new[]{(external,externalName)});
    renameSettings.Save(legacy);var reloaded=Settings.Load(legacy);
    Assert(FilmNaming.Desired(external,reloaded)==externalName&&!FilmNaming.ObserveName(external,reloaded),"Manual name survives restart and scan");
    Assert(File.Exists(Path.Combine(external.Folder,"Tên mới trong Windows S1.mp4")),"External rename syncs MP4");
    var compactA=Make("40. Cùng tên S1","测试甲第一季","9902");
    var compactB=Make("41. Cùng tên S1","测试乙第一季","9903");
    var compactC=Make("41. Tên khác S2","测试丙第二季","9904");
    var compactD=Make("42. Cùng tên S1","测试丁第一季","9905");
    Film[] batch=[compactA,compactB,compactC,compactD];
    Assert(FilmNaming.Related(compactB,batch).Any(x=>x.Key==compactC.Key),"Same leading queue number joins display group");
    FilmNaming.Move(new[]{(compactA,FilmNaming.PrefixName(compactA.Name,null,true))},skipUnchangedVideoTitles:true);
    Assert(Directory.Exists(compactB.Folder)&&Directory.Exists(compactC.Folder)&&Directory.Exists(compactD.Folder),"Skipping never shifts any other number");
    Assert(File.Exists(Path.Combine(queueRoot,"X - Cùng tên S1","01.mp4")),"Skip only changes prefix, not MP4");
    var held=FilmNaming.FirstFree(new[]{compactB,compactC,compactD});
    Assert(held==1,"First free computed from actual occupied numbers");
    // V2.3: late seasons must remain unnumbered until explicitly selected; requeue existing seasons into gaps.
    var q1=Make("1. Kiểm thử A S1","测试新甲第一季","2301");
    var q2=Make("2. Kiểm thử B S1","测试新乙第一季","2302");
    var q5=Make("5. Kiểm thử C S1","测试新丙第一季","2303");
    var q7=Make("7. Kiểm thử D S1","测试新丁第一季","2304");
    var q7b=Make("7. Kiểm thử D S2","测试新丁第二季","2305");
    var qNew=Make("Kiểm thử D S3","测试新丁第三季","2306");
    var q8=Make("8. Kiểm thử E S1","测试新戊第一季","2307");
    Film[] qAll=[q1,q2,q5,q7,q7b,qNew,q8];var qs=new Settings();
    Assert(FilmNaming.FirstFree(qAll)==3,"First missing number is 3");
    Assert(FilmNaming.Numbered(FilmNaming.Desired(qNew,qs)).Number==null,"Auto normalize does not assign queue number to new season");
    var existingParts=FilmNaming.QueueMembers(q7,qAll,qs,false);
    Assert(existingParts.Length==2&&!existingParts.Contains(qNew),"Requeue existing seasons does not add new unnumbered season");
    Assert(FilmNaming.QueueNumber(existingParts,qAll,selected:q7)==3,"Requeue existing series into gap");
    var joinParts=FilmNaming.QueueMembers(qNew,qAll,qs,false);
    Assert(joinParts.Length==3&&FilmNaming.QueueNumber(joinParts,qAll,selected:qNew)==7,"Explicitly queue new season using existing number rather than gap");
    Assert(qNew.SeasonLabel=="S3"&&other.SeasonLabel=="","Season badge independent of queue number and episode count");
    var qp=FilmNaming.QueuePlan(q7,qAll,qs,false);
    Assert(qp.Length==2&&qp.All(x=>FilmNaming.Numbered(x.Name).Number==3)&&!qp.Any(x=>x.Film.Key==qNew.Key),"Requeue only selected numbered group, leaves new season and gaps alone");
    FilmNaming.Move(qp,skipUnchangedVideoTitles:true);
    var qMoved=Library.Read(Path.Combine(queueRoot,"3. Kiểm thử D S1"),CancellationToken.None);
    Assert(File.Exists(Path.Combine(qMoved.Folder,"01.mp4"))&&Directory.Exists(qNew.Folder)&&Directory.Exists(q5.Folder)&&Directory.Exists(q8.Folder),"Requeue changes only folder prefix; other movies and MP4 untouched");
    var afterMove=qAll.Select(x=>qp.Any(p=>p.Film.Key==x.Key)?x with{Name=qp.Single(p=>p.Film.Key==x.Key).Name}:x).ToArray();
    Assert(FilmNaming.FirstFree(afterMove)==4,"Next queue uses smallest remaining gap");
    var join=FilmNaming.QueuePlan(qNew,qAll,qs,false);
    Assert(join.Length==1&&join[0].Name=="7. Kiểm thử D S3","New season joins existing number without changing title or other folders");
    var unq=FilmNaming.QueuePlan(q7,qAll,qs,true);
    Assert(unq.Length==2&&unq.All(x=>!FilmNaming.Numbered(x.Name).Number.HasValue),"Unqueue only selected numbered parts");
    var seq=new[]{q1,q2,q5 with{Name="3. Kiểm thử C S1"}};
    Assert(FilmNaming.QueueNumber([q2],seq,selected:q2)==2,"Keep number when no gap exists");
    var skipCurrent=FilmNaming.StatusName(true,null,"Kiểm thử D",1);
    FilmNaming.Move(new[]{(qMoved,skipCurrent)});
    var qSkipped=Library.Read(Path.Combine(queueRoot,skipCurrent),CancellationToken.None);qs.SetStatus(qSkipped.Key,2);
    FilmNaming.RememberName(qSkipped,skipCurrent,qs,new NamePreference("Kiểm thử D",ManualFolder:true));
    Assert(FilmNaming.Desired(qSkipped,qs)==skipCurrent&&File.Exists(Path.Combine(qSkipped.Folder,"Kiểm thử D S1.mp4")),"Skip name and video survive normalization");
    var qBack=FilmNaming.StatusName(false,null,"Kiểm thử D",1);FilmNaming.Move(new[]{(qSkipped,qBack)});
    var qRestored=Library.Read(Path.Combine(queueRoot,qBack),CancellationToken.None);qs.SetStatus(qRestored.Key,0);
    FilmNaming.RememberName(qRestored,qBack,qs,new NamePreference("Kiểm thử D",ManualFolder:true));
    Assert(FilmNaming.Desired(qRestored,qs)==qBack&&File.Exists(Path.Combine(qRestored.Folder,"Kiểm thử D S1.mp4")),"Restore from skipped without assigning a queue number");
    var oldScroll=Path.Combine(temp,"scroll-old.json");File.WriteAllText(oldScroll,JsonSerializer.Serialize(new Settings{LayoutVersion=22,Look=new Appearance{ScrollWidth=12}}));
    Assert(Settings.Load(oldScroll).Look.ScrollWidth==4&&Settings.Load(oldScroll).LayoutVersion==23,"Migrate previous thick scrollbar setting to 4 DIP");
    // V2.3.1: sync actual selected title, keep every part's number, skip marker and S suffix.
    var ns1=Make("07. Tên cũ S1","同步测试第一季","23101");
    var ns2=Make("07. Tên chuẩn S2","同步测试第二季","23102");
    var ns3=Make("Tên cũ khác S3","同步测试第三季","23103");
    var ns4=Make("X - Tên cũ S4","同步测试第四季","23104");
    var notRelated=Make("99. Phim ngoài S1","其他测试第一季","23105");
    Film[] nsAll=[ns1,ns2,ns3,ns4,notRelated];
    var nsPlan=FilmNaming.SyncNamePlan(ns2,nsAll);
    Assert(nsPlan.Length==4&&nsPlan.Single(x=>x.Film.Key==ns1.Key).Name=="07. Tên chuẩn S1"&&nsPlan.Single(x=>x.Film.Key==ns2.Key).Name==ns2.Name&&nsPlan.Single(x=>x.Film.Key==ns3.Key).Name=="Tên chuẩn S3"&&nsPlan.Single(x=>x.Film.Key==ns4.Key).Name=="X - Tên chuẩn S4","Sync name without renumbering, changing skip prefix, or including unrelated film");
    FilmNaming.Move(nsPlan);
    foreach(var item in nsPlan){var path=Path.Combine(queueRoot,item.Name);Assert(Directory.Exists(path)&&File.Exists(Path.Combine(path,FilmNaming.VideoTitle(item.Name)+".mp4")),"Sync folder and MP4: "+item.Name);}
    var syncState=new Settings();var nsRead=Library.Read(Path.Combine(queueRoot,"07. Tên chuẩn S1"),CancellationToken.None);
    FilmNaming.RememberName(nsRead,nsRead.Name,syncState,new NamePreference("Tên chuẩn",ManualFolder:true));
    Assert(FilmNaming.Desired(nsRead,syncState)==nsRead.Name,"Synced name is authoritative across scan");
    var existingLocal=Make("Tên đã sửa S1","迁移测试第一季","23106");
    Assert(FilmNaming.ObserveName(existingLocal,syncState)&&syncState.Names[existingLocal.Key].ManualFolder&&FilmNaming.Desired(existingLocal,syncState)==existingLocal.Name,"Migration protects existing local folder title");
    var prefixOnly=Make("61. Chỉ đổi số S1","数字测试第一季","23107");
    FilmNaming.Move(new[]{(prefixOnly,"62. Chỉ đổi số S1")},skipUnchangedVideoTitles:true);
    Assert(File.Exists(Path.Combine(queueRoot,"62. Chỉ đổi số S1","01.mp4")),"Queue-only transaction leaves video file untouched");
    // V2.3.2: new translation of one title leaves existing description cache intact.
    var originalForCache="测试重译"+Guid.NewGuid().ToString("N");
    FilmOnline.SaveTranslation(originalForCache,"原简介",new Translation("Tên cũ","Mô tả đã dịch"));
    FilmOnline.SaveTitle(originalForCache,"Tên dịch lại");
    Assert(FilmOnline.CachedTitle(originalForCache,"原简介","")=="Tên dịch lại"&&FilmOnline.CachedTranslation(originalForCache,"原简介")?.Intro=="Mô tả đã dịch","Retranslate title preserves description cache");
    Assert(FilmNaming.Retitle(ns2,"Tên mới")=="07. Tên mới S2"&&FilmNaming.Retitle(ns4,"Tên mới")=="X - Tên mới S4","Retranslated title keeps queue number, season and skip prefix");
    var renameTitle=Make("77. Bản dịch cũ S1","新标题第一季","23201");
    var newTitle=FilmNaming.Retitle(renameTitle,"Bản dịch mới");
    FilmNaming.Move(new[]{(renameTitle,newTitle)});
    var renamedTitle=Library.Read(Path.Combine(queueRoot,newTitle),CancellationToken.None);
    FilmNaming.RememberName(renamedTitle,newTitle,qs,new NamePreference("Bản dịch mới",ManualFolder:true));
    Assert(File.Exists(Path.Combine(renamedTitle.Folder,"Bản dịch mới S1.mp4"))&&FilmNaming.Desired(renamedTitle,qs)==newTitle,"Explicit title translation commits folder, MP4 and persistent preference");
    // Windows file sharing: wait for an internal reader to finish before entering writer.
    using(var readStarted=new ManualResetEventSlim())using(var releaseRead=new ManualResetEventSlim()){
        var reader=Task.Run(()=>Library.ReadDisk(()=>{readStarted.Set();if(!releaseRead.Wait(5000))throw new TimeoutException();return true;}));
        Assert(readStarted.Wait(5000),"Reader holds disk gate");
        var writer=Task.Run(()=>Library.WriteDisk(()=>{}));
        bool premature=writer.Wait(120);releaseRead.Set();Task.WaitAll(reader,writer);
        Assert(!premature,"Writer waits until active reader releases disk gate");
    }
    if(OperatingSystem.IsWindows()){
        var r1=Make("Retry khóa video","锁定重试","23108");
        var locked=new FileStream(Path.Combine(r1.Folder,"01.mp4"),FileMode.Open,FileAccess.Read,FileShare.Read);
        var unlock=Task.Run(()=>{Thread.Sleep(350);locked.Dispose();});
        try{FilmNaming.Move(new[]{(r1,"Retry đã mở khóa")});}finally{locked.Dispose();unlock.GetAwaiter().GetResult();}
        Assert(File.Exists(Path.Combine(queueRoot,"Retry đã mở khóa","Retry đã mở khóa.mp4")),"Retry succeeds after external file releases sharing lock");
        var rollbackA=Make("Rollback A","回滚甲","23109");var rollbackB=Make("Rollback B","回滚乙","23110");
        bool rolledBack=false;
        using(var hold=new FileStream(Path.Combine(rollbackB.Folder,"01.mp4"),FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{FilmNaming.Move(new[]{(rollbackA,"Rollback A new"),(rollbackB,"Rollback B new")},retry:false);}catch(RenameTransactionException ex){rolledBack=ex.RollbackSucceeded&&ex.AccessIssue;}
        }
        Assert(rolledBack&&File.Exists(Path.Combine(rollbackA.Folder,"01.mp4"))&&File.Exists(Path.Combine(rollbackB.Folder,"01.mp4")),"Locked video rolls back previous file rename without data loss");
    }
    // V2.3.3: distinct tab namespaces, transfer every season, sequential compaction,
    // and file inventory reuse. Fixtures are separate from the legacy tests above.
    var t1=Make("1. Tab nguồn A S1","新分组甲第一季","23301");
    var t2=Make("2. Tab chuyển B S1","新分组乙第一季","23302");
    var t2b=Make("2. Tab chuyển B S2","新分组乙第二季","23303");
    var t2c=Make("Tab chuyển B S3","新分组乙第三季","23304");
    var t3=Make("3. Tab nguồn C S1","新分组丙第一季","23305");
    var t3b=Make("3. Tab nguồn C S2","新分组丙第二季","23306");
    var t4=Make("4. Tab nguồn D S1","新分组丁第一季","23307");
    var td=Make("Y - 2. Tab đích E S1","新分组戊第一季","23308");
    var tx=Make("X - 2. Tab loại F S1","新分组己第一季","23309");
    var tnew=Make("Tab mới chưa số S1","新分组庚第一季","23310");
    var tstate=new Settings();
    Film[] tall=[t1,t2,t2b,t2c,t3,t3b,t4,td,tx,tnew];
    Assert(FilmNaming.Numbered(td.Name).Number==2&&FilmNaming.VideoTitle(td.Name)=="Tab đích E S1"&&tstate.Status(td)==1&&tstate.Status(tx)==2,"Read Y/X markers and strip from video names");
    Assert(FilmNaming.Related(t2,tall,tstate).Length==3,"Same number in different tabs does not join unrelated series; unnumbered related part included");
    var transfer=FilmNaming.TransferPlan(t2,tall,tstate,1);
    Assert(transfer.Length==3&&transfer.All(x=>x.Name.StartsWith("Y - 3. ")),"Transfer all seasons; destination maximum plus one, not first free");
    Assert(FilmNaming.TransferPlan(td,tall,tstate,1).Length==0,"Already in destination is no-op");
    File.WriteAllText(Path.Combine(t2.Folder,"A.SRT"),"subtitle");
    Directory.CreateDirectory(Path.Combine(t2.Folder,"sub"));File.WriteAllText(Path.Combine(t2.Folder,"sub","B.srt"),"other subtitle");
    var beforeMedia=Library.Read(t2.Folder,CancellationToken.None);
    Assert(beforeMedia.Media.Length==3&&beforeMedia.Media.Count(m=>Path.GetExtension(m.FullPath).Equals(".srt",StringComparison.OrdinalIgnoreCase))==2&&beforeMedia.VideoCount==1,"Single scan records recursive MP4 and SRT without counting subtitles as videos");
    FilmNaming.Move(transfer,skipUnchangedVideoTitles:true);
    var movedNames=transfer.ToDictionary(x=>x.Film.Key,x=>x.Name);
    var afterTransfer=tall.Select(f=>movedNames.TryGetValue(f.Key,out var dest)?Library.Read(Path.Combine(queueRoot,dest),CancellationToken.None):f).ToArray();
    var moved=afterTransfer.Single(f=>f.Id==t2.Id);
    Assert(tstate.Status(moved)==1&&moved.Media.Length==3&&moved.Media.All(m=>File.Exists(m.FullPath))&&File.Exists(Path.Combine(moved.Folder,"01.mp4")),"Prefix-only transfer preserves MP4 and SRT contents and paths");
    Assert(Library.MediaFor(afterTransfer,tstate,".mp4","").Length==5&&Library.MediaFor(afterTransfer,tstate,".srt","").Length==0,"File tabs exclude every done/skipped part");
    Assert(Library.MediaFor([beforeMedia],tstate,".srt","").Length==2&&Library.MediaFor([beforeMedia],tstate,".srt","A.SRT").Length==1,"Subtitle inventory selection and search");
    var compact=FilmNaming.CompactPlans(afterTransfer,tstate,0);
    Assert(compact.Length==2&&compact[0].Length==2&&compact[0].All(x=>x.Name.StartsWith("2. "))&&compact[1].Single().Name.StartsWith("3. "),"Compact source only in ascending group steps, leave unnumbered parts untouched");
    foreach(var step in compact)FilmNaming.Move(step,skipUnchangedVideoTitles:true);
    Assert(Directory.Exists(td.Folder)&&Directory.Exists(tx.Folder)&&Directory.Exists(tnew.Folder)&&File.Exists(Path.Combine(queueRoot,"2. Tab nguồn C S1","01.mp4")),"Sequential source compaction does not touch other tabs or MP4 names");
    var skippedQueue=FilmNaming.QueuePlan(tx,[tx,td,t1],tstate,false);
    Assert(skippedQueue.Length==1&&skippedQueue[0].Name=="X - 1. Tab loại F S1","Queue numbering in skipped tab is independent");
    Assert(FilmNaming.Retitle(td,"Tên mới") == "Y - 2. Tên mới S1","Retitle preserves done prefix");
    var legacyDone=Make("87. Phim hoàn thành cũ S1","旧完成第一季","23311");tstate.SetStatus(legacyDone.Key,1);
    Assert(FilmNaming.Desired(legacyDone,tstate)=="Y - 87. Phim hoàn thành cũ S1","Legacy saved Done gets marker without renumbering");
    tstate.Names[td.Key]=new NamePreference(LastFolderName:td.Name);tstate.SetStatus(td.Key,1);
    Assert(tstate.Status(td with{Name="4. Tab đích E S1"})==0,"Removing a previously committed status marker restores pending");
    Console.WriteLine($"All {checks} checks passed.");
} finally { Directory.Delete(temp,true); }
