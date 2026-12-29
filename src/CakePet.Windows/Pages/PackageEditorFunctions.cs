using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private void AuthoredFunctions(string? selected=null,bool creating=false,string? linkedScope=null,string? linkedCommand=null)
    {
        animationDetail=null;animationList=null;
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(320),MinWidth=220});
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var left=new DockPanel{Margin=new Thickness(0,0,8,0)};
        var detail=new ContentControl{Margin=new Thickness(8,0,0,0)};
        var splitter=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,Background=Ui.Brush("Line")};
        Grid.SetColumn(splitter,1);detail.Margin=new Thickness(0);var pane=Ui.ContentPane(detail);Grid.SetColumn(pane,2);layout.Children.Add(left);layout.Children.Add(splitter);layout.Children.Add(pane);host.Content=layout;
        var list=new StackPanel();var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var buttons=new List<(string Id,Button Row)>();
        string? active=null;JsonObject? snapshot=null;HashSet<string>? images=null;bool pendingNew=false;
        Dictionary<(string Id,string Scope),(JsonNode? Conditions,JsonNode? Actions,JsonNode? Lifecycle)> scopeDrafts=new();
        bool conditionsOpen=true,actionsOpen=true;var collapsedConditions=new HashSet<JsonObject>();
        expandedFolders.Add("authored:全部");
        var tools=new StackPanel{Orientation=Orientation.Horizontal};
        tools.Children.Add(Ui.Light("＋",()=>Create(null)));
        tools.Children.Add(Ui.More(("新建分组",()=>Manage(EditFunctionGroups)),("条件组合规则",()=>Manage(()=>EditRules())),("变量管理",()=>Manage(()=>{EditVariables();return true;}))));
        var header=Ui.Pair(Ui.Caption(linkedScope=="food"?"食物":linkedScope=="preview"?"首页预览":"功能"),tools);DockPanel.SetDock(header,Dock.Top);left.Children.Add(header);left.Children.Add(scroll);
        void Manage(Func<bool> edit){if(!FinishFunctionEdit())return;if(edit())CommitChanges();RefreshList();}
        void Create(string? group,string? copyFrom=null)
        {
            if(!FinishFunctionEdit()||!CommitChanges())return;
            snapshot=editor.Document.DeepClone().AsObject();images=SnapshotImages();pendingNew=true;
            var id=Guid.NewGuid().ToString("N");
            var node=copyFrom!=null?editor.Function(copyFrom).DeepClone().AsObject():new JsonObject{["name"]=linkedScope=="food"?"新食物":"新功能",["conditions"]=new JsonObject{["all"]=new JsonArray()},["actions"]=new JsonArray(),["groups"]=StringNodes(group==null?Array.Empty<string>():new[]{group})};
            if(copyFrom!=null)node["name"]=(node["name"]?.ToString()??copyFrom)+" 副本";
            if(linkedScope!=null){node["scope"]=linkedScope;if(linkedScope=="food"&&copyFrom==null)FoodLifecycle.Prepare(node,false);}
            editor.Functions[id]=node;Changed();Begin(id);
        }
        string ActionSummary(JsonObject node){var items=(node["actions"] as JsonArray??new()).OfType<JsonObject>().ToArray();var labels=new List<string>();foreach(var group in items.GroupBy(a=>a["type"]?.ToString()??"")){if(group.Key=="animation.set")labels.Add("动画 "+group.Sum(a=>(a["modes"] as JsonArray)?.Count??0)+" 项");else if(group.Key=="thinking.set")labels.Add("碎碎念 "+group.Sum(a=>(a["pool"] as JsonObject)?.Count??0)+" 条");else labels.Add(AuthoredCapabilities.ActionName(group.Key)+(group.Count()>1?" "+group.Count()+" 项":""));}return labels.Count==0?"无行为":string.Join("、",labels.Take(4))+(labels.Count>4?" 等":"");}
        void RefreshList()
        {
            var offset=scroll.VerticalOffset;list.Children.Clear();buttons.Clear();
            var ids=editor.FunctionPaths().Where(id=>linkedScope==null||(editor.Function(id)["scope"]?.ToString()??"role")==linkedScope).ToArray();
            var declared=(editor.Document["functionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0);
            var groups=new[]{"全部"}.Concat(declared).Concat(ids.SelectMany(id=>(editor.Function(id)["groups"] as JsonArray??new()).Select(x=>x?.ToString()??""))).Append("未分组").Where(x=>x.Length>0).Distinct();
            foreach(var group in groups)
            {
                var members=ids.Where(id=>{var gs=(editor.Function(id)["groups"] as JsonArray??new()).Select(x=>x?.ToString()).ToArray();return group=="全部"||(group=="未分组"?gs.Length==0:gs.Contains(group));}).ToArray();
                var body=new StackPanel();
                foreach(var id in members)
                {
                    var node=editor.Function(id);var name=node["name"]?.ToString()??id;
                    TextBlock CompactLine(string value,double size,bool muted){var line=Ui.Text(value,size,muted);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;line.ToolTip=value;return line;}
                    var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var title=CompactLine(name+(node["enabled"]?.ToString()=="false"?"（已禁用）":""),14,false);title.FontWeight=FontWeights.Medium;labels.Children.Add(title);
                    labels.Children.Add(CompactLine("条件："+(FoodLifecycle.IsLifecycle(node)?"食物出现时 · 食物被吃时":DescribeCondition(node["conditions"])),8,true));
                    labels.Children.Add(CompactLine("行为："+ActionSummary(node),8,true));
                    var row=Ui.Nav(name,()=>Open(id));row.Padding=new Thickness(0);row.Margin=new Thickness(0);row.BorderThickness=new Thickness(0);row.MinHeight=0;
                    var cardContent=new Grid();cardContent.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(44)});cardContent.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    var preview=new Border{Width=40,Height=40,Background=Ui.Brush("Sidebar"),CornerRadius=new CornerRadius(4),VerticalAlignment=VerticalAlignment.Center};cardContent.Children.Add(preview);
                    var mode=(node["actions"] as JsonArray??new()).OfType<JsonObject>().Where(n=>n["type"]?.ToString()=="animation.set").SelectMany(n=>(n["modes"] as JsonArray??new()).Select(m=>m?.ToString())).FirstOrDefault(m=>m!=null);if(mode!=null){var res=editor.Frames(mode).FirstOrDefault()?["res"]?.ToString();if(res!=null)preview.Child=Thumbnail(editor,res,40);}
                    Grid.SetColumn(labels,1);labels.Margin=new Thickness(3,0,0,0);cardContent.Children.Add(labels);row.Content=cardContent;row.Background=Ui.Brush(id==active?"AccentSoft":"Surface");row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    buttons.Add((id,row));
                    var more=Ui.More(("编辑",()=>Open(id)),("复制",()=>{if(!FinishFunctionEdit())return;var copy=editor.Function(id).DeepClone().AsObject();copy["name"]=(copy["name"]?.ToString()??id)+" 副本";editor.Functions[Guid.NewGuid().ToString("N")]=copy;Changed();CommitChanges();RefreshList();}),("启用／禁用",()=>{if(!FinishFunctionEdit())return;var n=editor.Function(id);var next=n["enabled"]?.ToString()=="false";if(MessageBox.Show(next?"启用此功能？":"禁用此功能？","功能状态",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;n["enabled"]=next;Changed();CommitChanges();RefreshList();}));
                    more.Width=24;more.Margin=new Thickness(2,0,0,0);more.Padding=new Thickness(2);var itemGrid=new Grid();itemGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});itemGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(24)});itemGrid.Children.Add(row);Grid.SetColumn(more,1);itemGrid.Children.Add(more);var itemCard=Ui.Card(itemGrid);itemCard.Padding=new Thickness(5,3,3,3);itemCard.Margin=new Thickness(0,0,0,3);itemCard.CornerRadius=new CornerRadius(6);body.Children.Add(itemCard);
                }
                var groupActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};var add=Ui.Light("＋",()=>Create(group is "全部" or "未分组"?null:group));add.Width=24;add.MinWidth=0;add.Padding=new Thickness(2);add.Margin=new Thickness(0);groupActions.Children.Add(add);
                var groupMore=Ui.More(("分组管理",()=>Manage(EditFunctionGroups)),("条件组合规则",()=>Manage(()=>EditRules())));groupMore.Width=24;groupMore.Margin=new Thickness(2,0,0,0);groupMore.Padding=new Thickness(2);groupActions.Children.Add(groupMore);
                list.Children.Add(ResourceFolder("authored:"+group,group,members.Length+"项",body,groupActions,search:false));
            }
            scroll.ScrollToVerticalOffset(offset);
        }
        void Clear(){active=null;snapshot=null;images=null;pendingNew=false;finishFunctionEdit=null;detail.Content=null;RefreshList();}
        void Cancel(){if(snapshot!=null)RestoreDocument(snapshot);if(images!=null)RemoveNewImages(images);Clear();}
        bool Accept(){if(!CommitChanges())return false;Clear();return true;}
        void Open(string id)
        {
            if(active==id)return;if(!FinishFunctionEdit()||!CommitChanges())return;
            snapshot=editor.Document.DeepClone().AsObject();images=SnapshotImages();pendingNew=false;Begin(id);
        }
        void Begin(string id)
        {
            active=id;scopeDrafts.Clear();collapsedConditions.Clear();collapsedActionNodes.Clear();conditionsOpen=true;actionsOpen=true;
            finishFunctionEdit=()=>{if(!dirty&&!pendingNew){Clear();return true;}var choice=MessageBox.Show("保存当前功能的修改？","功能编辑",MessageBoxButton.YesNoCancel);if(choice==MessageBoxResult.Cancel)return false;if(choice==MessageBoxResult.Yes)return Accept();Cancel();return true;};
            RefreshList();Render();
        }
        void Render()
        {
            if(active==null)return;var id=active;var node=editor.Function(id);
            var panel=new DockPanel();var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
            var name=new TextBox{Text=node["name"]?.ToString()??id,FontSize=19,BorderThickness=new Thickness(0,0,0,1),Background=Brushes.Transparent};
            name.TextChanged+=(_,_)=>{if(!string.IsNullOrWhiteSpace(name.Text)){node["name"]=name.Text.Trim();Changed();}};
            var scope=node["scope"]?.ToString()??"role";var scopes=new[]{"role","food","preview"};var scopeBox=new ComboBox{ItemsSource=new[]{"桌面角色","食物","首页预览"},SelectedIndex=Math.Max(0,Array.IndexOf(scopes,scope)),Width=110};scopeBox.SelectionChanged+=(_,_)=>{if(scopeBox.SelectedIndex<0)return;var next=scopes[scopeBox.SelectedIndex];if(next==scope)return;scopeDrafts[(id,scope)]=(node["conditions"]?.DeepClone(),node["actions"]?.DeepClone(),node["foodLifecycle"]?.DeepClone());scopeDrafts.TryGetValue((id,next),out var draft);node["conditions"]=draft.Conditions?.DeepClone()??new JsonObject{["all"]=new JsonArray()};node["actions"]=draft.Actions?.DeepClone()??new JsonArray();node.Remove("foodLifecycle");if(draft.Lifecycle!=null)node["foodLifecycle"]=draft.Lifecycle.DeepClone();node["scope"]=next;if(next=="food"&&draft.Actions==null)FoodLifecycle.Prepare(node,false);Changed();Render();};
            var titleRow=Ui.Pair(name,scopeBox);top.Children.Add(titleRow);
            var memberships=(node["groups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).ToArray();
            var settings=new StackPanel{Orientation=Orientation.Horizontal};
            var enabled=Ui.Light(node["enabled"]?.ToString()=="false"?"禁用 ▾":"启用 ▾",()=>{node["enabled"]=node["enabled"]?.ToString()=="false";Changed();Render();});

            settings.Children.Add(Ui.More(("删除功能",()=>{if(MessageBox.Show("删除这个功能？","删除",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;editor.Functions.Remove(id);Changed();if(!Accept())Cancel();})));
            top.Children.Add(Ui.Pair(Ui.Light("所属分组："+(memberships.Length==0?"未分组":string.Join(" · ",memberships)),()=>{if(EditFunctionMembership(node)){Changed();Render();}}),settings));
            var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            footer.Children.Add(Ui.Button("取消",Cancel));footer.Children.Add(Ui.Button("确定",()=>Accept(),true));var bottom=new DockPanel();DockPanel.SetDock(enabled,Dock.Left);bottom.Children.Add(enabled);if(memberships.Any(g=>(editor.Document["disabledFunctionGroups"] as JsonArray??new()).Any(v=>v?.ToString()==g))){var inherited=Ui.Text("所属分组已禁用",12,true);inherited.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(inherited,Dock.Left);bottom.Children.Add(inherited);}bottom.Children.Add(footer);DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
            var columns=new Grid{Margin=new Thickness(0,8,0,8)};
            columns.ColumnDefinitions.Add(new ColumnDefinition{Width=scope=="food"?new GridLength(0):new GridLength(1,GridUnitType.Star)});
            columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});columns.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});columns.RowDefinitions.Add(new RowDefinition{Height=new GridLength(0)});
            var condition=new StackPanel{Margin=new Thickness(0,0,5,0)};var behavior=new StackPanel{Margin=new Thickness(5,0,0,0)};
            var cs=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var bs=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var combined=new StackPanel();var shared=new ScrollViewer{Content=combined,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var contentHost=new ContentControl();panel.Children.Add(contentHost);
            bool? stackedMode=null;
            void ArrangeDetail(){bool stacked=scope!="food"&&contentHost.ActualWidth<300;if(stackedMode==stacked)return;stackedMode=stacked;contentHost.Content=null;cs.Content=null;bs.Content=null;combined.Children.Clear();columns.Children.Clear();if(stacked){condition.Margin=new Thickness(0);behavior.Margin=new Thickness(0);combined.Children.Add(condition);combined.Children.Add(behavior);contentHost.Content=shared;}else{condition.Margin=new Thickness(0,0,5,0);behavior.Margin=new Thickness(5,0,0,0);cs.Content=condition;bs.Content=behavior;Grid.SetColumn(bs,1);columns.Children.Add(cs);columns.Children.Add(bs);contentHost.Content=columns;}}
            contentHost.SizeChanged+=(_,_)=>ArrangeDetail();contentHost.Loaded+=(_,_)=>ArrangeDetail();ArrangeDetail();
            if(scope=="food")
            {
                if(!FoodLifecycle.IsLifecycle(node)||FoodLifecycle.Stage(node,FoodLifecycle.Created)==null)
                {
                    behavior.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("食物行为","将食物展示转换为出现和被吃两个阶段，保留原动画和旧投食变大设置。"),Ui.Light("编辑食物",()=>{FoodLifecycle.Prepare(node,true);Changed();Render();}))));
                }
                else
                {
                    void AddPhase(string phase,string title,string note)
                    {
                        var card=new StackPanel();card.Children.Add(Ui.Caption(title,note,true));
                        var children=FoodLifecycle.EnsureStage(node,phase);var actionScope=phase==FoodLifecycle.Created?"food":"role";
                        foreach(var action in children.OfType<JsonObject>().ToArray())AddActionRow(card,action,children,()=>Render(),0,actionScope);
                        card.Children.Add(Ui.Light("＋ 添加行为",()=>{if(EditActionVisual(null,actionScope) is JsonObject action){children.Add(action);Changed();Render();}}));
                        behavior.Children.Add(Ui.Card(card));
                    }
                    AddPhase(FoodLifecycle.Created,"食物出现时","编辑食物自身的动画、名称和属性。");
                    AddPhase(FoodLifecycle.Eaten,"食物被吃时","对吃到食物的角色执行行为。");
                }
            }

            else
            {
                var conditionCard=new StackPanel();conditionCard.Children.Add(Ui.Pair(Ui.FoldHeader("条件",conditionsOpen,()=>{conditionsOpen=!conditionsOpen;Render();}),Ui.Light("＋",()=>{if(EditConditionLeaf(null) is JsonObject added){var current=node["conditions"] as JsonObject??new JsonObject{["all"]=new JsonArray()};if(current["all"] is JsonArray all)all.Add(added);else node["conditions"]=new JsonObject{["all"]=new JsonArray(current.DeepClone(),added)};if(node["conditions"]==null)node["conditions"]=current;Changed();conditionsOpen=true;Render();}})));
                if(conditionsOpen)
                {
                    var root=node["conditions"] as JsonObject??new JsonObject{["all"]=new JsonArray()};
                    void Tree(StackPanel parent,JsonObject item,int depth,Action<JsonObject> replace,Action? remove,Action? duplicate=null)
                    {
                        if(depth>32)return;
                        var kind=new[]{"all","any","not"}.FirstOrDefault(k=>item.ContainsKey(k));
                        var card=new StackPanel{Margin=new Thickness(depth==0?0:8,2,0,2)};
                        var label=kind switch{"all"=>"同时满足","any"=>"任一满足","not"=>"不满足",_=>DescribeCondition(item)};
                        void EditItem(){var edited=kind==null?EditConditionLeaf(item):EditConditionTree("编辑条件",item);if(edited!=null){replace(edited);Changed();Render();}}
                        var operations=new List<(string Label,Action Run)>();if(kind!=null){operations.Add(("编辑逻辑组合",EditItem));operations.Add(("查看执行关系",()=>{if(EditRules())Render();}));}else operations.Add(("替换条件",()=>{if(EditConditionLeaf(null) is JsonObject edited){replace(edited);Changed();Render();}}));if(duplicate!=null)operations.Add(("复制",duplicate));
                        if(remove!=null)operations.Add(("删除",()=>{remove();Changed();Render();}));
                        card.Children.Add(Ui.Pair(kind==null?(FrameworkElement)ClickableEditorBody(Ui.Caption(label),EditItem):Ui.FoldHeader(label,!collapsedConditions.Contains(item),()=>{if(!collapsedConditions.Add(item))collapsedConditions.Remove(item);Render();}),Ui.More(operations.ToArray())));if(ConditionNotice(item) is string notice)card.Children.Add(Ui.Text(notice,12,true));
                        if(kind!=null&&collapsedConditions.Contains(item))card.Children.Add(Ui.Text(DescribeCondition(item),12,true));else if(kind!=null&&item[kind] is JsonArray children)
                        {
                            foreach(var child in children.OfType<JsonObject>().ToArray())Tree(card,child,depth+1,v=>{var i=children.IndexOf(child);if(i>=0)children[i]=v;},()=>children.Remove(child),()=>{var i=children.IndexOf(child);if(i>=0){children.Insert(i+1,child.DeepClone());Changed();Render();}});
                            if(kind!="not"||children.Count==0)card.Children.Add(Ui.Light("＋ 条件",()=>{if(EditConditionLeaf(null) is JsonObject added){children.Add(added);Changed();Render();}}));
                        }
                        else if(kind=="not"&&item[kind] is JsonObject child)Tree(card,child,depth+1,v=>item[kind]=v,null);
                        parent.Children.Add(Ui.Card(card));
                    }
                    Tree(conditionCard,root,0,v=>node["conditions"]=v,null);
                    conditionCard.Children.Add(Ui.Light("条件组合规则 ›",()=>{if(EditRules())Render();}));
                }
                else conditionCard.Children.Add(Ui.Text(DescribeCondition(node["conditions"]),12,true));
                condition.Children.Add(Ui.Card(conditionCard));
                var actions=new StackPanel();actions.Children.Add(Ui.Pair(Ui.FoldHeader("行为",actionsOpen,()=>{actionsOpen=!actionsOpen;Render();}),Ui.Light("＋",()=>{if(EditActionVisual(null,scope) is JsonObject action){if(node["actions"] is not JsonArray a){a=new JsonArray();node["actions"]=a;}a.Add(action);Changed();actionsOpen=true;Render();}})));
                if(node["actions"] is not JsonArray array){array=new JsonArray();node["actions"]=array;}
                if(actionsOpen)foreach(var action in array.OfType<JsonObject>().ToArray())AddActionRow(actions,action,array,Render,0,scope);else actions.Children.Add(Ui.Text(ActionSummary(node),12,true));
                behavior.Children.Add(Ui.Card(actions));
            }
            detail.Content=panel;
        }
        RefreshList();
        if(creating)Create(null,linkedCommand=="copy"?selected:null);
        else if(selected!=null&&editor.FunctionPaths().Contains(selected))Open(selected);
        else if(linkedScope=="preview")
        {
            var candidate=editor.FunctionPaths().Where(id=>editor.Function(id)["scope"]?.ToString()=="preview").FirstOrDefault(id=>{
                var node=editor.Function(id);bool tap=(node["conditions"]?.ToJsonString()??"").Contains("input.tap",StringComparison.Ordinal);return tap==(linkedCommand=="interaction");});
            if(candidate!=null)Open(candidate);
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
    private readonly HashSet<JsonObject> collapsedActionNodes=new();
    private void AddActionRow(StackPanel panel,JsonObject node,JsonArray parent,Action refresh,int depth,string scope)
    {
        if(depth>24)return;
        var type=node["type"]?.ToString()??"未知行为";
        var title=AuthoredCapabilities.ActionName(type);
        var summary=ActionParameterSummary(node);
        var box=new StackPanel{Margin=new Thickness(depth==0?0:8,2,0,2)};var buttons=new StackPanel{Orientation=Orientation.Horizontal};
        void EditItem(){if(EditActionVisual(node,scope) is not JsonObject edited)return;var i=parent.IndexOf(node);if(i<0)return;parent[i]=edited;Changed();refresh();}
        if(node["actions"] is JsonArray)buttons.Children.Add(Ui.Light("编辑",EditItem));
        buttons.Children.Add(Ui.More(("上移",()=>{var i=parent.IndexOf(node);if(i<=0)return;parent.RemoveAt(i);parent.Insert(i-1,node);Changed();refresh();}),("下移",()=>{var i=parent.IndexOf(node);if(i<0||i>=parent.Count-1)return;parent.RemoveAt(i);parent.Insert(i+1,node);Changed();refresh();}),("复制",()=>{var i=parent.IndexOf(node);if(i>=0){parent.Insert(i+1,node.DeepClone());Changed();refresh();}}),("删除",()=>{parent.Remove(node);Changed();refresh();})));
        var body=Ui.Caption(title,summary);
        if(node["conditions"] is JsonObject executionCondition)body.Children.Add(Ui.Text("执行条件："+DescribeCondition(executionCondition),10,true));
        FrameworkElement editBody=body;
        if(type=="animation.set"){
            var row=new DockPanel();var modes=(node["modes"] as JsonArray??new()).Select(m=>m?.ToString()).Where(m=>!string.IsNullOrEmpty(m)).ToArray();
            var res=modes.SelectMany(m=>editor.Frames(m!)).Select(f=>f?["res"]?.ToString()).FirstOrDefault(v=>!string.IsNullOrEmpty(v));
            if(res!=null){var preview=Thumbnail(editor,res,44);preview.Margin=new Thickness(0,0,5,0);DockPanel.SetDock(preview,Dock.Left);row.Children.Add(preview);}
            row.Children.Add(body);editBody=row;
        }
        box.Children.Add(Ui.Pair(node["actions"] is JsonArray?(FrameworkElement)Ui.FoldHeader(title,!collapsedActionNodes.Contains(node),()=>{if(!collapsedActionNodes.Add(node))collapsedActionNodes.Remove(node);refresh();}):ClickableEditorBody(editBody,EditItem),buttons));
        if(!AuthoredCapabilities.Actions.ContainsKey(type))box.Children.Add(Ui.Caption("平台兼容性","当前 Windows 不支持此行为；保留原配置。"));else{var issue=AuthoredCapabilities.ActionIssue(node,editor.Document,scope);if(issue!=null)box.Children.Add(Ui.Caption("异常",issue));}
        if(node["actions"] is JsonArray children&&collapsedActionNodes.Contains(node))box.Children.Add(Ui.Text(children.Count+" 项子行为",12,true));else if(node["actions"] is JsonArray expandedChildren){foreach(var child in expandedChildren.OfType<JsonObject>().ToArray())AddActionRow(box,child,expandedChildren,refresh,depth+1,scope);box.Children.Add(Ui.Light("＋ 添加子行为",()=>{if(EditActionVisual(null,scope) is JsonObject action){expandedChildren.Add(action);Changed();refresh();}}));}
        panel.Children.Add(Ui.Card(box));
    }
    private string ActionParameterSummary(JsonObject node)
    {
        var type=node["type"]?.ToString()??"";
        if(type=="animation.set")return string.Join(" · ",(node["modes"] as JsonArray??new()).Select(m=>m?.ToString()))+"\n"+(node["interrupt"]?.ToString()=="false"?"不打断":"允许打断")+" · "+(node["avoidCurrent"]?.ToString()=="true"?"避免重复":"允许重复");
        if(type=="thinking.set")return (node["policy"]?.ToString() switch{"off"=>"不播放","hold"=>"持续",_=>"轮播"})+" · "+((node["pool"] as JsonObject)?.Count??0)+" 条";
        if(type=="variable.set")return ReferenceLabel("[self.vars."+(node["variable"]?.ToString()??"")+"]")+" "+OperationLabel(node["operation"]?.ToString()??"set")+" "+ExpressionLabel(node["value"]);
        if(type=="config.set"){var key=node["setting"]?.ToString()??"";return (RoleSettingCapabilities.Entries.TryGetValue(key,out var setting)?setting.Name:"角色设置")+" "+OperationLabel(node["operation"]?.ToString()??"set")+(node["value"]!=null?" "+ExpressionLabel(node["value"]):"");}
        if(node["actions"] is JsonArray children)return children.Count+" 项行为";
        if(node["value"] is JsonNode value)return ExpressionLabel(value);
        if(node["direction"] is JsonNode direction)return direction.ToString()=="left"?"左":"右";
        if(node["target"] is JsonNode target)return ExpressionLabel(target);
        if(node["timer"] is JsonNode timer)return timer.ToString()+(node["seconds"]!=null?" · "+ExpressionLabel(node["seconds"])+" 秒":"");
        if(node["name"] is JsonNode name)return ExpressionLabel(name);
        return "";
    }
    private static FrameworkElement ClickableEditorBody(FrameworkElement body,Action edit){var button=new Button{Content=body,Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand};button.Click+=(_,_)=>edit();return button;}
    private string DescribeCondition(JsonNode? node)
    {
        if(node is not JsonObject o)return "无附加条件";
        if(o["all"] is JsonArray all)return all.Count==0?"始终满足":"同时满足："+string.Join("；",all.Select(DescribeCondition));
        if(o["any"] is JsonArray any)return "任一满足："+string.Join("；",any.Select(DescribeCondition));
        if(o["not"] is JsonArray negated)return "不满足："+string.Join("；",negated.Select(DescribeCondition));if(o["not"] is JsonNode not)return "不满足："+DescribeCondition(not);
        if(o["event"] is JsonNode evt)return "事件："+EventLabel(evt.ToString());
        if(o["signal"] is JsonObject signal)return "事件："+EventLabel(signal["event"]?.ToString()??"")+" "+string.Join("；",(signal["filters"] as JsonArray??new()).Select(DescribeCondition));
        if(o["compound"] is JsonNode c)return "组合条件："+(editor.Document["compoundConditions"]?[c.ToString()]?["name"]?.ToString()??"已定义的组合");
        if(o["proximity"] is JsonObject proximity)return (proximity["mode"]?.ToString() switch{"enter"=>"进入范围","leave"=>"离开范围",_=>"处于范围内"})+" · "+proximity["distance"]+(proximity["unit"]?.ToString()=="px"?" px":" 角色宽度")+" · "+(proximity["target"] is JsonNode target?ExpressionLabel(target):"任意角色");
        if(o["query"] is JsonObject query)return "查询"+(query["source"]?.ToString()=="food"?"食物":"角色")+" · "+(query["select"]?.ToString() switch{"nearest"=>"最近","farthest"=>"最远","first"=>"第一个","random"=>"随机",_=>"查询对象"})+" · "+DescribeCondition(query["where"]);
        if(o["compare"] is JsonArray compare)return string.Join(" ",compare.Select((x,i)=>i==1?CompareDisplay(x?.ToString()):ExpressionLabel(x)));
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
