using CakePet.Core;
using System.Text.Json.Nodes;

internal static class MealTests
{
    private static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception("Meal: "+reason);
    }

    public static void Run(string root,string classic)
    {
        var world=new FoodWorld(new Random(3));
        var area=new Bounds(0,0,1800,540);
        RolePackage Pack(string preset,Action<PackageEditor>? change=null)
        {
            var draft=new PackageEditor(root);
            CatTemplates.Apply(draft.Document["appearance"]!.AsObject(),preset);
            change?.Invoke(draft);
            return draft.Preview();
        }
        PetEngine Pet(RolePackage pack,int x)
        {
            var pet=new PetEngine(new RoleRuntime(pack,new Random(12)),area,100,new Point(x,540));
            world.Add(pet);
            pet.Role.Initialize();
            return pet;
        }
        FoodInstance Feed(PetEngine owner,PetEngine eater)
        {
            var food=world.Spawn(owner,area,40,null,false)!;
            Check(world.Hold(food),"hold");
            world.Move(food,eater.Center);
            Check(world.Release(food,eater.Center)&&!world.Foods.Contains(food),"manual consume");
            Check(eater.Role.Animation.Meal?.Id==food.Id,"instance snapshot");
            return food;
        }
        void Sample(PetEngine pet,string art)
        {
            var role=pet.Role;
            var cursor=role.Animation;
            var track=new CatTransition();
            for(int i=0;i<6;i++)
            {
                var key=role.Package.CatAt(cursor.Current)!;
                var pose=track.Sample(role.Package,cursor,100*i)!;
                Check(pose.MealArt==art&&key.MealArt==null,$"meal and shared pose at {i} ({art})");
                role.Advance(cursor.FrameDuration);
            }
        }
        var multi=Pack("白酥",editor=>editor.Document["appearance"]!["foodChoices"]=new JsonArray("白酥","milk","milk"));
        using(var pet=Pet(multi,1250))
        {
            var ids=multi.FoodOptions("f022","食物").Select(x=>x.Id).ToArray();
            Check(ids.SequenceEqual(new[]{"f022@白酥","f022@milk"}),"multi choices");
            Check(world.Spawn(pet,area,requestedFood:ids[1],disabledFoods:new HashSet<string>{ids[1]})==null,"disabled food");
            var weightedDrop=world.Spawn(pet,area,weights:new Dictionary<string,int>{{ids[0],0}});
            Check(weightedDrop?.Art=="milk"&&weightedDrop.Name==multi.FoodLabel("milk"),"weighted choice lost lifecycle");
            world.Remove(pet);
        }
        // A consumed drink and a per-frame expression travel on the same pose.
        var shared=Pack("狼咪",editor=>{
            var first=editor.Mode("投食")["keyframes"]![0]!.AsObject();
            first["eyes"]=new JsonObject{["left"]="smile",["right"]="round",["transition"]="cut"};
        });
        using var wolf=Pet(shared,100);
        using var second=Pet(shared,350);
        using var yuan=Pet(Pack("元咪"),600);
        using var white=Pet(RolePackage.Load(classic),850);
        Check(shared.Modes["投食"].Next==null&&shared.Modes["投食-探头"].Next==null,"forced reaction");
        var own=new RoleSettings().WithFoodAppearance("f022","milk");
        var restored=System.Text.Json.JsonSerializer.Deserialize(
            System.Text.Json.JsonSerializer.Serialize(own,CoreJson.Default.RoleSettings),CoreJson.Default.RoleSettings)!;
        string? measured=null;
        var customDrop=world.Spawn(wolf,area,requestedFood:"f022",appearances:restored.FoodAppearances,
            measureFood:(_,art)=>{measured=art;return new FoodExtent(40,40);})!;
        var normalDrop=world.Spawn(second,area,requestedFood:"f022")!;
        Check(customDrop.Art=="milk"&&measured=="milk"&&normalDrop.Art=="狼咪"&&normalDrop.ArtOverride==null,"shared package food isolation");
        Check(restored.WithFoodAppearance("f022","").FoodAppearances.Count==0&&restored.FoodAppearances.Count==1,"reset food override");
        world.Remove(customDrop);world.Remove(normalDrop);
        var rollSettings=restored.WithFoodAppearance("f022","萤绒绒");
        var rollDrop=world.Spawn(wolf,area,requestedFood:"f022",appearances:rollSettings.FoodAppearances)!;
        Check(rollDrop.Art=="萤绒绒"&&restored.FoodAppearances["f022"]=="milk","oak roll override isolation");
        world.Remove(rollDrop);
        // Alternating and repeated jaw keys must still drain a drink monotonically.
        foreach(var mode in new[]{"投食","投食-探头"})
        {
            var cursor=new AnimationCursor(shared,mode,new Random(1)){Meal=new ConsumedFood(Guid.Empty,"薄荷猫")};
            var track=new CatTransition();
            for(int i=0;i<6;i++)
            {
                cursor.Advance(cursor.FrameDuration-1);
                var pose=track.Sample(shared,cursor,cursor.ModeElapsed)!;
                Check(pose.MealArt=="薄荷猫"&&pose.SwallowStep==Math.Max(0,i-1),$"potion {mode} frame {i}");
                cursor.Advance(1);
            }
        }
        var tea=Feed(yuan,wolf);
        var sip=new CatTransition().Sample(shared,wolf.Role.Animation,0);
        Check(sip is {MealArt:"milk",Eyes:{Left:"smile",Right:"round"}},"drink erased edited eyes");
        var fish=Feed(white,second);
        Check(tea.Art=="milk"&&fish.Art=="白酥","food display identity");
        Check(wolf.Role.QueuedModes.SequenceEqual(new[]{"高兴"}),"queue");
        Sample(wolf,"milk");
        Sample(second,"白酥");
        Check(wolf.Role.Animation.Mode.Id=="高兴"&&CatTemplates.Food(shared.Appearance)=="狼咪","finish and retain preset");
        Feed(white,yuan);
        Sample(yuan,"白酥");
        Check(Feed(wolf,yuan).Art=="狼咪","source preset");
        Sample(yuan,"狼咪");
        yuan.Role.Advance(4000);
        Check(yuan.Role.Animation.Meal==null,"standby retained meal");

        second.BeginDrag();second.Body.SnapDistance=100;second.EndDrag(default);
        Check(second.Role.Snapped,"attach");
        Feed(yuan,second);
        Check(second.Role.Animation.Mode.Id=="投食-探头","ledge bite");
        Sample(second,"milk");
        Check(second.Role.Animation.Mode.Id=="高兴-探头","ledge chain");

        using var custom=Pet(Pack("元咪",d=>{
            d.Document["appearance"]!["foodChoice"]="糯米团";
            var f=d.Function("f023");
            f["conditions"]=JsonNode.Parse("""{"signal":{"event":"food.consumed","filters":[{"compare":["[event.food.art]","==","milk"]},{"compare":["[event.food.definitionId]","==","f022"]}]}}""");
            f["actions"]![2]!["modes"]![0]="摸头低落";
        }),1100);
        Feed(yuan,custom);
        Sample(custom,"milk");
        Check(custom.Role.Animation.Mode.Id=="摸头低落","custom reaction");
        Check(Feed(custom,wolf).Art=="糯米团","explicit choice");
        Feed(yuan,wolf);
        Check(wolf.Role.QueuedModes.Count()==1,"interrupted meal left extra queue entries");
        Sample(wolf,"milk");

        using var seeker=Pet(Pack("白酥",d=>d.Function("f023")["actions"]!.AsArray().RemoveAt(2)),1350);
        seeker.SetForagePath("track");seeker.SetAutoForage(true);
        var target=world.Spawn(yuan,area,40,null,false)!;
        world.Hold(target);world.Move(target,seeker.Center);world.Release(target,seeker.Center,allowConsume:false);
        if(!seeker.Foraging&&world.Foods.Contains(target))Check(seeker.ChooseForage!(),"automatic select");
        world.UpdateInteractions();
        Check(!world.Foods.Contains(target)&&seeker.Role.Animation.Meal?.Id==target.Id,"automatic consume");
        Sample(seeker,"milk");
        Check(!seeker.Role.PresentationProtected&&seeker.Role.Animation.Meal==null,"no forced reaction");
        seeker.SetAutoForage(false);

        using var side=Pet(Pack("白酥",d=>{
            var actions=d.Function("f022")["actions"]![1]!["actions"]!.AsArray();
            actions.Add(JsonNode.Parse("""{"type":"animation.set","modes":["摇头"]}"""));
        }),1600);
        Feed(side,side);
        Check(side.Role.Animation.Mode.Id=="投食"&&side.Role.QueuedModes.SequenceEqual(new[]{"高兴","摇头"}),"food effect replaced role chain");
        Feed(side,wolf);
        Check(wolf.Role.QueuedModes.SequenceEqual(new[]{"高兴"}),"foreign animation escaped its package");

        using var legacy=new PackageDraft(root);
        var editor=new PackageEditor(legacy.Root);
        var list=editor.Function("f023")["actions"]!.AsArray();
        list.RemoveAt(4);list.RemoveAt(2);
        editor.Mode("投食")["nextMode"]="高兴";
        editor.Mode("投食-探头")["nextMode"]="高兴-探头";
        editor.Save();
        var updated=new PackageEditor(legacy.Root);
        Check(!updated.Mode("投食").ContainsKey("nextMode")&&updated.Function("f023")["actions"]!.AsArray().Count==6,"stock editor upgrade");
        editor.Mode("投食")["nextMode"]="摇头";editor.Save();
        Check(new PackageEditor(legacy.Root).Mode("投食")["nextMode"]!.ToString()=="摇头","user chain overwritten");
        Console.WriteLine("Multi-role feeding, forage, reactions and legacy packages passed.");
    }
}
