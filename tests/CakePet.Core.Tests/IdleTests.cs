using CakePet.Core;

internal static class IdleTests
{
    public static void Run(RolePackage pack)
    {
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        var scale=SettingLimits.Specs.Single(x=>x.Key=="Scale");
        Check(SettingLimits.Get(new(),scale)==new SettingLimit(.5,3),"comfortable initial scale range");
        var extended=new RoleSettings{Scale=30,FoodScale=.01,MaxSpeed=80000,Gravity=80000,Bounce=30,
            FoodOpacity=0,FoodLimit=100,FeedGrowth=10,OffsetLeft=-4000,OffsetRight=4000,
            Limits=new(){["Scale"]=new(.01,30,30),["FoodScale"]=new(.01,30,.01)}};
        var roundtrip=SettingLimits.Clamp(extended.Normalize()).Normalize();
        Check(roundtrip.Scale==30&&roundtrip.MaxScale==30&&roundtrip.FoodScale==.01&&
            roundtrip.FoodOpacity==0&&roundtrip.FoodLimit==100&&roundtrip.FeedGrowth==10&&
            roundtrip.MaxSpeed==80000&&roundtrip.Gravity==80000&&roundtrip.Bounce==30&&
            roundtrip.OffsetLeft==-4000&&roundtrip.OffsetRight==4000,"extended limits survive settings roundtrip");
        Check(SettingLimits.ResetValue(roundtrip,"Scale")==30&&SettingLimits.ResetValue(roundtrip,"FoodScale")==.01,
            "defaults can coincide with both ends");
        Check(SettingLimits.Get(new(){Limits=new(){["Scale"]=new(-100,90,45)}},scale)==new SettingLimit(.01,30,30),
            "imported overrides respect hard limits");
        Check(SettingLimits.ApplyItem(new(),extended,"Scale").Scale==30,"copy extended scale");
        var profiles=pack.Profiles;
        Check(pack.Version=="1.30"&&profiles.Choices.Count==4&&profiles.DefaultId=="life","default life profile");
        var life=profiles.Switch(new RoleSettings{Scale=1.7},"life");
        life=profiles.Write(life,"sleep",1d);
        var quiet=profiles.Switch(life,"quiet");
        Check(!quiet.Move&&!quiet.Feed&&quiet.Scale==1.7&&!profiles.Shows(quiet,"feed"),"quiet without changes to the body");
        var restored=profiles.Switch(quiet,"life");
        Check(restored.Move&&restored.Feed&&(double)profiles.Values(restored)["sleep"]==1,"per-profile restoration");
        var drowsy=new RoleRuntime(pack,new Random(61));
        var schedule=profiles.Write(profiles.Write(profiles.Write(restored,"activityGap",10d),"restAfter",60d),"activity",0d);
        drowsy.Configure(schedule);drowsy.Initialize();drowsy.Advance(55000);
        drowsy.Dispatch("input.tap");
        Check(drowsy.Animation.Mode.Id=="摸摸头","ordinary pat before a nap");
        for(int tick=0;tick<300&&!drowsy.Resting;tick++)drowsy.Advance(100);
        Check(drowsy.Resting&&drowsy.Animation.StartMode is ("香箱睡" or "盘成一团" or "趴着睡"),"brief pat preserves time toward next nap");
        var clicks=new RoleRuntime(pack,new Random(4));
        clicks.Configure(life);clicks.Initialize();
        var sized=new RoleRuntime(pack,new Random(4));var custom=life with{Limits=new(){["Scale"]=new(.6,2.8,.8)}};
        sized.Configure(custom);
        using(var pet=new PetEngine(sized,new Bounds(0,0,3840,2160),120,new Point(200,200))){
            sized.Initialize();pet.MaxDisplaySize=3*pack.AnchorRes;
            pet.Resize(2.3*pack.AnchorRes);sized.CompleteClicks(4);
            Check(Math.Abs(pet.DisplaySize-.8*pack.AnchorRes)<.01&&custom.Scale==1.7,"four clicks use marker, not configured or live scale");
            pet.DefaultScale=1.15;pet.Resize(custom.Scale*pack.AnchorRes);sized.CompleteClicks(4);
            Check(Math.Abs(pet.DisplaySize-1.15*pack.AnchorRes)<.01,"updated marker works without feeding");
            foreach(var endpoint in new[]{30d,.01}){
                pet.DefaultScale=endpoint;sized.CompleteClicks(4);
                Check(Math.Abs(pet.DisplaySize-endpoint*pack.AnchorRes)<.001,"reset at scale endpoint");
            }
            pet.DefaultScale=null;sized.Configure(life);pet.RestoreSize();
            Check(Math.Abs(pet.DisplaySize-SettingLimits.FactoryValue("Scale")*pack.AnchorRes)<.01,"factory fallback");
        }
        var actions=new List<string>();
        clicks.PlatformAction=a=>{actions.Add(a.GetProperty("type").GetString()!);return true;};
        clicks.CompleteClicks(3);clicks.CompleteClicks(4);
        Check(actions.SequenceEqual(new[]{"food.create","size.reset"})&&Convert.ToDouble(clicks.Functions!.Values["pat_count"])==0,
            "counted clicks commit once without tap or Android vibration");
        clicks.CompleteClicks(1);clicks.CompleteClicks(2);
        Check(Convert.ToDouble(clicks.Functions!.Values["pat_count"])==3,"uncaptured click sequences still pat");
        var turns=new CatTransition();var key=pack.CatAt(pack.Modes["走路"].Frames[0])!;
        turns.Turn(key,1,0,out _);var pivot=turns.Turn(key,-1,135,out var facing);
        Check(pivot.Side<.01f&&turns.Turning&&key.Side>.9f,"turn through front without mutating asset");
        turns.Turn(key,-1,270,out facing);Check(facing==-1&&!turns.Turning,"turn settles");
        var change=new CatTransition();var seated=pack.CatAt(pack.Modes["静坐"].Frames[0])!;
        var before=change.Sample(seated,"静坐",300,0,0)!;
        var start=change.Sample(key,"走路",120,0,80)!;
        var middle=change.Sample(key,"走路",120,90,170)!;
        Check(Math.Abs(start.Side-before.Side)<.001&&middle.Side>start.Side&&middle.Side<key.Side,"sit to walk retains the departing pose and interpolates");
        var walk=new AnimationCursor(pack,"走路",new Random(1));var ms=walk.FrameDuration;double travelled=0;
        walk.MotionAdvanced+=(frame,part)=>travelled+=frame.Dx*part;
        walk.Advance(ms/2);
        Check(travelled>0&&travelled<7,"mid-key displacement");
        walk.Advance(ms-ms/2);Check(Math.Abs(travelled-7)<1e-8,"one key retains exact stride");
        walk.Advance(walk.FrameDuration+1);Check(travelled>14&&travelled<15,"cross-key tick");
        var role=new RoleRuntime(pack,new Random(73));
        role.Configure(restored);
        role.Initialize();
        var other=new RoleRuntime(pack,new Random(73));
        other.Configure(quiet);other.Initialize();
        Check(!other.Functions!.Allows("f_role_encounter")&&role.Functions!.Allows("f_role_encounter"),"shared pack isolation");
        var initial=role.Animation;
        Check(initial.Mode.Id=="静坐" && initial.TargetDuration is >=14000 and <=26000,"initial steady pose");
        role.Advance(4000);
        role.RefreshFunctions(true);
        Check(role.Animation==initial,"a rescan must not restart the cursor");
        bool rested=false;
        for(int i=0;i<1800;i++)
        {
            var prior=role.Animation;
            role.Advance(100);
            if(role.Animation==prior)continue;
            var current=role.Animation.StartMode;
            if(prior.StartMode is "摇头" or "走路" or "蠕动" or "扒鱼")
                Check(current is "静坐" or "趴着","short gesture must settle");
            if(current is "香箱睡" or "盘成一团" or "趴着睡")
            {
                Check(i*100+4100>=70000,"no early sleep");
                Check(role.Resting,"sleep starts with the selected rest clip");
                rested=true;
                break;
            }
        }
        Check(rested,"forced probability after quiet interval");
        void Pat()=>role.Dispatch("input.tap");
        double Value(string key)=>Convert.ToDouble(role.Functions!.Values[key]);
        role.Dispatch("input.clicks",new Dictionary<string,object?>{{"count",2d}});
        Check(Value("pat_count")==0,"Android trigger excluded on Windows");
        Pat();
        Check(!role.Resting&&role.Animation.Mode.Id=="摸摸头"&&Value("pat_count")==1&&Value("mood")==1,"pat wakes and rewards");
        role.Advance(6000);
        Check(role.Animation.Mode.Id=="静坐","no forced anger chain");
        role.AdvanceFunctions(4000);
        Check(Value("pat_count")==0,"separate pat sessions");
        Pat();Pat();Pat();
        Check(Value("pat_count")==3&&Value("mood")==2,"three pats are friendly");
        for(int i=0;i<5;i++)Pat();
        Check(Value("pat_count")==0&&Value("mood")==2,"rapid play never punishes");
        role.Dispatch("food.lureLost");
        Check(Value("mood")==2,"missed food is a reaction only");
        role.SetEnvironment(true,PhysicalState.Free);
        role.Advance(6000);
        Check(role.Animation.Mode.Id=="探头","snapped idle");
    }
}
