using System.IO;
using System.Windows;
using System.Windows.Controls;
using CakePet.Core;
namespace CakePet.Windows;

internal sealed partial class Launcher
{
    private void ForgetPackImages(string root)
    {
        foreach(var key in packages.Keys.Where(k=>k==root||k.StartsWith(root+"|",StringComparison.Ordinal)).ToArray())
            if(packages.Remove(key,out var old))old.Images.Clear();
    }
    private (RolePackage Pack,WpfImageCache Images) GetRolePreview(RoleEntry entry)
    {
        if(string.IsNullOrEmpty(entry.Look))return GetPack(entry.PackId);
        var root=storage.Resolve(FindPack(entry.PackId)!);var key=root+"|"+entry.Id;
        if(!packages.TryGetValue(key,out var pair)){
            var model=RoleLook.Load(root,entry,storage.Extras(entry));
            packages[key]=pair=(model,new WpfImageCache(model));
        }
        return pair;
    }
    private async Task SaveRoleAppearance(Guid id,PackageEditor edit,string patch)
    {
        await commandTail;await WaitForPendingSave();
        var before=FindRole(id)??throw new InvalidDataException("角色已不存在。");
        var root=storage.Resolve(FindPack(before.PackId)!);
        var assets=Guid.NewGuid();var dir=storage.LookFolder(assets);
        var copied=patch.Length>0&&RoleLook.SaveExtras(new PackageEditor(root),edit,dir);
        var next=before with{Look=patch,LookAssets=copied?assets:null};
        RoleLook.Load(root,next,storage.Extras(next),WpfImageCache.IsReadable);
        catalog.Update(next);dirty=true;commandRevision++;saveTimer.Stop();
        try{await SaveStrictAsync();}
        catch{
            if(FindRole(id) is {} r)catalog.Update(r with{Look=before.Look,LookAssets=before.LookAssets});
            QueueSave();throw;
        }
        if(packages.Remove(root+"|"+id,out var cache))cache.Images.Clear();
        if(before.LookAssets is Guid old&&!catalog.Roles.Any(r=>r.LookAssets==old)){
            var folder=storage.LookFolder(old);
            try{if(Directory.Exists(folder))Directory.Delete(folder,true);}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){System.Diagnostics.Trace.TraceWarning(e.Message);}
        }
        if(dirty)saveTimer.Start();
    }
    private void ExportCharacter(Guid id)
    {
        if(FindRole(id) is not {} entry||FindPack(entry.PackId) is not {} pack)return;
        var root=storage.Resolve(pack);
        var manifest=ArchiveIO.Read(Path.Combine(root,"modes.jsonc"));
        var dialog=new PackageEditorPage.InlineEditorDialog(launcherLayers,"导出角色 · "+entry.Name){PreferredWidth=578,Compact=true};
        var body=new StackPanel{Margin=new Thickness(18,0,18,14)};
        body.Children.Add(Ui.Caption("导出形象","选择新素材包的初始形象，之后仍可继续编辑。"));
        var options=new Grid{Margin=new Thickness(0,10,0,10)};
        options.ColumnDefinitions.Add(new ColumnDefinition());options.ColumnDefinitions.Add(new ColumnDefinition());
        RadioButton Option(string label,(RolePackage Pack,WpfImageCache Images) pair,int index){
            var art=TemplateArt.Preview(pair.Pack,pair.Images);
            var choice=new RadioButton{GroupName="export-look",IsChecked=index==0,Content=label,HorizontalAlignment=HorizontalAlignment.Center};
            var card=Ui.Card(new StackPanel{Children={new Image{Source=art,Height=105,Margin=new Thickness(0,0,0,8)},choice}});
            card.Background=Ui.Brush(index==0?"AccentSoft":"Surface");
            choice.Checked+=(_,_)=>card.Background=Ui.Brush("AccentSoft");
            choice.Unchecked+=(_,_)=>card.Background=Ui.Brush("Surface");
            card.MouseLeftButtonUp+=(_,_)=>choice.IsChecked=true;
            card.Margin=new Thickness(4);Grid.SetColumn(card,index);options.Children.Add(card);return choice;
        }
        var personal=Option("当前角色形象",GetRolePreview(entry),0);Option("素材包原始形象",GetPack(entry.PackId),1);
        body.Children.Add(options);
        var compatibility=Ui.Text("",12,true);compatibility.TextWrapping=TextWrapping.Wrap;
        void ShowCapabilities(){
            var model=personal.IsChecked==true?GetRolePreview(entry).Pack:GetPack(entry.PackId).Pack;
            compatibility.Text=model.Capabilities.Summary;
            compatibility.ToolTip=string.Join("\n",model.Capabilities.Issues);
        }
        personal.Checked+=(_,_)=>ShowCapabilities();personal.Unchecked+=(_,_)=>ShowCapabilities();
        ShowCapabilities();body.Children.Add(compatibility);
        var settings=new CheckBox{Content="附带当前玩法方案和角色设置",IsChecked=true,Margin=new Thickness(4,6,4,4)};
        body.Children.Add(settings);body.Children.Add(Ui.Text("接收者可以选择是否使用。显示器、活动边界和召唤数量不会导出。",12,true));
        TextBox Field(string label,string text){
            var box=new TextBox{Text=text,MinWidth=265,MaxWidth=320,MinHeight=30,Margin=new Thickness(4)};
            body.Children.Add(Ui.Pair(Ui.Text(label,14),box));return box;
        }
        var name=Field("素材包名称",entry.Name);var author=Field("追加作者（可选）","");
        var note=Field("简介",manifest["note"]?.ToString()??"");note.AcceptsReturn=true;note.TextWrapping=TextWrapping.Wrap;note.MaxHeight=74;note.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        actions.Children.Add(Ui.Light("取消",()=>dialog.DialogResult=false));
        actions.Children.Add(Ui.Button("导出素材包",async ()=>{
            var title=name.Text.Trim();if(title.Length==0){name.Focus();return;}
            var filename=string.Concat(title.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
            var output=ChooseSave(filename+"-1.30.zip","角色素材包|*.zip");if(output==null)return;
            var who=author.Text;var intro=note.Text;bool custom=personal.IsChecked==true,include=settings.IsChecked==true;
            var extras=storage.Extras(entry);
            dialog.Busy=true;
            try{
                await Task.Run(()=>RoleLook.Export(root,entry,extras,output,title,who,intro,custom,include));
                dialog.Busy=false;dialog.DialogResult=true;Notice.Toast("已导出角色素材包");
            }catch(Exception e){dialog.Busy=false;ShowMessage(e.Message,"导出角色");}
        },true));
        body.Children.Add(actions);dialog.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dialog.ShowDialog();
    }
}
