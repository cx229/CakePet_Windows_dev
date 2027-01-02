using CakePet.Core;
using System.Text.Json.Nodes;

internal static class WorkspaceTests
{
    private static void Check(bool condition,string message)
    {
        if(!condition)throw new Exception(message);
    }

    private static void TestComics(string temp,string rigRoot)
    {
        var folder=Path.Combine(temp,"comic-upgrade");
        CatTemplates.CopyPreset(rigRoot,folder,"白酥");
        var old=new PackageEditor(folder);
        old.Document.Remove("comicEdition");
        var pool=old.Functions["f040"]!["actions"]![0]!["modes"]!.AsArray();
        while(pool.Count>9)pool.RemoveAt(9);
        old.Modes.Remove("很生气");
        old.Mode("无语")["comic"]=new JsonObject{["text"]="自定义",["bubble"]="text"};
        old.Save();
        PresetUpgrade.Run(folder,rigRoot);
        var edit=new PackageEditor(folder);
        Check(edit.Mode("无语")["comic"]?["text"]?.ToString()=="自定义","custom comic lost");
        Check(edit.Mode("很生气")["comic"]?["bubble"]?.ToString()=="scribble","missing upgraded pose");
        edit.Mode("走路")["comic"]=new JsonObject{["bubble"]="dots",["dots"]=4,["waves"]=true};
        edit.Mode("尖叫").Remove("comic");
        edit.Mode("香箱睡")["loopMode"]="infinite";
        edit.Save();PresetUpgrade.Run(folder,rigRoot);
        var pack=RolePackage.Load(folder);
        CatPose At(string id,int age)
        {
            var cursor=new AnimationCursor(pack,id,new Random(1));cursor.Advance(age);
            return new CatTransition().Sample(pack,cursor,age)!;
        }
        Check(At("走路",75).Comic is {Dots:4,Waves:true}&&At("行走",75).Comic==null,"shared keys leaked");
        Check(At("尖叫",1070).Comic==null&&At("无语",1200).Comic?.Text=="自定义","settings reverted");
        Check(At("很生气",1100).SideCurl>.99f&&At("静坐",1100).SideCurl==0,"lost side curl");
        Check(At("香箱睡",24080).Asleep,"infinite nap restarted");
        Check(!At("纸箱睡",950).Asleep&&At("纸箱睡",3500) is {CurledUp:true,Asleep:true},"box nap timeline");
        Check(At("打哈欠",1300).Yawn>.75f&&At("打哈欠",2820).Yawn==0,"yawn did not close");
        Check(At("睡觉",4600).Yawn>.7f&&At("睡觉",9700).Asleep&&At("睡觉",24100).RestStyle=="stretch"&&
              At("睡觉",25999).RestAmount==0,"sleep sequence went out of phase");
        Check(At("盘成一团",3300).Breath!=At("盘成一团",4400).Breath&&At("瘫了",1500).Blink<.8f,"sleep distinct from flop");
        Check(At("气急败坏",883).Stomp>.9f&&At("气急败坏",1080).Stomp<-.9f,"alternate paws");
        Check(!pack.FixedPreview("拍尾")&&pack.HasTimedLayers("拍尾"),"single frame lost clock");
    }

    public static void Run(string temp,string bundled)
    {
        var catalog=new RoleCatalog();
        PackEntry Pack(string label)=>new(Guid.NewGuid(),label,Guid.NewGuid().ToString("N"));
        var shared=Pack("共享");
        catalog.Packs.Add(shared);
        var first=catalog.AddRole(shared.Id,"我的角色","团");
        var other=catalog.AddRole(shared.Id,"其他角色","酥");
        var third=catalog.AddRole(shared.Id,"第三个");
        var copy=Pack("副本");
        catalog.RegisterForRole(copy,first.Id);
        Check(catalog.Roles[0]==(first with{PackId=copy.Id}),"fork changed role settings or identity");
        Check(catalog.Roles[1]==other&&catalog.Roles[2]==third,"fork affected other roles");
        var path=Path.Combine(temp,"roles.json");
        catalog.Save(path);
        var reload=RoleCatalog.Load(path);
        Check(reload.Roles.Count(r=>r.PackId==copy.Id)==1&&reload.Roles[0].ShortName=="团","fork did not persist");
        try{catalog.RegisterForRole(Pack("missing"),Guid.NewGuid());throw new Exception("missing role accepted");}
        catch(InvalidDataException){}
        Check(catalog.Packs.Count==2,"failed fork left a pack");

        // Never publish to the checked-in sample package.
        using var fixture=new PackageDraft(bundled);
        var src=fixture.Root;
        var old=File.ReadAllText(Path.Combine(src,"modes.jsonc"));
        string abandoned;
        using(var edit=new PackageDraft(src))
        {
            var editor=new PackageEditor(edit.Root);
            abandoned=edit.Root;editor.Document["name"]="草稿";editor.Save();
            File.WriteAllText(Path.Combine(edit.Root,"test.txt"),"draft");
            Check(!File.Exists(Path.Combine(src,"test.txt"))&&File.ReadAllText(Path.Combine(src,"modes.jsonc"))==old,"draft leaked");
        }
        Check(!Directory.Exists(abandoned),"draft retained after closing");
        using(var edit=new PackageDraft(src))
        {
            var editor=new PackageEditor(edit.Root);
            editor.NewFolder("","空目录");editor.Document["name"]="已更新";editor.Save();
            edit.Overwrite();
            Check(Directory.Exists(Path.Combine(src,"空目录"))&&RolePackage.Load(src).Name=="已更新","overwrite incomplete");
            editor.Document["name"]="再次更新";editor.Save();edit.Overwrite();
            File.AppendAllText(Path.Combine(src,"modes.jsonc"),"\n ");
            try{edit.Overwrite();throw new Exception("stale draft overwrote external edits");}
            catch(IOException){}
            Check(RolePackage.Load(src).Name=="再次更新","conflict damaged pack");
        }

        var rigRoot=Path.GetFullPath(Path.Combine(bundled,"..","baishu-rig"));
        if(!Directory.Exists(rigRoot))return;
        MealTests.Run(rigRoot,bundled);
        MouseTests.Run(rigRoot);
        using(var preMouse=new PackageDraft(rigRoot))
        {
            var previous=new PackageEditor(preMouse.Root);
            var doc=previous.Document;
            doc.Remove("mousePresetVersion");
            var priority=doc["rules"]!["r004"]!["selection"]![0]!["functions"]!.AsArray();
            priority.RemoveAt(3);priority.RemoveAt(3);
            var order=doc["functionOrder"]!.AsArray();
            foreach(var key in previous.Functions.Select(p=>p.Key).Where(k=>k.StartsWith("f_mouse_")).ToArray())
            {
                previous.Functions.Remove(key);
                order.Remove(order.Single(x=>x?.ToString()==key));
            }
            foreach(string name in previous.Grouped(false).Single(x=>x.Name=="鼠标交互").Ids.ToArray())previous.Modes.Remove(name);
            previous.Save();PresetUpgrade.Run(preMouse.Root,rigRoot);
            var mouseUpgrade=new PackageEditor(preMouse.Root);
            Check(mouseUpgrade.Function("f_mouse_leftDown")["actions"]![0]!["modes"]![0]!.ToString()=="轻轻低头"&&
                mouseUpgrade.Modes.ContainsKey("纸箱睡")&&mouseUpgrade.Modes.ContainsKey("短暂趴下"),"stock mouse upgrade");
            mouseUpgrade.Function("f_mouse_leftDown")["actions"]=new JsonArray();
            mouseUpgrade.Save();PresetUpgrade.Run(preMouse.Root,rigRoot);
            Check(new PackageEditor(preMouse.Root).Function("f_mouse_leftDown")["actions"]!.AsArray().Count==0,"mouse action restored after removal");
        }
        TestComics(temp,rigRoot);
        using(var preSleep=new PackageDraft(rigRoot))
        {
            var v1=new PackageEditor(preSleep.Root);
            var pool=v1.Functions["f040"]!["actions"]![0]!["modes"]!.AsArray();
            while(pool.Count>21)pool.RemoveAt(21);
            v1.Document.Remove("restEdition");
            v1.Document.Remove("boxNapEdition");
            foreach(string n in v1.Grouped(false).Single(g=>g.Name=="睡眠与休息").Ids)v1.Modes.Remove(n);
            v1.Mode("无语").Remove("comic");v1.Save();
            PresetUpgrade.Run(preSleep.Root,rigRoot);
            var v2=new PackageEditor(preSleep.Root);
            Check(v2.Mode("无语")["comic"]==null&&v2.Preview().Candidates("menu/pool").Contains("睡觉"),"v1 menu or edits lost");
            Check(v2.Modes.ContainsKey("纸箱睡")&&!v2.Preview().Candidates("menu/pool").Contains("纸箱睡"),"missing box or unwanted binding");
        }
        foreach(string name in CatTemplates.Names)
        {
            var slim=Path.Combine(temp,"preset-"+name);
            CatTemplates.CopyPreset(rigRoot,slim,name,"自定义"+name);
            var minimal=RolePackage.Load(slim);
            Check(minimal.Name=="自定义"+name&&minimal.HasSkeletalAppearance,name+" sparse preset unreadable");
            Check(minimal.FixedPreview("外出")&&!minimal.FixedPreview("走路"),"incorrect single frame detection");
            Check(!Directory.EnumerateFiles(slim,"*.png",SearchOption.AllDirectories).Any()&&
                RolePackage.IsSkeletal(minimal.Modes["外出"]),name+" copied unrelated artwork");
            Check(minimal.Modes["生气"].Frames.All(frame=>minimal.CatAt(frame)?.Eyes is {Left:"angry",Right:"angry"})&&
                minimal.Modes.ContainsKey("炸毛")&&!minimal.Modes.ContainsKey("炸毛-立毛"),name+" angry preset");
            using var editCopy=new PackageDraft(slim,lazy:true);
            var presetEditor=new PackageEditor(editCopy.Root);
            CatTemplates.SelectStill(presetEditor.Document,"元咪",editCopy.Root);
            Check(editCopy.InMemory&&!Directory.Exists(Path.Combine(slim,"外出")),"unnecessary resource copy");
            presetEditor.Document["name"]="测试";
            editCopy.PublishManifest(presetEditor.Document.ToJsonString());
            Check(RolePackage.Load(slim).Name=="测试","manifest publish");
            editCopy.Materialize();
            Check(editCopy.Root!=slim&&RolePackage.Load(editCopy.Root).Name=="测试","lazy materialization");
        }
        // Upgrade the manifest without deleting or rewriting original artwork.
        var priorRoot=Path.Combine(temp,"earlier-builtin");
        CatTemplates.CopyPreset(rigRoot,priorRoot,"白酥");
        var prior=new PackageEditor(priorRoot);
        prior.RenameMode("炸毛","炸毛-立毛");prior.RenameMode("生气","炸毛");
        prior.Mode("炸毛").Remove("eyes");prior.Mode("炸毛").Remove("defaultEyes");
        prior.Modes["外出"]=JsonNode.Parse("""{"type":"frames","loopMode":"infinite","frames":[{"delay":120,"res":"外出/白酥.png"}]}""");
        CatTemplates.SelectStill(prior.Document,"白酥",priorRoot);
        Directory.CreateDirectory(Path.Combine(priorRoot,"支鱼"));
        using(var stockFish=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.Food.Sesame")!)
        using(var targetFile=File.Create(prior.ResourcePath("支鱼/芝麻酥.png")))stockFish.CopyTo(targetFile);
        File.WriteAllText(prior.ResourcePath("支鱼/雪花酥.png"),"custom");
        prior.Save();
        var stillBytes=File.ReadAllBytes(prior.ResourcePath("外出/白酥.png"));
        var fishBytes=File.ReadAllBytes(prior.ResourcePath("支鱼/芝麻酥.png"));
        PresetUpgrade.Run(priorRoot);PresetUpgrade.Run(priorRoot);
        var upgraded=new PackageEditor(priorRoot);
        Check(upgraded.Mode("外出")["frames"]==null&&upgraded.Mode("生气")["eyes"]?["right"]?.ToString()=="angry"&&
            stillBytes.SequenceEqual(File.ReadAllBytes(prior.ResourcePath("外出/白酥.png")))&&
            fishBytes.SequenceEqual(File.ReadAllBytes(prior.ResourcePath("支鱼/芝麻酥.png")))&&
            File.ReadAllText(prior.ResourcePath("支鱼/雪花酥.png"))=="custom","preset upgrade failed or modified original artwork");
        using(var conflict=new PackageDraft(priorRoot,lazy:true))
        {
            File.AppendAllText(prior.ResourcePath("支鱼/雪花酥.png")," edit");
            try{conflict.PublishManifest(upgraded.Document.ToJsonString());throw new Exception("stale manifest published");}
            catch(IOException){}
        }
        using(var images=new PackageDraft(rigRoot))
        {
            var editor=new PackageEditor(images.Root);
            foreach(string name in CatTemplates.Names)
            {
                CatTemplates.Apply(editor.Document["appearance"]!.AsObject(),name);
                CatTemplates.SelectStill(editor.Document,name,images.Root);
                var pack=editor.Preview();
                var preview=new PreviewPlayer(pack,"summoned");
                var frame=preview.Cursor!.Current;
                var pose=pack.CatAt(frame);
                Check(pose is {HasBody:true}&&pose.Has("outing")&&pose.Joint(29).X>0,name+" missing portrait");
                var transition=new CatTransition();
                preview.Advance(3000);
                Check(ReferenceEquals(pose,transition.Sample(pack,preview.Cursor!,3000)),name+" portrait not cacheable");
            }
            File.WriteAllText(Path.Combine(images.Root,"portrait.png"),"user");
            editor.Modes["外出"]=JsonNode.Parse("""{"frames":[{"res":"portrait.png","delay":120}]}""");
            var frames=editor.Frames("外出");
            frames.Add(frames[0]!.DeepClone());
            Check(editor.Preview().Modes["外出"].Frames.Count==2,"custom sequence replaced");
            frames.RemoveAt(1);
            File.WriteAllText(Path.Combine(images.Root,frames[0]!["res"]!.ToString()),"custom");
            Check(!RolePackage.IsSkeletal(editor.Preview().Modes["外出"]),"user artwork replaced");
        }
        using var rig=new PackageDraft(rigRoot);
        var source=new PackageEditor(rig.Root);
        var originalBindings=source.Functions.ToJsonString();
        var target=new PackageEditor(src);
        var oldStandby=target.Mode("静坐").ToJsonString();
        var oldBindings=target.Functions.ToJsonString();
        Check(!target.Preview().HasSkeletalAppearance,"sample clips treated as a configured appearance");
        foreach(string style in new[]{"preview","static_pool","standby","summoned"})
        {
            var player=new PreviewPlayer(target.Preview(),style,true,new Random(42));
            for(int i=0;i<30;i++)
            {
                Check(player.Cursor!=null&&!RolePackage.IsSkeletal(player.Cursor.Mode),"classic preview chose a rig: "+style);
                if(i==3)player.Tap();
                player.Advance(530);
            }
        }
        target.AddCatAppearance(source,"糯米团");
        var result=target.Save();
        Check(result.HasSkeletalAppearance&&target.Mode("静坐").ToJsonString()==oldStandby&&target.Functions.ToJsonString()==oldBindings,"adding appearance replaced animations or bindings");
        Check(result.IsPlayable("静坐-2")&&RolePackage.IsSkeletal(result.Modes["静坐-2"]),"imported pose not usable");
        var outing=source.Mode("外出").DeepClone();
        File.WriteAllText(Path.Combine(rig.Root,"portrait.png"),"user");
        source.Modes["外出"]=JsonNode.Parse("""{"frames":[{"res":"portrait.png","delay":120}]}""");
        source.Document["appearance"]!["skeletonEnabled"]=false;
        var off=source.Save();
        Check(off.HasSkeletalAppearance&&!off.SkeletonEnabled&&off.PlayableModes.SequenceEqual(new[]{"外出"}),"disabled skeleton still playing");
        Check(off.Warnings.Count==0&&source.Functions.ToJsonString()==originalBindings&&off.Authored!=null,"disabled skeleton affected bindings");
        Check(new RoleRuntime(off).Animation.Mode.Id=="外出"&&new PreviewPlayer(off,"preview").Cursor?.Mode.Id=="外出","missing static fallback");
        source.Document["appearance"]!["skeletonEnabled"]=true;
        source.Modes["外出"]=outing;
        var on=source.Save();
        Check(on.IsPlayable("静坐")&&source.Functions.ToJsonString()==originalBindings,"re-enable lost bindings");
        var keys=source.Mode("扒鱼")["keyframes"]!.AsArray();
        source.Mode("扒鱼")["eyes"]=new JsonObject{["left"]="half"};
        keys[5]!["eyes"]=new JsonObject{["left"]="angry",["right"]="round"};
        keys[6]!["eyes"]=new JsonObject{["left"]="spiral",["transition"]="cut"};
        keys[7]!["eyeCues"]=new JsonArray(new JsonObject{["at"]=50,["eyes"]=new JsonObject{["left"]="tears"}});
        source.Mode("宕机")["eyes"]=new JsonObject{["left"]="dot"};
        source.Save();
        var edited=RolePackage.Load(rig.Root);
        CatPose Key(string id,int n)=>edited.CatAt(edited.Modes[id].Frames[n])!;
        var poses=edited.Modes["扒鱼"].Frames.Skip(5).Take(3);
        Check(poses.Select(x=>x.Pose).Distinct().Count()==1&&poses.Distinct().Count()==3,"reused key identity");
        Check(Key("扒鱼",5).Eyes is {Left:"angry",Right:"round"}&&Key("扒鱼",6).Eyes?.Left=="spiral"&&Key("扒鱼",7).Eyes?.Left=="half","per-key eyes");
        var player2=new CatTransition();
        Check(player2.Sample(Key("扒鱼",7),"扒鱼",70,34,34)!.Eyes?.Left=="half","cue started early");
        Check(player2.Sample(Key("扒鱼",7),"扒鱼",70,35,35)!.Eyes?.Left=="tears","cue was skipped");
        Check(Key("宕机",0).Eyes?.Left=="dot"&&Key("吸引落空",0).Eyes?.Left=="round"&&Key("摸头低落",0).Eyes==null,"shared pose leaked");
        Check(source.Functions.ToJsonString()==originalBindings,"expressions changed functions");
        // Sample live motion after the initial transient. Opposite keys must
        // still turn the face after smoothing, with no drift in the seated body.
        var joyTrack=new CatTransition();
        var turns=new List<CatPose>();
        for(int ms=0;ms<1200;ms+=20)
        {
            var joyKey=Key("高兴",ms/100%3);
            var poseAtTime=joyTrack.Sample(joyKey,"高兴",100,ms%100,ms)!;
            if(ms>=600)turns.Add(poseAtTime);
        }
        Check(turns.Min(p=>p.Joint(5).Z)<-7&&turns.Max(p=>p.Joint(5).Z)>7,"joy roll lost to smoothing");
        Check(turns.Min(p=>p.Joint(8).X)<-98&&turns.Max(p=>p.Joint(8).X)>-56,"missing face turn");
        Check(turns.Max(p=>p.Joint(5).Y)-turns.Min(p=>p.Joint(5).Y)>5,"missing upward arc");
        foreach(int joint in new[]{0,1,2,3,13,16,23,29})
            Check(turns.All(p=>p.Joint(joint)==turns[0].Joint(joint)),"joy moved seated support");
        foreach(string id in new[]{"摇头","高兴-探头","摸头低落","吸引落空","宕机","投食"})
            Check(edited.Modes[id].Frames.All(f=>edited.CatAt(f)?.TurningJoy==false),id+" inherited joy turn");
        Check(Key("摇头",0).Has("shake")&&Key("摇头",1).Joint(5).Z==0,"original shake lost");

        foreach(string suffix in new[]{"","-探头"})
        {
            var lowTrack=new CatTransition();
            var missedTrack=new CatTransition();
            var dips=new List<CatPose>();
            var search=new List<CatPose>();
            for(int ms=0;ms<=1800;ms+=20)
            {
                int k=ms/65%6;
                string lowId="摸头低落"+suffix,missId="吸引落空"+suffix;
                var lowKey=Key(lowId,k);
                var bow=lowTrack.Sample(lowKey,lowId,65,ms%65,ms)!;
                var lift=missedTrack.Sample(Key(missId,k),missId,65,ms%65,ms)!;
                dips.Add(bow);search.Add(lift);
                Check(lowKey.HeadPitch==0&&lowKey.Yaw==0,"mutated wait key");
                foreach(int j in new[]{0,1,2,3,13,16})
                    Check(bow.Joint(j)==lift.Joint(j),"reaction displaced support");
            }
            Check(dips[20].HeadPitch<-.9f&&dips[20].Joint(8).Y>70&&dips[20].Joint(10).Y>120,"missing bow");
            Check(dips.Skip(20).All(p=>p.HeadPitch<-.45f)&&dips[60].HeadPitch>-.55f,"bow restarted with wait loop");
            Check(search[8].HeadPitch>.85f&&search[8].Joint(8).Y<0&&search[8].Joint(10).Y<65,"missing upward gaze");
            Check(search[20].Yaw>.6f&&search[42].Yaw<-.55f,"missed search pauses");
            Check(search[20].Eyes?.Left=="round"&&dips[20].Eyes==null,"reaction changed expression");
            string restId=suffix==""?"静坐":"探头";
            Check(lowTrack.Sample(Key(restId,0),restId,500,0,1820)!.HeadPitch==dips[^1].HeadPitch,"bow snapped on exit");
            Check(lowTrack.Sample(Key(restId,0),restId,500,200,2020)!.HeadPitch==0,"bow persisted at rest");
            string waitId="宕机"+suffix;
            Check(missedTrack.Sample(Key(waitId,0),waitId,65,0,1820)!.HeadPitch==0,"gesture leaked to wait");
        }
        var ledgeTrack=new CatTransition();
        var ledgeTurns=new List<CatPose>();
        for(int ms=0;ms<700;ms+=20)
            ledgeTurns.Add(ledgeTrack.Sample(Key("高兴-探头",ms/100%3),"高兴-探头",100,ms%100,ms)!);
        Check(ledgeTurns.Min(p=>p.Yaw)<-.75f&&ledgeTurns.Max(p=>p.Yaw)>.75f,"ledge joy face turn");
        Check(ledgeTurns[10].HeadPitch>ledgeTurns[15].HeadPitch,"ledge joy arc");
        Check(ledgeTrack.Sample(Key("摇头",0),"摇头",65,0,710)!.HeadPitch==0,"shake inherited pitch");

        using(var layered=new PackageDraft(rigRoot))
        {
            var edit=new PackageEditor(layered.Root);
            var mode=edit.Mode("扒鱼");
            var repeat=mode["keyframes"]!.AsArray();
            edit.Document["wardrobe"]=new JsonArray(new JsonObject{["uid"]="hat",["name"]="帽子",["mount"]="头顶",["width"]=120});
            mode["look"]=new JsonObject{["headSize"]=1.04,["bell"]=false,["wear"]=new JsonObject{["hat"]=new JsonObject{["hidden"]=false}}};
            repeat[5]!["look"]=new JsonObject{["headSize"]=.97,["wear"]=new JsonObject{["hat"]=new JsonObject{["angle"]=23}}};
            mode["eyes"]=new JsonObject{["left"]="half",["pupil"]=80};
            var eyes=new JsonObject();
            AppearanceLayers.SetEye(eyes,true,false,"type","tears");
            AppearanceLayers.SetEye(eyes,false,true,"pupil",110);
            AppearanceLayers.SetEye(eyes,true,true,"shine",40);
            repeat[5]!["eyes"]=eyes;
            edit.Document["appearance"]!["furColor"]="FFABCD";
            edit.Save();
            var loaded=RolePackage.Load(layered.Root);
            var a=loaded.CatAt(loaded.Modes["扒鱼"].Frames[5])!;
            var b=loaded.CatAt(loaded.Modes["扒鱼"].Frames[6])!;
            Check(a.FrameLook.GetProperty("headSize").GetDouble()==.97&&b.FrameLook.GetProperty("headSize").GetDouble()==1.04,"repeated pose appearance");
            Check(!a.FrameLook.GetProperty("bell").GetBoolean()&&a.FrameLook.GetProperty("furColor").GetString()=="FFABCD","sparse look merge");
            Check(a.FrameLook.GetProperty("attachments")[0].GetProperty("angle").GetInt32()==23&&!b.FrameLook.GetProperty("attachments")[0].TryGetProperty("angle",out _),"wearable leaked");
            Check(a.Eyes is {Left:"tears",Right:"half",Pupil:.8f,Shine:.4f}&&a.Eyes.ForJoint(9).Pupil==1.1f,"left/right inheritance");
            Check(b.Eyes?.Left=="half"&&b.Eyes.Right=="half","old eye shorthand");
            AppearanceLayers.ClearEye(eyes,true,false);
            Check(eyes["left"]==null&&eyes["rightValues"]?["pupil"]?.ToString()=="110","single eye reset");
            var sampled=new CatTransition().Sample(a,"扒鱼",100,10,10);
            Check(sampled!.FrameLook.Equals(a.FrameLook),"pose sampling lost outfit");
        }
        var dir=Path.Combine(temp,"looks");
        var clock=new PreviewTimeline([100,300,120]);
        Check(clock.At(1,50)==250&&clock.Total==520,"cue time");
        clock.Seek(100);
        Check(clock.Index==1&&clock.Age==0,"frame boundary");
        clock.Seek(399);
        Check(clock.Index==1&&clock.Age==299,"uneven seek");
        Check(!clock.Advance(130,false)&&clock.Position==519,"one shot");
        Check(clock.Advance(3,true)&&clock.Position==2&&clock.Index==0,"repeat");
        var store=new AppearanceLibrary(dir,rig.Root);
        foreach(string look in CatTemplates.Names)
        {
            var normal=AppearanceLibrary.Builtin(look);
            Check(!store.Modified(normal),"new "+look);
            normal["skeletonEnabled"]=false;normal.Remove("preset");
            normal["headSize"]=1.05;Check(store.Modified(normal),"edited "+look);
            normal["headSize"]=1d;normal["attachments"]=new JsonArray();
            normal["visor"]??=false;
            Check(!store.Modified(normal),"restored "+look);
            store.Remember(normal);Check(store.Drafts[look]==null,"unchanged draft "+look);
        }
        var pink=AppearanceLibrary.Builtin("白酥");pink["furColor"]="FFB6C1";pink["headSize"]=1.08;
        store.Remember(pink);store.SaveAs("粉团",pink);
        Check(!store.Modified(store.Personal["粉团"]!.AsObject()),"personal template baseline");
        var another=new AppearanceLibrary(dir,src);
        Check(another.Drafts.Count==0&&another.Personal.ContainsKey("粉团"),"draft escaped its pack");
        store=new AppearanceLibrary(dir,rig.Root);
        store.Apply(source,AppearanceLibrary.Builtin("狼咪"),"狼咪");
        Check(source.Document["appearance"]!["visor"]!.GetValue<bool>(),"missing visor");
        store.Apply(source,store.Drafts["白酥"]!.AsObject(),"白酥");
        var back=source.Document["appearance"]!.AsObject();
        Check(back["furColor"]?.ToString()=="FFB6C1"&&back["headSize"]!.GetValue<double>()==1.08&&back["visor"]==null,"switch lost changes");
        var borrowed=AppearanceLibrary.Borrow(back,AppearanceLibrary.Builtin("咖啡喵"),[7]);
        Check(borrowed["shades"]!.GetValue<bool>()&&borrowed["furColor"]?.ToString()=="FFB6C1"&&back["shades"]==null,"borrow replaced base");
        borrowed["furColor"]="123456";
        Check(store.Drafts["白酥"]!["furColor"]!.ToString()=="FFB6C1"&&store.Personal["粉团"]!["furColor"]!.ToString()=="FFB6C1","shared storage");
        var staged=new AppearanceLibrary(dir,rig.Root);
        var fresh=pink.DeepClone().AsObject();
        fresh["headSize"]=.97;
        var pendingLooks=new JsonObject{["白酥"]=fresh};
        staged.MergeSession(pendingLooks,new JsonObject());
        using(var unsaved=new PackageDraft(rig.Root))
        {
            var scratch=new PackageEditor(unsaved.Root);
            staged.Apply(scratch,AppearanceLibrary.Builtin("元咪"),"元咪",false);
            scratch.Save();
            var preferences=new AppearanceLibrary(dir,rig.Root);
            preferences.Favorites["元咪"]=true;
            preferences.SaveAs("新模板",fresh);
        }
        var original=new AppearanceLibrary(dir,rig.Root);
        Check(original.Drafts["白酥"]!["headSize"]!.GetValue<double>()==1.08&&original.Recent["元咪"]==null,
            "discard persisted draft or recent");
        Check(original.Personal.ContainsKey("新模板")&&original.Favorites.ContainsKey("元咪"),"explicit preferences lost");
        var destination=new AppearanceLibrary(dir,src);
        destination.MergeSession(pendingLooks,staged.Recent,original);
        destination.Save();
        Check(new AppearanceLibrary(dir,src).Drafts["白酥"]!["headSize"]!.GetValue<double>()==.97,"fork missing new draft");
        original=new AppearanceLibrary(dir,rig.Root);
        Check(original.Drafts["白酥"]!["headSize"]!.GetValue<double>()==1.08,"fork altered source drafts");
        original.MergeSession(new JsonObject{["白酥"]=null},new JsonObject());
        original.Save();
        Check(!new AppearanceLibrary(dir,rig.Root).Drafts.ContainsKey("白酥")&&
            new AppearanceLibrary(dir,src).Drafts.ContainsKey("白酥"),"draft deletion crossed package boundary");
        Console.WriteLine("Role workspace, preview, expression and wardrobe tests passed.");
    }
}
