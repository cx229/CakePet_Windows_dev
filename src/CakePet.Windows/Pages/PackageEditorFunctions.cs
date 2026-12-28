using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private void AuthoredFunctions(string? selected=null)
    {
        animationDetail=null;animationList=null;
        var layout=new DockPanel();var tools=new StackPanel{Orientation=Orientation.Horizontal};tools.Children.Add(Ui.Light("变量管理",()=>{EditVariables();AuthoredFunctions(selected);}));tools.Children.Add(Ui.Light("执行关系",()=>{EditRules();AuthoredFunctions(selected);}));var create=Ui.Button("＋ 新建",()=>{});tools.Children.Add(create);var header=Ui.Pair(Ui.Caption("功能","条件与行为",true),tools);
        create.Click+=(_,_)=>{
            var id=Guid.NewGuid().ToString("N");editor.Functions[id]=new JsonObject{["name"]="新功能",["conditions"]=new JsonObject{["all"]=new JsonArray()},["actions"]=new JsonArray()};
            Changed();AuthoredFunctions(id);
        };
        DockPanel.SetDock(header,Dock.Top);header.Margin=new Thickness(0,0,0,12);layout.Children.Add(header);
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(220),MinWidth=160});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var list=new StackPanel{Margin=new Thickness(0,0,12,0)};grid.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var detail=new ContentControl();Grid.SetColumn(detail,1);grid.Children.Add(detail);AddResourceSplitter(grid);layout.Children.Add(grid);host.Content=layout;
        var ids=editor.FunctionPaths().ToArray();var buttons=new Dictionary<string,Button>();var scopeDrafts=new Dictionary<(string Id,string Scope),(JsonNode? Conditions,JsonNode? Actions,JsonNode? Lifecycle)>();
        foreach(var group in ids.GroupBy(id=>(editor.Function(id)["groups"] as JsonArray)?.FirstOrDefault()?.ToString()??"未分组"))
        {
            var body=new StackPanel();
            foreach(var id in group)
            {
                var node=editor.Function(id);var name=node["name"]?.ToString()??id;
                var button=ResourceRow(name,node["enabled"]?.ToString()=="false"?"已禁用":"",null,null,()=>Show(id));buttons[id]=button;body.Children.Add(button);
            }
            list.Children.Add(ResourceFolder("authored:"+group.Key,group.Key,group.Count()+" 项",body));
        }
        if(ids.Length>0)Show(selected!=null&&ids.Contains(selected)?selected:ids[0]);
        void Show(string id)
        {
            foreach(var pair in buttons)pair.Value.Background=Ui.Brush(pair.Key==id?"AccentSoft":"Sidebar");
            var node=editor.Function(id);var panel=new StackPanel();
            var name=new TextBox{Text=node["name"]?.ToString()??id,FontSize=19,MinHeight=32};name.LostFocus+=(_,_)=>{if(!string.IsNullOrWhiteSpace(name.Text)&&name.Text!=node["name"]?.ToString()){node["name"]=name.Text.Trim();Changed();}};
            panel.Children.Add(Ui.Pair(name,Ui.Light("删除",()=>{if(MessageBox.Show("删除这个功能？","删除",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;editor.Functions.Remove(id);Changed();AuthoredFunctions();})));
            var scope=node["scope"]?.ToString()??"role";var scopes=new[]{"role","food","preview"};var scopeBox=new ComboBox{ItemsSource=new[]{"角色","食物","首页预览"},SelectedIndex=Math.Max(0,Array.IndexOf(scopes,scope)),Width=140};scopeBox.SelectionChanged+=(_,_)=>{if(scopeBox.SelectedIndex<0)return;var next=scopes[scopeBox.SelectedIndex];if(next==scope)return;scopeDrafts[(id,scope)]=(node["conditions"]?.DeepClone(),node["actions"]?.DeepClone(),node["foodLifecycle"]?.DeepClone());scopeDrafts.TryGetValue((id,next),out var draft);node["conditions"]=draft.Conditions?.DeepClone()??new JsonObject{["all"]=new JsonArray()};node["actions"]=draft.Actions?.DeepClone()??new JsonArray();node.Remove("foodLifecycle");if(draft.Lifecycle!=null)node["foodLifecycle"]=draft.Lifecycle.DeepClone();node["scope"]=next;if(next=="food"&&draft.Actions==null)FoodLifecycle.Prepare(node,false);Changed();Show(id);};panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("适用对象"),scopeBox)));var groupText=new TextBox{Text=(node["groups"] as JsonArray)?.FirstOrDefault()?.ToString()??"",MinWidth=140};groupText.LostFocus+=(_,_)=>{var old=(node["groups"] as JsonArray)?.FirstOrDefault()?.ToString()??"";if(old==groupText.Text.Trim())return;node["groups"]=string.IsNullOrWhiteSpace(groupText.Text)?new JsonArray():new JsonArray(JsonValue.Create(groupText.Text.Trim()));Changed();};panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("所属分组"),groupText)));
            var enabled=Ui.Switch(node["enabled"]?.ToString()!="false");enabled.Click+=(_,_)=>{node["enabled"]=enabled.IsChecked==true;Changed();};panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("启用"),enabled)));
            if(scope=="food")
            {
                if(!FoodLifecycle.IsLifecycle(node)||FoodLifecycle.Stage(node,FoodLifecycle.Created)==null)
                {
                    panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("食物行为","将食物展示转换为出现和被吃两个阶段，保留原动画和旧投食变大设置。"),Ui.Light("编辑食物",()=>{FoodLifecycle.Prepare(node,true);Changed();Show(id);}))));
                }
                else
                {
                    void AddPhase(string phase,string title,string note)
                    {
                        var card=new StackPanel();card.Children.Add(Ui.Caption(title,note,true));
                        var children=FoodLifecycle.EnsureStage(node,phase);
                        foreach(var action in children.OfType<JsonObject>().ToArray())AddActionRow(card,action,children,()=>Show(id),0);
                        card.Children.Add(Ui.Light("＋ 添加行为",()=>{if(EditActionVisual(null) is JsonObject action){children.Add(action);Changed();Show(id);}}));
                        panel.Children.Add(Ui.Card(card));
                    }
                    AddPhase(FoodLifecycle.Created,"食物出现时","编辑食物自身的动画、名称和属性。");
                    AddPhase(FoodLifecycle.Eaten,"食物被吃时","对吃到食物的角色执行行为。");
                }
            }
            else
            {
                var conditionCard=new StackPanel();conditionCard.Children.Add(Ui.Caption("条件",DescribeCondition(node["conditions"]),true));
                conditionCard.Children.Add(Ui.Light("编辑条件 ›",()=>{if(EditConditionTree("编辑条件",node["conditions"]) is JsonObject edited){node["conditions"]=edited;Changed();Show(id);}}));
                panel.Children.Add(Ui.Card(conditionCard));
                var actions=new StackPanel();actions.Children.Add(Ui.Caption("行为","按顺序执行",true));
                if(node["actions"] is not JsonArray array){array=new JsonArray();node["actions"]=array;}
                foreach(var action in array.OfType<JsonObject>().ToArray())AddActionRow(actions,action,array,()=>Show(id),0);
                actions.Children.Add(Ui.Light("＋ 添加行为",()=>{if(EditActionVisual(null) is JsonObject action){array.Add(action);Changed();Show(id);}}));
                panel.Children.Add(Ui.Card(actions));
            }
            var rule=Ui.Card(Ui.Pair(Ui.Caption("条件组合规则","编辑素材包中的执行关系"),Ui.Light("查看 ›",()=>{if(EditRules()){Show(id);}})));panel.Children.Add(rule);
            detail.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        }
    }
    private void AddActionRow(StackPanel panel,JsonObject node,JsonArray parent,Action refresh,int depth)
    {
        if(depth>24)return;
        var type=node["type"]?.ToString()??"未知行为";
        var title=type switch{"animation.set"=>"播放动画","thinking.set"=>"播放碎碎念","variable.set"=>"设置变量","actions.sequence"=>"顺序执行","actions.priority"=>"按优先顺序选择","actions.random"=>"随机选择","size.reset"=>"恢复大小","food.create"=>"生成食物","physics.leapTo"=>"向对象飞跃","movement.approach"=>"靠近对象","movement.retreat"=>"远离对象","movement.targetStop"=>"停止目标移动","facing.target"=>"朝向对象","food.forageAbandon"=>"放弃觅食","food.name.set"=>"修改食物名称",_=>type};
        var summary=type=="animation.set"?string.Join(" · ",(node["modes"] as JsonArray??new()).Select(x=>x?.ToString())):type=="variable.set"?(node["variable"]?.ToString()??"")+" · "+node["operation"]+" "+node["value"]:DescribeCondition(node["conditions"]);
        var box=new StackPanel{Margin=new Thickness(depth==0?0:12,3,0,3)};var buttons=new StackPanel{Orientation=Orientation.Horizontal};
        buttons.Children.Add(Ui.Light("编辑",()=>{
            if(type=="animation.set"){var modes=PickResources("动画",(node["modes"] as JsonArray??new()).Select(x=>x?.ToString()??""),true);if(modes==null)return;node["modes"]=new JsonArray(modes.Select(m=>(JsonNode?)JsonValue.Create(m)).ToArray());}
            else{if(EditActionVisual(node) is not JsonObject edited)return;var i=parent.IndexOf(node);if(i<0)return;parent[i]=edited;}
            Changed();refresh();
        }));
        buttons.Children.Add(Ui.Light("条件",()=>{if(EditConditionTree("行为执行条件",node["conditions"]) is JsonObject c){node["conditions"]=c;Changed();refresh();}}));
        buttons.Children.Add(Ui.Light("↑",()=>{var i=parent.IndexOf(node);if(i<=0)return;parent.RemoveAt(i);parent.Insert(i-1,node);Changed();refresh();}));buttons.Children.Add(Ui.Light("↓",()=>{var i=parent.IndexOf(node);if(i<0||i>=parent.Count-1)return;parent.RemoveAt(i);parent.Insert(i+1,node);Changed();refresh();}));buttons.Children.Add(Ui.Light("移除",()=>{parent.Remove(node);Changed();refresh();}));
        box.Children.Add(Ui.Pair(Ui.Caption(title,summary),buttons));
        if(node["actions"] is JsonArray children){foreach(var child in children.OfType<JsonObject>().ToArray())AddActionRow(box,child,children,refresh,depth+1);box.Children.Add(Ui.Light("＋ 添加子行为",()=>{if(EditActionVisual(null) is JsonObject action){children.Add(action);Changed();refresh();}}));}
        panel.Children.Add(box);
    }
    private static string DescribeCondition(JsonNode? node)
    {
        if(node is not JsonObject o)return "无附加条件";
        if(o["all"] is JsonArray all)return all.Count==0?"始终满足":"同时满足："+string.Join("；",all.Select(DescribeCondition));
        if(o["any"] is JsonArray any)return "任一满足："+string.Join("；",any.Select(DescribeCondition));
        if(o["not"] is JsonNode not)return "不满足："+DescribeCondition(not);
        if(o["event"] is JsonNode evt)return "事件："+evt;
        if(o["signal"] is JsonObject signal)return "事件："+signal["event"]+" "+string.Join("；",(signal["filters"] as JsonArray??new()).Select(DescribeCondition));
        if(o["compound"] is JsonNode c)return "组合条件："+c;
        if(o["proximity"] is JsonObject proximity)return (proximity["mode"]?.ToString() switch{"enter"=>"进入范围","leave"=>"离开范围",_=>"处于范围内"})+" · "+proximity["distance"]+(proximity["unit"]?.ToString()=="px"?" px":" 角色宽度")+" · "+(proximity["target"]?.ToString()??"任意角色");
        if(o["query"] is JsonObject query)return "查询"+(query["source"]?.ToString()=="food"?"食物":"角色")+" · "+query["select"]+" · "+DescribeCondition(query["where"]);
        if(o["compare"] is JsonArray compare)return string.Join(" ",compare.Select(x=>x?.ToString()));
        return o.ToJsonString();
    }
    private JsonNode? EditJsonNode(string title,JsonNode? value,bool objectRequired)
    {
        var dialog=EditorDialog(title,650,540);var panel=new StackPanel();
        panel.Children.Add(Ui.Caption("高级配置","保留完整协议结构；未实现的 Windows 条件或行为不会被自动改写。"));
        var input=new TextBox{Text=value?.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=true})??"{}",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=320,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};panel.Children.Add(input);
        JsonNode? result=null;
        DialogBody(dialog,panel,()=>{try{result=JsonNode.Parse(input.Text);if(result==null||(objectRequired&&result is not JsonObject))throw new FormatException("需要一个 JSON 对象。");dialog.DialogResult=true;}catch(Exception e){MessageBox.Show(e.Message,"配置格式错误");}});
        return dialog.ShowDialog()==true?result:null;
    }
}
