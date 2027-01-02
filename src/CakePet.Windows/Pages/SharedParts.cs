using CakePet.Core;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Build the index only when requested. Only the selected source needs a rendered preview.
    private void PickPart(string kind,Action<PackageEditor,AppearanceCatalog.Part> accept)
    {
        var label=kind switch{"wear"=>"装扮","food"=>"食物",_=>"眼型"};
        var dialog=EditorDialog("选择"+label,780,540);
        var layout=new DockPanel{Margin=new Thickness(14)};
        var search=Input("");
        var bar=Ui.Search(search,"搜索"+label+"、来源或作者");
        DockPanel.SetDock(bar,Dock.Top);layout.Children.Add(bar);
        var list=new StackPanel();
        var preview=new Image{Height=186,Margin=new Thickness(6)};
        var info=Ui.Text("选择一项查看预览",13,true);info.TextWrapping=TextWrapping.Wrap;
        (PackageEditor Source,AppearanceCatalog.Part Item)? choice=null;
        var use=Ui.Button("使用"+label,()=>{if(choice!=null)dialog.DialogResult=true;},true);
        use.IsEnabled=false;
        var side=new StackPanel{Width=250,Margin=new Thickness(14,6,0,0),Children={preview,info,use}};
        DockPanel.SetDock(side,Dock.Right);layout.Children.Add(side);
        layout.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var rows=new List<(string Path,string Title,string By,AppearanceCatalog.Part Part)>();
        var seen=new HashSet<string>();
        void Index(string path,JsonObject doc,bool local){
            string origin=local?"当前形象":doc["name"]?.ToString()??"其他素材包";
            string authors=string.Join("、",(doc["authors"] as JsonArray??new()).OfType<JsonValue>());
            var v=PackageAssets.Version(doc);
            var by=origin+(v==""?"":" · "+v)+(authors==""?"":" · "+authors);
            foreach(var item in AppearanceCatalog.List(doc,kind)){
                if(local&&item.Id=="appearance")continue;
                var key=kind=="eyes"?item.Data.ToJsonString():path+"|"+item.Id;
                if(seen.Add(key))rows.Add((path,item.Name,by,item));
            }
        }
        if(kind=="eyes")Index("",editor.Document,true);
        int skipped=0;
        foreach(var pack in otherPacks){
            try{Index(pack.Root,ArchiveIO.Read(Path.Combine(pack.Root,"modes.jsonc")),false);}
            catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException){skipped++;}
        }
        void Draw(){
            list.Children.Clear();preview.Source=null;choice=null;use.IsEnabled=false;info.Text="选择一项查看预览";
            foreach(var row in rows.Where(x=>(x.Title+x.By).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
                var button=Ui.Light("",()=>{
                    use.IsEnabled=false;choice=null;preview.Source=null;
                    try{
                        var source=row.Path==""?editor:new PackageEditor(row.Path);
                        var pack=kind=="eyes"?editor.Preview():source.Preview();
                        var pose=pack.Modes.Values.SelectMany(m=>m.Frames).Select(pack.CatAt)
                            .FirstOrDefault(p=>kind=="food"?p?.Has("food")==true:p?.HasBody==true);
                        if(pose==null)throw new InvalidDataException("缺少可预览的骨骼动作");
                        if(kind=="food"){
                            if(pack.Picture(row.Part.Id)==null)throw new InvalidDataException("找不到食物图片");
                            preview.Source=PropImage(pack,pose,row.Part.Id);
                        }else{
                            var trial=AppearanceLibrary.Snapshot(editor.Document["appearance"]!.AsObject());
                            trial.Remove("attachments");
                            if(kind=="eyes"){
                                foreach(var key in AppearanceCatalog.EyeFields)trial[key]=row.Part.Data[key]?.DeepClone();
                                trial["visor"]=false;trial["shades"]=false;trial["starPatch"]=false;
                                preview.Source=EyeCloseup(pose.WithEyes(null),AppearanceLayers.Freeze(trial),pack);
                            }else{
                                var piece=row.Part.Data.DeepClone().AsObject();piece.Remove("hidden");
                                trial["attachments"]=new JsonArray(piece);
                                preview.Source=DrawCat(pose.Timed("静坐",0),AppearanceLayers.Freeze(trial),pack,280);
                            }
                        }
                        info.Text=row.Title+"\n"+row.By;
                        choice=(source,row.Part);use.IsEnabled=true;
                    }catch(Exception ex){info.Text="无法使用这项素材。"+ex.Message;}
                });
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.ToolTip=row.By;button.Content=Ui.Pair(Ui.Caption(row.Title,row.By.Split(" · ")[0]),Ui.Text("›",17));
                list.Children.Add(button);
            }
            if(list.Children.Count==0)list.Children.Add(Ui.Text(rows.Count==0?"没有可借用的兼容"+label+"。":"没有匹配的素材",13,true));
            if(skipped>0)list.Children.Add(Ui.Text(skipped+" 个素材包无法读取",12,true));
        }
        search.TextChanged+=(_,_)=>Draw();Draw();dialog.Content=layout;
        if(dialog.ShowDialog()==true&&choice is {} picked)accept(picked.Source,picked.Item);
    }

    private static string[] PresetFields(string kind)=>kind switch{
        "eyes"=>AppearanceCatalog.EyeFields,
        "face"=>AppearanceCatalog.EyeFields.Concat(AppearanceLibrary.Parts[4].Keys.Split(' ')).Concat(new[]{"eyeSize","eyeSpacing"}).ToArray(),
        _=>new[]{0,1,5,6,8}.SelectMany(i=>AppearanceLibrary.Parts[i].Keys.Split(' ')).Where(k=>Category(k)=="外观").ToArray()
    };
    private readonly HashSet<string> customTabs=new();
    private void Presets(CatPlayer player,StackPanel panel,string kind,JsonObject form,RolePackage pack,Action<PackageEditor,AppearanceCatalog.Part> apply,Action rebuild,WrapPanel? stock=null)
    {
        string key=kind=="eyes"?"eyePresets":kind+"Presets";
        string label=kind switch{"eyes"=>"眼型","face"=>"五官",_=>"外观"};
        var fields=PresetFields(kind);
        var list=editor.Document[key] as JsonArray;
        JsonObject Capture(JsonObject source){
            var full=AppearanceLibrary.Snapshot(source);var data=new JsonObject();
            foreach(var id in fields)if(full[id]!=null)data[id]=full[id]!.DeepClone();
            return data;
        }
        void Save(){
            var name=AskName("收藏当前"+label,label+"名称","我的"+label)?.Trim();
            if(string.IsNullOrEmpty(name))return;
            var saved=Items(editor.Document,key);
            var item=saved.OfType<JsonObject>().FirstOrDefault(x=>x["name"]?.ToString()==name);
            if(item!=null&&Notice.Show("更新「"+name+"」？","更新"+label,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(item==null){item=new JsonObject{["name"]=name,["id"]=Guid.NewGuid().ToString("N")};saved.Add(item);}
            item["look"]=Capture(form);customTabs.Add(kind);Changed();rebuild();
        }
        var plus=Ui.Light("＋",()=>Safe(Save));plus.ToolTip="收藏当前"+label;plus.MinWidth=30;plus.Padding=new Thickness(6,2,6,2);
        if(kind=="eyes"){
            var menu=new ContextMenu();plus.ContextMenu=menu;
            var save=new MenuItem{Header="收藏当前眼型与配色"};save.Click+=(_,_)=>Safe(Save);menu.Items.Add(save);
            var pick=new MenuItem{Header="从其他素材包借用…"};
            pick.Click+=(_,_)=>Safe(()=>PickPart("eyes",apply));menu.Items.Add(pick);
            plus=Ui.Light("＋",()=>{menu.PlacementTarget=plus;menu.IsOpen=true;});
            plus.ToolTip="收藏或借用眼型";plus.MinWidth=30;plus.Padding=new Thickness(6,2,6,2);
        }
        var row=new WrapPanel();
        var bar=new WrapPanel{Margin=new Thickness(0,2,0,5)};
        var builtins=Ui.Light("预装",()=>{customTabs.Remove(kind);rebuild();});
        var custom=Ui.Light(stock==null?"我的"+label:"自定义",()=>{if(!customTabs.Add(kind)&&stock==null)customTabs.Remove(kind);rebuild();});
        if(stock!=null)bar.Children.Add(builtins);
        bar.Children.Add(custom);
        bool show=customTabs.Contains(kind);
        foreach(var b in new[]{builtins,custom}){
            var active=(b==custom)==show;
            b.Padding=new Thickness(12,6,12,6);b.Margin=new Thickness(0,0,6,0);b.MinWidth=0;
            b.Background=Ui.Brush(active?"AccentSoft":"Tile");b.Foreground=Ui.Brush(active?"Ink":"Muted");
            b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
            b.BorderThickness=new Thickness(0);
        }
        plus.Background=Ui.Brush("AccentSoft");plus.BorderThickness=new Thickness(0);
        plus.Width=34;plus.Height=32;
        var shelf=Ui.Pair(bar,plus);shelf.Margin=new Thickness(4,4,4,8);
        panel.Children.Add(shelf);
        if(!show){if(stock!=null)panel.Children.Add(stock);return;}
        panel.Children.Add(row);
        var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(p=>p?.HasBody==true);
        var current=Capture(form);
        foreach(var item in (list??new()).OfType<JsonObject>()){
            if(item["look"] is not JsonObject look)continue;
            string name=item["name"]?.ToString()??label;
            var preview=AppearanceLibrary.Snapshot(form);
            foreach(var field in fields)preview[field]=look[field]?.DeepClone();
            var image=new Image{Height=57};
            if(pose!=null){
                if(kind=="eyes"){preview["visor"]=false;preview["shades"]=false;preview["starPatch"]=false;}
                image.Source=kind=="eyes"?EyeCloseup(pose.WithEyes(null),AppearanceLayers.Freeze(preview),pack):
                    Tight(DrawCat(pose.Timed("静坐",0),AppearanceLayers.Freeze(preview),pack,176));
            }
            var tile=Ui.PreviewTile(image,name,90,()=>apply(editor,new(kind,item["id"]?.ToString()??"",name,look)));
            tile.ToolTip=name+" · 右键管理";tile.Margin=new Thickness(2);tile.MinWidth=0;
            ChoiceMark(tile);Ui.SelectTile(tile,JsonNode.DeepEquals(current,look));
            player.Preview(tile,name,trial=>{
                foreach(var field in fields){
                    if(look[field]!=null)trial[field]=look[field]!.DeepClone();else trial.Remove(field);
                }
            });
            var remove=new MenuItem{Header="移除收藏"};
            remove.Click+=(_,_)=>{if(Notice.Show("移除「"+name+"」？当前形象会保留。","移除收藏",MessageBoxButton.YesNo)==MessageBoxResult.Yes){list!.Remove(item);Changed();rebuild();}};
            tile.ContextMenu=new ContextMenu{Items={remove}};row.Children.Add(tile);
        }
        if(row.Children.Count==0)row.Children.Add(Ui.Text("点击 ＋ 收藏当前"+label,12,true));
    }
}
