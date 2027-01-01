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
        var key=pack.CatAt(a.Role.Animation.Current)!;
        var baseline=a.MousePose(key)!;
        foreach(var cue in new[]{MouseCue.Left,MouseCue.Right,MouseCue.WheelUp,MouseCue.WheelDown})
        {
            a.SampleMouse(pointer,cue);a.Step(100);
            var pose=a.MousePose(key)!;
            Check(cue switch{
                MouseCue.Right=>pose.Joint(5).Z>baseline.Joint(5).Z+8,
                MouseCue.WheelUp=>pose.HeadPitch>baseline.HeadPitch+.4,
                _=>pose.HeadPitch<baseline.HeadPitch-.3},cue.ToString());
            a.SampleMouse(pointer,MouseCue.Right);a.Step(100);
            Check(cue==MouseCue.Right||a.MousePose(key)!.Joint(5).Z==baseline.Joint(5).Z,"debounce");
            RunFor(a,15,pointer);
        }
        Check(key.HeadPitch==0,"shared rig untouched");
        a.SampleMouse(rest,MouseCue.Left,true);a.Step(80);
        Check(a.Center==rest&&!a.WalkingToMouse,"direct interaction");
        a.PatHead();a.Step(30);
        Check(a.Role.PresentationProtected&&a.Role.FunctionPath!="mouse","pat takes priority");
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
        Check(!b.FollowingMouse&&b.Role.FunctionPath!="mouse","off");
        Console.WriteLine("芝麻酥 mouse smoke tests passed.");
    }
}
