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
            Check(pack.Capabilities.Supports("mount.脖子")&&pack.Capabilities.Supports("eyes.gaze")&&
                pack.Capabilities.Summary.Contains("仅 Android")&&pack.Capabilities.Issues.Count==0,"platform and mount catalog");
            var prior=Area("prior-rig");
            Directory.CreateDirectory(Path.Combine(prior,"skeletal"));
            var model=ArchiveIO.Read(Path.Combine(pack.Root,"skeletal/baisu.cp3d.json"));
            var manifest=ArchiveIO.Read(Path.Combine(pack.Root,"modes.jsonc"));
            manifest.Remove("ledgeEdition");manifest["contentVersion"]="1.4";
            var originalEntry=manifest["functions"]!["f010"]!["actions"]!.AsArray();
            originalEntry[0]!["modes"]![0]="探头中";
            originalEntry.Insert(0,new JsonObject{["type"]="facing.randomize"});
            foreach(var clip in new[]{"吸附预备","吸附起身"}){
                model["poses"]!.AsObject().Remove(clip+"·1");
                manifest["modes"]!.AsObject().Remove(clip);
            }
            ArchiveIO.Write(Path.Combine(prior,"skeletal/baisu.cp3d.json"),model.ToJsonString());
            var edited=manifest.DeepClone().AsObject();
            edited["functions"]!["f010"]!["actions"]![1]!["modes"]![0]="高兴-探头";
            var bundled=ArchiveIO.Read(Path.Combine(pack.Root,"modes.jsonc"));
            Check(PresetUpgrade.AddLedgePoses(prior,manifest,pack.Root,bundled)&&
                !PresetUpgrade.AddLedgePoses(prior,manifest,pack.Root,bundled),"idempotent ledge update");
            Check(manifest["functions"]!["f010"]!["actions"]![0]!["modes"]![0]!.ToString()=="吸附起身","replace stock entry");
            ArchiveIO.Write(Path.Combine(prior,"modes.jsonc"),manifest.ToJsonString());
            var upgraded=RolePackage.Load(prior);
            Check(upgraded.IsPlayable("吸附预备")&&upgraded.IsPlayable("吸附起身"),"playable upgraded poses");
            Check(PresetUpgrade.AddLedgePoses(prior,edited,pack.Root,bundled)&&
                edited["functions"]!["f010"]!["actions"]![1]!["modes"]![0]!.ToString()=="高兴-探头","respect authored entry");
            var trial=source.Document.DeepClone().AsObject();trial["contentVersion"]="1.3";
            foreach(var key in new[]{"f_size_reset_four","f_food_create_three"}){
                var fn=trial["functions"]![key]!.AsObject();fn["platform"]="android";
                fn["actions"]![0]!.AsObject().Remove("platform");
            }
            trial["functions"]!["f_size_reset_four"]!["name"]="custom";
            Check(PresetUpgrade.RepairWindowsClicks(trial,source.Document)&&
                trial["functions"]!["f_size_reset_four"]!["platform"]!=null&&
                trial["functions"]!["f_food_create_three"]!["platform"]==null&&
                !PresetUpgrade.RepairWindowsClicks(trial,source.Document),"repair only unchanged Android-only click definitions once");
            var look=AppearanceLibrary.Builtin("白酥");
            look["eyeStyle"]="ring";look["pupilColor"]="ABABAB";
            var preset=AppearanceCatalog.EyePreset(look);
            Check(preset["eyeStyle"]?.ToString()=="ring"&&preset["pupilColor"]?.ToString()=="ABABAB"&&preset["furColor"]==null,"isolated eye preset");
            var resources=new JsonObject{["appearance"]=look,["wardrobe"]=new JsonArray(
                new JsonObject{["uid"]="ok",["mount"]="脖子",["res"]="a.png"},
                new JsonObject{["uid"]="hidden",["mount"]="脖子",["shared"]=false,["res"]="b.png"},
                new JsonObject{["uid"]="bad",["mount"]="鸟喙",["res"]="c.png"})};
            Check(AppearanceCatalog.List(resources,"wear").Single().Id=="ok","public compatible items only");
            var unsupported=source.Document.DeepClone().AsObject();
            unsupported["functions"]!["f019"]!["requires"]=new JsonArray("missing.feature");
            var fallback=RolePackage.FromDraft(pack.Root,unsupported.ToJsonString(),File.Exists);
            Check(!fallback.Authored!.Functions.ContainsKey("f019")&&fallback.Capabilities.Issues.Count==1,"unavailable capability reported");
            using(var mirror=new PackageDraft(pack.Root)){
                Check(PackageAssets.Identical(pack.Root,mirror.Root),"same package not recognized");
                File.WriteAllText(Path.Combine(mirror.Root,"extra.txt"),"local");
                Check(!PackageAssets.Identical(pack.Root,mirror.Root),"local edit lost");
                var other=new PackageEditor(mirror.Root);
                File.WriteAllText(other.ResourcePath("berry.png"),"borrowed");
                other.Document["foodImages"]=new JsonArray(new JsonObject{["id"]="custom-test",["res"]="berry.png",["name"]="莓"});
                var chosen=new JsonObject{["foodChoice"]="custom-test",["foodChoices"]=new JsonArray("milk","custom-test")};
                using var dst=new PackageDraft(pack.Root);
                var target=new PackageEditor(dst.Root);
                target.Document["foodImages"]=new JsonArray(new JsonObject{["id"]="custom-test",["res"]="existing.png"});
                var next=chosen.DeepClone().AsObject();
                PackageAssets.CopyFoodChoices(next,other,target);
                var key=next["foodChoice"]!.ToString();
                Check(key!="custom-test"&&next["foodChoices"]![1]!.ToString()==key&&next["foodChoices"]![0]!.ToString()=="milk","food identity collision");
                PackageAssets.CopyFoodChoices(chosen,other,target);
                Check(chosen["foodChoice"]!.ToString()==key&&target.Document["foodImages"]!.AsArray().Count==2,"duplicate food");
                Check(File.ReadAllText(target.ResourcePath(target.Document["foodImages"]![1]!["res"]!.ToString()))=="borrowed","food file missing");
            }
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
            var life=plans.Switch(new RoleSettings(),"life");
            var noMeals=plans.SetModule(life,"meals",false).Effective(pack);
            Check(!noMeals.Feed&&!noMeals.AutoFeed&&!noMeals.Forage,"hidden meals still running");
            var watching=(life with{MouseEvents=true,Move=false}).Effective(pack);
            Check(!watching.MouseEvents&&!watching.MouseFollow&&watching.WatchCursor,"no background mouse reactions");
            var following=(life with{MouseFollow=true}).Effective(pack);
            Check(following.MouseEvents&&following.MouseLeft&&following.MouseRight,"follow includes buttons");
            var gaze=new CursorInterest();
            Check(gaze.Observe(new Point(1,1),0,120,life,.5)&&!gaze.Observe(new Point(3,5),4000,120,life,.5),"tiny jitter cannot sustain gaze");
            Check(!gaze.Observe(new Point(450,5),4500,120,life,.5)&&gaze.Observe(new Point(510,5),8500,120,life,.5),"look away then refocus");
            Check(!plans.SetModule(following,"mouse",false).Effective(pack).MouseEvents,"mouse bindings filtered");
            Check(plans.Switch(watching,"life",true).MouseEvents,"profile restores mouse settings");
            var muted=plans.SetModule(a.Settings,"watch",false);
            Check(plans.Disabled(muted).Contains("watch_meal")&&!plans.Disabled(b.Settings).Contains("watch_meal"),"module scope");
            Check(before==File.ReadAllText(source.ResourcePath("modes.jsonc")),"export mutated source");
            Console.WriteLine("Role isolation, settings links and four sharing combinations passed.");
        }finally{sample.Delete(true);}
    }
}
