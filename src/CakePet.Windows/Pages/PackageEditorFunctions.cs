using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static readonly string[] FunctionPlatforms=["all","windows","android"];
    private static readonly string[] FunctionPlatformNames=["通用","仅 Windows","仅 Android"];
    private static int FunctionPlatformIndex(JsonObject node)
    {
        string value=node["platform"]?.ToString()??"";
        return value.Length==0?0:Array.IndexOf(FunctionPlatforms,value);
    }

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
        bool linkedSettings=linkedCommand=="mouse"||linkedCommand?.StartsWith("link:")==true;
        string[]? relatedIds=linkedCommand?.StartsWith("link:")==true?selected?.Split(' '):null;
        string relatedTitle=relatedIds==null?"鼠标交互":linkedCommand![5..];
        if(relatedIds!=null)selected=relatedIds[0];
        FrameworkElement Welcome()=>StartPane("功能","选择功能查看触发条件和行为，或创建一个新功能。","新建功能",()=>Create(null));
        var query=new TextBox();detail.Content=Welcome();var tools=new StackPanel{Orientation=Orientation.Horizontal};
        if(relatedIds==null)tools.Children.Add(Ui.Light("＋",()=>Create(null)));
        if(!linkedSettings)tools.Children.Add(Ui.More(("新建分组",()=>Manage(EditFunctionGroups)),("条件组合规则",()=>Manage(()=>EditRules())),("变量管理",()=>Manage(()=>{EditVariables();return true;}))));
        bool LinkedBinding(string id)=>relatedIds!=null?relatedIds.Contains(id):(editor.Function(id)["groups"] as JsonArray)?.Any(g=>g?.ToString()=="鼠标交互")==true||
            editor.Function(id)["conditions"]?.ToJsonString().Contains("mouse.",StringComparison.Ordinal)==true;
        if(linkedSettings)expandedFolders.Add("authored:"+relatedTitle);
        var header=Ui.Pair(Ui.Caption(linkedSettings?relatedTitle:linkedScope=="food"?"食物":linkedScope=="preview"?"首页预览":"功能"),tools);DockPanel.SetDock(header,Dock.Top);left.Children.Add(header);
        if(!linkedSettings){
            var plans=Ui.Light("玩法方案与设置页",()=>Manage(EditBehavior));
            DockPanel.SetDock(plans,Dock.Top);left.Children.Add(plans);
        }
        var field=Ui.Search(query,"搜索功能");DockPanel.SetDock(field,Dock.Top);left.Children.Add(field);left.Children.Add(scroll);
        query.TextChanged+=(_,_)=>RefreshList();
        void Manage(Func<bool> edit){if(!FinishFunctionEdit())return;if(edit())CommitChanges();RefreshList();}
        void Create(string? group,string? copyFrom=null)
        {
            if(!FinishFunctionEdit()||!CommitChanges())return;
            snapshot=editor.Document.DeepClone().AsObject();images=SnapshotImages();pendingNew=true;
            var id=Guid.NewGuid().ToString("N");
            if(linkedCommand=="mouse")group??="鼠标交互";
            var node=copyFrom!=null?editor.Function(copyFrom).DeepClone().AsObject():new JsonObject{["name"]=linkedScope=="food"?"新食物":"新功能",["conditions"]=new JsonObject{["all"]=new JsonArray()},["actions"]=new JsonArray(),["groups"]=StringNodes(group==null?Array.Empty<string>():new[]{group})};
            if(copyFrom!=null)node["name"]=(node["name"]?.ToString()??copyFrom)+" 副本";
            if(linkedScope!=null){node["scope"]=linkedScope;if(linkedScope=="food"&&copyFrom==null)FoodLifecycle.Prepare(node,false);}
            editor.Functions[id]=node;Changed();Begin(id);
        }
        string ActionSummary(JsonObject node)
        {
            var items=editor.ActionNodes(node["actions"] as JsonArray).Where(x=>x["actions"] is not JsonArray).ToArray();
            var animations=items.Where(x=>x["type"]?.ToString()=="animation.set").ToArray();var thinking=items.Where(x=>x["type"]?.ToString()=="thinking.set").ToArray();var labels=new List<string>();
            if(animations.Length>0)labels.Add("动画 "+animations.Sum(x=>(x["modes"] as JsonArray)?.Count??0)+" 项");
            if(thinking.Length>0)labels.Add(thinking.All(x=>x["policy"]?.ToString()=="off")?"不播放碎碎念":"碎碎念 "+thinking.Sum(x=>(x["pool"] as JsonObject)?.Count??0)+" 条");
            var others=items.Where(x=>x["type"]?.ToString() is not ("animation.set" or "thinking.set")).Select(x=>ActionCardTitle(x)+(ActionCompatibility(x["type"]?.ToString()??"") is string tag?" · "+tag:"")).Distinct().ToArray();
            if(others.Length>0)labels.Add(CompactActionList(others,2));return labels.Count==0?"未配置行为":string.Join("、",labels);
        }
        void GroupOperation(string group,string operation)
        {
            if(!FinishFunctionEdit()||!CommitChanges())return;
            var declared=(editor.Document["functionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Concat(editor.FunctionPaths().SelectMany(id=>(editor.Function(id)["groups"] as JsonArray??new()).Select(x=>x?.ToString()??""))).Where(x=>x.Length>0).Distinct().ToList();
            var disabled=(editor.Document["disabledFunctionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").ToHashSet();
            if(operation=="toggle"){var enable=disabled.Contains(group);if(enable)disabled.Remove(group);else disabled.Add(group);}
            else
            {
                string? next=null;if(operation=="rename"){next=AskName("重命名分组","分组名称",group);if(string.IsNullOrWhiteSpace(next)||next==group)return;if(next is "全部" or "未分组"||declared.Contains(next)){Notice.Show("分组名称无效或已存在。");return;}}
                else if(Notice.Show("仅删除分组，保留其中的全部功能。","删除分组",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                declared=declared.Select(x=>x==group?next:x).OfType<string>().ToList();
                if(disabled.Remove(group)&&next!=null)disabled.Add(next);
                foreach(var id in editor.FunctionPaths().ToArray()){var node=editor.Function(id);var memberships=(node["groups"] as JsonArray??new()).Select(x=>x?.ToString()??"").ToArray();if(memberships.Contains(group))node["groups"]=StringNodes(memberships.Select(x=>x==group?next:x).OfType<string>());}
                if(expandedFolders.Remove("authored:"+group)&&next!=null)expandedFolders.Add("authored:"+next);
            }
            editor.Document["functionGroups"]=StringNodes(declared);editor.Document["disabledFunctionGroups"]=StringNodes(disabled);Changed();CommitChanges();RefreshList();
        }
        void ToggleFunction(string id)
        {
            if(!FinishFunctionEdit())return;var node=editor.Function(id);var enable=node["enabled"]?.ToString()=="false";

            node["enabled"]=enable;Changed();CommitChanges();RefreshList();
        }
        void RefreshList()
        {
            var offset=scroll.VerticalOffset;list.Children.Clear();buttons.Clear();
            var ids=editor.FunctionPaths().Where(id=>(editor.Function(id)["name"]?.ToString()??id).Contains(query.Text,StringComparison.OrdinalIgnoreCase)).Where(id=>linkedScope==null||(editor.Function(id)["scope"]?.ToString()??"role")==linkedScope).ToArray();
            var declared=(editor.Document["functionGroups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0);
            var groups=new[]{"全部"}.Concat(declared).Concat(ids.SelectMany(id=>(editor.Function(id)["groups"] as JsonArray??new()).Select(x=>x?.ToString()??""))).Append("未分组").Where(x=>x.Length>0).Distinct();
            if(linkedSettings)
            {
                ids=ids.Where(LinkedBinding).ToArray();
                groups=new[]{relatedTitle};
            }
            foreach(var group in groups)
            {
                var members=linkedSettings?ids:ids.Where(id=>{var gs=(editor.Function(id)["groups"] as JsonArray??new()).Select(x=>x?.ToString()).ToArray();return group=="全部"||(group=="未分组"?gs.Length==0:gs.Contains(group));}).ToArray();
                var body=new StackPanel();
                void Populate(){foreach(var id in members)
                {
                    var node=editor.Function(id);var name=node["name"]?.ToString()??id;
                    TextBlock CompactLine(string value,double size,bool muted){var line=Ui.Text(value,size,muted);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;line.ToolTip=value;return line;}
                    var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var title=CompactLine(name,14,false);title.FontWeight=FontWeights.Medium;
                    int platform=FunctionPlatformIndex(node);
                    var badges=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                    badges.Children.Add(new Border{Background=Ui.Brush(platform==1?"AccentSoft":"Tile"),CornerRadius=new CornerRadius(4),
                        Margin=new Thickness(5,0,0,0),Padding=new Thickness(4,1,4,1),
                        Child=Ui.Text(platform<0?"未知平台":FunctionPlatformNames[platform],10,true)});
                    if(node["enabled"]?.ToString()=="false")badges.Children.Add(Ui.DisabledBadge(()=>ToggleFunction(id)));
                    labels.Children.Add(Ui.TitleWithAccessory(title,badges));
                    labels.Children.Add(CompactLine("条件："+(FoodLifecycle.IsLifecycle(node)?"食物出现时 · 食物被吃时":CompactConditionSummary(node["conditions"])),10,true));
                    labels.Children.Add(CompactLine("行为："+ActionSummary(node),10,true));
                    var row=Ui.Nav(name,()=>Open(id));row.Padding=new Thickness(0);row.Margin=new Thickness(0);row.BorderThickness=new Thickness(0);row.MinHeight=0;
                    var cardContent=new Grid();cardContent.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(44)});cardContent.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    var preview=new Border{Width=40,Height=40,Background=Ui.Brush("Sky"),CornerRadius=new CornerRadius(11),VerticalAlignment=VerticalAlignment.Center};cardContent.Children.Add(preview);
                    var modes=editor.ActionNodes(node["actions"] as JsonArray).Where(n=>n["type"]?.ToString()=="animation.set").SelectMany(n=>(n["modes"] as JsonArray??new()).Select(m=>m?.ToString()??"")).Where(m=>m.Length>0).Distinct().ToArray();
                    preview.Child=ActionPreview(modes,40);
                    Grid.SetColumn(labels,1);labels.Margin=new Thickness(3,0,0,0);cardContent.Children.Add(labels);row.Content=cardContent;row.Background=Ui.Brush(id==active?"AccentSoft":"Surface");row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    buttons.Add((id,row));
                    var more=Ui.More(("编辑",()=>Open(id)),("复制",()=>{if(!FinishFunctionEdit())return;var copy=editor.Function(id).DeepClone().AsObject();copy["name"]=(copy["name"]?.ToString()??id)+" 副本";editor.Functions[Guid.NewGuid().ToString("N")]=copy;Changed();CommitChanges();RefreshList();}),(node["enabled"]?.ToString()=="false"?"启用":"禁用",()=>ToggleFunction(id)));
                    more.Width=24;more.Margin=new Thickness(2,0,0,0);more.Padding=new Thickness(2);var itemGrid=new Grid();itemGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});itemGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(24)});itemGrid.Children.Add(row);Grid.SetColumn(more,1);itemGrid.Children.Add(more);var itemCard=Ui.Card(itemGrid);itemCard.Padding=new Thickness(5,3,3,3);itemCard.Margin=new Thickness(0,0,0,3);itemCard.CornerRadius=new CornerRadius(6);body.Children.Add(itemCard);
                }}
                var groupActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};var add=Ui.Light("＋",()=>{expandedFolders.Add("authored:"+group);Create(group is "全部" or "未分组"?null:group);});add.Width=24;add.MinWidth=0;add.Padding=new Thickness(2);add.Margin=new Thickness(0);if(relatedIds==null)groupActions.Children.Add(add);
                bool groupDisabled=(editor.Document["disabledFunctionGroups"] as JsonArray??new()).Any(x=>x?.ToString()==group);
                if(!linkedSettings&&group is not ("全部" or "未分组")){var groupMore=Ui.More(("重命名分组",()=>GroupOperation(group,"rename")),(groupDisabled?"启用":"禁用",()=>GroupOperation(group,"toggle")),("删除分组",()=>GroupOperation(group,"delete")));groupMore.Width=28;groupMore.Margin=new Thickness(2,0,0,0);groupMore.Padding=new Thickness(2);groupActions.Children.Add(groupMore);}
                var folder=ResourceFolder("authored:"+group,group,members.Length+"项",body,groupActions,search:query.Text.Length>0,titleAccessory:groupDisabled?Ui.DisabledBadge(()=>GroupOperation(group,"toggle")):null);LoadOnExpand(folder,Populate);list.Children.Add(folder);
            }
            scroll.ScrollToVerticalOffset(offset);
        }
        void Clear(){active=null;snapshot=null;images=null;pendingNew=false;finishFunctionEdit=null;detail.Content=Welcome();RefreshList();}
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
            // Show the branch conditions first. Expand a branch to edit its effects.
            if(editor.Function(id)["actions"] is JsonArray topActions)
                foreach(var parent in topActions.OfType<JsonObject>())
                    if(parent["actions"] is JsonArray branches)
                        foreach(var child in branches.OfType<JsonObject>())
                            if(child["actions"] is JsonArray)collapsedActionNodes.Add(child);
            finishFunctionEdit=()=>{if(!dirty&&!pendingNew){Clear();return true;}if(Staged)return Accept();var choice=Notice.Show("保存当前功能的修改？","功能编辑",MessageBoxButton.YesNoCancel);if(choice==MessageBoxResult.Cancel)return false;if(choice==MessageBoxResult.Yes)return Accept();Cancel();return true;};
            RefreshList();Render();
        }
        void Render()
        {
            if(active==null)return;var id=active;var node=editor.Function(id);
            var panel=new DockPanel();var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
            var name=new TextBox{Text=node["name"]?.ToString()??id,FontSize=19,BorderThickness=new Thickness(0,0,0,1),Background=Brushes.Transparent};
            name.TextChanged+=(_,_)=>{if(!string.IsNullOrWhiteSpace(name.Text)){node["name"]=name.Text.Trim();Changed();}};
            var scope=node["scope"]?.ToString()??"role";var scopes=new[]{"role","food","preview"};var scopeBox=new ComboBox{ItemsSource=new[]{"桌面角色","食物","首页预览"},SelectedIndex=Math.Max(0,Array.IndexOf(scopes,scope)),Width=110};scopeBox.SelectionChanged+=(_,_)=>{if(scopeBox.SelectedIndex<0)return;var next=scopes[scopeBox.SelectedIndex];if(next==scope)return;scopeDrafts[(id,scope)]=(node["conditions"]?.DeepClone(),node["actions"]?.DeepClone(),node["foodLifecycle"]?.DeepClone());scopeDrafts.TryGetValue((id,next),out var draft);node["conditions"]=draft.Conditions?.DeepClone()??new JsonObject{["all"]=new JsonArray()};node["actions"]=draft.Actions?.DeepClone()??new JsonArray();node.Remove("foodLifecycle");if(draft.Lifecycle!=null)node["foodLifecycle"]=draft.Lifecycle.DeepClone();node["scope"]=next;if(next=="food"&&draft.Actions==null)FoodLifecycle.Prepare(node,false);Changed();Render();};

            var memberships=(node["groups"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).ToArray();
            var settings=new StackPanel{Orientation=Orientation.Horizontal};
            var enabled=Ui.Light(node["enabled"]?.ToString()=="false"?"禁用 ▾":"启用 ▾",()=>{});
            var statusMenu=new ContextMenu();foreach(var state in new[]{true,false}){var item=new MenuItem{Header=state?"启用":"禁用",IsCheckable=true,IsChecked=(node["enabled"]?.ToString()!="false")==state};item.Click+=(_,_)=>{node["enabled"]=state;Changed();Render();};statusMenu.Items.Add(item);}enabled.ContextMenu=statusMenu;enabled.Click+=(_,_)=>{statusMenu.PlacementTarget=enabled;statusMenu.IsOpen=true;};

            settings.Children.Add(Ui.More(("允许玩家调整概率…",()=>ExposeChance(node,Render)),("触发概率",()=>{
                var d=EditorDialog("触发概率",460,280);
                var options=new StackPanel();
                options.Children.Add(Ui.Caption("每次满足条件时","填 0 到 1 的数值，或选择玩家能调整的方案参数。"));
                var read=TypedValue(options,"概率","number",node["probability"]??JsonValue.Create(1));
                DialogBody(d,options,()=>{
                    var value=read();
                    if(value==null)return;
                    if(!value.ToString().StartsWith("[")&&(!double.TryParse(value.ToString(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var chance)||!double.IsFinite(chance)||chance<0||chance>1)){
                        Notice.Show("概率需要在 0 和 1 之间。");return;
                    }
                    node["probability"]=value.DeepClone();Changed();d.DialogResult=true;
                });
                d.ShowDialog();
            }),("删除功能",()=>{if(Notice.Show("删除这个功能？","删除",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;editor.Functions.Remove(id);Changed();if(!Accept())Cancel();})));
            var titleTools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};titleTools.Children.Add(scopeBox);
            var groupButton=Ui.Light("",()=>{if(EditFunctionMembership(node)){Changed();Render();}});var groupLabel=memberships.Length==0?"未分组":string.Join(" · ",memberships);var groupText=Ui.Text(groupLabel,12);groupText.MaxWidth=100;groupText.TextWrapping=TextWrapping.NoWrap;groupText.TextTrimming=TextTrimming.CharacterEllipsis;groupButton.Content=groupText;groupButton.ToolTip="所属分组："+groupLabel;groupButton.Margin=new Thickness(4,0,0,0);titleTools.Children.Add(groupButton);titleTools.Children.Add(settings);top.Children.Add(Ui.Pair(name,titleTools));
            var links=editor.Preview().Profiles.Links(id);
            if(links.Length>0)top.Children.Add(Ui.Text("关联玩法与设置 · "+links,12,true));
            var platformBox=new ComboBox{ItemsSource=FunctionPlatformNames,SelectedIndex=FunctionPlatformIndex(node),
                Width=116,FontSize=12,Margin=new Thickness(0,0,6,0),ToolTip="适用平台"};
            System.Windows.Automation.AutomationProperties.SetName(platformBox,"适用平台");
            platformBox.SelectionChanged+=(_,_)=>{
                if(platformBox.SelectedIndex<0)return;
                node["platform"]=FunctionPlatforms[platformBox.SelectedIndex];
                Changed();RefreshList();
            };
            var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            footer.Children.Add(Ui.Button("取消",()=>{Cancel();if(linkedScope!=null&&!Staged)back();}));footer.Children.Add(Ui.Button("确定",()=>{if(Accept()&&linkedScope!=null&&!Staged)back();},true));var bottom=new DockPanel();DockPanel.SetDock(enabled,Dock.Left);bottom.Children.Add(enabled);DockPanel.SetDock(platformBox,Dock.Left);bottom.Children.Add(platformBox);if(memberships.Any(g=>(editor.Document["disabledFunctionGroups"] as JsonArray??new()).Any(v=>v?.ToString()==g))){var inherited=Ui.Text("所属分组已禁用",12,true);inherited.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(inherited,Dock.Left);bottom.Children.Add(inherited);}bottom.Children.Add(footer);DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
            var columns=new Grid{Margin=new Thickness(0,8,0,8)};
            columns.ColumnDefinitions.Add(new ColumnDefinition{Width=scope=="food"?new GridLength(0):new GridLength(1,GridUnitType.Star)});
            columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});columns.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});columns.RowDefinitions.Add(new RowDefinition{Height=new GridLength(0)});
            var condition=new StackPanel{Margin=new Thickness(0,0,5,0)};var behavior=new StackPanel{Margin=new Thickness(5,0,0,0)};
            var cs=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var bs=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var combined=new StackPanel();var shared=new ScrollViewer{Content=combined,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var contentHost=new ContentControl();panel.Children.Add(contentHost);
            bool? stackedMode=null;
            void ArrangeDetail(){bool stacked=scope!="food"&&contentHost.ActualWidth<620;if(stackedMode==stacked)return;stackedMode=stacked;contentHost.Content=null;cs.Content=null;bs.Content=null;combined.Children.Clear();columns.Children.Clear();if(stacked){condition.Margin=new Thickness(0);behavior.Margin=new Thickness(0);combined.Children.Add(condition);combined.Children.Add(behavior);contentHost.Content=shared;}else{condition.Margin=new Thickness(0,0,5,0);behavior.Margin=new Thickness(5,0,0,0);cs.Content=condition;bs.Content=behavior;Grid.SetColumn(bs,1);columns.Children.Add(cs);columns.Children.Add(bs);contentHost.Content=columns;}}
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
                var conditionCard=new StackPanel();conditionCard.Children.Add(Ui.Pair(Ui.FoldHeader("条件",conditionsOpen,()=>{conditionsOpen=!conditionsOpen;Render();}),Ui.Light("＋",()=>{if(EditConditionLeaf(null,scope) is JsonObject added){var current=node["conditions"] as JsonObject??new JsonObject{["all"]=new JsonArray()};if(current["all"] is JsonArray all)all.Add(added);else node["conditions"]=new JsonObject{["all"]=new JsonArray(current.DeepClone(),added)};if(node["conditions"]==null)node["conditions"]=current;Changed();conditionsOpen=true;Render();}})));
                if(conditionsOpen)
                {
                    var root=node["conditions"] as JsonObject??new JsonObject{["all"]=new JsonArray()};if(node["conditions"]==null)node["conditions"]=root;
                    RenderConditionCards(conditionCard,root,0,v=>node["conditions"]=v,null,scope,collapsedConditions,()=>{Changed();Render();},Render,true);
                    conditionCard.Children.Add(Ui.Light("条件组合规则 ›",()=>{if(EditRules())Render();}));
                }
                else{var remark=Ui.Text(DescribeCondition(node["conditions"]),12,true);remark.TextWrapping=TextWrapping.NoWrap;remark.TextTrimming=TextTrimming.CharacterEllipsis;remark.ToolTip=remark.Text;conditionCard.Children.Add(remark);}
                condition.Children.Add(Ui.Card(conditionCard));
                var actions=new StackPanel();actions.Children.Add(Ui.Pair(Ui.FoldHeader("行为",actionsOpen,()=>{actionsOpen=!actionsOpen;Render();}),Ui.Light("＋",()=>{if(EditActionVisual(null,scope) is JsonObject action){if(node["actions"] is not JsonArray a){a=new JsonArray();node["actions"]=a;}a.Add(action);Changed();actionsOpen=true;Render();}})));
                if(node["actions"] is not JsonArray array){array=new JsonArray();node["actions"]=array;}
                if(actionsOpen)foreach(var action in array.OfType<JsonObject>().ToArray())AddActionRow(actions,action,array,Render,0,scope);else actions.Children.Add(Ui.CompactText(ActionSummary(node),12,true));
                behavior.Children.Add(Ui.Card(actions));
            }
            detail.Content=panel;
        }
        RefreshList();
        if(creating)Create(null,linkedCommand=="copy"?selected:null);
        else if(selected!=null&&editor.FunctionPaths().Contains(selected))Open(selected);
        else if(linkedSettings)
        {
            var candidate=editor.FunctionPaths().Where(id=>(editor.Function(id)["scope"]?.ToString()??"role")=="role")
                .Where(LinkedBinding).OrderByDescending(id=>editor.Function(id)["conditions"]?.ToJsonString().Contains("mouse.leftDown")==true)
                .FirstOrDefault();
            if(candidate!=null)Open(candidate);
        }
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
    private static string CompactActionList(IEnumerable<string> items,int limit=3){var values=items.Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray();return string.Join("、",values.Take(limit))+(values.Length>limit?" 等 "+values.Length+" 项":"");}
    private string CompactConditionSummary(JsonNode? node)
    {
        if(node is JsonObject o){if(o["any"] is JsonArray any)return "任一条件组合（"+any.Count+" 组）";if(o["all"] is JsonArray all){var summary=CompactActionList(all.Select(DescribeCondition),2);return summary.Length==0?"无额外条件":summary;}}
        return DescribeCondition(node);
    }
    private string ActionCardTitle(JsonObject a)
    {
        var type=a["type"]?.ToString()??"";
        if(ActionCompatibility(type) is string tag)return tag=="未知"?"行为":ActionPickerName(type);
        return type switch{"config.set" when a["setting"]?.ToString()=="alpha"=>"修改透明度",_ when type.StartsWith("size.")=>"修改大小",_ when type.StartsWith("facing.")&&type!="facing.food"=>"修改朝向",_ when type.StartsWith("timer.")=>"管理倒计时","physics.leapTo"=>"飞跃",_=>AuthoredCapabilities.ActionName(type)};
    }
    private FrameworkElement ActionPreview(IEnumerable<string> modes,int size)
    {
        var ids=modes.ToArray();foreach(var mode in ids)
        {
            if(editor.Modes[mode] is not JsonObject clip)continue;
            if(MotionType(clip)!="帧动画"&&editor.Document["appearance"]?["skeletonEnabled"]?.ToString()!="false")
            {
                try
                {
                    var pack=AnimationPreviewPack(mode,clip);
                    var sequence=pack.Modes[mode].Frames;
                    var cache=new WpfImageCache(pack);
                    try{return new Image{Source=cache.Get(sequence[sequence.Count/2]),Height=size,Width=size,Stretch=Stretch.Uniform};}
                    finally{cache.Clear();}
                }
                catch(Exception ex){System.Diagnostics.Trace.TraceWarning(ex.Message);}
            }
            if(clip["frames"] is not JsonArray frames)continue;
            foreach(var frame in frames.OfType<JsonObject>())try{if(string.IsNullOrWhiteSpace(frame["res"]?.ToString()))continue;var image=AnimationThumbnail(frame,size);if(image.Source!=null){image.Margin=new Thickness(0);return image;}}catch{}
        }
        var icon=(System.Windows.Shapes.Path)Ui.Glyph(ids.Length==0?"M3,5 H17 M3,10 H17 M3,15 H17 M7,3 V7 M13,8 V12 M9,13 V17":"M2,3 H18 V17 H2 Z M3,15 L8,9 L12,13 L16,7",Math.Max(14,size-18));icon.Stroke=Ui.Brush("Muted");icon.HorizontalAlignment=HorizontalAlignment.Center;return icon;
    }
    private void AddActionRow(StackPanel panel,JsonObject node,JsonArray parent,Action refresh,int depth,string scope,bool weighted=false)
    {
        if(depth>48)return;
        var type=node["type"]?.ToString()??"";var tag=ActionCompatibility(type);var title=ActionCardTitle(node);var summary=tag==null?ActionParameterSummary(node):"";var children=node["actions"] as JsonArray;bool group=children!=null,open=!collapsedActionNodes.Contains(node);
        var box=new StackPanel();var notes=new List<string>();
        if(!group&&!string.IsNullOrWhiteSpace(summary))notes.Add(summary);
        if(group&&!open&&node["conditions"]==null)notes.Add(CompactActionList(children!.OfType<JsonObject>().Select(ActionCardTitle)));
        if(tag==null&&node["conditions"] is JsonObject guard)notes.Add("执行条件："+CompactConditionSummary(guard));
        if(weighted)notes.Add("权重 "+(node["weight"]?.ToString()??"1"));
        void EditItem(){if(EditActionVisual(node,scope) is not JsonObject edited)return;var index=parent.IndexOf(node);if(index<0)return;if(weighted&&node["weight"]!=null)edited["weight"]=node["weight"]!.DeepClone();if(collapsedActionNodes.Remove(node)&&edited["actions"] is JsonArray)collapsedActionNodes.Add(edited);parent[index]=edited;Changed();refresh();}
        var options=new List<(string Label,Action Run)>{("上移",()=>{var index=parent.IndexOf(node);if(index<=0)return;parent.RemoveAt(index);parent.Insert(index-1,node);Changed();refresh();}),("下移",()=>{var index=parent.IndexOf(node);if(index<0||index>=parent.Count-1)return;parent.RemoveAt(index);parent.Insert(index+1,node);Changed();refresh();}),("复制",()=>{var index=parent.IndexOf(node);if(index>=0){parent.Insert(index+1,node.DeepClone());Changed();refresh();}}),("删除",()=>{parent.Remove(node);Changed();refresh();})};
        if(weighted)options.Add(("设置权重",()=>{var dialog=EditorDialog("选择权重",360,200);var fields=new StackPanel();var input=Input(node["weight"]?.ToString()??"1");fields.Children.Add(input);DialogBody(dialog,fields,()=>{if(!double.TryParse(input.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var weight)||!double.IsFinite(weight)||weight<=0){Notice.Show("权重必须大于 0。");return;}node["weight"]=weight;Changed();dialog.DialogResult=true;});if(dialog.ShowDialog()==true)refresh();}));
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var heading=new DockPanel{LastChildFill=true};var headingText=Ui.CompactText(title,13);headingText.FontWeight=FontWeights.Medium;
        if(group){var count=Ui.Text(children!.Count+" 项行为",10,true);count.Margin=new Thickness(5,0,0,0);count.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(count,Dock.Right);heading.Children.Add(count);}
        if(tag!=null){var badge=CompatibilityBadge(tag);DockPanel.SetDock(badge,Dock.Right);heading.Children.Add(badge);}var issue=tag==null?AuthoredCapabilities.ActionIssue(node,editor.Document,scope):null;
        if(issue!=null){var mark=Ui.Text(" !",12);mark.Foreground=Ui.Brush("Berry");mark.ToolTip="配置异常";DockPanel.SetDock(mark,Dock.Right);heading.Children.Add(mark);}
        heading.Children.Add(headingText);labels.Children.Add(heading);foreach(var note in notes.Where(x=>x.Length>0)){var t=Ui.Text(note,10,true);t.TextWrapping=TextWrapping.NoWrap;t.TextTrimming=TextTrimming.CharacterEllipsis;t.ToolTip=note;t.Margin=new Thickness(0,1,0,0);labels.Children.Add(t);}
        var row=new DockPanel();
        if(!group&&type=="animation.set"){var modes=(node["modes"] as JsonArray??new()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0);var preview=new Border{Width=44,Height=44,Margin=new Thickness(0,0,5,0),Child=ActionPreview(modes,44)};DockPanel.SetDock(preview,Dock.Left);row.Children.Add(preview);}
        row.Children.Add(labels);var body=ClickableEditorBody(row,EditItem);
        var more=Ui.More(options.ToArray());more.Width=26;more.Margin=new Thickness(2,0,0,0);var actionHeader=new DockPanel();DockPanel.SetDock(more,Dock.Right);actionHeader.Children.Add(more);if(group){var fold=Ui.IconButton(open?"M4,7 L10,13 L16,7":"M7,4 L13,10 L7,16",open?"收起行为":"展开行为",()=>{if(!collapsedActionNodes.Add(node))collapsedActionNodes.Remove(node);refresh();});fold.Width=25;fold.Padding=new Thickness(2);DockPanel.SetDock(fold,Dock.Left);actionHeader.Children.Add(fold);}actionHeader.Children.Add(body);box.Children.Add(actionHeader);
        if(group&&open)
        {
            var inner=new StackPanel{Margin=new Thickness(depth<3?7:0,3,0,0)};foreach(var child in children!.OfType<JsonObject>().ToArray())AddActionRow(inner,child,children,refresh,depth+1,scope,type=="actions.random");
            inner.Children.Add(Ui.Light("＋ 行为",()=>{if(EditActionVisual(null,scope) is JsonObject action){children.Add(action);Changed();refresh();}}));box.Children.Add(inner);
        }
        var card=Ui.EditableCard(box,EditItem);card.Padding=new Thickness(7,5,4,5);card.Margin=new Thickness(0,3,0,2);card.CornerRadius=new CornerRadius(7);panel.Children.Add(card);
    }
    private string ActionParameterSummary(JsonObject node)
    {
        var type=node["type"]?.ToString()??"";string Val(string key)=>ExpressionLabel(node[key]);string Op()=>OperationLabel(node["operation"]?.ToString()??"set");string Var()=>ReferenceLabel("[self.vars."+(node["variable"]?.ToString()??"").Replace("self.vars.","")+"]");
        if(type=="animation.set"){var names=CompactActionList((node["modes"] as JsonArray??new()).Select(m=>m?.ToString()??""));return names.Length==0?"未选择动画":names;}
        if(type=="thinking.set")return node["policy"]?.ToString()=="off"?"不播放碎碎念":(node["policy"]?.ToString()=="hold"?"持续":"轮播")+"（"+((node["pool"] as JsonObject)?.Count??0)+" 条）";
        if(type=="variable.set"){var op=node["operation"]?.ToString();return op=="toggle"?"反转"+Var():op=="reset"?Var()+" 恢复初始值":Var()+" "+Op()+" "+Val("value");}
        if(type=="config.set"){var key=node["setting"]?.ToString()??"";var label=RoleSettingCapabilities.Entries.TryGetValue(key,out var setting)?setting.Name:"角色设置";var op=node["operation"]?.ToString()??"set";string value=Val("value");if(node["value"] is JsonValue v){if(v.TryGetValue<bool>(out var flag))value=flag?"开":"关";else if(key=="alpha"&&op!="multiply")value=Val("value")+"%";}return label+" · "+(op=="reset"?"恢复初始设置":op=="toggle"?"反转":Op()+" "+value+(op=="multiply"?" 倍":""));}
        if(node["actions"] is JsonArray children)return children.Count+" 项行为";
        if(type.StartsWith("size."))return type switch{"size.set"=>"设置为 "+Val("value"),"size.add"=>"增加 "+Val("value"),"size.subtract"=>"减少 "+Val("value"),"size.multiply"=>"按 "+Val("value")+" 倍缩放","size.reset"=>"恢复角色大小",_=>Val("value")};
        if(type.StartsWith("facing."))return type switch{"facing.set"=>node["direction"]?.ToString()=="left"?"朝左":"朝右","facing.reverse"=>"反转朝向","facing.randomize"=>"随机朝向","facing.target"=>"朝向 "+Val("target"),_=>""};
        if(type.StartsWith("timer.")){var verb=type switch{"timer.start"=>"开始","timer.pause"=>"暂停","timer.resume"=>"恢复",_=>"停止"};return verb+" "+(node["timer"]?.ToString()??"")+(node["seconds"]!=null?" · "+Val("seconds")+" s":"");}
        if(type=="physics.leap")return node["target"]?.ToString() switch{"randomOtherWall"=>"随机其他边缘","left"=>"左侧","right"=>"右侧","top"=>"顶部","bottom"=>"底部",_=>Val("target")};
        if(type=="physics.leapTo")return "飞向 "+Val("target");
        if(type is "movement.position" or "movement.approach" or "movement.retreat")
        {
            string Ratio(string key)=>node[key] is JsonValue v&&v.TryGetValue<double>(out var n)?(n*100).ToString("0.##")+"%":Val(key);
            string Unit(string key,string fallback)=>node[key]?.ToString() switch{"rw"=>"角色宽度","rw/s"=>"角色宽度/秒","px"=>"px","px/s"=>"px/s",_=>fallback};
            var target=type=="movement.position"?Ratio("xRatio")+"，"+Ratio("yRatio"):Val("target");
            return target+(node["distance"]!=null?" · 间距 "+Val("distance")+" "+Unit("distanceUnit","角色宽度"):"")+(node["speed"]!=null?" · 速度 "+Val("speed")+" "+Unit("speedUnit","角色宽度/秒"):"");
        }
        var capability=AndroidActions.FirstOrDefault(x=>x.Id==type);if(capability!=null)return string.Join(" · ",capability.Parameters.Where(x=>node[x.Id]!=null).Select(x=>Val(x.Id)));
        return "";
    }
    private static FrameworkElement ClickableEditorBody(FrameworkElement body,Action edit){var button=new Button{Content=body,Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand};button.Click+=(_,_)=>edit();return button;}
    private string DescribeCondition(JsonNode? node)=>DescribeCondition(node,true);
    private string DescribeCondition(JsonNode? node,bool includeTag)
    {
        if(node is not JsonObject o)return "无附加条件";
        if(ConditionNotice(o) is string tag){var id=o["event"]?.ToString()??o["signal"]?["event"]?.ToString();var label=tag=="未知"?"条件":id!=null?EventLabel(id):o["compare"] is JsonArray cmp?ReferenceName(cmp.FirstOrDefault()?.ToString()??""):"条件";return label+(includeTag?" · "+tag:"");}
        if(o["all"] is JsonArray all)return all.Count==0?"始终满足":"同时满足："+string.Join("；",all.Select(DescribeCondition));
        if(o["any"] is JsonArray any)return "任一满足："+string.Join("；",any.Select(DescribeCondition));
        if(o["not"] is JsonArray negated)return "不满足："+string.Join("；",negated.Select(DescribeCondition));if(o["not"] is JsonNode not)return "不满足："+DescribeCondition(not);
        if(o["event"] is JsonNode evt)return "事件："+EventLabel(evt.ToString());
        if(o["signal"] is JsonObject signal)return "事件："+EventLabel(signal["event"]?.ToString()??"")+" "+string.Join("；",(signal["filters"] as JsonArray??new()).Select(DescribeCondition));
        if(o["compound"] is JsonNode c)return "组合条件："+(editor.Document["compoundConditions"]?[c.ToString()]?["name"]?.ToString()??"已定义的组合");
        if(o["proximity"] is JsonObject proximity)return (proximity["mode"]?.ToString() switch{"enter"=>"进入范围","leave"=>"离开范围",_=>"处于范围内"})+" · "+proximity["distance"]+(proximity["unit"]?.ToString()=="px"?" px":" 角色宽度")+" · "+(proximity["target"] is JsonNode target?ExpressionLabel(target):"任意角色");
        if(o["query"] is JsonObject query)return "查询"+(query["source"]?.ToString()=="food"?"食物":"角色")+" · "+(query["select"]?.ToString() switch{"nearest"=>"最近","farthest"=>"最远","first"=>"第一个","random"=>"随机",_=>"查询对象"})+" · "+DescribeCondition(query["where"]);
        if(o["compare"] is JsonArray compare)return string.Join(" ",compare.Select((x,i)=>i==1?CompareDisplay(x?.ToString()):ExpressionLabel(x)));
        if(o["timeRange"] is JsonObject time)return "当前时间 · "+MinuteText(time["start"],0)+" ～ "+MinuteText(time["end"],0);
        if(o["timerState"] is JsonObject timer)return "倒计时状态 · "+(timer["name"]?.ToString()??"");
        if(o["edgeDistance"] is JsonObject distance)return "边缘距离";
        return "条件 · 未知";
    }
    private JsonNode? EditJsonNode(string title,JsonNode? value,bool objectRequired){ShowCompatibility(title,"未知");return null;}
}
