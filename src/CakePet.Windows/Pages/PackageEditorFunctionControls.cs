using CakePet.Core;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static readonly Dictionary<string,string> EventLabels=new(){
        ["role.nearEntered"]="遇到角色",["role.nearLeft"]="离开角色范围",["role.instanceCreated"]="实例初始化",["role.initialized"]="角色出现时",["input.tap"]="单击角色",["input.clicks"]="连击角色",["input.doubleTap"]="双击角色",["input.holdReached"]="长按角色",["input.holdReleased"]="结束长按",["physics.snapEntered"]="吸附边缘",["physics.snapExited"]="解除吸附",["physics.throwEnded"]="抛掷落地",["physics.leapLanded"]="飞跃落地",["physics.leapStarted"]="开始飞跃",["physics.rollEntered"]="开始滚动",["food.lureLost"]="失去食物吸引",["food.consumed"]="吃到食物",["food.eaten"]="食物被吃时",["object.created"]="对象出现时",["menu.actionSelected"]="选择菜单操作",["timer.ended"]="倒计时结束",["food.unreachable"]="无法接近食物",["movement.targetReached"]="到达目标",["movement.targetLost"]="失去移动目标",["role.reset"]="角色被召回时",["input.dragStart"]="开始拖动",["input.dragEnd"]="松开角色",["food.lureStarted"]="开始食物吸引",["food.forageRequested"]="尝试寻找食物",["food.forageStarted"]="开始觅食",["config.changed"]="角色设置变更",["config.movementChanged"]="移动开关变更"};
    private static readonly string[] SupportedEvents={"role.nearEntered","role.nearLeft","role.instanceCreated","role.initialized","role.reset","input.tap","input.clicks","input.doubleTap","input.holdReached","input.holdReleased","input.dragStart","input.dragEnd","physics.snapEntered","physics.snapExited","physics.throwEnded","physics.leapLanded","physics.leapStarted","physics.rollEntered","food.lureStarted","food.lureLost","food.consumed","food.eaten","food.unreachable","food.forageRequested","food.forageStarted","object.created","menu.actionSelected","timer.ended","movement.targetReached","movement.targetLost","config.changed","config.movementChanged"};
    private static string EventLabel(string id)=>EventLabels.GetValueOrDefault(id,id);
    private static bool IsUnlistedEvent(string id)=>id.Length>0&&!SupportedEvents.Contains(id,StringComparer.Ordinal);
    private static string? ConditionNotice(JsonObject node)
    {
        var id=node["event"]?.ToString()??node["signal"]?["event"]?.ToString()??"";
        if(IsUnlistedEvent(id))return "当前 Windows 事件列表未收录："+id;
        if(!new[]{"event","signal","compare","proximity","query","compound","timeRange","all","any","not"}.Any(node.ContainsKey))return "当前编辑器没有对应的可视化条件";
        return null;
    }
    private static ComboBox LabeledChoice(IEnumerable<string> ids,Func<string,string> label,string? selected)
    {
        var values=ids.Distinct().ToArray();if(selected!=null&&!values.Contains(selected))values=values.Append(selected).ToArray();
        var c=new ComboBox{ItemsSource=values.Select(x=>new KeyValuePair<string,string>(x,label(x))).ToArray(),DisplayMemberPath="Value",SelectedValuePath="Key",MinWidth=145,Margin=new Thickness(4,2,0,2)};
        c.SelectedValue=selected??values.FirstOrDefault();return c;
    }
    private static string OperationLabel(string id)=>id switch{"set"=>"设置为","add"=>"增加","subtract"=>"减少","multiply"=>"乘以","divide"=>"除以","toggle"=>"反转","reset"=>"还原",_=>id};
    private static JsonNode Scalar(string text)
    {
        if(bool.TryParse(text,out var b))return JsonValue.Create(b)!;
        if(double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n))return JsonValue.Create(n)!;
        return JsonValue.Create(text)!;
    }
    private static ComboBox Choice(IEnumerable<string> options,string? selected=null,bool editable=false)
    {
        var values=options.Distinct().ToArray();
        var c=new ComboBox{ItemsSource=values,IsEditable=editable,MinWidth=145,Margin=new Thickness(4,2,0,2)};
        c.SelectedIndex=selected==null?0:Array.IndexOf(values,selected);
        if(editable&&selected!=null)c.Text=selected;
        return c;
    }
    private static TextBox Input(string? value=null)=>new(){Text=value??"",MinWidth=145,Margin=new Thickness(4,2,0,2)};
    private static void FieldRow(StackPanel p,string label,FrameworkElement control)=>p.Children.Add(Ui.Pair(Ui.Caption(label),control));
    private static JsonArray StringNodes(IEnumerable<string> items)=>new(items.Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());
    private static readonly Dictionary<string,string> VariableLabels=new(){
        ["self.size"]="大小",["self.speed"]="速度",["self.vx"]="横向速度",["self.vy"]="纵向速度",["self.relativeVx"]="相对横向速度",["self.relativeVy"]="相对纵向速度",["self.snapped"]="吸附状态",["self.dragging"]="拖动状态",["self.throwing"]="抛掷状态",["self.flying"]="飞跃状态",["self.climbing"]="攀岩状态",["self.foodLureActive"]="食物吸引状态",["self.forageTravelActive"]="觅食状态",["self.orientation"]="朝向",["self.timeMinute"]="系统时间",["self.weekday"]="星期",["self.date"]="日期",["self.name"]="角色名称",["self.animation"]="当前动画",["self.pressed"]="按下状态",["self.holdSeconds"]="长按时长",["self.foodName"]="食物名称",["self.held"]="持有状态",["self.x"]="横坐标",["self.y"]="纵坐标",["self.viewWidth"]="显示宽度",["self.viewHeight"]="显示高度",["event.role"]="触发角色",["event.role.name"]="触发角色名称",["event.role.packName"]="触发角色素材包",["event.role.distance"]="角色距离",["event.role.distancePx"]="角色距离（像素）",["event.food"]="触发食物",["event.food.name"]="触发食物名称",["event.count"]="连击次数",["event.timer"]="倒计时名称",["event.seconds"]="时长"};
    private string ReferenceLabel(string reference)=>"["+(reference.Trim('[',']').StartsWith("self.vars.")?"":"_")+ReferenceName(reference)+"]";
    private string ReferenceName(string reference)
    {
        var key=reference.Trim('[',']');
        if(VariableLabels.TryGetValue(key,out var label))return label;
        if(key.StartsWith("self.vars.")){var parts=key[10..].Split('.');var name=editor.Document["variables"]?[parts[0]]?["name"]?.ToString()??"未找到的变量";return parts.Length==1?name:name+" · "+(parts[1] switch{"name"=>"名称","packName"=>"素材包","distance"=>"距离","distancePx"=>"距离（像素）","x"=>"横坐标","y"=>"纵坐标","held"=>"持有状态","scale"=>"大小",_=>"属性"});}
        if(key.StartsWith("self.config.")&&RoleSettingCapabilities.Entries.TryGetValue(key[12..],out var setting))return setting.Name;
        var fallback=AuthoredCapabilities.VariableName(reference);return fallback==reference||fallback==key?"未收录的变量":fallback;
    }
    private static string CompareDisplay(string? value)=>value switch{"=="=>"=","!="=>"≠",">="=>"≥","<="=>"≤",_=>value??""};
    private static string LiteralDisplay(string value)=>value.ToLowerInvariant() switch{"true"=>"是","false"=>"否",_=>value};
    private string ReferenceDisplay(string value)=>value.StartsWith("[")?ReferenceLabel(value):LiteralDisplay(value);
    private ComboBox ReferenceChoice(string selected){var c=LabeledChoice(VariableReferences().Append(selected),ReferenceDisplay,selected);c.IsEditable=true;TextSearch.SetTextPath(c,"Value");c.Text=ReferenceDisplay(selected);return c;}
    private string ReferenceValue(ComboBox c)=>c.SelectedValue is string id&&c.Text==ReferenceDisplay(id)?id:c.Text switch{"是"=>"true","否"=>"false",_=>c.Text};
    private ComboBox ObjectChoice(string selected)=>LabeledChoice(ObjectVariableIds(),x=>x.Length==0?"不保存":editor.Document["variables"]?[x]?["name"]?.ToString()??"未找到的变量",selected);
    private static string ChoiceValue(ComboBox c)=>c.SelectedValue as string??"";
    private int ReferenceCount(string key)
    {
        int Visit(JsonNode? n,string field=""){if(n is JsonObject o)return o.Sum(x=>Visit(x.Value,x.Key));if(n is JsonArray a)return a.Sum(x=>Visit(x,field));if(n is JsonValue v&&v.TryGetValue<string>(out var s)){if(s==key||s=="["+key+"]"||s.StartsWith("["+key+".",StringComparison.Ordinal)||s.StartsWith(key+".",StringComparison.Ordinal))return 1;if(key.StartsWith("self.vars.")&&(field=="variable"||field=="saveAs")&&s==key[10..])return 1;}return 0;}
        return editor.Document.Where(x=>x.Key!="variables").Sum(x=>Visit(x.Value));
    }
    private IEnumerable<string> VariableReferences()
    {
        foreach(var name in new[]{"self.size","self.speed","self.vx","self.vy","self.relativeVx","self.relativeVy","self.snapped","self.dragging","self.throwing","self.flying","self.climbing","self.foodLureActive","self.forageTravelActive","self.orientation","self.timeMinute","self.config.moveEnabled","self.config.throwEnabled","self.config.climbEnabled","self.config.forageEnabled","self.config.leapEnabled","self.config.snapEnabled","self.foodName","self.held","self.x","self.y","self.viewWidth","self.viewHeight","self.config.forageLeapEnabled","event.role","event.role.name","event.role.packName","event.role.distance","event.role.scale","event.role.relativeX","event.role.relativeY","event.food.name","event.food.ownerName","event.count","event.timer"})yield return "["+name+"]";
        foreach(var key in new[]{"self.name","self.weekday","self.date","self.animation","self.pressed","self.holdSeconds","event.role.distancePx","event.food","event.seconds","event.range","event.unit","event.target"})yield return "["+key+"]";
        foreach(var key in RoleSettingCapabilities.Entries.Keys)yield return "[self.config."+key+"]";
        if(editor.Document["variables"] is JsonObject vars)foreach(var v in vars){yield return "[self.vars."+v.Key+"]";if(v.Value?["type"]?.ToString()=="object")foreach(var field in new[]{"name","packName","distance","distancePx","x","y","held","scale"})yield return "[self.vars."+v.Key+"."+field+"]";}
    }
    private IEnumerable<string> ObjectVariableIds()
    {
        yield return "";
        if(editor.Document["variables"] is JsonObject vars)foreach(var v in vars)if(v.Value?["type"]?.ToString()=="object")yield return v.Key;
    }
    private JsonObject? EditConditionTree(string title,JsonNode? original)
    {
        var dialog=EditorDialog(title,700,640);var panel=new StackPanel();JsonObject draft=original?.DeepClone() as JsonObject??new JsonObject{["all"]=new JsonArray()};
        void Refresh(){panel.Children.Clear();panel.Children.Add(Ui.Caption("条件组合","同组条件可同时满足、任一满足或不满足。"));Render(draft,x=>{draft=x;Refresh();},null,0);}
        void Render(JsonObject node,Action<JsonObject> replace,Action? remove,int depth)
        {
            if(depth>24)return;
            var card=new StackPanel{Margin=new Thickness(depth*10,4,0,4)};
            var group=new[]{"all","any","not"}.FirstOrDefault(k=>node[k] is JsonArray);
            var buttons=new StackPanel{Orientation=Orientation.Horizontal};
            if(group!=null)
            {
                var kinds=new[]{"all","any","not"};var box=Choice(new[]{"同时满足","任一满足","不满足"},group=="all"?"同时满足":group=="any"?"任一满足":"不满足");
                box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex<0)return;var children=node[group]!.DeepClone();var next=new JsonObject{[kinds[box.SelectedIndex]]=children};replace(next);};
                buttons.Children.Add(box);buttons.Children.Add(Ui.Light("＋ 条件",()=>{if(EditConditionLeaf(null) is JsonObject c){node[group]!.AsArray().Add(c);Refresh();}}));
            }
            else buttons.Children.Add(Ui.Light("编辑",()=>{if(EditConditionLeaf(node) is JsonObject c)replace(c);}));
            if(remove!=null)buttons.Children.Add(Ui.More(("删除条件",remove)));
            card.Children.Add(Ui.Pair(Ui.Caption(group!=null?"条件组合":"条件 · "+DescribeCondition(node)),buttons));if(ConditionNotice(node) is string notice)card.Children.Add(Ui.Caption("兼容性",notice+"；保留原配置。"));panel.Children.Add(Ui.Card(card));
            if(group!=null){var array=node[group]!.AsArray();foreach(var child in array.OfType<JsonObject>().ToArray()){var item=child;Render(item,x=>{var i=array.IndexOf(item);if(i>=0)array[i]=x;Refresh();},()=>{array.Remove(item);Refresh();},depth+1);}}
        }
        Refresh();DialogBody(dialog,panel,()=>dialog.DialogResult=true);return dialog.ShowDialog()==true?draft:null;
    }
    private static void AddPickerColumns(StackPanel panel,StackPanel choices,FrameworkElement selected,StackPanel fields)
    {
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});choices.Margin=new Thickness(0,0,8,0);grid.Children.Add(choices);var detail=new StackPanel{Margin=new Thickness(8,0,0,0)};detail.Children.Add(Ui.Card(selected));detail.Children.Add(fields);Grid.SetColumn(detail,1);grid.Children.Add(detail);panel.Children.Add(grid);
    }
    private JsonObject? EditConditionLeaf(JsonObject? old)
    {
        var kinds=new[]{"事件","变量比较","角色距离","对象查询","引用组合","系统时间","同时满足","任一满足","不满足","高级配置"};
        var initial=old==null?"事件":old.ContainsKey("event")||old.ContainsKey("signal")?"事件":old.ContainsKey("compare")?"变量比较":old.ContainsKey("proximity")?"角色距离":old.ContainsKey("query")?"对象查询":old.ContainsKey("compound")?"引用组合":old.ContainsKey("timeRange")?"系统时间":old.ContainsKey("all")?"同时满足":old.ContainsKey("any")?"任一满足":old.ContainsKey("not")?"不满足":"高级配置";
        var dialog=EditorDialog("条件",600,570);var panel=new StackPanel();var kind=Choice(kinds,initial);var picker=new StackPanel();var selectedCondition=Ui.Caption("当前条件",initial);var fields=new StackPanel();AddPickerColumns(panel,picker,selectedCondition,fields);Func<JsonObject?> collect=()=>null;
        void Refresh()
        {
            fields.Children.Clear();((TextBlock)selectedCondition.Children[1]).Text=kind.SelectedItem as string??"";
            switch(kind.SelectedItem as string)
            {
                case "事件":
                    var events=SupportedEvents;
                    var signal=old?["signal"] as JsonObject;var evt=LabeledChoice(events,id=>EventLabel(id)+(IsUnlistedEvent(id)?"（当前平台未收录）":""),signal?["event"]?.ToString()??old?["event"]?.ToString()??"input.tap");
                    var filters=signal?["filters"] as JsonArray;var filterKey=Input((filters?.FirstOrDefault()?["compare"] as JsonArray)?.FirstOrDefault()?.ToString()??"");var filterValue=Input((filters?.FirstOrDefault()?["compare"] as JsonArray)?.LastOrDefault()?.ToString()??"");var filterOp=LabeledChoice(new[]{"==","!=",">",">=","<","<="},CompareDisplay,(filters?.FirstOrDefault()?["compare"] as JsonArray)?.ElementAtOrDefault(1)?.ToString()??"==");
                    FieldRow(fields,"事件",evt);FieldRow(fields,"事件参数（可留空）",filterKey);FieldRow(fields,"比较关系",filterOp);FieldRow(fields,"参数值",filterValue);
                    collect=()=>{var e=evt.SelectedValue as string??"";if(e.Length==0)return null;if(IsUnlistedEvent(e)&&old!=null)return old.DeepClone().AsObject();if(string.IsNullOrWhiteSpace(filterKey.Text)){if(signal!=null){var copy=old!.DeepClone().AsObject();copy["signal"]!["event"]=e;if(filters?.Count>0){var rest=filters.DeepClone().AsArray();rest.RemoveAt(0);copy["signal"]!["filters"]=rest;}return copy;}return new JsonObject{["event"]=e};}var all=filters?.DeepClone() as JsonArray??new JsonArray();var first=new JsonObject{["compare"]=new JsonArray(JsonValue.Create(filterKey.Text.Trim()),JsonValue.Create(filterOp.SelectedValue as string??"=="),Scalar(filterValue.Text))};if(all.Count==0)all.Add(first);else all[0]=first;var result=signal!=null?old!.DeepClone().AsObject():new JsonObject{["signal"]=new JsonObject()};result["signal"]!["event"]=e;result["signal"]!["filters"]=all;return result;};break;
                case "角色距离":
                    var prox=old?["proximity"] as JsonObject;var mode=LabeledChoice(new[]{"inside","enter","leave"},id=>id switch{"enter"=>"进入范围","leave"=>"离开范围",_=>"范围内"},prox?["mode"]?.ToString()??"inside");var unit=LabeledChoice(new[]{"rw","px"},id=>id=="rw"?"角色宽度":"像素",prox?["unit"]?.ToString()??"rw");var distance=Input(prox?["distance"]?.ToString()??"1");
                    var targetType=LabeledChoice(new[]{"any","name","pack","object"},id=>id switch{"name"=>"指定名称","pack"=>"指定素材包","object"=>"对象变量",_=>"任意角色"},prox?["targetType"]?.ToString()??"any");var target=ReferenceChoice(prox?["target"]?.ToString()??"");var save=ObjectChoice(prox?["saveAs"]?.ToString()??"");
                    FieldRow(fields,"状态（范围内／进入／离开）",mode);FieldRow(fields,"距离单位（角色宽度／像素）",unit);FieldRow(fields,"距离",distance);FieldRow(fields,"目标类型（任意／名称／素材包／对象）",targetType);FieldRow(fields,"目标",target);FieldRow(fields,"保存对象到变量（可选）",save);
                    collect=()=>{if(!double.TryParse(distance.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||n<0)return null;var p=prox?.DeepClone() as JsonObject??new JsonObject();p["mode"]=mode.SelectedValue as string??"inside";p["unit"]=unit.SelectedValue as string??"rw";p["distance"]=n;p["targetType"]=targetType.SelectedValue as string??"any";if((targetType.SelectedValue as string)!="any")p["target"]=Scalar(ReferenceValue(target));else p.Remove("target");if(string.IsNullOrWhiteSpace(ChoiceValue(save)))p.Remove("saveAs");else p["saveAs"]=ChoiceValue(save).Trim();return new JsonObject{["proximity"]=p};};break;
                case "对象查询":
                    var query=old?["query"] as JsonObject;var source=LabeledChoice(new[]{"role","food"},id=>id=="food"?"食物":"角色",query?["source"]?.ToString()??"role");var alias=Input(query?["as"]?.ToString()??"candidate");var selector=LabeledChoice(new[]{"nearest","farthest","first","random"},id=>id switch{"farthest"=>"最远","first"=>"第一个","random"=>"随机",_=>"最近"},query?["select"]?.ToString()??"nearest");var output=Input(query?["output"]?.ToString()??"target");var saveQuery=ObjectChoice(query?["saveAs"]?.ToString()??"");
                    var where=query?["where"]?.DeepClone() as JsonObject??new JsonObject{["all"]=new JsonArray()};var desc=Ui.Caption("筛选条件",DescribeCondition(where));fields.Children.Add(Ui.Pair(desc,Ui.Light("编辑筛选",()=>{var next=EditConditionTree("查询筛选（如 [candidate.name]）",where);if(next!=null){where=next;desc.ToolTip=DescribeCondition(where);}})));
                    FieldRow(fields,"查询对象（角色／食物）",source);FieldRow(fields,"筛选时的对象名称",alias);FieldRow(fields,"选择方式",selector);FieldRow(fields,"结果名称",output);FieldRow(fields,"保存对象到变量（可选）",saveQuery);
                    collect=()=>{if(string.IsNullOrWhiteSpace(alias.Text)||selector.SelectedValue==null)return null;var q=query?.DeepClone() as JsonObject??new JsonObject();q["source"]=source.SelectedValue as string??"role";q["as"]=alias.Text.Trim();q["select"]=selector.SelectedValue as string??"nearest";q["where"]=where.DeepClone();q["output"]=output.Text.Trim();if(string.IsNullOrWhiteSpace(ChoiceValue(saveQuery)))q.Remove("saveAs");else q["saveAs"]=ChoiceValue(saveQuery).Trim();return new JsonObject{["query"]=q};};break;
                case "变量比较":
                    var comp=old?["compare"] as JsonArray;var leftValue=ExpressionControl(fields,"左侧表达式",comp?.FirstOrDefault());var compareOp=LabeledChoice(new[]{"==","!=",">",">=","<","<="},CompareDisplay,comp?.ElementAtOrDefault(1)?.ToString()??"==");FieldRow(fields,"比较关系",compareOp);var rightValue=ExpressionControl(fields,"右侧表达式",comp?.LastOrDefault()??JsonValue.Create(true));collect=()=>{var l=leftValue();var r=rightValue();return l==null||r==null?null:new JsonObject{["compare"]=new JsonArray(l,JsonValue.Create(compareOp.SelectedValue as string??"=="),r)};};break;
                case "引用组合":
                    var compounds=editor.Document["compoundConditions"] as JsonObject;var c=Choice(compounds?.Select(x=>x.Key)??Array.Empty<string>(),old?["compound"]?.ToString(),true);FieldRow(fields,"组合名称",c);collect=()=>string.IsNullOrWhiteSpace(c.Text)?null:new JsonObject{["compound"]=c.Text};break;
                case "系统时间":
                    var start=Input(old?["timeRange"]?["start"]?.ToString()??"0");var end=Input(old?["timeRange"]?["end"]?.ToString()??"1439");FieldRow(fields,"起始（分钟 0–1439）",start);FieldRow(fields,"结束（分钟 0–1439）",end);collect=()=>int.TryParse(start.Text,out var x)&&int.TryParse(end.Text,out var y)&&x>=0&&x<1440&&y>=0&&y<1440?new JsonObject{["timeRange"]=new JsonObject{["start"]=x,["end"]=y}}:null;break;
                case "同时满足":collect=()=>new JsonObject{["all"]=new JsonArray()};break;
                case "任一满足":collect=()=>new JsonObject{["any"]=new JsonArray()};break;
                case "不满足":collect=()=>new JsonObject{["not"]=new JsonArray()};break;
                default:
                    fields.Children.Add(Ui.Caption("高级配置","用于保留或编辑其他平台的条件。"));collect=()=>EditJsonNode("高级条件",old,true) as JsonObject;break;
            }
        }
        foreach(var (group,items) in new (string,string[])[]{("逻辑组合",new[]{"同时满足","任一满足","不满足","引用组合"}),("自定义变量",new[]{"变量比较"}),("交互事件",new[]{"事件"}),("对象与查询",new[]{"角色距离","对象查询"}),("其他引擎事件",new[]{"系统时间"}),("其他",new[]{"高级配置"})})
        {
            var body=new StackPanel();foreach(var item in items){var help=item switch{"变量比较"=>"比较两个值或表达式。","角色距离"=>"根据目标角色与自身的距离判断。","对象查询"=>"查找符合条件的角色或食物。","事件"=>"在指定事件发生时触发。","系统时间"=>"判断当前时间是否位于指定范围。","同时满足"=>"全部子条件都满足。","任一满足"=>"至少一个子条件满足。","不满足"=>"对子条件取反。","引用组合"=>"引用已经定义的条件组合。",_=>"编辑原始条件配置。"};body.Children.Add(Ui.Pair(Ui.Nav(item,()=>kind.SelectedItem=item),Ui.Light("?",()=>MessageBox.Show(help,item))));}picker.Children.Add(ResourceFolder("condition-picker:"+group,group,items.Length+" 项",body,search:items.Contains(initial)));
        }
        kind.SelectionChanged+=(_,_)=>Refresh();Refresh();JsonObject? result=null;
        DialogBody(dialog,panel,()=>{result=collect();if(result!=null)dialog.DialogResult=true;else if(kind.SelectedItem as string!="高级配置")MessageBox.Show("请检查条件参数。");});return dialog.ShowDialog()==true?result:null;
    }
    private string ExpressionLabel(JsonNode? value)
    {
        if(value is JsonObject o)
        {
            if(o["calc"] is JsonObject c)return "（"+ExpressionLabel(c["left"])+" "+c["op"]+" "+ExpressionLabel(c["right"])+"）";
            if(o["random"] is JsonObject r)return "随机数（"+ExpressionLabel(r["min"])+" ～ "+ExpressionLabel(r["max"])+"）";
        }
        var raw=value?.ToString()??"0";return raw.StartsWith("[")&&raw.EndsWith("]")?ReferenceLabel(raw):LiteralDisplay(raw);
    }
    private Func<JsonNode?> ExpressionControl(StackPanel panel,string title,JsonNode? original,int depth=0)
    {
        var host=new StackPanel();var current=original?.DeepClone()??JsonValue.Create(0)!;
        var choices=new[]{"固定值 / 变量","运算","随机数"};
        var mode=Choice(choices,current is JsonObject o&&o["calc"]!=null?"运算":current is JsonObject r&&r["random"]!=null?"随机数":"固定值 / 变量");
        var content=new StackPanel{Margin=new Thickness(8,4,0,4)};FieldRow(host,title,mode);var preview=Ui.Text("",12,true);host.Children.Add(preview);host.Children.Add(content);panel.Children.Add(Ui.Card(host));
        Func<JsonNode?> collect=()=>current.DeepClone();
        void Render()
        {
            content.Children.Clear();var obj=current as JsonObject;
            if(depth<5&&mode.SelectedIndex==1)
            {
                var calc=obj?["calc"] as JsonObject;
                var left=ExpressionControl(content,"左值",calc?["left"],depth+1);
                var op=Choice(new[]{"+","-","*","/"},calc?["op"]?.ToString()??"+");FieldRow(content,"运算",op);
                var right=ExpressionControl(content,"右值",calc?["right"],depth+1);
                collect=()=>{var l=left();var r=right();return l==null||r==null?null:new JsonObject{["calc"]=new JsonObject{["left"]=l,["op"]=op.Text,["right"]=r}};};
            }
            else if(depth<5&&mode.SelectedIndex==2)
            {
                var range=obj?["random"] as JsonObject;var min=ExpressionControl(content,"最小值",range?["min"],depth+1);
                var max=ExpressionControl(content,"最大值",range?["max"]??JsonValue.Create(1),depth+1);
                var integer=new CheckBox{Content="仅整数",IsChecked=range?["integer"]?.ToString()=="true"};content.Children.Add(integer);
                collect=()=>{var l=min();var r=max();return l==null||r==null?null:new JsonObject{["random"]=new JsonObject{["min"]=l,["max"]=r,["integer"]=integer.IsChecked==true}};};
            }
            else
            {
                var value=ReferenceChoice(current.ToString());FieldRow(content,"值 / 引用",value);
                collect=()=>{var raw=ReferenceValue(value);return current.ToString()==raw?current.DeepClone():Scalar(raw);};
            }
        }
        if(depth>=5)mode.IsEnabled=false;
        void UpdatePreview(){preview.Text=ExpressionLabel(collect());}host.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,new TextChangedEventHandler((_,_)=>UpdatePreview()));host.AddHandler(System.Windows.Controls.Primitives.Selector.SelectionChangedEvent,new SelectionChangedEventHandler((_,_)=>UpdatePreview()));mode.SelectionChanged+=(_,_)=>{current=collect()??current;Render();UpdatePreview();};Render();UpdatePreview();return ()=>collect();
    }
    private JsonObject? EditActionVisual(JsonObject? old,string scope="role")
    {
        var available=AuthoredCapabilities.Actions.Values.Where(x=>x.AppliesTo(scope)&&((x.Id!="timer.cancel"&&x.Id!="variable.clear")||old?["type"]?.ToString()==x.Id)).ToArray();
        var types=available.Select(x=>x.Id).ToArray();var labels=available.Select(x=>x.Name).ToArray();
        var current=old?["type"]?.ToString()??types[0];var index=Array.IndexOf(types,current);
        if(index<0&&old!=null)return EditJsonNode("高级行为",old,true) as JsonObject;
        var dialog=EditorDialog("行为",650,600);var panel=new StackPanel();var kind=Choice(labels,labels[Math.Max(0,index)]);var categories=new StackPanel();var selectedLabel=Ui.Caption("当前行为",labels[Math.Max(0,index)]);var fields=new StackPanel();AddPickerColumns(panel,categories,selectedLabel,fields);Func<JsonObject?> collect=()=>null;
        void Refresh()
        {
            fields.Children.Clear();var type=types[Math.Max(0,kind.SelectedIndex)];var node=type==current?old?.DeepClone() as JsonObject??new JsonObject():new JsonObject();node["type"]=type;
            if(old?["conditions"] is JsonNode cond)node["conditions"]=cond.DeepClone();
            collect=()=>node;
            var capability=AuthoredCapabilities.Actions[type];((TextBlock)selectedLabel.Children[1]).Text=capability.Name;fields.Children.Add(Ui.Pair(Ui.Caption(capability.Name),Ui.Light("帮助",()=>MessageBox.Show(capability.Help,capability.Name))));
            if(type=="config.set")
            {
                var entries=RoleSettingCapabilities.Entries.Values.ToArray();
                var setting=Choice(entries.Select(x=>x.Name),entries.FirstOrDefault(x=>x.Key==node["setting"]?.ToString())?.Name??entries[0].Name);
                var options=new StackPanel();FieldRow(fields,"角色设置",setting);fields.Children.Add(options);
                void BindSetting()
                {
                    options.Children.Clear();var selected=entries[Math.Max(0,setting.SelectedIndex)];options.Children.Add(Ui.Text(RoleSettingCapabilities.Help(selected.Key,true),12,true));
                    var op=LabeledChoice(selected.Type=="boolean"?new[]{"set","toggle","reset"}:new[]{"set","add","subtract","multiply","divide","reset"},OperationLabel,node["operation"]?.ToString()??"set");
                    if(op.SelectedIndex<0)op.SelectedIndex=0;FieldRow(options,"操作",op);
                    var value=ExpressionControl(options,"表达式",node["value"]??(selected.Type=="boolean"?JsonValue.Create(true):JsonValue.Create(1)));
                    collect=()=>{node["setting"]=selected.Key;node["operation"]=op.SelectedValue as string??"set";node["value"]=value();return node;};
                }
                setting.SelectionChanged+=(_,_)=>BindSetting();BindSetting();
            }
            else if(type=="physics.leap")
            {
                var target=LabeledChoice(new[]{"randomOtherWall","bottom","left","right","top"},id=>id switch{"bottom"=>"下","left"=>"左","right"=>"右","top"=>"上",_=>"随机其他边缘"},node["target"]?.ToString()??"randomOtherWall");FieldRow(fields,"目标边缘",target);collect=()=>{node["target"]=target.SelectedValue as string??"randomOtherWall";return node;};
            }
            else if(type=="thinking.set")
            {
                var policy=LabeledChoice(new[]{"off","hold","cycle"},id=>id switch{"off"=>"不播放","hold"=>"持续",_=>"轮播"},node["policy"]?.ToString()??"cycle");FieldRow(fields,"播放策略",policy);
                var draft=new JsonObject{["thinking"]=new JsonObject{["policy"]="cycle",["pool"]=node["pool"]?.DeepClone()??new JsonObject()}};
                var count=Ui.Caption("候选文本",(draft["thinking"]?["pool"] as JsonObject)?.Count+" 条");fields.Children.Add(Ui.Pair(count,Ui.Light("选择文本及播放时间",()=>{if(EditThinkingPool(draft))UpdateCaption(count,(draft["thinking"]?["pool"] as JsonObject)?.Count+" 条");})));
                collect=()=>{node["policy"]=policy.SelectedValue as string??"cycle";node["pool"]=draft["thinking"]?["pool"]?.DeepClone()??new JsonObject();return node;};
            }
            else if(type=="animation.set")
            {
                var selected=(node["modes"] as JsonArray)?.Select(v=>v?.ToString()??"").ToList()??new List<string>();
                var pool=new StackPanel();fields.Children.Add(Ui.Card(pool));
                void DrawPool(){pool.Children.Clear();pool.Children.Add(Ui.Pair(Ui.Caption("动画",selected.Count+" 项"),Ui.Light("＋",()=>{var picked=PickResources("动画",selected,true);if(picked==null)return;selected=picked;DrawPool();})));
                    foreach(var mode in selected.ToArray()){var row=new DockPanel();var res=editor.Frames(mode).FirstOrDefault()?["res"]?.ToString();if(res!=null){var image=Thumbnail(editor,res,44);image.Margin=new Thickness(0,0,5,0);DockPanel.SetDock(image,Dock.Left);row.Children.Add(image);}var remove=Ui.Light("−",()=>{selected.Remove(mode);DrawPool();});DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);row.Children.Add(Ui.Caption(mode));pool.Children.Add(row);}}
                DrawPool();
                var options=new StackPanel();
                var interrupt=new CheckBox{Content="是否打断",IsChecked=node["interrupt"]?.GetValue<bool>()??true};
                var avoid=new CheckBox{Content="避免重复",IsChecked=node["avoidCurrent"]?.GetValue<bool>()??false};
                options.Children.Add(interrupt);options.Children.Add(Ui.Text("允许打断当前正在播放的动画。",12,true));options.Children.Add(avoid);options.Children.Add(Ui.Text("有其他动画可选时，避免再次选中当前动画。",12,true));fields.Children.Add(Ui.Card(options));
                collect=()=>{node["modes"]=StringNodes(selected);node["interrupt"]=interrupt.IsChecked==true;node["avoidCurrent"]=avoid.IsChecked==true;return node;};
            }
            else if(type.StartsWith("variable."))
            {
                var vars=editor.Document["variables"] as JsonObject;var variable=LabeledChoice(vars?.Select(x=>x.Key)??Array.Empty<string>(),id=>vars?[id]?["name"]?.ToString()??id,node["variable"]?.ToString());
                var op=LabeledChoice(new[]{"set","add","subtract","multiply","divide","toggle","reset"},OperationLabel,node["operation"]?.ToString()??"set");Func<JsonNode?> val=()=>null;
                var assignment=new WrapPanel{Margin=new Thickness(0,4,0,4)};assignment.Children.Add(Ui.Text("将",13));assignment.Children.Add(variable);if(type=="variable.set"){assignment.Children.Add(Ui.Text("进行",13));assignment.Children.Add(op);}fields.Children.Add(Ui.Card(assignment));if(type=="variable.set")val=ExpressionControl(fields,"表达式",node["value"]);
                collect=()=>{if(variable.SelectedValue is not string variableId||string.IsNullOrWhiteSpace(variableId))return null;node["variable"]=variableId; if(type=="variable.set"){node["operation"]=op.SelectedValue as string??"set";var expression=val();if(expression==null)return null;node["value"]=expression;}return node;};
            }
            else if(type is "physics.leapTo" or "movement.approach" or "movement.retreat" or "facing.target")
            {
                var target=ReferenceChoice(node["target"]?.ToString()??"[event.role]");
                FieldRow(fields,"目标对象或变量",target);
                fields.Children.Add(Ui.Light("选择最近对象／指定名称",()=>{var d=EditorDialog("目标对象",460,360);var p=new StackPanel();var source=Choice(new[]{"role","food"},"role");var match=Choice(new[]{"any","name","pack"},"any");var name=Input();FieldRow(p,"对象类型",source);FieldRow(p,"筛选方式",match);FieldRow(p,"名称",name);DialogBody(d,p,()=>{node["target"]=new JsonObject{["objectTarget"]=new JsonObject{["source"]=source.Text,["match"]=match.Text,["value"]=name.Text}};target.Text=node["target"]!.ToJsonString();d.DialogResult=true;});d.ShowDialog();}));
                Func<JsonNode?> distance=()=>null,speed=()=>null;ComboBox? distanceUnit=null,speedUnit=null;
                if(type is "movement.approach" or "movement.retreat")
                {
                    distance=ExpressionControl(fields,"目标距离",node["distance"]??JsonValue.Create(type=="movement.retreat"?2d:.5d));
                    distanceUnit=Choice(new[]{"rw","px"},node["distanceUnit"]?.ToString()??"rw");FieldRow(fields,"距离单位",distanceUnit);
                    speed=ExpressionControl(fields,"移动速度",node["speed"]??JsonValue.Create(1));
                    speedUnit=Choice(new[]{"rw/s","px/s"},node["speedUnit"]?.ToString()??"rw/s");FieldRow(fields,"速度单位",speedUnit);
                }
                collect=()=>{if(string.IsNullOrWhiteSpace(ReferenceValue(target)))return null;node["target"]=node["target"] is JsonNode previous&&(previous.ToString()==target.Text||previous.ToJsonString()==target.Text)?previous.DeepClone():Scalar(ReferenceValue(target));if(distanceUnit!=null){node["distance"]=distance();node["distanceUnit"]=distanceUnit.Text;node["speed"]=speed();node["speedUnit"]=speedUnit!.Text;}return node;};
            }
            else if(type=="facing.set"){var direction=LabeledChoice(new[]{"left","right"},id=>id=="left"?"左":"右",node["direction"]?.ToString()??"right");FieldRow(fields,"朝向",direction);collect=()=>{node["direction"]=direction.SelectedValue as string??"right";return node;};}
            else if(type=="food.name.set"){var value=ReferenceChoice(node["name"]?.ToString()??"");FieldRow(fields,"名称",value);collect=()=>{node["name"]=Scalar(ReferenceValue(value));return node;};}
            else if(type is "size.set" or "size.add" or "size.subtract" or "size.multiply" or "opacity.set")
            {
                var val=ExpressionControl(fields,"表达式",node["value"]??JsonValue.Create(1));collect=()=>{var expression=val();if(expression==null)return null;node["value"]=expression;return node;};
            }
            else if(type.StartsWith("timer."))
            {
                var name=Input(node["timer"]?.ToString()??"计时器");FieldRow(fields,"计时器名称",name);Func<JsonNode?> seconds=()=>null;if(type=="timer.start")seconds=ExpressionControl(fields,"秒数",node["seconds"]??JsonValue.Create(10));collect=()=>{if(string.IsNullOrWhiteSpace(name.Text))return null;node["timer"]=name.Text;if(type=="timer.start"){var duration=seconds();if(duration==null)return null;node["seconds"]=duration;}return node;};
            }
            else if(type.StartsWith("actions.")){if(node["actions"] is not JsonArray)node["actions"]=new JsonArray();fields.Children.Add(Ui.Caption("行为组合","确认后在组合中添加子行为。"));}
            var guard=new StackPanel();fields.Children.Add(Ui.Card(guard));
            void DrawGuard(){guard.Children.Clear();guard.Children.Add(ClickableEditorBody(Ui.Caption("行为执行条件",node["conditions"] is JsonObject condition?DescribeCondition(condition):"无条件"),()=>{if(EditConditionTree("行为执行条件",node["conditions"]) is JsonObject edited){node["conditions"]=edited;DrawGuard();}}));if(node["conditions"]!=null)guard.Children.Add(Ui.Light("移除执行条件",()=>{node.Remove("conditions");DrawGuard();}));}
            DrawGuard();
        }
        string Category(string id)=>id.StartsWith("animation.")||id.StartsWith("thinking.")?"动画与碎碎念":id.StartsWith("actions.")?"逻辑组合":id.StartsWith("variable.")?"自定义变量":id.StartsWith("config.")?"角色设置":id.StartsWith("size.")||id.StartsWith("opacity.")?"角色属性":id.StartsWith("timer.")?"倒计时":id.StartsWith("food.")?"食物":id.StartsWith("physics.")||id.StartsWith("movement.")||id.StartsWith("facing.")?"移动物理":"其他";
        foreach(var group in available.GroupBy(x=>Category(x.Id)).OrderBy(g=>Array.IndexOf(new[]{"动画与碎碎念","逻辑组合","自定义变量","移动物理","食物","角色属性","角色设置","倒计时","其他"},g.Key)))
        {
            var body=new StackPanel();foreach(var action in group){var i=Array.IndexOf(types,action.Id);body.Children.Add(Ui.Pair(Ui.Nav(action.Name,()=>{kind.SelectedIndex=i;}),Ui.Light("?",()=>MessageBox.Show(action.Help,action.Name))));}
            categories.Children.Add(ResourceFolder("action-picker:"+group.Key,group.Key,group.Count()+" 项",body,search:group.Key=="动画与碎碎念"));
        }
        kind.SelectionChanged+=(_,_)=>Refresh();Refresh();JsonObject? result=null;DialogBody(dialog,panel,()=>{result=collect();if(result!=null)dialog.DialogResult=true;else MessageBox.Show("请检查行为参数。");});return dialog.ShowDialog()==true?result:null;
    }
    private void EditVariables()
    {
        var dialog=EditorDialog("变量管理",620,550);var panel=new StackPanel();var draft=editor.Document["variables"]?.DeepClone() as JsonObject??new JsonObject();
        void Refresh(){panel.Children.Clear();panel.Children.Add(Ui.Caption("自定义变量","创建和管理功能中使用的变量。"));foreach(var pair in draft.ToArray()){var id=pair.Key;var node=pair.Value as JsonObject;if(node==null)continue;var buttons=new StackPanel{Orientation=Orientation.Horizontal};buttons.Children.Add(Ui.Light("编辑",()=>{if(Edit(id,node))Refresh();}));buttons.Children.Add(Ui.More(("删除",()=>{if(MessageBox.Show("删除变量定义？已有引用不会被自动改写。","删除变量",MessageBoxButton.YesNo)==MessageBoxResult.Yes){draft.Remove(id);Refresh();}})));panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(node["name"]?.ToString()??id,"当前引用数量："+ReferenceCount("self.vars."+id)),buttons)));}panel.Children.Add(Ui.Light("＋ 新建变量",()=>{if(Edit(null,null))Refresh();}));var system=new StackPanel();foreach(var reference in VariableReferences().Distinct().Where(x=>!x.StartsWith("[self.vars."))){var key=reference.Trim('[',']');var title=ReferenceLabel(reference);system.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(title,"当前引用数量："+ReferenceCount(key)),Ui.Light("?",()=>MessageBox.Show(key.StartsWith("self.config.")?RoleSettingCapabilities.Help(key[12..],true):"读取："+title,title)))));}panel.Children.Add(ResourceFolder("system-variables","系统变量",system.Children.Count+" 项",system));}
        bool Edit(string? id,JsonObject? node)
        {
            var d=EditorDialog("变量定义",480,340);var p=new StackPanel();var key=Input(id??"var_"+Guid.NewGuid().ToString("N")[..6]);key.IsReadOnly=id!=null;var name=Input(node?["name"]?.ToString()??"新变量");var kinds=new[]{"number","boolean","string","object"};var kind=Choice(kinds,node?["type"]?.ToString()??"number");var initial=Input(node?["default"]?.ToString()??"0");FieldRow(p,"标识",key);FieldRow(p,"名称",name);FieldRow(p,"类型",kind);FieldRow(p,"初始值",initial);
            DialogBody(d,p,()=>{var k=key.Text.Trim();if(k.Length==0||id==null&&draft.ContainsKey(k)||kind.SelectedItem is not string type)return;JsonNode? val=type=="object"?null:type=="string"?JsonValue.Create(initial.Text)!:Scalar(initial.Text);if(type=="number"&&(!double.TryParse(initial.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)||!double.IsFinite(number))||type=="boolean"&&!bool.TryParse(initial.Text,out _)){MessageBox.Show("初始值与类型不匹配。");return;}var copy=node?.DeepClone() as JsonObject??new JsonObject();copy["name"]=name.Text;copy["type"]=type;copy["default"]=val;draft[k]=copy;d.DialogResult=true;});return d.ShowDialog()==true;
        }
        Refresh();DialogBody(dialog,panel,()=>{editor.Document["variables"]=draft;Changed();dialog.DialogResult=true;});dialog.ShowDialog();
    }
    private bool EditRules()
    {
        var dialog=EditorDialog("条件组合规则",720,650);var panel=new StackPanel();var draft=editor.Document["rules"]?.DeepClone() as JsonObject??new JsonObject();
        void Refresh()
        {
            panel.Children.Clear();panel.Children.Add(Ui.Caption("执行关系","默认共同执行；选择组内可按顺序或随机选取一个功能。"));
            foreach(var pair in draft.ToArray())
            {
                var id=pair.Key;if(pair.Value is not JsonObject node)continue;var card=new StackPanel();card.Children.Add(Ui.Pair(Ui.Caption(DescribeCondition(node["conditions"])),Ui.Light("条件 ›",()=>{if(EditConditionTree("规则条件",node["conditions"]) is JsonObject c){node["conditions"]=c;Refresh();}})));
                var exclusive=new HashSet<string>((node["exclusiveResources"] as JsonArray??new()).Select(x=>x?.ToString()??""));
                foreach(var (resource,label) in new[]{("animation","动画互斥"),("thinking","碎碎念互斥")})
                {
                    var check=new CheckBox{Content=label,IsChecked=exclusive.Contains(resource)};
                    check.Click+=(_,_)=>{if(check.IsChecked==true)exclusive.Add(resource);else exclusive.Remove(resource);node["exclusiveResources"]=StringNodes(exclusive);};card.Children.Add(check);
                }
                if(node["selection"] is not JsonArray groups){groups=new JsonArray();node["selection"]=groups;}
                foreach(var group in groups.OfType<JsonObject>().ToArray())
                {
                    var item=group;var entries=(item["functions"] as JsonArray)?.Select(x=>x is JsonObject o?o["id"]?.ToString()??"":x?.ToString()??"").ToArray()??Array.Empty<string>();
                    var b=new StackPanel{Orientation=Orientation.Horizontal};b.Children.Add(Ui.Light("编辑",()=>{if(EditGroup(item) is JsonObject g){groups[groups.IndexOf(item)]=g;Refresh();}}));b.Children.Add(Ui.More(("删除选择组",()=>{groups.Remove(item);Refresh();})));card.Children.Add(Ui.Pair(Ui.Caption(item["type"]?.ToString()=="random"?"随机选择":item["type"]?.ToString()=="ranked"?"优先级竞争":"顺序互斥",string.Join(" · ",entries.Select(x=>editor.Functions[x]?["name"]?.ToString()??x))),b));
                }
                card.Children.Add(Ui.Light("＋ 添加选择组",()=>{if(EditGroup(null) is JsonObject g){groups.Add(g);Refresh();}}));card.Children.Add(Ui.More(("删除规则",()=>{if(MessageBox.Show("删除此条件组合规则？","删除",MessageBoxButton.YesNo)==MessageBoxResult.Yes){draft.Remove(id);Refresh();}})));var count=groups.OfType<JsonObject>().SelectMany(g=>g["functions"] as JsonArray??new JsonArray()).Select(x=>x is JsonObject o?o["id"]?.ToString():x?.ToString()).Distinct().Count();panel.Children.Add(Ui.Card(ResourceFolder("rule:"+id,"当以下条件满足时",count+" 项功能",card)));
            }
            panel.Children.Add(Ui.Light("＋ 添加规则",()=>{draft[Guid.NewGuid().ToString("N")]=new JsonObject{["conditions"]=new JsonObject{["all"]=new JsonArray()},["selection"]=new JsonArray()};Refresh();}));
        }
        JsonObject? EditGroup(JsonObject? old)
        {
            var d=EditorDialog("选择组",550,580);var p=new StackPanel();var kind=LabeledChoice(new[]{"priority","random","ranked"},id=>id switch{"random"=>"随机选择","ranked"=>"优先级竞争",_=>"顺序互斥"},old?["type"]?.ToString()??"priority");FieldRow(p,"选择方式",kind);
            var ids=editor.FunctionPaths().ToArray();var selected=(old?["functions"] as JsonArray)?.Select(x=>x is JsonObject o?o["id"]?.ToString()??"":x?.ToString()??"").ToList()??new List<string>();
            var entries=(old?["functions"] as JsonArray)?.OfType<JsonObject>().GroupBy(x=>x["id"]?.ToString()??"").ToDictionary(x=>x.Key,x=>x.First().DeepClone().AsObject())??new Dictionary<string,JsonObject>();
            JsonObject Entry(string id){if(!entries.TryGetValue(id,out var e))entries[id]=e=new JsonObject{["id"]=id,["priority"]=1,["weight"]=1d};return e;}
            var list=new StackPanel();p.Children.Add(list);
            void Render()
            {
                list.Children.Clear();var type=kind.SelectedValue as string??"priority";
                foreach(var id in selected.Concat(ids.Where(x=>!selected.Contains(x))).Distinct().ToArray())
                {
                    var key=id;var check=new CheckBox{Content=editor.Functions[key]?["name"]?.ToString()??key,IsChecked=selected.Contains(key)};
                    check.Click+=(_,_)=>{if(check.IsChecked==true&&!selected.Contains(key))selected.Add(key);else if(check.IsChecked!=true)selected.Remove(key);Render();};
                    var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(check);
                    if(selected.Contains(key)&&type!="priority")
                    {
                        var entry=Entry(key);
                        void Numeric(string field,string label,double fallback)
                        {
                            var value=Input(entry[field]?.ToString()??fallback.ToString(CultureInfo.InvariantCulture));value.Width=72;value.MinWidth=60;
                            value.TextChanged+=(_,_)=>{if(double.TryParse(value.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)&&n>0)entry[field]=n;};
                            row.Children.Add(Ui.Text(label));row.Children.Add(value);
                        }
                        if(type=="ranked")Numeric("priority","优先级",1);
                        Numeric("weight","权重",1);
                    }
                    var b=new StackPanel{Orientation=Orientation.Horizontal};
                    b.Children.Add(Ui.Light("↑",()=>{var i=selected.IndexOf(key);if(i<=0)return;selected.RemoveAt(i);selected.Insert(i-1,key);Render();}));
                    b.Children.Add(Ui.Light("↓",()=>{var i=selected.IndexOf(key);if(i<0||i>=selected.Count-1)return;selected.RemoveAt(i);selected.Insert(i+1,key);Render();}));
                    list.Children.Add(Ui.Pair(row,b));
                }
            }
            kind.SelectionChanged+=(_,_)=>Render();Render();
            JsonObject? result=null;DialogBody(d,p,()=>{if(selected.Count==0)return;result=old?.DeepClone() as JsonObject??new JsonObject();var type=kind.SelectedValue as string??"priority";result["type"]=type;result["functions"]=new JsonArray(selected.Select(x=>type=="priority"?(JsonNode?)JsonValue.Create(x):Entry(x).DeepClone()).ToArray());d.DialogResult=true;});return d.ShowDialog()==true?result:null;
        }
        Refresh();DialogBody(dialog,panel,()=>{editor.Document["rules"]=draft;Changed();dialog.DialogResult=true;});return dialog.ShowDialog()==true;
    }
}
