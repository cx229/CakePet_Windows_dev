using CakePet.Core;
using System.Text.Json;

internal static class ProfileTests
{
    public static void Run(RolePackage pack)
    {
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        const string custom="""
        {"version":"1.30","functions":{"win":{"platform":"windows"},"phone":{"platform":"android"},"free":{}},
         "behavior":{"default":"custom","profiles":{"custom":{"modules":["two"]},"other":{"modules":[],"settings":{"moveEnabled":false}}},
         "modules":{"one":{"functions":["win"]},"two":{"functions":["win"]}},
         "parameters":{"rate":{"type":"number","min":1,"max":4},"color":{"type":"string","options":["red","blue"]},"on":{"type":"boolean"}},
         "pages":[{"name":"Custom","keys":["on","rate","color"]},{"platform":"android","name":"Phone","keys":["rate"]}]}}
        """;
        FunctionProgram program;
        using(var doc=JsonDocument.Parse(custom))program=new FunctionProgram(doc.RootElement);
        var schema=program.Profiles;
        Check(!program.Functions.ContainsKey("phone")&&program.Functions.ContainsKey("win")&&schema.Pages.Single().Name=="Custom","platform filters");
        var original=schema.Switch(new RoleSettings{Move=true},"custom");
        var next=schema.Write(schema.Write(schema.Write(original,"rate",6d),"color","blue"),"on",true);
        var second=schema.Switch(next,"other");
        Check(!second.Move&&schema.Disabled(second).SetEquals(new[]{"win"})&&!schema.Disabled(next).Any(),"module union and unmanaged functions");
        var back=schema.Switch(second,"custom");
        var values=schema.Values(back);
        Check(back.Move&&(double)values["rate"]==4&&(string)values["color"]=="blue"&&values["on"] is true,"custom settings round trip");
        Check(schema.Values(schema.Switch(back,"custom",true))["on"] is false,"reset current profile");
        var profiles=pack.Profiles;
        var behavior=new PackageEditor(pack.Root).Document["behavior"]!.AsObject();
        foreach(var group in behavior["pages"]!.AsArray().Concat(behavior["modules"]!.AsObject().Select(x=>x.Value))){
            if(group?["previews"] is not System.Text.Json.Nodes.JsonArray samples)continue;
            foreach(var sample in samples){
                foreach(var id in sample!["clips"]!.AsArray())Check(pack.IsPlayable(id!.ToString()),"invalid sample "+id);
                if(sample["partner"] is {} partner)Check(pack.IsPlayable(partner.ToString()),"invalid partner "+partner);
            }
        }
        var quiet=profiles.Switch(new RoleSettings(),"quiet");
        var lively=profiles.Write(profiles.Switch(quiet,"life"),"attention",1d);
        Check(pack.HasFood(lively)&&!pack.HasFood(quiet),"food definitions follow module selection");
        var watch=profiles.Pages.Single(p=>p.Keys.Contains("attention"));
        Check(profiles.ShowsPage(lively,watch,pack.Authored)&&!profiles.ShowsPage(quiet,watch,pack.Authored),"settings page follows active modules");
        var folder=Directory.CreateTempSubdirectory("CakePet-empty-");
        try{
            var manifest=Path.Combine(folder.FullName,"modes.jsonc");
            File.WriteAllText(manifest,"""{"version":"1.30","draft":true,"modes":{},"functions":{}}""");
            var editor=new PackageEditor(folder.FullName);
            Check(editor.Save().PlayableModes.Count==0,"empty editable material");
            File.WriteAllText(Path.Combine(folder.FullName,"custom.png"),"fixture");
            editor.AddMode("自定义动作","custom.png");
            editor.Document["behavior"]=System.Text.Json.Nodes.JsonNode.Parse(custom)!["behavior"]!.DeepClone();
            editor.Functions["win"]=System.Text.Json.Nodes.JsonNode.Parse("""
              {"name":"自定义行为","conditions":{"all":[{"event":"input.tap"},{"compare":["[self.params.on]","==",true]}]},
               "actions":[{"type":"animation.set","modes":["自定义动作"],"interrupt":true}]}
              """);
            var authored=editor.Save();
            var created=new RoleRuntime(authored);
            created.Configure(back);created.Initialize();created.Dispatch("input.tap");
            Check(created.FunctionPath=="win","blank material to authored reaction");
            created.Configure(second);created.Dispatch("input.tap");
            Check(!created.Functions!.Allows("win"),"switch off custom reaction");
        }finally{folder.Delete(true);}
        var world=new FoodWorld(new Random(7));
        PetEngine Create(double x,RoleSettings settings){
            var role=new RoleRuntime(pack,new Random(3));role.Configure(settings);
            var pet=new PetEngine(role,new Bounds(0,0,3000,500),100,new Point(x,300));
            world.Add(pet);role.Initialize();return pet;
        }
        using var source=Create(100,lively);
        using var near=Create(300,lively);
        using var far=Create(2000,lively);
        using var passive=Create(200,quiet);
        using var busy=Create(400,lively);
        busy.Role.PlayExternal(new[]{"高兴"});
        source.BeginDrag();
        Check(near.Role.FunctionPath=="watch_lift","nearby idle observer");
        Check(far.Role.FunctionPath!="watch_lift"&&passive.Role.FunctionPath!="watch_lift"&&busy.Role.FunctionPath=="external","respect range, profile and active animation");
        var party=profiles.Write(profiles.Switch(quiet,"party"),"playChance",1d);
        Check(!profiles.Disabled(party).Contains("party_visit")&&profiles.Disabled(lively).Contains("party_visit"),"distinct social preset");
        using var guest=Create(310,party);
        using var guest2=Create(340,party);
        using var guest3=Create(370,party);
        using var host=Create(150,party);
        host.Role.Dispatch("input.tap");
        var guests=new[]{guest,guest2,guest3};
        Check(guests.Count(g=>g.Role.FunctionPath=="party_visit")==2,"limited local response");
        foreach(var g in guests){
            for(int i=0;i<90;i++)g.Step(16);
            Check(g.Role.ReadDebugValue("self.targetMoving") is not true,"bounded social approach");
        }
        var walk=profiles.Write(profiles.Write(party,"company",1d),"parade",1d);
        var scene=new FoodWorld(new Random(121));
        using var one=Create(1200,walk);using var two=Create(1460,walk);
        foreach(var pet in new[]{one,two}){
            world.Remove(pet);pet.SetDesktopSpace(new DesktopSpace([new Bounds(0,0,3000,600)]),false);scene.Add(pet);
        }
        scene.Advance(100);
        Check(one.Role.FunctionPath=="walkTogether"&&two.Role.FunctionPath=="walkTogether","a local invitation creates one pair");
        one.BeginDrag();scene.Advance(80);
        Check(two.Role.ReadDebugValue("self.targetMoving") is not true,"drag dissolves shared walk");
        Console.WriteLine("Profile and local observation tests passed.");
    }
}
