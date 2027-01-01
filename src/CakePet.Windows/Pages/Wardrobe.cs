using CakePet.Core;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private readonly string originalRoot;
    private static string LibraryRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CakePet","Looks");
    private AppearanceLibrary Library()=>new(LibraryRoot,originalRoot);
    private int appearanceTab;
    private string? appearanceClip;
    private bool appearancePaused;
    private int appearanceFrame;

    private void ReplaceAppearance(JsonObject next)
    {
        editor.Document["appearance"]=next;
        thumbnailCache.Clear();Changed();BaiSuAppearance();
    }

    private void SaveLook(JsonObject current)
    {
        var lib=Library();
        var name=AskName("保存为新形象","形象名称",AppearanceLibrary.Name(current)+" 副本");
        if(name==null)return;
        if(lib.Personal.ContainsKey(name)&&Notice.Show($"将更新「{name}」的形象模板。","更新形象",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        StoreLook(lib,name,current);
        Notice.Toast("已保存到我的形象");
    }

    private void Looks(JsonObject current,bool borrow)
    {
        var lib=Library();
        var pack=editor.Preview();
        var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").Select(m=>pack.CatAt(m.Frames[0])).FirstOrDefault(x=>x?.HasBody==true);
        if(pose==null)return;
        var dialog=EditorDialog(borrow?"借用形象特征":"更换形象",960,650);
        var root=new DockPanel{Margin=new Thickness(16,0,16,16)};dialog.Content=root;
        var side=new DockPanel{Width=254,Margin=new Thickness(12,0,0,0)};
        DockPanel.SetDock(side,Dock.Right);root.Children.Add(side);
        var list=new DockPanel();root.Children.Add(list);
        var header=new WrapPanel{Margin=new Thickness(0,0,0,9)};
        DockPanel.SetDock(header,Dock.Top);list.Children.Add(header);
        var filter=new ComboBox{ItemsSource=new[]{"全部","最近使用","我的形象","内置形象","收藏","本包草稿"},SelectedIndex=0,Width=115,Margin=new Thickness(0,0,8,0)};
        header.Children.Add(filter);
        var search=new TextBox{Width=170};header.Children.Add(Ui.Search(search,"搜索形象"));
        var cards=new WrapPanel();list.Children.Add(new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var preview=new Image{Height=borrow?155:230};
        var label=Ui.Text("",14);var details=new StackPanel();details.Children.Add(preview);details.Children.Add(label);
        var buttons=new WrapPanel{Margin=new Thickness(0,10,0,0)};
        var accept=Ui.Button(borrow?"借用所选特征":"应用形象",()=>dialog.DialogResult=true,true);
        buttons.Children.Add(Ui.Light("取消",()=>dialog.DialogResult=false));buttons.Children.Add(accept);
        DockPanel.SetDock(buttons,Dock.Bottom);side.Children.Add(buttons);
        side.Children.Add(new ScrollViewer{Content=details,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var selected=AppearanceLibrary.Name(current);

        bool original=false;
        var source=current.DeepClone().AsObject();
        var cache=new Dictionary<string,BitmapSource>();
        JsonObject Resolve(string name,bool clean=false)
        {
            if(!clean)
            {
                if(name==AppearanceLibrary.Name(current)&&filter.SelectedIndex!=5)return current.DeepClone().AsObject();
                if(lib.Drafts[name] is JsonObject draft)return draft.DeepClone().AsObject();
            }
            if(lib.Personal[name] is JsonObject saved)return saved.DeepClone().AsObject();
            return AppearanceLibrary.Builtin(CatTemplates.Names.Contains(name)?name:"白酥");
        }
        var selectedParts=new HashSet<int>();
        JsonObject Result()=>borrow?AppearanceLibrary.Borrow(current,source,selectedParts):source.DeepClone().AsObject();
        void Show()
        {
            var data=Result();
            preview.Source=DrawCat(pose,JsonSerializer.SerializeToElement(data),pack,360);
            label.Text=selected+(original?" · 原版":lib.Drafts.ContainsKey(selected)?" · 草稿":"");
            accept.IsEnabled=!borrow||selectedParts.Count>0;
        }
        void Select(string name,bool clean=false)
        {
            selected=name;original=clean;source=Resolve(name,clean);Show();
        }
        void Refresh()
        {
            cards.Children.Clear();
            IEnumerable<string> names=filter.SelectedIndex switch
            {
                1=>lib.Recent.OrderByDescending(x=>x.Value?.GetValue<long>()).Select(x=>x.Key),
                2=>lib.Personal.Select(x=>x.Key),3=>CatTemplates.Names,
                4=>lib.Favorites.Select(x=>x.Key),5=>lib.Drafts.Select(x=>x.Key),
                _=>CatTemplates.Names.Concat(lib.Personal.Select(x=>x.Key))
            };
            foreach(var name in names.Distinct().Where(n=>n.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)))
            {
                var tile=Ui.Light("",()=>Safe(()=>{Select(name);Refresh();}));
                tile.Width=124;tile.Margin=new Thickness(3);tile.Padding=new Thickness(4);
                var stack=new StackPanel{Width=108};
                var image=new Image{Height=86};
                image.Loaded+=(_,_)=>Safe(()=>{
                    var key=name+"|"+filter.SelectedIndex;
                    if(!cache.TryGetValue(key,out var icon))
                        cache[key]=icon=DrawCat(pose,JsonSerializer.SerializeToElement(Resolve(name)),pack,156);
                    image.Source=icon;
                });
                stack.Children.Add(image);
                stack.Children.Add(Ui.CompactText(name,13));
                stack.Children.Add(Ui.CompactText((lib.Favorites.ContainsKey(name)?"★  ":"")+
                    (lib.Personal.ContainsKey(name)?"我的形象":"内置形象")+(lib.Drafts.ContainsKey(name)?" · 草稿":""),11,true));
                tile.Content=stack;tile.ToolTip=name;
                if(name==selected)tile.Background=Ui.Brush("AccentSoft");
                cards.Children.Add(tile);
            }
            if(cards.Children.Count==0)cards.Children.Add(Ui.Text("没有匹配的形象",13,true));
        }
        if(borrow)
        {
            for(int i=0;i<AppearanceLibrary.Parts.Length;i++)
            {
                int n=i;var check=new CheckBox{Content=AppearanceLibrary.Parts[i].Name,Margin=new Thickness(2,5,2,5)};
                check.Click+=(_,_)=>{if(check.IsChecked==true)selectedParts.Add(n);else selectedParts.Remove(n);Show();};
                details.Children.Add(check);
            }
        }
        else
        {
            var row=new WrapPanel{Margin=new Thickness(0,12,0,8)};
            row.Children.Add(Ui.Light("收藏 / 取消",()=>Safe(()=>{
                if(!lib.Favorites.Remove(selected))lib.Favorites[selected]=true;
                lib.Save();Refresh();
            })));
            row.Children.Add(Ui.Light("查看原版",()=>Select(selected,true)));
            row.Children.Add(Ui.Light("继续编辑",()=>Select(selected)));
            row.Children.Add(Ui.Light("删除草稿",()=>Safe(()=>{
                if(!lib.Drafts.ContainsKey(selected)){Notice.Toast("该形象没有草稿");return;}
                if(Notice.Show("删除「"+selected+"」在此素材包中的草稿？","删除草稿",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                lib.Drafts.Remove(selected);lib.Save();cache.Clear();Select(selected,true);Refresh();
            })));
            details.Children.Add(row);
            details.Children.Add(Ui.Text("试穿只在这里预览。应用后可在素材包中继续编辑。",12,true));
        }
        filter.SelectionChanged+=(_,_)=>Refresh();search.TextChanged+=(_,_)=>Refresh();
        Show();Refresh();
        if(dialog.ShowDialog()!=true)return;
        var result=Result();
        if(!borrow)
        {
            if(AppearanceLibrary.Name(current)!=selected)lib.Remember(current);
            if(original)lib.Drafts.Remove(selected);
            if(original||!lib.Drafts.ContainsKey(selected))RestoreExtras(lib,selected,result);
            lib.Apply(editor,result,selected);
            result=editor.Document["appearance"]!.AsObject();
            editor.Document.Remove("appearance");
        }
        else if(selectedParts.Contains(7)&&(original||!lib.Drafts.ContainsKey(selected)))RestoreExtras(lib,selected,result);
        ReplaceAppearance(result);
    }

    private void ExportLook(JsonObject form)
    {
        var save=new SaveFileDialog{Filter="CakePet 形象|*.cakepetlook",FileName="CakePet.cakepetlook"};
        if(save.ShowDialog(Window.GetWindow(this))!=true)return;
        WriteBundle(save.FileName,form);
        Notice.Toast("已导出形象");
    }

    private void StoreLook(AppearanceLibrary library,string name,JsonObject form)
    {
        string? old=library.Bundles[name]?.ToString();
        if(form["attachments"] is JsonArray {Count:>0})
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
            CopyExtras(extracted,package,editor);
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
            output.Document["appearance"]=data;
            output.Document["format"]="cakepet.look/1";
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
    private void ImportLook(JsonObject current)
    {
        var open=new OpenFileDialog{Filter="CakePet 形象|*.cakepetlook"};
        if(open.ShowDialog(Window.GetWindow(this))!=true)return;
        var temp=Directory.CreateTempSubdirectory("CakePet-look-");
        try
        {
            ArchiveIO.Extract(open.FileName,temp.FullName);
            var source=new PackageEditor(temp.FullName);
            if(source.Document["format"]?.ToString()!="cakepet.look/1"||source.Document["appearance"] is not JsonObject form||
                form["model"]?.ToString()!=CatPose.Renderer)throw new InvalidDataException("无法读取猫形象。");
            var name=AskName("导入形象","形象名称",AppearanceLibrary.Name(form)+" 导入");
            if(name==null)return;
            var lib=Library();
            if(lib.Personal.ContainsKey(name)||CatTemplates.Names.Contains(name))throw new InvalidDataException("形象名称已存在。");
            lib.Remember(current);
            var data=AppearanceLibrary.Snapshot(form);data["skinName"]=name;
            CopyExtras(data,source,editor);
            StoreLook(lib,name,data);lib.Apply(editor,data,name);
            thumbnailCache.Clear();Changed();BaiSuAppearance();Notice.Toast("已导入形象");
        }
        finally{temp.Delete(true);}
    }
}
