using CakePet.Core;

internal static class IdleTests
{
    public static void Run(RolePackage pack)
    {
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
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
