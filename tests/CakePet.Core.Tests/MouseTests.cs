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
        var settings=new RoleSettings();
        Check(!settings.MouseFollow,"opt in");
        settings=settings with{MouseFollow=true,MouseSpeed=2.25,MouseDistance=1};
        Check(!settings.Effective(pack,new(){Move=false}).MouseFollow,"global movement");
        Check(SettingLimits.ApplyGroup(new(),settings,"鼠标交互").MouseSpeed==2.25,"habits");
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
        Check(a.Facing==1&&Math.Abs(pointer.X-rest.X-128*.85)<5,"face cursor");
        RunFor(a,150,pointer+new Point(3,-2));
        Check((rest-a.Center).Length<.01,"jitter");
        Check(a.MouseParked&&Equals(a.Role.ReadDebugValue("self.mouseParked"),true),"park condition");
        Check(!pack.Authored!.HasMouseButtons&&!pack.Authored.HasMouseWheel,"empty mappings need no raw input");
        a.SampleMouse(pointer,MouseCue.Left);a.Step(16);
        Check(!a.Role.PresentationProtected&&a.Role.Animation.Mode.Id=="静坐","no implicit click animation");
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
        Check(Convert.ToDouble(a.Role.Functions.Values["mood"])>mood,"encounter still dispatched");
        Check((a.Center-b.Center).Length>120&&!a.WalkingToMouse&&!b.WalkingToMouse,"separate parking");
        a.SetForagePath("track");a.SetAutoForage(true);
        Check(a.StartForage(new Point(840,350))&&!a.FollowingMouse,"forage takes priority");
        a.Step(16);Check(a.Foraging&&a.ForageDriving&&!a.FollowingMouse,"food owns travel");
        a.StopForage();RunFor(a,4,pointer);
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
        draft.RenameMode("走路","自定义移动");
        draft.RenameMode("静坐","自定义等待");
        draft.Function("f_mouse_walk")["actions"]![0]!["modes"]=new JsonArray("蠕动");
        draft.Function("f_mouse_park")["actions"]![0]!["modes"]=new JsonArray("趴着");
        foreach(var (id,amount) in new[]{("leftDown",1),("rightDown",2),("wheelUp",4),("wheelDown",8)})
            draft.Function("f_mouse_"+id)["actions"]=new JsonArray(new JsonObject{
                ["type"]="variable.set",["variable"]="mood",["operation"]="add",["value"]=amount});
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
        var count=Value("mood");
        foreach(var cue in new[]{MouseCue.Left,MouseCue.Right,MouseCue.WheelUp,MouseCue.WheelDown})
        {
            custom.SampleMouse(pointer,cue);custom.Step(16);custom.Step(16);
        }
        Check(Value("mood")==count+15,"four independent inputs, once each");
        custom.SampleMouse(pointer,MouseCue.Right,true);custom.Step(16);
        Check(Value("mood")==count+15,"direct input excluded");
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
