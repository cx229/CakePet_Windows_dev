using CakePet.Core;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class SharingTests
{
    public static void Run(RolePackage pack)
    {
        static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        var source=new PackageEditor(pack.Root);
        var sample=Directory.CreateTempSubdirectory("CakePet-sharing-");
        string Area(string path)=>Path.Combine(sample.FullName,path);
        try{
            var before=File.ReadAllText(source.ResourcePath("modes.jsonc"));
            var catalog=new RoleCatalog();var id=Guid.NewGuid();
            catalog.Packs.Add(new PackEntry(id,"Twin","pack"));
            var a=catalog.AddRole(id,"First");var b=catalog.AddRole(id,"Second");
            using(var workspace=new PackageDraft(pack.Root)){
                var draft=new PackageEditor(workspace.Root);
                draft.Document["appearance"]!["furColor"]="ADBEEF";
                draft.Mode("静坐")["keyframes"]![0]!["look"]=new JsonObject{["headSize"]=1.14};
                var path=draft.ResourcePath("borrow.png");
                File.WriteAllBytes(path,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKm0WQAAAABJRU5ErkJggg=="));
                draft.AddMode("借用动作","borrow.png");
                var patch=RoleLook.Capture(source.Document,draft.Document);
                Check(!patch.Contains("functions")&&!patch.Contains("profiles"),"appearance carries unrelated definitions");
                Check(RoleLook.SaveExtras(source,draft,Area("extras"))&&Directory.GetFiles(Area("extras"),"*",SearchOption.AllDirectories).Length==1,"copy only dependent files");
                var settings=pack.Profiles.Switch(new RoleSettings{Count=8,MonitorId="Private",ClickThrough=true},"party");
                settings=pack.Profiles.SetFunction(settings,"watch_lift",false);
                a=a with{Look=patch,LookAssets=Guid.NewGuid(),Settings=settings};catalog.Update(a);
            }
            var parsed=RoleCatalog.Parse(JsonSerializer.Serialize(catalog,CoreJson.Default.RoleCatalog));
            a=parsed.Roles[0];
            var local=RoleLook.Load(pack.Root,a,Area("extras"));
            Check(local.IsPlayable("借用动作")&&local.Appearance.GetProperty("furColor").GetString()=="ADBEEF","role after reopening");
            Check(!RoleLook.Load(pack.Root,b,null).IsPlayable("借用动作"),"sibling leaked");
            var newer=source.Document.DeepClone().AsObject();
            newer["modes"]!["静坐"]!["keyframes"]![0]!["delay"]=427;
            RoleLook.Apply(newer,a.Look);
            Check(newer["modes"]!["静坐"]!["keyframes"]![0]!["delay"]!.ToString()=="427","updated timing lost");
            var ids=new HashSet<string>();
            foreach(bool custom in new[]{false,true})foreach(bool include in new[]{false,true}){
                var folder=Area(custom+"-"+include);var file=folder+".zip";
                RoleLook.Export(pack.Root,a,Area("extras"),file,"Share","Artist","Note",custom,include);
                ArchiveIO.Extract(file,folder);
                var result=RolePackage.Load(folder);
                Check(result.Version=="1.30"&&result.Id!=pack.Id&&ids.Add(result.Id)&&result.Name=="Share","package identity");
                Check(result.IsPlayable("借用动作")==custom&&File.Exists(Path.Combine(folder,"borrow.png"))==custom,"asset selection");
                Check((result.RecommendedSettings!=null)==include,"settings choice");
                if(result.RecommendedSettings is {} fields){
                    Check(!fields.ContainsKey("MonitorId")&&!fields.ContainsKey("ClickThrough")&&!fields.ContainsKey("Count"),"private settings exported");
                    var restored=RoleLook.Recommend(new RoleSettings{MonitorId="Receiver"},fields);
                    Check(restored.ProfileId=="party"&&restored.MonitorId=="Receiver"&&result.Profiles.Disabled(restored).Contains("watch_lift"),"recommendations restored");
                }
            }
            var plans=pack.Profiles;
            Check(plans.FunctionsFor("attention").Contains("watch_meal")&&plans.FunctionsFor("sleep").Contains("f001"),"reverse links");
            var muted=plans.SetModule(a.Settings,"watch",false);
            Check(plans.Disabled(muted).Contains("watch_meal")&&!plans.Disabled(b.Settings).Contains("watch_meal"),"module scope");
            Check(before==File.ReadAllText(source.ResourcePath("modes.jsonc")),"export mutated source");
            Console.WriteLine("Role isolation, settings links and four sharing combinations passed.");
        }finally{sample.Delete(true);}
    }
}
