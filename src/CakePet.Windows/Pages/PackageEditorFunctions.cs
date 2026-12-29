using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private void AuthoredFunctions(string? selected=null,bool creating=false)
    {
        animationDetail=null;animationList=null;
        var layout=new DockPanel();var tools=new StackPanel{Orientation=Orientation.Horizontal};tools.Children.Add(Ui.More(("变量管理",()=>{EditVariables();CommitChanges();AuthoredFunctions();}),("功能分组",()=>{if(EditFunctionGroups()){CommitChanges();AuthoredFunctions();}}),("条件组合规则",()=>{if(EditRules()){CommitChanges();AuthoredFunctions();}})));var create=Ui.Button("＋ 新建",()=>{});tools.Children.Add(create);var header=Ui.Pair(Ui.Caption("功能","条件与行为",true),tools);
        create.Click+=(_,_)=>{
            if(!CommitChanges())return;
            var id=Guid.NewGuid().ToString("N");editor.Functions[id]=new JsonObject{["name"]="新功能",["conditions"]=new JsonObject{["all"]=new JsonArray()},["actions"]=new JsonArray()};
            Changed();AuthoredFunctions(id,true);
        };
        DockPanel.SetDock(header,Dock.Top);header.Margin=new Thickness(0,0,0,12);layout.Children.Add(header);
        var list=new StackPanel{MaxWidth=900};var listView=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        layout.Children.Add(listView);host.Content=layout;
        var ids=editor.FunctionPaths().ToArray();var buttons=new Dictionary<string,Button>();
        var declared=(editor.Document["functionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0);var grouped=ids.GroupBy(id=>(editor.Function(id)["groups"] as JsonArray)?.FirstOrDefault()?.ToString()??"未分组").ToDictionary(x=>x.Key,x=>x.ToArray());var disabledGroups=(editor.Document["disabledFunctionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").ToHashSet();
        foreach(var group in declared.Concat(grouped.Keys).Distinct())
        {
            var body=new StackPanel();
            foreach(var id in grouped.GetValueOrDefault(group)??Array.Empty<string>())
            {
                var node=editor.Function(id);var name=node["name"]?.ToString()??id;
                var note=node["enabled"]?.ToString()=="false"?"已禁用":(node["groups"] as JsonArray??new()).Any(x=>disabledGroups.Contains(x?.ToString()??""))?"分组已禁用":DescribeCondition(node["conditions"])+" · "+(node["actions"] as JsonArray??new()).Count+" 项行为";var button=ResourceRow(name,note,null,null,()=>Open(id));buttons[id]=button;var enabled=Ui.Switch(node["enabled"]?.ToString()!="false");enabled.Click+=(_,_)=>{var next=enabled.IsChecked==true;if(MessageBox.Show(next?"启用此功能？":"禁用此功能？","功能状态",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){enabled.IsChecked=!next;return;}node["enabled"]=next;Changed();CommitChanges();AuthoredFunctions();};body.Children.Add(Ui.Card(Ui.Pair(button,enabled)));
            }
            list.Children.Add(ResourceFolder("authored:"+group,group+(disabledGroups.Contains(group)?"（已禁用）":""),(grouped.GetValueOrDefault(group)?.Length??0)+" 项",body));
        }
        if(selected!=null&&ids.Contains(selected))Open(selected);
        void Open(string id)
        {
            if(!(creating&&id==selected)&&!CommitChanges())return;
            var snapshot=editor.Document.DeepClone().AsObject();var originalFiles=SnapshotImages();var wasDirty=dirty;var previousStatus=status.Text;
            if(creating&&id==selected)snapshot["functions"]?.AsObject().Remove(id);
            var dialog=EditorDialog("功能",820,720);var scopeDrafts=new Dictionary<(string Id,string Scope),(JsonNode? Conditions,JsonNode? Actions,JsonNode? Lifecycle)>();
            void Show(string targetId)
            {
            foreach(var pair in buttons)pair.Value.Background=Ui.Brush(pair.Key==id?"AccentSoft":"Sidebar");
            var node=editor.Function(id);var panel=new StackPanel{MaxWidth=900};
            var name=new TextBox{Text=node["name"]?.ToString()??id,FontSize=19,MinHeight=32};name.LostFocus+=(_,_)=>{if(!string.IsNullOrWhiteSpace(name.Text)&&name.Text!=node["name"]?.ToString()){node["name"]=name.Text.Trim();Changed();}};
            panel.Children.Add(Ui.Pair(name,Ui.More(("删除功能",()=>{if(MessageBox.Show("删除这个功能？","删除",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;var deletionSnapshot=editor.Document.DeepClone().AsObject();editor.Functions.Remove(id);Changed();if(CommitChanges())dialog.DialogResult=true;else{RestoreDocument(deletionSnapshot);Changed();Show(id);}}))));
            var scope=node["scope"]?.ToString()??"role";var scopes=new[]{"role","food","preview"};var scopeBox=new ComboBox{ItemsSource=new[]{"角色","食物","首页预览"},SelectedIndex=Math.Max(0,Array.IndexOf(scopes,scope)),Width=140};scopeBox.SelectionChanged+=(_,_)=>{if(scopeBox.SelectedIndex<0)return;var next=scopes[scopeBox.SelectedIndex];if(next==scope)return;scopeDrafts[(id,scope)]=(node["conditions"]?.DeepClone(),node["actions"]?.DeepClone(),node["foodLifecycle"]?.DeepClone());scopeDrafts.TryGetValue((id,next),out var draft);node["conditions"]=draft.Conditions?.DeepClone()??new JsonObject{["all"]=new JsonArray()};node["actions"]=draft.Actions?.DeepClone()??new JsonArray();node.Remove("foodLifecycle");if(draft.Lifecycle!=null)node["foodLifecycle"]=draft.Lifecycle.DeepClone();node["scope"]=next;if(next=="food"&&draft.Actions==null)FoodLifecycle.Prepare(node,false);Changed();Show(id);};panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("适用对象"),scopeBox)));var memberships=(node["groups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).ToArray();panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("所属分组",memberships.Length==0?"未分组":string.Join(" · ",memberships)),Ui.Light("选择 ›",()=>{if(EditFunctionMembership(node)){Changed();Show(id);}}))));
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
                        var children=FoodLifecycle.EnsureStage(node,phase);var actionScope=phase==FoodLifecycle.Created?"food":"role";
                        foreach(var action in children.OfType<JsonObject>().ToArray())AddActionRow(card,action,children,()=>Show(id),0,actionScope);
                        card.Children.Add(Ui.Light("＋ 添加行为",()=>{if(EditActionVisual(null,actionScope) is JsonObject action){children.Add(action);Changed();Show(id);}}));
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
                foreach(var action in array.OfType<JsonObject>().ToArray())AddActionRow(actions,action,array,()=>Show(id),0,scope);
                actions.Children.Add(Ui.Light("＋ 添加行为",()=>{if(EditActionVisual(null,scope) is JsonObject action){array.Add(action);Changed();Show(id);}}));
                panel.Children.Add(Ui.Card(actions));
            }
            var rule=Ui.Card(Ui.Pair(Ui.Caption("条件组合规则","编辑素材包中的执行关系"),Ui.Light("查看 ›",()=>{if(EditRules()){Show(id);}})));panel.Children.Add(rule);
            DialogBody(dialog,panel,()=>{if(CommitChanges())dialog.DialogResult=true;});
            }
            Show(id);
            if(dialog.ShowDialog()!=true){editor.Document.Clear();foreach(var pair in snapshot)editor.Document[pair.Key]=pair.Value?.DeepClone();RemoveNewImages(originalFiles);dirty=creating&&id==selected?false:wasDirty;status.Text=dirty?previousStatus:"";}
            AuthoredFunctions();
        }
    }
    private bool EditFunctionMembership(JsonObject function)
    {
        var selected=(function["groups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).ToHashSet();
        var groups=(editor.Document["functionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Concat(selected).Where(x=>x.Length>0).Distinct().ToArray();
        var dialog=EditorDialog("所属分组",420,420);var panel=new StackPanel();
        foreach(var group in groups){var check=new CheckBox{Content=group,IsChecked=selected.Contains(group),Margin=new Thickness(0,4,0,4)};check.Click+=(_,_)=>{if(check.IsChecked==true)selected.Add(group);else selected.Remove(group);};panel.Children.Add(check);}
        if(groups.Length==0)panel.Children.Add(Ui.Caption("还没有功能分组","可在功能分组管理中新建。"));
        DialogBody(dialog,panel,()=>{function["groups"]=StringNodes(groups.Where(selected.Contains));dialog.DialogResult=true;});
        return dialog.ShowDialog()==true;
    }
    private bool EditFunctionGroups()
    {
        var membership=editor.FunctionPaths().ToDictionary(id=>id,id=>(editor.Function(id)["groups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).Distinct().ToList());
        var groups=(editor.Document["functionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Concat(membership.Values.SelectMany(x=>x)).Where(x=>x.Length>0).Distinct().ToList();
        var disabled=(editor.Document["disabledFunctionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").ToHashSet();
        var dialog=EditorDialog("功能分组",560,520);var panel=new StackPanel();var rows=new StackPanel();panel.Children.Add(rows);
        var add=Input("");panel.Children.Add(Ui.Pair(add,Ui.Light("新建分组",()=>{var name=add.Text.Trim();if(name.Length==0||groups.Contains(name))return;groups.Add(name);add.Text="";Refresh();})));
        void Refresh()
        {
            rows.Children.Clear();
            foreach(var group in groups.ToArray())
            {
                var card=new StackPanel();var name=Input(group);var controls=new StackPanel{Orientation=Orientation.Horizontal};var enabled=Ui.Switch(!disabled.Contains(group));enabled.Click+=(_,_)=>{if(enabled.IsChecked==true)disabled.Remove(group);else disabled.Add(group);};controls.Children.Add(enabled);
                controls.Children.Add(Ui.Light("重命名",()=>{var next=name.Text.Trim();if(next.Length==0||groups.Contains(next))return;groups[groups.IndexOf(group)]=next;if(disabled.Remove(group))disabled.Add(next);foreach(var list in membership.Values){var i=list.IndexOf(group);if(i>=0)list[i]=next;}Refresh();}));
                controls.Children.Add(Ui.Light("↑",()=>{var i=groups.IndexOf(group);if(i>0){groups.RemoveAt(i);groups.Insert(i-1,group);Refresh();}}));
                controls.Children.Add(Ui.Light("↓",()=>{var i=groups.IndexOf(group);if(i<groups.Count-1){groups.RemoveAt(i);groups.Insert(i+1,group);Refresh();}}));
                controls.Children.Add(Ui.Light("解散",()=>{groups.Remove(group);disabled.Remove(group);foreach(var list in membership.Values)list.Remove(group);Refresh();}));
                card.Children.Add(Ui.Pair(name,controls));card.Children.Add(Ui.Caption(membership.Values.Count(x=>x.Contains(group))+" 项功能"));rows.Children.Add(Ui.Card(card));
            }
        }
        Refresh();DialogBody(dialog,panel,()=>{editor.Document["functionGroups"]=StringNodes(groups);editor.Document["disabledFunctionGroups"]=StringNodes(groups.Where(disabled.Contains));foreach(var pair in membership)editor.Function(pair.Key)["groups"]=StringNodes(pair.Value);Changed();dialog.DialogResult=true;});
        return dialog.ShowDialog()==true;
    }
    private void AddActionRow(StackPanel panel,JsonObject node,JsonArray parent,Action refresh,int depth,string scope)
    {
        if(depth>24)return;
        var type=node["type"]?.ToString()??"未知行为";
        var title=AuthoredCapabilities.ActionName(type);
        var summary=type=="animation.set"?string.Join(" · ",(node["modes"] as JsonArray??new()).Select(x=>x?.ToString())):type=="variable.set"?(node["variable"]?.ToString()??"")+" · "+OperationLabel(node["operation"]?.ToString()??"set")+" "+ExpressionLabel(node["value"]):DescribeCondition(node["conditions"]);
        var box=new StackPanel{Margin=new Thickness(depth==0?0:12,3,0,3)};var buttons=new StackPanel{Orientation=Orientation.Horizontal};
        buttons.Children.Add(Ui.Light("编辑",()=>{
            if(type=="animation.set"){var modes=PickResources("动画",(node["modes"] as JsonArray??new()).Select(x=>x?.ToString()??""),true);if(modes==null)return;node["modes"]=new JsonArray(modes.Select(m=>(JsonNode?)JsonValue.Create(m)).ToArray());}
            else{if(EditActionVisual(node,scope) is not JsonObject edited)return;var i=parent.IndexOf(node);if(i<0)return;parent[i]=edited;}
            Changed();refresh();
        }));
        buttons.Children.Add(Ui.Light("条件",()=>{if(EditConditionTree("行为执行条件",node["conditions"]) is JsonObject c){node["conditions"]=c;Changed();refresh();}}));
        buttons.Children.Add(Ui.More(("上移",()=>{var i=parent.IndexOf(node);if(i<=0)return;parent.RemoveAt(i);parent.Insert(i-1,node);Changed();refresh();}),("下移",()=>{var i=parent.IndexOf(node);if(i<0||i>=parent.Count-1)return;parent.RemoveAt(i);parent.Insert(i+1,node);Changed();refresh();}),("删除",()=>{parent.Remove(node);Changed();refresh();})));
        box.Children.Add(Ui.Pair(Ui.Caption("行为 · "+title,summary),buttons));
        if(!AuthoredCapabilities.Actions.ContainsKey(type))box.Children.Add(Ui.Caption("平台兼容性","当前 Windows 不支持此行为；保留原配置。"));else{var issue=AuthoredCapabilities.ActionIssue(node,editor.Document,scope);if(issue!=null)box.Children.Add(Ui.Caption("异常",issue));}
        if(node["actions"] is JsonArray children){foreach(var child in children.OfType<JsonObject>().ToArray())AddActionRow(box,child,children,refresh,depth+1,scope);box.Children.Add(Ui.Light("＋ 添加子行为",()=>{if(EditActionVisual(null,scope) is JsonObject action){children.Add(action);Changed();refresh();}}));}
        panel.Children.Add(Ui.Card(box));
    }
    private static string DescribeCondition(JsonNode? node)
    {
        if(node is not JsonObject o)return "无附加条件";
        if(o["all"] is JsonArray all)return all.Count==0?"始终满足":"同时满足："+string.Join("；",all.Select(DescribeCondition));
        if(o["any"] is JsonArray any)return "任一满足："+string.Join("；",any.Select(DescribeCondition));
        if(o["not"] is JsonNode not)return "不满足："+DescribeCondition(not);
        if(o["event"] is JsonNode evt)return "事件："+EventLabel(evt.ToString());
        if(o["signal"] is JsonObject signal)return "事件："+EventLabel(signal["event"]?.ToString()??"")+" "+string.Join("；",(signal["filters"] as JsonArray??new()).Select(DescribeCondition));
        if(o["compound"] is JsonNode c)return "组合条件："+c;
        if(o["proximity"] is JsonObject proximity)return (proximity["mode"]?.ToString() switch{"enter"=>"进入范围","leave"=>"离开范围",_=>"处于范围内"})+" · "+proximity["distance"]+(proximity["unit"]?.ToString()=="px"?" px":" 角色宽度")+" · "+(proximity["target"]?.ToString()??"任意角色");
        if(o["query"] is JsonObject query)return "查询"+(query["source"]?.ToString()=="food"?"食物":"角色")+" · "+query["select"]+" · "+DescribeCondition(query["where"]);
        if(o["compare"] is JsonArray compare)return string.Join(" ",compare.Select((x,i)=>i==1?x?.ToString():ExpressionLabel(x)));
        return "其他平台或高级条件";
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
