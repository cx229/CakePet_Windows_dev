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
            foreach(var (key,label) in new[]{("name","素材包名称"),("contentVersion","内容版本"),("shortName","默认角色简称"),("authors","作者"),("note","备注"),("usage","使用说明")})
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
        if(role!=null){
            var confirm=EditorDialog("保存形象修改？",480,245);confirm.Compact=true;
            var panel=new StackPanel{Margin=new Thickness(18,2,18,18)};
            var portrait=new Image{Width=72,Height=72,Margin=new Thickness(0,0,14,0)};
            try{
                var model=editor.Preview();
                var pose=model.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(model.CatAt).FirstOrDefault(p=>p?.HasBody==true);
                if(pose!=null)portrait.Source=DrawCat(pose.Timed("静坐",0),model.Appearance,model,160);
            }catch{portrait.Visibility=Visibility.Collapsed;}
            var label=Ui.Caption(role.Current().Name,"仅保存当前角色的形象，其他角色保持不变。");
            label.VerticalAlignment=VerticalAlignment.Center;
            panel.Children.Add(Ui.Card(new DockPanel{Children={portrait,label}}));
            var buttons=new WrapPanel{Margin=new Thickness(0,14,0,0),HorizontalAlignment=HorizontalAlignment.Right};
            buttons.Children.Add(Ui.Light("取消",()=>confirm.DialogResult=false));
            buttons.Children.Add(Ui.Light("不保存",()=>confirm.DialogResult=true));
            buttons.Children.Add(Ui.Button("保存",async ()=>{
                if(confirm.Busy)return;
                confirm.Busy=true;var ok=await SaveRoleLook();confirm.Busy=false;if(ok)confirm.DialogResult=true;
            },true));
            panel.Children.Add(buttons);confirm.Content=panel;return confirm.ShowDialog()==true;
        }
        var d=EditorDialog(quit?"退出前是否更新素材包？":"是否将修改写入素材包？",510,332);d.Compact=true;
        var body=new StackPanel{Margin=new Thickness(16,0,16,16)};
        var chips=new WrapPanel();
        body.Children.Add(new Border{Background=Ui.Brush("AccentSoft"),CornerRadius=new CornerRadius(12),
            Padding=new Thickness(10,8,10,8),Margin=new Thickness(0,3,0,13),Child=chips});
        int count=role?.Usage()??packageUsage?.Invoke()??0;
        string impact=count switch
        {
            0=>"还没有角色使用此素材包。覆盖后，新建角色将使用修改后的内容。",
            1=>"覆盖后，使用此素材包的 1 个角色将同步更新。",
            _=>$"覆盖后，共用此素材包的 {count} 个角色都会同步更新。"
        };
        var details=Ui.Text("当前配置与素材包中的内容不同，请确认本次修改的影响范围。",13);
        details.TextWrapping=TextWrapping.Wrap;
        body.Children.Insert(0,details);
        var notice=Ui.Text(impact,13);
        notice.TextWrapping=TextWrapping.Wrap;notice.Margin=new Thickness(0,8,0,6);
        body.Children.Insert(1,notice);
        if(role!=null||saveCopy!=null)
        {
            var hint=Ui.Text(role!=null||bindCopy?"若只想修改当前角色，请另存为新素材包，当前角色会自动关联新包。":
                "另存为只会创建新素材包，已有角色仍使用原包。",12,true);
            hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,0,0,8);
            body.Children.Insert(3,hint);
        }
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
        var discard=Ui.Light(quit?"放弃修改并退出":"放弃本次修改",()=>d.DialogResult=true);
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
