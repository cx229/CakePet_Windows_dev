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
        var d=EditorDialog(quit?"退出前保存修改？":"返回前保存修改？",452,230);d.Compact=true;
        var body=new StackPanel{Margin=new Thickness(16,0,16,16)};
        var chips=new WrapPanel();
        body.Children.Add(new Border{Background=Ui.Brush("AccentSoft"),CornerRadius=new CornerRadius(12),
            Padding=new Thickness(10,8,10,8),Margin=new Thickness(0,3,0,13),Child=chips});
        if(modifiedPages.Count==0)chips.Children.Add(Ui.Text("当前素材包有未保存的修改",13));
        string? navigate=null;
        foreach(var label in modifiedPages.Order())
            if(label=="素材包信息"||tabs.ContainsKey(label))
                chips.Children.Add(Ui.Light(label+" ›",()=>{navigate=label;d.DialogResult=false;}));
            else chips.Children.Add(Ui.Text(label,13));
        var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var resume=Ui.Button("继续编辑",()=>d.DialogResult=false,true);
        resume.IsDefault=true;d.Loaded+=(_,_)=>resume.Focus();
        async void SaveBeforeLeaving(bool copy)
        {
            if(d.Busy)return;
            d.Busy=true;
            bool ok=false;
            try{ok=await PublishAsync(copy,true);}
            finally{d.Busy=false;}
            if(ok)d.DialogResult=true;
        }
        var discard=Ui.Light(quit?"丢弃并退出":"丢弃修改",()=>d.DialogResult=true);
        discard.Foreground=Ui.Brush("Muted");
        discard.MouseEnter+=(_,_)=>discard.Foreground=Ui.Brush("Berry");
        discard.MouseLeave+=(_,_)=>discard.Foreground=Ui.Brush("Muted");
        row.Children.Add(discard);
        var commands=new StackPanel{Orientation=Orientation.Horizontal};
        void Part(Button b)
        {
            b.Margin=new Thickness(0);b.BorderThickness=new Thickness(0);
            b.Background=System.Windows.Media.Brushes.Transparent;commands.Children.Add(b);
        }
        Part(Ui.Light("覆盖当前素材包",()=>SaveBeforeLeaving(false)));
        if(role!=null||saveCopy!=null)
        {
            var more=Ui.Light("▾",()=>{});more.MinWidth=28;more.Padding=new Thickness(6);
            var menu=new ContextMenu{PlacementTarget=more,Placement=PlacementMode.Bottom};
            var copy=new MenuItem{Header="另存为新素材包"};
            copy.Click+=(_,_)=>SaveBeforeLeaving(true);menu.Items.Add(copy);
            more.Click+=(_,_)=>menu.IsOpen=true;
            commands.Children.Add(new Border{Width=1,Background=Ui.Brush("Muted"),Opacity=.35,Margin=new Thickness(0,6,0,6)});
            Part(more);
        }
        row.Children.Add(new Border{Child=commands,Background=Ui.Brush("Control"),CornerRadius=new CornerRadius(14),Margin=new Thickness(3,0,6,0)});
        row.Children.Add(resume);
        body.Children.Add(row);
        var users=Ui.Text(usage.Text,12,true);users.TextAlignment=TextAlignment.Right;users.Margin=new Thickness(0,5,0,0);
        body.Children.Add(users);d.Content=body;
        if(d.ShowDialog()!=true)
        {
            if(navigate=="素材包信息")PackageInfo();
            else if(navigate!=null&&tabs.ContainsKey(navigate))SelectTab(navigate);
            return false;
        }
        return true;
    }
}
