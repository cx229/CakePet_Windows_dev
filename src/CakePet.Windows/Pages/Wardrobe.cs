using CakePet.Core;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;


namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private string originalRoot;
    private static string LibraryRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CakePet","Looks");
    private string LibraryKey=>role==null?originalRoot:Path.Combine(LibraryRoot,"roles",role.Current().Id.ToString("N"));
    private AppearanceLibrary Library()=>new(LibraryRoot,LibraryKey);
    private int appearanceTab;
    private string? appearanceClip;
    private bool appearancePaused;
    private long appearancePosition;
    private bool appearanceMirror,appearanceBones;
    private double viewScale=1,viewX,viewY;

    private void SaveLook(JsonObject current)
    {
        var lib=Library();
        var name=AskName("保存为新形象","形象名称",CatProfiles.Display(AppearanceLibrary.Name(current))+" 副本");
        if(name==null)return;
        if(lib.Personal.ContainsKey(name)&&Notice.Show($"将更新「{name}」的形象模板。","更新形象",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        StoreLook(lib,name,current);
        Notice.Toast("已保存到我的形象");
    }

    private void Looks(JsonObject current)
    {
        var lib=SessionLibrary();
        var pack=editor.Preview();
        var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").Select(m=>pack.CatAt(m.Frames[0])).FirstOrDefault(x=>x?.HasBody==true);
        if(pose==null)return;
        var dialog=EditorDialog("更换形象",960,650);
        var root=new DockPanel{Margin=new Thickness(16,0,16,16)};dialog.Content=root;
        var side=new DockPanel{Width=254,Margin=new Thickness(12,0,0,0)};
        DockPanel.SetDock(side,Dock.Right);root.Children.Add(side);
        var list=new DockPanel();root.Children.Add(list);
        var header=new WrapPanel{Margin=new Thickness(0,0,0,9)};
        DockPanel.SetDock(header,Dock.Top);list.Children.Add(header);
        var filter=new ComboBox{ItemsSource=new[]{"全部","最近使用","我的形象","内置形象","收藏","本包草稿","已归档"},SelectedIndex=0,Width=115,Margin=new Thickness(0,0,8,0)};
        header.Children.Add(filter);
        var search=new TextBox{Width=170};header.Children.Add(Ui.Search(search,"搜索形象"));
        var cards=new WrapPanel();list.Children.Add(new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var preview=new Image{Height=230,Stretch=Stretch.Uniform};
        var label=Ui.CompactText("",15);label.TextAlignment=TextAlignment.Center;
        var portrait=new Border{Background=CakeArt.Wash("StageStart","StageEnd"),CornerRadius=new CornerRadius(18),
            Child=new Grid{Children={CakeArt.Sparkles(),preview}},Margin=new Thickness(2,0,2,10)};
        var details=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={portrait,label}};
        var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,10,0,0)};
        var accept=Ui.Button(lib.Modified(current)?"覆盖当前形象":"应用形象",()=>dialog.DialogResult=true,true);
        buttons.Children.Add(Ui.Light("取消",()=>dialog.DialogResult=false));buttons.Children.Add(accept);
        DockPanel.SetDock(buttons,Dock.Bottom);side.Children.Add(buttons);
        side.Children.Add(new ScrollViewer{Content=details,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        string active=AppearanceLibrary.Name(current),selected=active;
        var cleared=new HashSet<string>();
        var cache=new Dictionary<string,BitmapSource>();
        JsonObject Resolve(string name)
        {
            if(!cleared.Contains(name))
            {
                if(name==active&&filter.SelectedIndex!=5)return current.DeepClone().AsObject();
                if(lib.Drafts[name] is JsonObject draft)return draft.DeepClone().AsObject();
            }
            return lib.Original(name);
        }
        var source=Resolve(active);
        void Delete(string name)
        {
            if(Notice.Show($"删除「{name}」在此素材包中的草稿？","删除草稿",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            lib.Drafts.Remove(name);lookChanges[name]=null;RememberEdit();cleared.Add(name);cache.Clear();
            if(selected==name)filter.SelectedIndex=0;
            Refresh();
        }
        void Archive(string name)
        {
            var preferences=Library();
            if(!preferences.Personal.ContainsKey(name))return;
            bool restore=preferences.Archived.Remove(name);
            if(!restore)preferences.Archived[name]=true;
            preferences.Save();
            lib=SessionLibrary();
            Refresh();
            Notice.Toast(restore?"已恢复到我的形象":"已移至「已归档」");
        }
        void Refresh()
        {
            cards.Children.Clear();
            IEnumerable<string> names=filter.SelectedIndex switch
            {
                1=>lib.Recent.OrderByDescending(x=>x.Value?.GetValue<long>()).Select(x=>x.Key),
                2=>lib.Personal.Select(x=>x.Key),3=>CatTemplates.Names,
                4=>lib.Favorites.Select(x=>x.Key),5=>lib.Drafts.Select(x=>x.Key),
                6=>lib.Archived.Select(x=>x.Key),
                _=>CatTemplates.Names.Concat(lib.Personal.Select(x=>x.Key))
            };
            if(filter.SelectedIndex is not (5 or 6))names=names.Where(n=>!lib.Archived.ContainsKey(n));
            var visible=names.Distinct().Where(n=>CatProfiles.Display(n).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)||n.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
            if(!visible.Contains(selected))selected=visible.FirstOrDefault()??"";
            if(selected=="")
            {
                cards.Children.Add(Ui.Text("没有匹配的形象",13,true));
                preview.Source=null;label.Text="";accept.IsEnabled=false;return;
            }
            source=Resolve(selected);
            preview.Source=DrawCat(pose,JsonSerializer.SerializeToElement(source),pack,420);
            label.Text=CatProfiles.Display(selected);accept.IsEnabled=!AppearanceLibrary.Same(current,source);
            foreach(var name in visible)
            {
                var image=new Image{Height=97,Margin=new Thickness(0,9,0,0)};
                var key=name+"|"+filter.SelectedIndex;
                image.Loaded+=(_,_)=>Safe(()=>{
                    if(!cache.TryGetValue(key,out var icon))
                        cache[key]=icon=DrawCat(pose,JsonSerializer.SerializeToElement(Resolve(name)),pack,184);
                    image.Source=icon;
                });
                var tile=Ui.PreviewTile(image,CatProfiles.Display(name),130,()=>Safe(()=>{selected=name;Refresh();}),
                    lib.Personal.ContainsKey(name)?"我的形象":"内置形象");
                Ui.SelectTile(tile,name==selected);
                var container=new Grid{Children={tile}};
                var star=Ui.Light(lib.Favorites.ContainsKey(name)?"★":"☆",()=>Safe(()=>{
                    if(!lib.Favorites.Remove(name))lib.Favorites[name]=true;
                    var preferences=Library();
                    if(lib.Favorites.ContainsKey(name))preferences.Favorites[name]=true;
                    else preferences.Favorites.Remove(name);
                    preferences.Save();Refresh();
                }));
                star.FontSize=18;star.Foreground=Ui.Brush(lib.Favorites.ContainsKey(name)?"ApricotInk":"Muted");
                star.Background=Ui.Brush(lib.Favorites.ContainsKey(name)?"Apricot":"Surface");
                star.ToolTip=lib.Favorites.ContainsKey(name)?"取消收藏":"收藏";
                star.Margin=new Thickness(6);star.Padding=new Thickness(4,1,4,1);
                star.HorizontalAlignment=HorizontalAlignment.Right;star.VerticalAlignment=VerticalAlignment.Top;
                container.Children.Add(star);
                var actions=new List<(string Label,Action Run)>();
                if(lib.Drafts.ContainsKey(name))actions.Add(("删除草稿",()=>Safe(()=>Delete(name))));
                if(lib.Personal.ContainsKey(name))
                    actions.Add((lib.Archived.ContainsKey(name)?"恢复到我的形象":"归档形象",()=>Safe(()=>Archive(name))));
                if(actions.Count>0)
                {
                    var more=Ui.More(actions.ToArray());
                    more.HorizontalAlignment=HorizontalAlignment.Left;more.VerticalAlignment=VerticalAlignment.Top;more.Margin=new Thickness(5);
                    container.Children.Add(more);
                }
                cards.Children.Add(container);
            }
        }
        filter.SelectionChanged+=(_,_)=>Safe(Refresh);search.TextChanged+=(_,_)=>Safe(Refresh);
        Refresh();
        if(dialog.ShowDialog()!=true||!accept.IsEnabled)return;
        if(active!=selected&&!cleared.Contains(active))lookChanges[active]=current.DeepClone();
        if(!lib.Drafts.ContainsKey(selected))RestoreExtras(lib,selected,source);
        if(editor.Modes["外出"]?["frames"]!=null)EnsureFiles();
        lib.Apply(editor,source,selected,false);
        recentChanges[selected]=lib.Recent[selected]?.DeepClone();
        thumbnailCache.Clear();RememberEdit();BaiSuAppearance();
    }

    private void StoreLook(AppearanceLibrary library,string name,JsonObject form)
    {
        string? old=library.Bundles[name]?.ToString();
        if(form["attachments"] is JsonArray {Count:>0}||PackageAssets.CustomFoods(form).Any())
        {
            string id=Guid.NewGuid().ToString("N");
            WriteBundle(Path.Combine(LibraryRoot,id+".zip"),form);
            library.Bundles[name]=id;
        }
        else library.Bundles.Remove(name);
        library.SaveAs(name,form);
        if(Guid.TryParseExact(old,"N",out _))
            try{File.Delete(Path.Combine(LibraryRoot,old+".zip"));}catch(IOException){}
    }

    private void RestoreExtras(AppearanceLibrary library,string name,JsonObject form)
    {
        string? id=library.Bundles[name]?.ToString();
        if(!Guid.TryParseExact(id,"N",out _))return;
        var dir=Directory.CreateTempSubdirectory("CakePet-wear-");
        try
        {
            ArchiveIO.Extract(Path.Combine(LibraryRoot,id+".zip"),dir.FullName);
            var package=new PackageEditor(dir.FullName);
            var extracted=package.Document["appearance"]!.AsObject();
            EnsureFiles();CopyExtras(extracted,package,editor);
            form["attachments"]=extracted["attachments"]?.DeepClone();
        }
        finally{dir.Delete(true);}
    }

    private void WriteBundle(string path,JsonObject form)
    {
        var data=AppearanceLibrary.Snapshot(form);
        var temp=Directory.CreateTempSubdirectory("CakePet-look-");
        try
        {
            File.WriteAllText(Path.Combine(temp.FullName,"modes.jsonc"),"{}");
            var output=new PackageEditor(temp.FullName);
            CopyExtras(data,editor,output);
            PackageAssets.CopyFoodChoices(data,editor,output);
            output.Document["appearance"]=data;
            output.Document["format"]="cakepet.look/1";
            output.Document["authors"]=editor.Document["authors"]?.DeepClone()??new JsonArray();
            ArchiveIO.Write(Path.Combine(temp.FullName,"modes.jsonc"),output.Document.ToJsonString());
            ArchiveIO.Zip(path,zip=>ArchiveIO.Tree(zip,temp.FullName,""));
        }
        finally{temp.Delete(true);}
    }

    private static void CopyExtras(JsonObject data,PackageEditor source,PackageEditor target)
    {
        if(data["attachments"] is not JsonArray items)return;
        var clips=new Dictionary<string,string>();
        foreach(var item in items.OfType<JsonObject>())
        {
            if(item["res"]?.ToString() is string res)item["res"]=target.CopyImageFrom(source.Root,res,"装扮");
            if(item["clip"]?.ToString() is string clip)
            {
                if(!clips.TryGetValue(clip,out var copied))clips[clip]=copied=target.ImportAnimation(source,clip,"装扮");
                item["clip"]=copied;
            }
        }
    }
}
