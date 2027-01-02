using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CakePet.Core;
using CakePet.Windows.CursorRig;
using Microsoft.Win32;

namespace CakePet.Windows;

internal static class TemplateArt
{
    private static readonly Dictionary<string,BitmapSource> images=new();
    internal static BitmapSource? Cat(RolePackage pack,string name)
    {
        if(images.TryGetValue(name,out var prior))return prior;
        var frame=pack.Modes.GetValueOrDefault("静坐")?.Frames.FirstOrDefault();
        if(frame==null||pack.CatAt(frame) is not {} pose)return null;
        var data=new JsonObject();CatTemplates.Apply(data,name);
        using var form=JsonDocument.Parse(data.ToJsonString());
        const int size=192;
        var pixels=CatSurface.Draw(pose,form.RootElement,size,1,false,pack);
        var result=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,pixels,size*4);
        result.Freeze();return images[name]=result;
    }

    internal static ImageSource? Preview(RolePackage pack,WpfImageCache cache)
    {
        var frame=new PreviewPlayer(pack,"preview",false).Cursor?.Current;
        return frame==null?null:cache.Get(frame);
    }
}

internal sealed partial class Launcher
{
    private sealed class SuggestedField:StackPanel
    {
        private readonly TextBox input=new(){MinHeight=34,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=60};
        private readonly TextBlock suggestion=Ui.CompactText("",14,true);
        public string Override=>input.Text.Trim();
        public string Value=>string.IsNullOrWhiteSpace(input.Text)?suggestion.Text:input.Text.Trim();
        public void Suggest(string value)=>suggestion.Text=value;
        public SuggestedField(string label,double width)
        {
            Width=width;Margin=new Thickness(0,0,12,0);
            Children.Add(Ui.Text(label,12,true));
            var grid=new Grid{Margin=new Thickness(0,4,0,0)};
            suggestion.IsHitTestVisible=false;suggestion.Margin=new Thickness(10,0,8,0);
            suggestion.VerticalAlignment=VerticalAlignment.Center;
            input.TextChanged+=(_,_)=>suggestion.Visibility=string.IsNullOrWhiteSpace(input.Text)?Visibility.Visible:Visibility.Hidden;
            grid.Children.Add(input);grid.Children.Add(suggestion);Children.Add(grid);
        }
    }

    private sealed record Source(string Root,string Name,string ShortName,string? Preset=null,Guid? PackId=null);
    private static string PackKey(PackEntry pack)=>pack.Id.ToString("N");
    private static List<string> Sources(RoleCatalog data,bool templates)
    {
        var available=templates?new List<string>():data.Packs.Select(PackKey).ToList();
        available.AddRange(CatTemplates.Names.Where(n=>templates||!data.Packs.Any(p=>p.Builtin==n)));
        var order=templates?data.TemplateOrder:data.SourceOrder;
        return order.Intersect(available).Union(available).ToList();
    }
    private static void ApplySourceOrder(RoleCatalog data,List<string> order)
    {
        data.SourceOrder=order;
        var sorted=data.Packs.OrderBy(p=>{
            int rank=order.IndexOf(PackKey(p));return rank<0?int.MaxValue:rank;
        }).ToArray();
        data.Packs.Clear();data.Packs.AddRange(sorted);
    }
    private void MoveSource(bool templates,string from,string to)
    {
        var order=Sources(catalog,templates);
        int a=order.IndexOf(from),b=order.IndexOf(to);
        if(a<0||b<0||a==b)return;
        order.RemoveAt(a);order.Insert(b,from);
        if(templates)catalog.TemplateOrder=order;
        else ApplySourceOrder(catalog,order);
        QueueSave();RefreshCards();
    }
    private void CreateRole(Guid? selected=null)=>Safe(()=>PickSource(false,selected));
    private PackEntry? PickSource(bool creatingPack,Guid? selected=null,bool import=false)
    {
        var dialog=new PackageEditorPage.InlineEditorDialog(launcherLayers,creatingPack?"新建素材包":"创建角色"){PreferredWidth=900};
        var body=new DockPanel{Margin=new Thickness(16,0,16,16)};
        var cards=new WrapPanel();
        var hint=Ui.Text(creatingPack?"长按拖动可调整模板顺序":"长按拖动可排序，已有素材包与素材包页共用顺序。",12,true);
        hint.Margin=new Thickness(5,0,0,6);DockPanel.SetDock(hint,Dock.Top);body.Children.Add(hint);
        Button? active=null;
        var keys=new Dictionary<Button,string>();
        string format=creatingPack?"CakePet.Template":"CakePet.Source";
        void Draggable(Button tile,string key)
        {
            keys[tile]=key;
            System.Windows.Point start=default;long pressed=0;
            tile.PreviewMouseLeftButtonDown+=(_,e)=>{pressed=Environment.TickCount64;start=e.GetPosition(tile);};
            tile.PreviewMouseLeftButtonUp+=(_,_)=>pressed=0;
            tile.LostMouseCapture+=(_,_)=>pressed=0;
            tile.PreviewMouseMove+=(_,e)=>{
                if(pressed==0||e.LeftButton!=MouseButtonState.Pressed||Environment.TickCount64-pressed<280||
                    (e.GetPosition(tile)-start).Length<6)return;
                pressed=0;e.Handled=true;tile.ReleaseMouseCapture();tile.Opacity=.5;
                try{DragDrop.DoDragDrop(tile,new DataObject(format,key),DragDropEffects.Move);}
                finally{tile.Opacity=1;}
            };
            tile.AllowDrop=true;
            tile.DragOver+=(_,e)=>{
                bool valid=e.Data.GetData(format) is string source&&source!=key&&keys.ContainsValue(source);
                e.Effects=valid?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
                if(valid)tile.BorderBrush=Ui.Brush("Accent");
            };
            tile.DragLeave+=(_,_)=>Ui.SelectTile(tile,tile==active);
            tile.Drop+=(_,e)=>{
                Ui.SelectTile(tile,tile==active);e.Handled=true;
                if(e.Data.GetData(format) is not string source||source==key)return;
                var dragged=keys.FirstOrDefault(k=>k.Value==source).Key;
                if(dragged==null)return;
                int target=cards.Children.IndexOf(tile);
                MoveSource(creatingPack,source,key);
                cards.Children.Remove(dragged);cards.Children.Insert(target,dragged);
            };
        }
        var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        var name=new SuggestedField(creatingPack?"素材包名称":"角色名称",220);
        var shortName=new SuggestedField(creatingPack?"默认角色简称":"角色简称",135);
        footer.Children.Add(name);footer.Children.Add(shortName);
        var recommended=new CheckBox{Content="使用作者推荐的玩法和设置",Margin=new Thickness(4,6,4,2),Visibility=Visibility.Collapsed};
        var profile=new ComboBox{Width=162,MinHeight=32};
        var note=Ui.Text("",12,true);note.TextWrapping=TextWrapping.Wrap;
        var selection=Ui.Pair(new StackPanel{Children={Ui.Text(creatingPack?"默认玩法方案":"玩法方案",14),note}},profile);
        selection.Margin=new Thickness(4,10,4,0);selection.Visibility=Visibility.Collapsed;
        profile.SelectionChanged+=(_,_)=>note.Text=(profile.SelectedItem as BehaviorProfiles.Choice)?.Note??"";
        Source? chosen=null;PackEntry? result=null;RoleEntry? role=null;
        var summon=new CheckBox{Content="添加后召唤",IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
        if(!creatingPack)footer.Children.Add(summon);
        var cancel=Ui.Light("取消",()=>dialog.DialogResult=false);
        var confirm=Ui.Button(creatingPack?"创建素材包":"创建角色",Confirm,true);confirm.IsEnabled=false;
        foreach(var b in new[]{cancel,confirm}){b.MinWidth=80;b.MinHeight=34;b.VerticalAlignment=VerticalAlignment.Bottom;footer.Children.Add(b);}
        DockPanel.SetDock(footer,Dock.Bottom);body.Children.Add(footer);DockPanel.SetDock(recommended,Dock.Bottom);body.Children.Add(recommended);DockPanel.SetDock(selection,Dock.Bottom);body.Children.Add(selection);
        body.Children.Add(new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        dialog.Content=body;
        var imports=new List<DirectoryInfo>();
        async void Confirm()
        {
            if(chosen==null||name.Value.Length==0||dialog.Busy)return;
            try
            {
                dialog.Busy=true;
                if(creatingPack)result=await RegisterAsync(chosen.Root,name.Value,chosen.Preset,shortName:shortName.Value,defaultProfile:(profile.SelectedItem as BehaviorProfiles.Choice)?.Id);
                else
                {
                    Guid id;
                    if(chosen.PackId is Guid existing)id=existing;
                    else if(chosen.Preset==null){
                        var installed=catalog.Packs.Select(x=>x.Id).ToHashSet();
                        var imported=await RegisterAsync(chosen.Root,null);
                        if(installed.Contains(imported.Id))Notice.Toast("已复用本地素材包 · "+imported.Name);
                        id=imported.Id;chosen=chosen with{PackId=id};
                    }
                    else
                    {
                        var preset=chosen.Preset!;
                        var order=Sources(catalog,false);
                        var shared=catalog.Packs.FirstOrDefault(p=>p.Builtin==preset)
                            ??await RegisterAsync(chosen.Root,chosen.Name,preset,builtin:true);
                        var index=order.IndexOf(preset);
                        if(index>=0){order[index]=PackKey(shared);ApplySourceOrder(catalog,order);}
                        id=shared.Id;
                    }
                    if(GetPack(id).Pack.PlayableModes.Count==0)throw new InvalidDataException("素材包没有可用动画。");
                    role=catalog.AddRole(id,name.Value,shortName.Override);
                    var options=GetPack(id).Pack.Profiles;
                    var selectedProfile=(profile.SelectedItem as BehaviorProfiles.Choice)?.Id??options.DefaultId;
                    var initial=options.Switch(role.Settings,selectedProfile);
                    if(recommended.IsChecked==true&&GetPack(id).Pack.RecommendedSettings is {} fields){
                        initial=RoleLook.Recommend(initial,fields);
                        if(options.Find(initial.ProfileId)==null)initial=options.Switch(initial,options.DefaultId);
                    }
                    role=role with{Settings=initial};
                    catalog.Update(role);QueueSave();
                }
                dialog.Busy=false;dialog.DialogResult=true;
            }
            catch(Exception ex){dialog.Busy=false;ShowMessage(ex.Message,dialog.Title);}
        }
        Button Tile(string text,string note,ImageSource? art,Action click,bool plus=false)
        {
            var b=Ui.Light("",click);Ui.SelectTile(b,false);b.Width=148;b.Height=158;b.Padding=new Thickness(6);b.Margin=new Thickness(4);
            var content=new StackPanel{Width=128};
            if(plus)
            {
                var symbol=Ui.Text("＋",38);symbol.Height=94;symbol.Padding=new Thickness(0,18,0,0);
                symbol.TextAlignment=TextAlignment.Center;content.Children.Add(symbol);
            }
            else if(art==null)content.Children.Add(new TextBlock{Text="暂无预览",Height=94,TextAlignment=TextAlignment.Center,Padding=new Thickness(0,32,0,0)});
            else content.Children.Add(new Image{Source=art,Height=94,Stretch=Stretch.Uniform});
            var caption=Ui.CompactText(text,14);caption.TextAlignment=TextAlignment.Center;caption.FontWeight=FontWeights.SemiBold;
            var detail=Ui.CompactText(note,11,true);detail.TextAlignment=TextAlignment.Center;
            content.Children.Add(caption);content.Children.Add(detail);b.Content=content;b.ToolTip=text;
            cards.Children.Add(b);return b;
        }
        RoutedEventHandler? changeChoice=null;
        void Add(Source item,string tileNote,ImageSource? art,bool select,BehaviorProfiles options,JsonObject? defaults=null,PackageCapabilities? capabilities=null)
        {
            Button? b=null;
            void Select()
            {
                if(active!=null)Ui.SelectTile(active,false);
                hint.Text=capabilities is {Summary.Length:>0} ? capabilities.Summary : "长按拖动可调整顺序";
                hint.ToolTip=capabilities?.Issues.Count>0?string.Join("\n",capabilities.Issues):null;
                profile.ItemsSource=options.Choices;profile.SelectedItem=options.Find(options.DefaultId);
                recommended.Visibility=!creatingPack&&defaults!=null?Visibility.Visible:Visibility.Collapsed;
                recommended.IsChecked=!creatingPack&&defaults!=null;
                void UpdateChoice(){
                    profile.IsEnabled=recommended.IsChecked!=true;
                    profile.SelectedItem=options.Find(recommended.IsChecked==true?defaults?["ProfileId"]?.ToString():null)??options.Find(options.DefaultId);
                }
                if(changeChoice!=null)recommended.Click-=changeChoice;
                changeChoice=(_,_)=>UpdateChoice();recommended.Click+=changeChoice;UpdateChoice();
                selection.Visibility=options.Choices.Count>0?Visibility.Visible:Visibility.Collapsed;
                chosen=item;active=b!;Ui.SelectTile(active,true);
                name.Suggest(item.Name);shortName.Suggest(item.ShortName);confirm.IsEnabled=true;
                if(active.IsLoaded)active.BringIntoView();
                else active.Loaded+=(_,_)=>{if(active==b)b!.BringIntoView();};
            }
            b=Tile(item.Name,tileNote,art,Select);
            if(item.PackId is Guid id)Draggable(b,id.ToString("N"));
            else if(item.Preset!=null)Draggable(b,item.Preset);
            if(select)Select();
        }
        void Existing(PackEntry pack,bool select)
        {
            try
            {
                var (model,cache)=GetPack(pack.Id);
                Add(new(model.Root,model.Name,model.ShortName,PackId:pack.Id),pack.Builtin!=null?"共享 · 预装":model.HasSkeletalAppearance&&model.SkeletonEnabled?"骨骼形象":"动画",
                    TemplateArt.Preview(model,cache),select,model.Profiles,model.RecommendedSettings,model.Capabilities);
            }
            catch(Exception e){var tile=Tile(pack.Name,"无法读取",null,()=>{});tile.IsEnabled=false;tile.ToolTip=e.Message;}
        }
        void Imported(string root)
        {
            var model=RolePackage.Load(root,WpfImageCache.IsReadable);
            var cache=new WpfImageCache(model);
            try{Add(new(root,model.Name,model.ShortName),"导入",TemplateArt.Preview(model,cache),true,model.Profiles,model.RecommendedSettings,model.Capabilities);}
            finally{cache.Clear();}
        }
        async void ImportZip()
        {
            var picker=new OpenFileDialog{Filter="素材包 ZIP|*.zip"};
            if(picker.ShowDialog(window!)!=true)return;
            try
            {
                dialog.Busy=true;
                var stage=Directory.CreateTempSubdirectory("CakePet-import-");imports.Add(stage);
                var folder=await Task.Run(()=>{
                    ArchiveIO.Extract(picker.FileName,stage.FullName);
                    var files=Directory.EnumerateFiles(stage.FullName,"modes.jsonc",SearchOption.AllDirectories).Take(2).ToArray();
                    if(files.Length!=1)throw new InvalidDataException("ZIP 必须包含一个素材包。");
                    return Path.GetDirectoryName(files[0])!;
                });
                Imported(folder);
            }
            catch(Exception e){ShowMessage(e.Message,"导入素材包");}
            finally{dialog.Busy=false;}
        }
        try
        {
            if(!creatingPack)
                Tile("从文件添加","选择角色 ZIP",null,ImportZip,true);
            if(creatingPack)
            {
                Tile("空白素材包","从零创建动作和功能",null,()=>Safe(()=>{
                    var stage=Directory.CreateTempSubdirectory("CakePet-draft-");imports.Add(stage);
                    var doc=new JsonObject{
                        ["id"]=Guid.NewGuid().ToString("N"),["version"]=RolePackage.ContractVersion,["draft"]=true,
                        ["name"]="新素材包",["modes"]=new JsonObject(),["functions"]=new JsonObject()
                    };
                    File.WriteAllText(Path.Combine(stage.FullName,"modes.jsonc"),doc.ToJsonString());
                    Add(new(stage.FullName,"新素材包",""),"空白 · 待编辑",null,true,BehaviorProfiles.Empty);
                }),true);
                var importTile=Tile("导入","ZIP 或目录",null,()=>{},true);
                var menu=new ContextMenu{PlacementTarget=importTile};
                AddMenu(menu,"导入 ZIP",ImportZip);
                AddMenu(menu,"导入目录",()=>{var d=new OpenFolderDialog{Title="选择包含 modes.jsonc 的目录"};if(d.ShowDialog(window!)==true)Imported(d.FolderName);});
                importTile.Click+=(_,_)=>menu.IsOpen=true;importTile.ContextMenu=menu;
            }
            else
            {
                Tile("新建素材包","从模板创建或导入",null,()=>Safe(()=>{
                    if(PickSource(true) is {} added)Existing(added,true);
                }),true);
            }
            var rigRoot=Path.GetFullPath(Path.Combine(defaultRoot,"..","baishu-rig"));
            var rig=File.Exists(Path.Combine(rigRoot,"modes.jsonc"))?RolePackage.Load(rigRoot):null;
            foreach(var key in Sources(catalog,creatingPack))
            {
                if(!creatingPack&&Guid.TryParseExact(key,"N",out var id)&&FindPack(id) is {} pack)
                    Existing(pack,selected==id||selected==null&&chosen==null);
                else if(rig!=null&&CatTemplates.Names.Contains(key))
                    Add(new(rig.Root,CatProfiles.Display(key),CatProfiles.Short(key),key),
                        creatingPack?"骨骼形象":"预装 · 按需创建",TemplateArt.Cat(rig,key),chosen==null&&selected==null,rig.Profiles,null,rig.Capabilities);
            }
            if(import)dialog.Loaded+=(_,_)=>ImportZip();
            if(dialog.ShowDialog()!=true)return null;
        }
        finally
        {
            foreach(var dir in imports)try{dir.Delete(true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        if(role!=null){
            if(summon.IsChecked==true){RefreshCards();_=RunCommandAsync(new("summon",role.Id),RefreshCards);}
            else EditAt(role,0,HomeTab(GetPack(role.PackId).Pack));
        }
        return result;
    }
}
