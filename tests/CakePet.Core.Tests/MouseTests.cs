using System.Text.Json.Nodes;
using CakePet.Core;

internal static class MouseTests
{
    private static void Check(bool condition,string label)
    {
        if(!condition)throw new Exception(label);
    }
    public static void Run(string root)
    {
        var draft=new PackageEditor(Path.GetFullPath(root));
        draft.Document["appearance"]=AppearanceLibrary.Builtin("芝麻酥");
        draft.Document["name"]="芝麻酥";
        CatProfiles.Apply(draft.Document,"芝麻酥");
        var pack=draft.Preview();
        Check(!pack.Modes.ContainsKey("摊平睡")&&draft.Document["hiddenModes"]?["摊平睡"]!=null,"hidden rest preserved");
        var trial=Directory.CreateTempSubdirectory("cakepet-upgrade-");
        try
        {
            CatTemplates.CopyPreset(root,trial.FullName,"芝麻酥");
            var previousPack=new PackageEditor(trial.FullName);
            previousPack.Document.Remove("mousePresetVersion");
            previousPack.Function("f_mouse_leftDown")["actions"]=new JsonArray();
            previousPack.Modes.Remove("轻轻低头");
            previousPack.Function("f_mouse_rightDown")["actions"]![0]!["modes"]=new JsonArray("静坐");
            previousPack.Save();
            PresetUpgrade.UpgradeMouseTrial(trial.FullName,root);
            var updated=new PackageEditor(trial.FullName);
            Check(updated.Function("f_mouse_leftDown")["actions"]![0]!["modes"]![0]!.ToString()=="轻轻低头"&&
                updated.Function("f_mouse_rightDown")["actions"]![0]!["modes"]![0]!.ToString()=="静坐","only upgrade empty bindings");
            updated.Function("f_mouse_leftDown")["actions"]=new JsonArray();
            updated.Save();PresetUpgrade.UpgradeMouseTrial(trial.FullName,root);
            Check(new PackageEditor(trial.FullName).Function("f_mouse_leftDown")["actions"]!.AsArray().Count==0,"don't restore removed actions");
        }
        finally{trial.Delete(true);}
        var area=new Bounds(0,0,1280,720);
        var world=new FoodWorld(new Random(2));
        PetEngine Create()
        {
            var role=new RoleRuntime(pack,new Random(3));
            var pet=new PetEngine(role,area,128,new Point(70,400),new Random(5));
            pet.SetDesktopSpace(new DesktopSpace([area]),false);
            pet.SetClimbing(true);
            world.Add(pet);
            role.Initialize();
            pet.ReturnHome();
            return pet;
        }
        var intent=new FollowIntent();
        var followOptions=new RoleSettings{MouseFollow=true};
        FollowDecision Decision(long now,double x,bool parked=false,bool hit=false)=>
            intent.Decide(followOptions,now,new Point(x,0),default,100,false,parked,hit,false);
        Check(Decision(0,200)==FollowDecision.Wait&&Decision(350,300)==FollowDecision.Wait&&Decision(500,400)==FollowDecision.Track,"moving cursor does not restart the delay");
        Check(Decision(520,90,true)==FollowDecision.Wait&&Decision(800,105,true)==FollowDecision.Wait,"parked jitter");
        Check(Decision(1000,5,true,true)==FollowDecision.Wait&&Decision(3499,12,true,true)==FollowDecision.Wait&&
            Decision(3500,15,true,true)==FollowDecision.Track,"slow hover and gentle clearance");
        intent.Released(4000,true);
        Check(Decision(8999,400)==FollowDecision.Free&&Decision(9000,410)==FollowDecision.Free&&Decision(15000,420)==FollowDecision.Free,"respect manual placement");
        Check(Decision(15100,610)==FollowDecision.Wait&&Decision(15600,720)==FollowDecision.Track,"resume on intentional travel");
        intent.Reset();followOptions=followOptions with{FollowMode="focus"};
        Check(Decision(0,90,true)==FollowDecision.Wait&&Decision(12000,90,true)==FollowDecision.Wait,"focus stays parked");
        intent.Reset();followOptions=followOptions with{FollowMode="natural"};
        Check(Decision(0,90,true)==FollowDecision.Wait&&Decision(5300,90,true)==FollowDecision.Free,"natural resumes play");
        intent.Reset();followOptions=followOptions with{FollowMode="free"};
        Check(Decision(0,210)==FollowDecision.Free&&Decision(2500,220)==FollowDecision.Free,"free ignores nearby cursor");
        var inputPause=new TypingPause();inputPause.Press(0);
        Check(inputPause.Age(100)>3000,"single key ignored");inputPause.Press(270);
        Check(inputPause.Age(3000)<3000&&inputPause.Age(3300)>3000,"typing grace");
        using(var carried=Create()){
            var meals=new[]{world.Spawn(carried,area)!,world.Spawn(carried,area)!};
            carried.BeginDrag();carried.DragTo(new Point(370,260),0);
            for(int n=0;n<2;n++){
                world.Hold(meals[n]);world.Move(meals[n],carried.Center+new Point(25*n,0));
                world.Release(meals[n],carried.Center,true);
            }
            Check(world.DropTarget(carried)==meals[0]&&world.Foods.Count==2,"body hover only previews the nearest meal");
            carried.DragTo(new Point(120,110),0);
            Check(!world.TryDropPet(carried)&&world.Foods.Count==2,"passing over food is not feeding");
            carried.DragTo(new Point(370,260),0);carried.FeedingEnabled=false;
            Check(!world.TryDropPet(carried),"feeding disabled");carried.FeedingEnabled=true;
            Check(world.TryDropPet(carried)&&!world.TryDropPet(carried)&&world.Foods.Single()==meals[1]&&
                carried.Role.Animation.Meal!=null&&carried.CanInteract,"one role drop, one meal");
            world.Remove(carried);
        }
        using(var rising=Create())
        {
            rising.SetClimbing(false);
            rising.Body.Reset(new Point(480,210));
            rising.Role.PlayExternal(new[]{"高兴"});
            var pos=rising.AnchorWorld;
            for(int t=0;t<500&&rising.Role.PresentationProtected;t++)
            {
                rising.Step(10);
                Check((rising.AnchorWorld-pos).Length<1,$"airborne reaction drift at {t} from {pos} to {rising.AnchorWorld} state {rising.Body.State} mode {rising.Role.Animation.Ended}");
            }
            rising.Step(10);
            Check(rising.Body.State==PhysicalState.Throwing,"reaction did not roll before falling");
            world.Remove(rising);
        }
        var settings=new RoleSettings();
        Check(!settings.MouseFollow,"opt in");
        settings=settings with{MouseFollow=true,MouseSpeed=2.25,MouseDistance=1};
        Check(!settings.Effective(pack,new(){Move=false}).MouseFollow,"global movement");
        Check(SettingLimits.ApplyGroup(new(),settings,"鼠标交互").MouseSpeed==2.25,"habits");
        using(var seated=Create()){
            seated.ReactToMouse(MouseCue.Left);
            Check(!seated.FollowingMouse&&seated.Role.Animation.Mode.Id=="轻轻低头","mouse cue without following");
        }
        using var a=Create();
        var pointer=new Point(990,300);
        void RunFor(PetEngine pet,int count,Point p)
        {
            for(int i=0;i<count;i++){pet.SampleMouse(p);pet.Step(16);}
        }
        a.Body.MaxSpeed=200;
        a.SampleMouse(pointer);
        a.Step(16);
        var start=a.Center;
        a.Step(100);
        Check(a.WalkingToMouse&&a.Role.Animation.Mode.Id=="走路"&&(a.Center-start).Length<=20.01,"walk and speed cap");
        Check(!a.Foraging&&Equals(a.Role.ReadDebugValue("self.forageTravelActive"),false),"independent of food");
        a.Body.MaxSpeed=7100;
        RunFor(a,260,pointer);
        var rest=a.Center;
        Check(!a.WalkingToMouse&&a.FollowingMouse&&a.Role.Animation.Mode.Id=="静坐"&&!a.Contains(pointer),"sit away from pointer");
        Check(a.Facing==1&&Math.Abs((pointer-rest).Length-128*.85)<14,"face cursor");
        RunFor(a,150,pointer+new Point(3,-2));
        Check((rest-a.Center).Length<.01,"jitter");
        Check(a.MouseParked&&Equals(a.Role.ReadDebugValue("self.mouseParked"),true),"park condition");
        Check(pack.Authored!.HasMouseButtons&&pack.Authored.HasMouseWheel,"stock mappings registered");
        foreach(var (cue,mode) in new[]{(MouseCue.Left,"轻轻低头"),(MouseCue.Right,"轻轻摇头"),
            (MouseCue.WheelUp,"高兴"),(MouseCue.WheelDown,"摸头低落")})
        {
            a.SampleMouse(pointer,cue);a.Step(16);
            Check(a.Role.Animation.Mode.Id==mode&&a.Role.PresentationProtected,"default "+mode);
            for(int i=0;i<10;i++){a.SampleMouse(pointer,cue);a.Step(16);}
            RunFor(a,230,pointer);
            Check(a.Role.Animation.Mode.Id=="静坐"&&a.Center==rest&&!a.Role.QueuedModes.Any(),"short reaction without backlog");
        }
        RunFor(a,250,new Point(1234,770));
        Check(a.FollowingMouse&&a.Center.Y<=720&&a.Center.X>990,"taskbar target projected");
        RunFor(a,250,pointer);rest=a.Center;
        Check(!(settings with{MouseFollow=true}).Effective(pack,new(){MouseFollow=false}).MouseFollow,"global mouse gate");
        var legacy=(settings with{MouseClicks=false}).Normalize();
        Check(!legacy.MouseLeft&&!legacy.MouseRight&&legacy.MouseClicks==null,"old input opt out");
        var copied=SettingLimits.ApplyGroup(new(),settings with{MouseLeft=false,PreferMouse=false},"鼠标交互");
        Check(!copied.MouseLeft&&copied.MouseRight&&!copied.PreferMouse,"independent switches");
        a.SampleMouse(rest,MouseCue.Left,true);a.Step(80);
        Check(a.Center==rest&&!a.WalkingToMouse,"direct interaction");
        a.PatHead();a.Step(30);
        Check(a.Role.PresentationProtected&&a.Role.FunctionPath!="f_mouse_park","pat takes priority");
        RunFor(a,700,new Point(2,2));
        Check(!a.WalkingToMouse&&a.Center.X>65&&a.Center.Y>=64&&a.Facing==-1,"top left parking");
        using var b=Create();
        var mood=Convert.ToDouble(a.Role.Functions!.Values["mood"]);
        for(int i=0;i<350;i++)
        {
            world.Advance(16);RunFor(a,1,pointer);RunFor(b,1,pointer);
            Check(a.Role.Animation.Mode.Id!="高兴"&&b.Role.Animation.Mode.Id!="高兴","greet without stopping");
        }
        Check(Convert.ToDouble(a.Role.Functions.Values["mood"])==mood,"suppressed encounter must not raise mood");
        Check((a.Center-b.Center).Length>120&&!a.WalkingToMouse&&!b.WalkingToMouse,"separate parking");
        a.SetForagePath("track");a.SetAutoForage(true);
        var distant=world.Spawn(a,area)!;
        RunFor(a,120,pointer);
        Check(a.MouseParked&&!a.Foraging&&!a.ForageAvailable!(),"ignore passive food");
        a.PreferMouse=false;
        Check(a.ChooseForage!()&&!a.FollowingMouse,"forage takes priority");
        a.Step(16);Check(a.Foraging&&a.ForageDriving&&!a.FollowingMouse,"food owns travel");
        a.StopForage();a.PreferMouse=true;world.UpdateInteractions();RunFor(a,4,pointer);
        Check(a.FollowingMouse,"resume");
        var fish=world.Spawn(a,area)!;
        Check(world.Hold(fish),"hold food");
        world.Move(fish,a.Center);
        Check(a.Foraging&&!a.FollowingMouse,"dragged food priority");
        world.Move(fish,new Point(410,310));a.Step(50);
        Check(a.ForageTargetPosition==fish.Center,"drag feed follows food, not mouse");
        world.Move(fish,a.Center);
        Check(world.Release(fish,a.Center)&&a.Role.PresentationProtected,"eat");
        a.Step(16);
        Check(!a.FollowingMouse&&a.Role.Animation.Meal!=null,"finish meal before following");
        RunFor(a,1000,pointer);
        Check(a.FollowingMouse,"return after meal");
        a.BeginDrag();a.Step(16);
        Check(!a.FollowingMouse&&a.Body.State==PhysicalState.Dragging,"drag");
        b.SampleMouse(null);b.Step(16);
        Check(!b.FollowingMouse&&b.Role.FunctionPath!="f_mouse_park","off");
        // Edit the same sesame package entirely in memory, as a player would.
        world.Remove(a);world.Remove(b);
        using(var paused=Create())
        {
            var target=new Point(1050,500);
            paused.SetAutoForage(true);paused.SetForagePath("track");paused.PreferMouse=false;
            RunFor(paused,5,target);var at=paused.Center;
            Check(paused.WalkingToMouse,"walking before Ctrl");
            for(int i=0;i<150;i++){paused.SampleMouse(new Point(300,160),MouseCue.Left,true);paused.Step(16);}
            Check(!paused.Foraging&&!paused.WalkingToMouse&&paused.Center==at&&!paused.Role.PresentationProtected,"Ctrl prevents movement and clicks");
            paused.PreferMouse=true;RunFor(paused,15,target);
            Check(paused.WalkingToMouse&&paused.Center!=at&&!paused.Role.PresentationProtected,"release resumes without queued click");
            world.Remove(paused);
        }
        var crowd=Enumerable.Range(0,24).Select(_=>Create()).ToArray();
        void CrowdStep(Point p)
        {
            foreach(var pet in crowd)RunFor(pet,1,p);
        }
        var middle=new Point(640,360);
        foreach(var target in new[]{middle,new Point(5,4),new Point(895,440)})
        {
            for(int i=0;i<520;i++)CrowdStep(target);
            var positions=crowd.Select(p=>p.Center).ToArray();
            Console.WriteLine($"24 followers at {target.X},{target.Y}: parked {crowd.Count(p=>p.MouseParked)}, distinct {positions.Distinct().Count()}, radius {positions.Min(q=>(q-target).Length):F0}..{positions.Max(q=>(q-target).Length):F0}");
            Check(crowd.All(p=>p.MouseParked),"crowd settled");
            Check(positions.Distinct().Count()==crowd.Length,"no identical destinations");
            Check(positions.Max(p=>(p-target).Length)>200,"allow early stop");
            for(int i=0;i<240;i++)CrowdStep(target+new Point(i%7,-i%5));
            Check(crowd.Select(p=>p.Center).SequenceEqual(positions),"no reflow on jitter");
        }
        var previous=crowd.Select(p=>p.Center).ToArray();
        world.Remove(crowd[0]);
        using(var newcomer=Create())
        {
            for(int i=0;i<340;i++){RunFor(newcomer,1,new Point(895,440));CrowdStep(new Point(895,440));}
            Check(crowd.Select(p=>p.Center).SequenceEqual(previous),"arrivals do not displace peers");
            world.Remove(newcomer);
        }
        foreach(var pet in crowd){world.Remove(pet);pet.Dispose();}
        draft.RenameMode("走路","自定义移动");
        draft.RenameMode("静坐","自定义等待");
        draft.Function("f_mouse_walk")["actions"]![0]!["modes"]=new JsonArray("蠕动");
        draft.Function("f_mouse_park")["actions"]![0]!["modes"]=new JsonArray("趴着");
        draft.Document["variables"]!["probeCount"]=new JsonObject{["type"]="number",["default"]=0,["name"]="测试次数"};
        foreach(var (id,amount) in new[]{("leftDown",1),("rightDown",2),("wheelUp",4),("wheelDown",8)})
            draft.Function("f_mouse_"+id)["actions"]=new JsonArray(new JsonObject{
                ["type"]="variable.set",["variable"]="probeCount",["operation"]="add",["value"]=amount});
        foreach(var id in new[]{"followStarted","walkStarted","arrived"})
            draft.Functions["test_"+id]=new JsonObject{
                ["conditions"]=new JsonObject{["event"]="mouse."+id},
                ["actions"]=new JsonArray(new JsonObject{["type"]="variable.set",
                    ["variable"]="pat_count",["operation"]="add",["value"]=1})};
        draft.InvalidatePreview();pack=draft.Preview();
        Check(pack.Authored!.HasMouseButtons&&pack.Authored.HasMouseWheel,"register only with mappings");
        using var custom=Create();
        RunFor(custom,1,pointer);
        Check(custom.Role.Animation.Mode.Id=="蠕动"&&custom.WalkingToMouse,"custom travel");
        RunFor(custom,250,pointer);
        Check(custom.Role.Animation.Mode.Id=="趴着"&&custom.MouseParked,"custom rest");
        double Value(string key)=>Convert.ToDouble(custom.Role.Functions!.Values[key]);
        Check(Value("pat_count")==3,"follow, walk, arrive once each");
        var count=Value("probeCount");
        foreach(var cue in new[]{MouseCue.Left,MouseCue.Right,MouseCue.WheelUp,MouseCue.WheelDown})
        {
            custom.SampleMouse(pointer,cue);custom.Step(16);custom.Step(16);
        }
        Check(Value("probeCount")==count+15,"four independent inputs, once each");
        custom.SampleMouse(pointer,MouseCue.Right,true);custom.Step(16);
        Check(Value("probeCount")==count+15,"direct input excluded");
        world.Remove(custom);
        draft.Function("f_mouse_leftDown")["actions"]=new JsonArray(
            new JsonObject{["type"]="animation.set",["modes"]=new JsonArray("摇头")},
            new JsonObject{["type"]="animation.set",["modes"]=new JsonArray("高兴")});
        draft.InvalidatePreview();pack=draft.Preview();
        using var chain=Create();RunFor(chain,220,pointer);
        chain.SampleMouse(pointer,MouseCue.Left);chain.Step(16);
        Check(chain.Role.Animation.Mode.Id=="摇头"&&chain.Role.QueuedModes.SequenceEqual(["高兴"]),"user animation chain");
        RunFor(chain,1100,pointer);
        Check(chain.Role.Animation.Mode.Id=="趴着"&&chain.MouseParked&&!chain.Role.PresentationProtected,"return to authored rest");
        world.Remove(chain);
        draft.Document["disabledFunctionGroups"]=new JsonArray("鼠标交互");
        draft.InvalidatePreview();pack=draft.Preview();
        Check(!pack.Authored!.HasMouseButtons&&!pack.Authored.HasMouseWheel,"disabled group unregisters input");
        using var unbound=Create();RunFor(unbound,220,pointer);
        Check(unbound.MouseParked&&!unbound.Role.FunctionPath.StartsWith("f_mouse_"),"movement independent of presentation");
        Console.WriteLine("芝麻酥 mouse smoke tests passed.");
    }
}
