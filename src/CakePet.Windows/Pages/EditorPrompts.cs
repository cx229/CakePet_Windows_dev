using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private async void PackageInfo()
    {
        if(busy||OutfitPending())return;
        try
        {
            await PrepareDraft();
            var dialog=EditorDialog("素材包信息",570,600);dialog.Compact=true;
            var box=new StackPanel();
            var fields=new Dictionary<string,TextBox>();
            foreach(var (key,label) in new[]{("name","素材包名称"),("shortName","简称"),("authors","作者"),("note","备注"),("usage","使用说明")})
            {
                var value=key=="authors"&&editor.Document[key] is System.Text.Json.Nodes.JsonArray authors
                    ?string.Join("\n",authors.Select(x=>x?.ToString())):editor.Document[key]?.ToString()??"";
                bool multi=key is "authors" or "note" or "usage";
                var input=new TextBox{Text=value,AcceptsReturn=multi,TextWrapping=TextWrapping.Wrap,
                    MinHeight=multi?64:32,MaxHeight=122,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,4,0,9)};
                fields[key]=input;box.Children.Add(Ui.Text(label,13));box.Children.Add(input);
            }
            var initial=fields.ToDictionary(pair=>pair.Key,pair=>pair.Value.Text);
            DialogBody(dialog,box,()=>{
                if(string.IsNullOrWhiteSpace(fields["name"].Text)){fields["name"].Focus();return;}
                var changes=fields.Where(pair=>pair.Value.Text!=initial[pair.Key]).ToArray();
                if(changes.Length>0)
                {
                    foreach(var (key,input) in changes)
                        if(key=="authors")editor.Document[key]=StringNodes(input.Text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries));
                        else editor.Document[key]=input.Text.Trim();
                    editorRevision++;dirty=true;MarkPage(role==null?"基本信息":"素材包信息");
                    if(role==null){title.Text=editor.Document["name"]!.ToString();if(activeTab=="基本信息")Info();}
                    if(activeTab=="形象")ResetAppearanceHistory();
                }
                dialog.DialogResult=true;
            });
            dialog.ShowDialog();
        }
        catch(Exception ex){Notice.Show(ex.Message,"素材包信息");}
    }

    internal bool ConfirmLeave(bool quit)
    {
        if(busy||OutfitPending()||editorLayers.Children.Count>1)return false;
        var d=EditorDialog("有未保存的修改",610,300);d.Compact=true;
        var body=new StackPanel{Margin=new Thickness(18)};
        var chips=new WrapPanel{Margin=new Thickness(0,7,0,14)};
        body.Children.Add(Ui.Text("以下页面有未保存的修改",14));body.Children.Add(chips);
        string? navigate=null;
        foreach(var label in modifiedPages.Order())
            chips.Children.Add(Ui.Light(label,()=>{navigate=label;d.DialogResult=false;}));
        var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        row.Children.Add(Ui.Light("继续编辑",()=>d.DialogResult=false));
        async void SaveBeforeLeaving(bool copy)
        {
            if(d.Busy)return;
            d.Busy=true;
            bool ok=false;
            try{ok=await PublishAsync(copy,true);}
            finally{d.Busy=false;}
            if(ok)d.DialogResult=true;
        }
        row.Children.Add(Ui.Button("覆盖当前素材包",()=>SaveBeforeLeaving(false),true));
        if(role!=null||saveCopy!=null)
        {
            var more=Ui.Button("▾",()=>{},true);more.MinWidth=28;more.Padding=new Thickness(6);
            var menu=new ContextMenu{PlacementTarget=more,Placement=PlacementMode.Bottom};
            var copy=new MenuItem{Header="另存为新素材包"};
            copy.Click+=(_,_)=>SaveBeforeLeaving(true);menu.Items.Add(copy);
            more.Click+=(_,_)=>menu.IsOpen=true;row.Children.Add(more);
        }
        row.Children.Add(Ui.Light(quit?"丢弃并退出":"丢弃修改",()=>d.DialogResult=true));
        body.Children.Add(row);
        body.Children.Add(Ui.Text(usage.Text,12,true));d.Content=body;
        if(d.ShowDialog()!=true)
        {
            if(navigate=="素材包信息")PackageInfo();
            else if(navigate!=null&&tabs.ContainsKey(navigate))SelectTab(navigate);
            return false;
        }
        return true;
    }
}
