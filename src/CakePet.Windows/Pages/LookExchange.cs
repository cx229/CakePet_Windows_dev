using CakePet.Core;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private void ExportAppearance(JsonObject current)
    {
        var file=new SaveFileDialog{FileName="角色形象.look.zip",Filter="CakePet 形象|*.zip"};
        if(file.ShowDialog()==true)WriteBundle(file.FileName,current);
    }
    private void ImportAppearance(JsonObject current,bool bundle)
    {
        if(OutfitPending())return;
        DirectoryInfo? dir=null;
        try{
            string path;
            if(bundle){
                var file=new OpenFileDialog{Filter="形象包或素材包|*.zip"};
                if(file.ShowDialog()!=true)return;
                dir=Directory.CreateTempSubdirectory("CakePet-import-look-");ArchiveIO.Extract(file.FileName,dir.FullName);
                var files=Directory.EnumerateFiles(dir.FullName,"modes.jsonc",SearchOption.AllDirectories).Take(2).ToArray();
                if(files.Length!=1)throw new InvalidDataException("请选择一个形象包或角色素材包。");
                path=Path.GetDirectoryName(files[0])!;
            }else{
                var chooser=EditorDialog("从其他素材包借用形象",460,470);var list=new StackPanel();string? selected=null;
                foreach(var item in otherPacks){
                    var src=item;
                    list.Children.Add(Ui.Light(src.Name+"  ›",()=>{selected=src.Root;chooser.DialogResult=true;}));
                }
                if(list.Children.Count==0){Notice.Show("还没有其他素材包，可以从 ZIP 借用形象。");return;}
                DialogBody(chooser,list,null);if(chooser.ShowDialog()!=true||selected==null)return;path=selected;
            }
            var source=new PackageEditor(path);
            if(source.Document["appearance"] is not JsonObject data||
                data["model"]?.ToString() is not ("baisu/1" or "baisu/2"))
                throw new InvalidDataException("这个素材包没有兼容的骨骼形象。");
            var dialog=EditorDialog("选择要借用的部分",520,500);
            var fields=new StackPanel();fields.Children.Add(Ui.Caption("借用形象","只替换勾选的部分。可以继续调整，保存后生效。"));
            var items=new WrapPanel();fields.Children.Add(items);
            var choices=new List<CheckBox>();
            foreach(var (label,_) in AppearanceLibrary.Parts){
                var check=new CheckBox{Content=label,MinWidth=190,IsChecked=true,Margin=new Thickness(7)};
                items.Children.Add(check);choices.Add(check);
            }
            fields.Children.Add(Ui.Light("全选 / 清空",()=>{
                bool fill=choices.Any(c=>c.IsChecked!=true);foreach(var check in choices)check.IsChecked=fill;
            }));
            DialogBody(dialog,fields,()=>dialog.DialogResult=true);if(dialog.ShowDialog()!=true)return;
            var indices=Enumerable.Range(0,choices.Count).Where(i=>choices[i].IsChecked==true).ToArray();
            if(indices.Length==0)return;
            var borrowed=AppearanceLibrary.Borrow(current,data,indices);
            if(indices.Any(i=>AppearanceLibrary.Parts[i].Keys.Split(' ').Contains("attachments"))&&borrowed["attachments"] is JsonArray){
                EnsureFiles();CopyExtras(borrowed,source,editor);
            }
            if(current["skeletonEnabled"] is {} enabled)borrowed["skeletonEnabled"]=enabled.DeepClone();
            if(source.Document["authors"] is JsonArray names){
                var credits=(borrowed["sourceAuthors"]??=new JsonArray()).AsArray();
                foreach(var author in names.Concat(data["sourceAuthors"] as JsonArray??new JsonArray()))
                    if(author!=null&&!credits.Any(a=>a?.ToString()==author.ToString()))credits.Add(author.DeepClone());
            }
            editor.Document["appearance"]=borrowed;TrackAppearance(borrowed);RememberEdit();thumbnailCache.Clear();BaiSuAppearance();
        }finally{dir?.Delete(true);}
    }
}
