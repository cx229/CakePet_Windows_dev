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
                button.Content=Ui.Pair(Ui.Caption(row.Title,row.By),Ui.Text("›",17));
                list.Children.Add(button);
            }
            if(list.Children.Count==0)list.Children.Add(Ui.Text(rows.Count==0?"没有可借用的兼容"+label+"。":"没有匹配的素材",13,true));
            if(skipped>0)list.Children.Add(Ui.Text(skipped+" 个素材包无法读取",12,true));
        }
        search.TextChanged+=(_,_)=>Draw();Draw();dialog.Content=layout;
        if(dialog.ShowDialog()==true&&choice is {} picked)accept(picked.Source,picked.Item);
    }

    private void SaveEyePreset(JsonObject view)
    {
        var name=AskName("保存眼型和配色","眼型名称","我的眼型");
        if(string.IsNullOrWhiteSpace(name))return;
        var list=Items(editor.Document,"eyePresets");
        var found=list.OfType<JsonObject>().FirstOrDefault(x=>x["name"]?.ToString()==name);
        if(found!=null&&Notice.Show("更新已有的「"+name+"」？","保存眼型",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(found==null){found=new JsonObject{["name"]=name,["id"]=Guid.NewGuid().ToString("N")};list.Add(found);}
        found["look"]=AppearanceCatalog.EyePreset(view);
        Changed();Notice.Toast("已加入眼型列表，随形象保存");
    }
}
