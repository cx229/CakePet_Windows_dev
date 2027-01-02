using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class RoleSettingsPage
{
    // This list is a projection of every authored food function, including disabled
    // and incomplete entries. Runtime Foods() intentionally filters those out.
    private void AddFoodFunctionCards(StackPanel parent,RolePackage pack,Action<string,string?>? edit,Func<string,ImageSource?>? preview,Func<RoleSettings> read,Action<Func<RoleSettings,RoleSettings>> write)
    {
        var header=Ui.Pair(Ui.Text("角色食物",14,true),edit==null?new Border():Ui.Light("＋ 食物功能",()=>edit("new",null)));
        header.Margin=new Thickness(4,0,0,6);parent.Children.Add(header);
        var rows=new StackPanel();var card=Ui.Card(rows);card.Padding=new Thickness(0,8,0,8);parent.Children.Add(card);
        void AddRow(FrameworkElement element)
        {
            if(rows.Children.Count>0)rows.Children.Add(new Border{Height=1,Background=Ui.Brush("Line"),Margin=new Thickness(16,0,16,0)});
            rows.Children.Add(element);
        }
        if(pack.Authored is not {} program)
        {
            var legacy=Ui.Nav("",()=>edit?.Invoke("edit",null));legacy.Content=Ui.Caption("食物","旧版素材包，可在编辑器中升级功能配置。");legacy.HorizontalContentAlignment=HorizontalAlignment.Stretch;legacy.IsEnabled=edit!=null;AddRow(legacy);return;
        }
        var excluded=pack.Profiles.Disabled(read());
        var foods=program.Functions.Where(f=>!excluded.Contains(f.Key)&&FunctionProgram.Scope(f.Value)=="food").ToArray();
        if(foods.Length==0){var empty=Ui.Text("暂无食物",12,true);empty.Margin=new Thickness(16,8,16,8);AddRow(empty);return;}
        bool lifecycleMode=foods.Any(f=>FunctionProgram.Field(f.Value,"foodLifecycle").ValueKind==JsonValueKind.True);
        bool linked=false;
        foreach(var (id,node) in foods)
        {
            var name=FunctionProgram.Text(FunctionProgram.Field(node,"name"));if(name.Length==0)name=id;
            var all=FunctionProgram.Field(node,"actions");bool lifecycle=FunctionProgram.Field(node,"foodLifecycle").ValueKind==JsonValueKind.True;
            JsonElement Stage(string phase)=>FunctionProgram.Field(FunctionProgram.Items(all).FirstOrDefault(x=>FunctionProgram.Text(FunctionProgram.Field(x,"foodPhase"))==phase),"actions");
            var created=lifecycle?Stage(FoodLifecycle.Created):all;
            var eaten=Stage(FoodLifecycle.Eaten);
            var firstMode=FunctionProgram.Nodes(created).Where(x=>FunctionProgram.Text(FunctionProgram.Field(x,"type"))=="animation.set").SelectMany(x=>FunctionProgram.Items(FunctionProgram.Field(x,"modes"))).Select(FunctionProgram.Text).FirstOrDefault(x=>x.Length>0);
            int effects=FunctionProgram.Nodes(eaten).Count(x=>FunctionProgram.Field(x,"actions").ValueKind!=JsonValueKind.Array);
            bool enabled=program.Enabled(node),ownEnabled=FunctionProgram.Field(node,"enabled").ValueKind!=JsonValueKind.False;
            foreach(var option in pack.FoodOptions(id,name))
            {
            var image=new Image{Width=48,Height=48,Stretch=Stretch.Uniform};if(option.Art==null&&firstMode!=null&&preview!=null)try{image.Source=preview(firstMode);}catch{}
            var thumb=new Border{Width=48,Height=48,Background=Ui.Brush("Sidebar"),CornerRadius=new CornerRadius(5),Child=image,Margin=new Thickness(0,0,8,0)};
            var labels=Ui.Caption(option.Name,!enabled?"已禁用":lifecycle?"被吃时 · "+effects+" 项行为":"食物功能");if(!enabled)((TextBlock)labels.Children[1]).Foreground=Ui.Brush("Berry");
            var info=new DockPanel();DockPanel.SetDock(thumb,Dock.Left);info.Children.Add(thumb);info.Children.Add(labels);
            var editButton=Ui.Nav("",()=>edit?.Invoke("edit",id));editButton.Content=info;editButton.HorizontalContentAlignment=HorizontalAlignment.Stretch;editButton.IsEnabled=edit!=null;editButton.Padding=new Thickness(0);editButton.Margin=new Thickness(0);
            var trailing=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            if(lifecycleMode)
            {
                int Weight()=>Math.Clamp(read().FoodWeights?.GetValueOrDefault(option.Id,1)??1,0,100);
                var weight=Ui.Light("权重 "+Weight(),()=>{});
                weight.Click+=(_,_)=>{
                    var d=Notice.Dialog("刷新权重",390);
                    var panel=new StackPanel{Margin=new Thickness(20)};panel.Children.Add(Ui.Text("0 不自动刷新；权重越大，出现得越频繁。",12,true));var input=Ui.NumericBox(Weight(),100);input.Margin=new Thickness(0,10,0,6);input.HorizontalAlignment=HorizontalAlignment.Left;panel.Children.Add(input);var error=Ui.Text("",12);error.Foreground=Ui.Brush("Berry");panel.Children.Add(error);
                    var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};buttons.Children.Add(Ui.Light("取消",()=>d.DialogResult=false));buttons.Children.Add(Ui.Button("保存",()=>{if(!int.TryParse(input.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var value)||value<0||value>100){error.Text="请输入 0～100";return;}write(r=>{var map=new Dictionary<string,int>(r.FoodWeights??new());map[option.Id]=value;return r with{FoodWeights=map};});weight.Content="权重 "+Weight();d.DialogResult=true;},true));panel.Children.Add(buttons);d.Content=panel;d.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};d.ShowDialog();
                };weight.Margin=new Thickness(4,0,0,0);trailing.Children.Add(weight);
            }
            if(option.Art!=null)
            {
                bool Active()=>read().DisabledFoods?.Contains(option.Id)!=true;
                var toggle=Ui.Light(Active()?"已启用":"已停用",()=>{});
                toggle.Click+=(_,_)=>{
                    write(r=>{
                        var set=new HashSet<string>(r.DisabledFoods??new());
                        if(!set.Add(option.Id))set.Remove(option.Id);
                        return r with{DisabledFoods=set};
                    });
                    toggle.Content=Active()?"已启用":"已停用";
                };
                toggle.ToolTip="仅影响当前角色";toggle.IsEnabled=enabled;trailing.Children.Add(toggle);
            }
            if(edit!=null)
            {
                var more=Ui.More(("编辑",()=>edit("edit",id)),("复制",()=>edit("copy",id)),("删除食物功能",()=>edit("delete",id)),(ownEnabled?"禁用食物功能":"启用食物功能",()=>edit("toggle",id)));
                foreach(var item in more.ContextMenu!.Items.OfType<MenuItem>().Where(x=>x.Header?.ToString()=="删除食物功能"))item.Foreground=Ui.Brush("Berry");
                trailing.Children.Add(more);
            }
            var row=Ui.Pair(editButton,trailing);row.Margin=new Thickness(12,8,8,8);
            if(firstMode!=null&&pack.Modes.TryGetValue(firstMode,out var mode)&&mode.Frames.Count>0&&
                pack.CatAt(mode.Frames[0]) is {} pose&&pose.Has("food"))
            {
                string art=option.Art??read().FoodAppearances?.GetValueOrDefault(id)??PackageEditorPage.DefaultArt(pack,pose);
                image.Source=PackageEditorPage.PropImage(pack,pose,art);
                if(option.Art==null)((TextBlock)labels.Children[0]).Text=pack.FoodLabel(art);
                if(edit!=null&&!linked)
                {
                    linked=true;
                    var link=Ui.Light("编辑角色食物 ›",()=>edit("props",id));link.HorizontalAlignment=HorizontalAlignment.Left;
                    link.Margin=new Thickness(14,0,0,6);rows.Children.Add(link);
                }
            }
            AddRow(row);
            }
        }
    }
}
