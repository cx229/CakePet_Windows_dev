using CakePet.Core;

internal static class IdleTests
{
    public static void Run(RolePackage pack)
    {
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        var role=new RoleRuntime(pack,new Random(73));
        role.Initialize();
        var initial=role.Animation;
        Check(initial.Mode.Id=="静坐" && initial.TargetDuration is >=16000 and <=32000,"initial steady pose");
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
                Check(i*100+4100>=90000,"no early sleep");
                rested=true;
                break;
            }
        }
        Check(rested,"sustained idle eventually rests");
        void Pat()=>role.Dispatch("input.clicks",new Dictionary<string,object?>{{"count",2d}});
        double Value(string key)=>Convert.ToDouble(role.Functions!.Values[key]);
        Pat();
        Check(role.Animation.Mode.Id=="摸摸头"&&Value("pat_count")==1&&Value("mood")==1,"pat wakes and rewards");
        role.Advance(4000);
        Check(role.Animation.Mode.Id=="静坐","no forced anger chain");
        role.AdvanceFunctions(8000);
        Check(Value("pat_count")==0,"separate pat sessions");
        Pat();
        var pat=role.Animation;
        role.Advance(120);
        Pat();Pat();
        Check(role.Animation==pat && pat.ModeElapsed==120 && Value("pat_count")==3,"burst input must not rewind the gesture");
        Pat();
        Check(role.Animation.Mode.Id=="宕机"&&Value("pat_count")==0&&Value("mood")==0,"overload is counted once per burst");
        role.SetEnvironment(true,PhysicalState.Free);
        role.Advance(3000);
        Check(role.Animation.Mode.Id=="探头","snapped idle");
    }
}
