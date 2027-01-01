using CakePet.Core;

internal static class WorkspaceTests
{
    private static void Check(bool condition,string message)
    {
        if(!condition)throw new Exception(message);
    }

    public static void Run(string temp,string bundled)
    {
        var catalog=new RoleCatalog();
        PackEntry Pack(string label)=>new(Guid.NewGuid(),label,Guid.NewGuid().ToString("N"));
        var shared=Pack("共享");
        catalog.Packs.Add(shared);
        var first=catalog.AddRole(shared.Id,"我的角色","团");
        var other=catalog.AddRole(shared.Id,"其他角色","酥");
        var third=catalog.AddRole(shared.Id,"第三个");
        var copy=Pack("副本");
        catalog.RegisterForRole(copy,first.Id);
        Check(catalog.Roles[0]==(first with{PackId=copy.Id}),"fork changed role settings or identity");
        Check(catalog.Roles[1]==other&&catalog.Roles[2]==third,"fork affected other roles");
        var path=Path.Combine(temp,"roles.json");
        catalog.Save(path);
        var reload=RoleCatalog.Load(path);
        Check(reload.Roles.Count(r=>r.PackId==copy.Id)==1&&reload.Roles[0].ShortName=="团","fork did not persist");
        try{catalog.RegisterForRole(Pack("missing"),Guid.NewGuid());throw new Exception("missing role accepted");}
        catch(InvalidDataException){}
        Check(catalog.Packs.Count==2,"failed fork left a pack");

        // Never publish to the checked-in sample package.
        using var fixture=new PackageDraft(bundled);
        var src=fixture.Root;
        var old=File.ReadAllText(Path.Combine(src,"modes.jsonc"));
        string abandoned;
        using(var edit=new PackageDraft(src))
        {
            var editor=new PackageEditor(edit.Root);
            abandoned=edit.Root;editor.Document["name"]="草稿";editor.Save();
            File.WriteAllText(Path.Combine(edit.Root,"test.txt"),"draft");
            Check(!File.Exists(Path.Combine(src,"test.txt"))&&File.ReadAllText(Path.Combine(src,"modes.jsonc"))==old,"draft leaked");
        }
        Check(!Directory.Exists(abandoned),"draft retained after closing");
        using(var edit=new PackageDraft(src))
        {
            var editor=new PackageEditor(edit.Root);
            editor.NewFolder("","空目录");editor.Document["name"]="已更新";editor.Save();
            edit.Overwrite();
            Check(Directory.Exists(Path.Combine(src,"空目录"))&&RolePackage.Load(src).Name=="已更新","overwrite incomplete");
            editor.Document["name"]="再次更新";editor.Save();edit.Overwrite();
            File.AppendAllText(Path.Combine(src,"modes.jsonc"),"\n ");
            try{edit.Overwrite();throw new Exception("stale draft overwrote external edits");}
            catch(IOException){}
            Check(RolePackage.Load(src).Name=="再次更新","conflict damaged pack");
        }

        var rigRoot=Path.GetFullPath(Path.Combine(bundled,"..","baishu-rig"));
        if(!Directory.Exists(rigRoot))return;
        MealTests.Run(rigRoot,bundled);
        using(var images=new PackageDraft(rigRoot))
        {
            var editor=new PackageEditor(images.Root);
            foreach(string name in CatTemplates.Names)
            {
                CatTemplates.Apply(editor.Document["appearance"]!.AsObject(),name);
                CatTemplates.SelectStill(editor.Document,name,images.Root);
                var pack=editor.Preview();
                var preview=new PreviewPlayer(pack,"summoned");
                var frame=preview.Cursor!.Current;
                var pose=pack.CatAt(frame);
                Check(pose is {HasBody:true}&&pose.Has("outing")&&pose.Joint(29).X>0,name+" missing portrait");
                var transition=new CatTransition();
                preview.Advance(3000);
                Check(ReferenceEquals(pose,transition.Sample(pack,preview.Cursor!,3000)),name+" portrait not cacheable");
            }
            var frames=editor.Frames("外出");
            frames.Add(frames[0]!.DeepClone());
            Check(editor.Preview().Modes["外出"].Frames.Count==2,"custom sequence replaced");
            frames.RemoveAt(1);
            File.WriteAllText(Path.Combine(images.Root,frames[0]!["res"]!.ToString()),"custom");
            Check(!RolePackage.IsSkeletal(editor.Preview().Modes["外出"]),"user artwork replaced");
        }
        using var rig=new PackageDraft(rigRoot);
        var source=new PackageEditor(rig.Root);
        var originalBindings=source.Functions.ToJsonString();
        var target=new PackageEditor(src);
        var oldStandby=target.Mode("静坐").ToJsonString();
        var oldBindings=target.Functions.ToJsonString();
        Check(!target.Preview().HasSkeletalAppearance,"sample clips treated as a configured appearance");
        target.AddCatAppearance(source,"糯米团");
        var result=target.Save();
        Check(result.HasSkeletalAppearance&&target.Mode("静坐").ToJsonString()==oldStandby&&target.Functions.ToJsonString()==oldBindings,"adding appearance replaced animations or bindings");
        Check(result.IsPlayable("静坐-2")&&RolePackage.IsSkeletal(result.Modes["静坐-2"]),"imported pose not usable");
        source.Document["appearance"]!["skeletonEnabled"]=false;
        var off=source.Save();
        Check(off.HasSkeletalAppearance&&!off.SkeletonEnabled&&off.PlayableModes.SequenceEqual(new[]{"外出"}),"disabled skeleton still playing");
        Check(off.Warnings.Count==0&&source.Functions.ToJsonString()==originalBindings&&off.Authored!=null,"disabled skeleton affected bindings");
        Check(new RoleRuntime(off).Animation.Mode.Id=="外出"&&new PreviewPlayer(off,"preview").Cursor?.Mode.Id=="外出","missing static fallback");
        source.Document["appearance"]!["skeletonEnabled"]=true;
        var on=source.Save();
        Check(on.IsPlayable("静坐")&&source.Functions.ToJsonString()==originalBindings,"re-enable lost bindings");
        Console.WriteLine("Role workspace tests passed.");
    }
}
