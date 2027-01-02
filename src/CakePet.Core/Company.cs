using static CakePet.Core.FunctionProgram;
namespace CakePet.Core;

public sealed partial class FoodWorld
{
    // A short invitation has no persistent relationship or character-specific preference.
    private sealed record Visit(PetEngine[] Members,string Kind,long Until);
    private readonly List<Visit> visits=new();
    private long nextVisit;
    private Point? VisitTarget(PetEngine member){
        foreach(var visit in visits){
            int index=Array.IndexOf(visit.Members,member);
            if(index>=0)return visit.Members[index==0?1:index-1].Center;
        }
        return null;
    }
    private void CancelVisits(PetEngine pet){
        foreach(var visit in visits.Where(v=>v.Members.Contains(pet)).ToArray())End(visit);
    }
    private void End(Visit visit){
        visits.Remove(visit);
        foreach(var p in visit.Members)p.EndVisit();
    }
    private bool CanJoin(PetEngine p,string kind){
        if(p.Role.Package.Authored is not {} program||p.Role.Functions is not {} runtime)return false;
        return program.Functions.Any(f=>Text(Field(f.Value,"invitation"))==kind&&runtime.Allows(f.Key)&&program.Enabled(f.Value));
    }
    private void InviteNearby(){
        for(int i=visits.Count-1;i>=0;i--){
            var v=visits[i];
            if(clockMs>=v.Until||v.Members.Any(p=>!p.CanInteract||p.FollowingMouse||p.Foraging||p.IsLuring||p.Role.Snapped||
                p.Resting||!p.Body.MotionEnabled||p.Role.ReadDebugValue("self.pressed") is true||!CanJoin(p,v.Kind)))End(v);
        }
        if(clockMs<nextVisit||pets.Count<2)return;
        nextVisit=clockMs+random.Next(6500,11501);
        bool Ready(PetEngine p)=>p.AvailableForCompany&&clockMs>=petReady.GetValueOrDefault(p)&&p.Role.ReadDebugValue("self.pressed") is not true;
        var available=pets.Where(Ready).ToArray();
        if(available.Length<2)return;
        int start=random.Next(available.Length);
        for(int i=0;i<available.Length;i++){
            var a=available[(start+i)%available.Length];
            if(random.NextDouble()>=a.Habit("company",0))continue;
            var kind=random.NextDouble()<a.Habit("parade",.35)?"walk":"meet";
            if(!CanJoin(a,kind))continue;
            var peers=available.Where(b=>b!=a&&b.RenderEdge==a.RenderEdge&&
                Gap(a,b.Center,b.DisplaySize,b.DisplaySize)<=Math.Min(a.Habit("companyRange",3)*a.DisplaySize,b.Habit("companyRange",3)*b.DisplaySize)&&
                a.InActivitySpace(b.Center)&&b.InActivitySpace(a.Center)&&CanJoin(b,kind))
                .OrderBy(b=>(b.Center-a.Center).Length).Take(kind=="walk"?2:1).ToArray();
            if(peers.Length==0)continue;
            var members=peers.Prepend(a).ToArray();
            var visit=new Visit(members,kind,clockMs+(kind=="walk"?3700:2800));visits.Add(visit);
            for(int j=0;j<members.Length;j++){
                var self=members[j];var target=members[j==0?1:j-1];
                petReady[self]=clockMs+(long)(1000*self.Habit("companyRest",30));
                var data=RoleData(self,target);data["position"]=j==0?"lead":"join";
                if(j==0&&kind=="walk")self.FaceCompanion(self.Center+(self.Center-target.Center));
                else self.FaceCompanion(target.Center);
                self.Role.Dispatch(kind=="walk"?"role.stroll":"role.meet",data);
            }
            return;
        }
    }
}
