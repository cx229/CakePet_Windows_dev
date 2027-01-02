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
    private static readonly string[] SupportedEvents={"role.meet","role.stroll","role.observed","mouse.followStarted","mouse.walkStarted","mouse.arrived","mouse.leftDown","mouse.rightDown","mouse.wheelUp","mouse.wheelDown","role.nearEntered","role.nearLeft","role.instanceCreated","role.initialized","role.reset","input.tap","input.clicks","input.doubleTap","input.holdReached","input.holdReleased","input.dragStart","input.dragEnd","physics.snapEntered","physics.snapExited","physics.throwEnded","physics.leapLanded","physics.leapStarted","physics.rollEntered","food.lureStarted","food.lureLost","food.consumed","food.eaten","food.unreachable","food.forageRequested","food.forageStarted","object.created","menu.actionSelected","timer.ended","movement.targetReached","movement.targetLost","config.changed","config.movementChanged"};
    private static string EventLabel(string id)=>AndroidEvents.FirstOrDefault(x=>x.Id==id)?.Name??EventLabels.GetValueOrDefault(id,"条件");
    private static string? EventCompatibility(string id)=>SupportedEvents.Contains(id,StringComparer.Ordinal)?null:AndroidEvents.Any(x=>x.Id==id)?"安卓":"未知";
    private static string? ActionCompatibility(string id)=>AuthoredCapabilities.Actions.ContainsKey(id)||id is "size.modify" or "facing.modify" or "leap.modify"?null:AndroidActions.Any(x=>x.Id==id)?"安卓":"未知";
    private static string? VariableCompatibility(string key)
    {
        key=key.Trim('[',']');if(key=="self.platform"||key.StartsWith("self.params.")||key.StartsWith("self.vars.")||key.StartsWith("event.")||key.StartsWith("candidate."))return null;
        if(key.StartsWith("self.config."))return RoleSettingCapabilities.Entries.ContainsKey(key[12..])?null:AndroidVariables.Any(x=>x.Id==key)?"安卓":"未知";
        if(key.StartsWith("self.app")||key is "self.orientation" or "self.battery" or "self.charging" or "self.keyboard" or "self.keyboardVisible" or "self.screenOn")return "安卓";
        return AndroidVariables.Any(x=>x.Id==key)||VariableLabels.ContainsKey(key)?null:"未知";
    }
    private static string? ConditionNotice(JsonObject node)
    {
        var id=node["event"]?.ToString()??node["signal"]?["event"]?.ToString()??"";
        if(id.Length>0)return EventCompatibility(id);
        if(node["compare"] is JsonArray compare){foreach(var operand in compare){if(operand is JsonValue v&&v.TryGetValue<string>(out var key)&&key.StartsWith("[")&&key.EndsWith("]")&&VariableCompatibility(key) is string tag)return tag;}}
        return new[]{"event","signal","compare","proximity","query","compound","timeRange","timerState","edgeDistance","all","any","not"}.Any(node.ContainsKey)?null:"未知";
    }
    private static FrameworkElement CompatibilityBadge(string tag)
    {
        var label=Ui.Text(tag,10,true);return new Border{Child=label,Background=Ui.Brush("Sidebar"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Padding=new Thickness(5,1,5,1),Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center};
    }
    private static FrameworkElement TaggedLabel(string title,string? tag)
    {
        var panel=new DockPanel{LastChildFill=true};if(tag!=null){var badge=CompatibilityBadge(tag);DockPanel.SetDock(badge,Dock.Right);panel.Children.Add(badge);}panel.Children.Add(Ui.CompactText(title,13));return panel;
    }
    private void ShowCompatibility(string title,string tag)
    {
        var dialog=EditorDialog(title,300,180);var panel=new StackPanel();panel.Children.Add(TaggedLabel(title,tag));DialogBody(dialog,panel,()=>dialog.DialogResult=true);dialog.ShowDialog();
    }
    private static ComboBox LabeledChoice(IEnumerable<string> ids,Func<string,string> label,string? selected)
    {
        var values=ids.Distinct().ToArray();if(selected!=null&&!values.Contains(selected))values=values.Append(selected).ToArray();
        var c=new ComboBox{ItemsSource=values.Select(x=>new KeyValuePair<string,string>(x,label(x))).ToArray(),DisplayMemberPath="Value",SelectedValuePath="Key",MinWidth=145,Margin=new Thickness(4,2,0,2)};
        c.SelectedValue=selected??values.FirstOrDefault();return c;
    }
    private static string OperationLabel(string id)=>id switch{"set"=>"设置为","add"=>"增加","subtract"=>"减少","multiply"=>"乘以","divide"=>"除以","toggle"=>"反转","reset"=>"还原",_=>"未知"};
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
        ["self.size"]="大小",["self.speed"]="速度",["self.vx"]="横向速度",["self.vy"]="纵向速度",["self.relativeVx"]="相对横向速度",["self.relativeVy"]="相对纵向速度",["self.snapped"]="吸附状态",["self.dragging"]="拖动状态",["self.throwing"]="抛掷状态",["self.flying"]="飞跃状态",["self.climbing"]="攀岩状态",["self.foodLureActive"]="食物吸引状态",["self.forageTravelActive"]="觅食状态",["self.orientation"]="朝向",["self.timeMinute"]="系统时间",["self.weekday"]="星期",["self.date"]="日期",["self.name"]="角色名称",["self.animation"]="当前动画",["self.pressed"]="按下状态",["self.holdSeconds"]="长按时长",["self.foodName"]="食物名称",["self.held"]="持有状态",["self.x"]="横坐标",["self.y"]="纵坐标",["self.viewWidth"]="显示宽度",["self.viewHeight"]="显示高度",["event.role"]="触发角色",["event.role.name"]="触发角色名称",["event.role.packName"]="触发角色素材包",["event.role.distance"]="角色距离",["event.role.distancePx"]="角色距离（像素）",["event.feedSource"]="进食来源（roleDrop / foodDrop / forage）",["event.food"]="触发食物",["event.food.art"]="食物外观",["event.food.definitionId"]="食物功能 ID",["event.food.mode"]="食物展示动画",["event.food.packName"]="食物来源素材包",["event.food.name"]="触发食物名称",["event.count"]="连击次数",["event.timer"]="倒计时名称",["event.seconds"]="时长"};
    private string ReferenceLabel(string reference)=>"["+(reference.Trim('[',']').StartsWith("self.vars.")?"":"_")+ReferenceName(reference)+"]"+(VariableCompatibility(reference) is string tag?" · "+tag:"");
    private string ReferenceName(string reference)
    {
        if(reference.Trim('[',']') is string path&&path.StartsWith("self.params."))return editor.Document["behavior"]?["parameters"]?[path[12..]]?["name"]?.ToString()??path;
        var key=reference.Trim('[',']');
        if(key=="self.platform")return "运行平台";
        var authored=AndroidVariables.FirstOrDefault(x=>x.Id==key);if(authored!=null)return authored.Name;
        if(VariableLabels.TryGetValue(key,out var label))return label;
        if(key.StartsWith("self.vars.")){var parts=key[10..].Split('.');var name=editor.Document["variables"]?[parts[0]]?["name"]?.ToString()??"未找到的变量";return parts.Length==1?name:name+" · "+(parts[1] switch{"name"=>"名称","packName"=>"素材包","distance"=>"距离","distancePx"=>"距离（像素）","x"=>"横坐标","y"=>"纵坐标","held"=>"持有状态","scale"=>"大小",_=>"属性"});}
        if(key.StartsWith("self.config.")&&RoleSettingCapabilities.Entries.TryGetValue(key[12..],out var setting))return setting.Name;
        var fallback=AuthoredCapabilities.VariableName(reference);return fallback==reference||fallback==key?"未知":fallback;
    }
    private static string CompareDisplay(string? value)=>value switch{"*"=>"×","/"=>"÷","-"=>"−","=="=>"=","!="=>"≠",">="=>"≥","<="=>"≤",_=>value??""};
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
        yield return "[self.platform]";
        if(editor.Document["behavior"]?["parameters"] is JsonObject inputs)
            foreach(var item in inputs)yield return "[self.params."+item.Key+"]";
        foreach(var name in new[]{"self.size","self.speed","self.vx","self.vy","self.relativeVx","self.relativeVy","self.snapped","self.dragging","self.throwing","self.flying","self.climbing","self.foodLureActive","self.forageTravelActive","self.orientation","self.timeMinute","self.config.moveEnabled","self.config.throwEnabled","self.config.climbEnabled","self.config.forageEnabled","self.config.leapEnabled","self.config.snapEnabled","self.foodName","self.held","self.x","self.y","self.viewWidth","self.viewHeight","self.config.forageLeapEnabled","event.role","event.role.name","event.role.packName","event.role.distance","event.role.scale","event.role.relativeX","event.role.relativeY","event.food.name","event.food.ownerName","event.food.art","event.food.definitionId","event.food.mode","event.food.packName","event.count","event.timer"})yield return "["+name+"]";
        foreach(var key in new[]{"self.name","self.weekday","self.date","self.animation","self.pressed","self.holdSeconds","event.role.distancePx","event.position","event.feedSource","event.food","event.seconds","event.range","event.unit","event.target"})yield return "["+key+"]";
        foreach(var d in AndroidVariables.Where(x=>!HiddenPickerVariables.Contains(x.Id)))yield return "["+d.Id+"]";
        foreach(var key in RoleSettingCapabilities.Entries.Keys)yield return "[self.config."+key+"]";
        if(editor.Document["variables"] is JsonObject vars)foreach(var v in vars){yield return "[self.vars."+v.Key+"]";if(v.Value?["type"]?.ToString()=="object")foreach(var field in new[]{"name","packName","distance","distancePx","x","y","held","scale"})yield return "[self.vars."+v.Key+"."+field+"]";}
    }
    private IEnumerable<string> ObjectVariableIds()
    {
        yield return "";
        if(editor.Document["variables"] is JsonObject vars)foreach(var v in vars)if(v.Value?["type"]?.ToString()=="object")yield return v.Key;
    }
    // Shared condition cards: function conditions, action guards and standalone tree editor.
    private void RenderConditionCards(StackPanel parent,JsonObject item,int depth,Action<JsonObject> replace,Action? remove,string scope,HashSet<JsonObject> collapsed,Action changed,Action redraw,bool allowRules=false,Action? duplicate=null)
    {
        if(depth>32)return;
        var kind=new[]{"all","any","not"}.FirstOrDefault(item.ContainsKey);
        var card=new StackPanel{Margin=new Thickness(depth==0?0:8,2,0,2)};
        var label=kind switch{"all"=>"同时满足","any"=>"任一满足","not"=>"不满足",_=>DescribeCondition(item,false)};
        void EditLeaf(){var next=kind==null?EditConditionLeaf(item,scope):EditConditionTree("编辑条件",item,scope);if(next!=null){replace(next);changed();}}
        var operations=new List<(string Label,Action Run)>();
        if(kind!=null)
        {
            foreach(var (key,name) in new[]{("all","同时满足"),("any","任一满足"),("not","不满足")})
            {
                if(key==kind)continue;
                operations.Add(("改为"+name,()=>{var children=item[kind]?.DeepClone()??new JsonArray();if(key=="not"&&children is JsonArray a)children=a.Count==1?a[0]!.DeepClone():new JsonObject{["all"]=a};else if(key!="not"&&children is JsonObject o)children=o.Count==0?new JsonArray():new JsonArray(o);replace(new JsonObject{[key]=children});changed();}));
            }
            if(allowRules)operations.Add(("查看执行关系",()=>{if(EditRules())redraw();}));
        }
        else operations.Add(("替换条件",()=>{if(EditConditionLeaf(null,scope) is JsonObject next){replace(next);changed();}}));
        if(duplicate!=null)operations.Add(("复制",duplicate));
        if(remove!=null)operations.Add(("删除",()=>{remove();changed();}));
        var header=new DockPanel();if(kind!=null){var fold=Ui.Fold(()=>{if(!collapsed.Add(item))collapsed.Remove(item);redraw();});fold.Content=Ui.Glyph(collapsed.Contains(item)?"M7,4 L13,10 L7,16":"M4,7 L10,13 L16,7",11);DockPanel.SetDock(fold,Dock.Left);header.Children.Add(fold);}header.Children.Add(ClickableEditorBody(TaggedLabel(label,ConditionNotice(item)),EditLeaf));
        card.Children.Add(Ui.Pair(header,Ui.More(operations.ToArray())));
        if(kind!=null&&collapsed.Contains(item))card.Children.Add(Ui.CompactText(DescribeCondition(item),12,true));
        else if(kind!=null)
        {
            if(item[kind] is JsonArray children)
            {
                foreach(var child in children.OfType<JsonObject>().ToArray())
                    RenderConditionCards(card,child,depth+1,v=>{var i=children.IndexOf(child);if(i>=0)children[i]=v;},()=>children.Remove(child),scope,collapsed,changed,redraw,allowRules,()=>{var i=children.IndexOf(child);if(i>=0){children.Insert(i+1,child.DeepClone());changed();}});
                if(kind!="not"||children.Count==0)card.Children.Add(Ui.Light("＋ 添加条件",()=>{if(EditConditionLeaf(null,scope) is JsonObject next){children.Add(next);changed();}}));
            }
            else if(kind=="not")
            {
                if(item[kind] is JsonObject child&&child.Count>0)RenderConditionCards(card,child,depth+1,v=>item[kind]=v,()=>item[kind]=new JsonObject(),scope,collapsed,changed,redraw,allowRules);
                else card.Children.Add(Ui.Light("＋ 添加条件",()=>{if(EditConditionLeaf(null,scope) is JsonObject next){item[kind]=next;changed();}}));
            }
        }
        var plate=Ui.EditableCard(card,EditLeaf);plate.Padding=new Thickness(8,5,5,5);plate.Margin=new Thickness(0,3,0,2);plate.CornerRadius=new CornerRadius(7);parent.Children.Add(plate);
    }
    private JsonObject? EditConditionTree(string title,JsonNode? original,string scope="role")
    {
        var dialog=EditorDialog(title,700,640);var panel=new StackPanel();JsonObject draft=original?.DeepClone() as JsonObject??new JsonObject{["all"]=new JsonArray()};var collapsed=new HashSet<JsonObject>();
        void Refresh(){panel.Children.Clear();RenderConditionCards(panel,draft,0,x=>draft=x,null,scope,collapsed,Refresh,Refresh);}
        Refresh();DialogBody(dialog,panel,()=>dialog.DialogResult=true);return dialog.ShowDialog()==true?draft:null;
    }
    private static void AddPickerColumns(StackPanel panel,StackPanel choices,FrameworkElement selected,StackPanel fields)
    {
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});choices.Margin=new Thickness(0,0,8,0);grid.Children.Add(choices);var detail=new StackPanel{Margin=new Thickness(8,0,0,0)};detail.Children.Add(Ui.Card(selected));detail.Children.Add(fields);Grid.SetColumn(detail,1);grid.Children.Add(detail);panel.Children.Add(grid);
    }

    // Authoring metadata copied from Android ee388d95; the engine protocol is unchanged.
    private sealed record PickerParameter(string Id,string Type,bool Required,string? Default);
    private sealed record PickerCapability(string Id,string Name,string Scopes,string Category,string Type,string Help,PickerParameter[] Parameters)
    { public bool Applies(string scope)=>scope=="all"||Scopes.Split(',').Contains(scope); }
    private static readonly PickerCapability[] AndroidEvents={
        new("mouse.followStarted","开始跟随鼠标","role","mouse","","取得鼠标跟随控制权时触发一次，也包括投食或拖动结束后恢复跟随。",new PickerParameter[]{}),
        new("mouse.walkStarted","开始追赶鼠标","role","mouse","","起步追赶指针时触发一次，停靠后再次起步可重新触发。",new PickerParameter[]{}),
        new("mouse.arrived","到达鼠标旁","role","mouse","","进入停靠范围时触发一次。鼠标轻微抖动不会重复触发。",new PickerParameter[]{}),
        new("mouse.leftDown","鼠标左键按下","role","mouse","","跟随期间在角色之外按下鼠标左键。",new PickerParameter[]{}),
        new("mouse.rightDown","鼠标右键按下","role","mouse","","跟随期间在角色之外按下鼠标右键。",new PickerParameter[]{}),
        new("mouse.wheelUp","滚轮向上","role","mouse","","跟随期间在角色之外向上滚动鼠标滚轮。",new PickerParameter[]{}),
        new("mouse.wheelDown","滚轮向下","role","mouse","","跟随期间在角色之外向下滚动鼠标滚轮。",new PickerParameter[]{}),
        new("input.clicks","点击角色","role","input","","连续点击同一角色，达到指定点击次数时匹配。一次连击按最终次数判断。",new PickerParameter[]{new("count","number",true,null)}),
        new("input.holdReached","长按角色","role","input","","持续按住角色，达到指定时长时触发。",new PickerParameter[]{new("seconds","number",true,null)}),
        new("input.holdReleased","长按后松手","role","input","","持续按住角色达到指定时长后，在松手时触发。拖动不属于长按。",new PickerParameter[]{new("seconds","number",true,null)}),
        new("time.minute","到达指定时间","role","time","","手机时间到达指定时刻时触发，可指定星期。",new PickerParameter[]{new("minute","number",true,null),new("weekday","number",true,null)}),
        new("time.dateChanged","日期变化","role","time","","手机日期发生变化时触发。",new PickerParameter[]{}),
        new("timer.ended","倒计时结束","role","time","","指定名称的倒计时归零时触发一次。",new PickerParameter[]{new("timer","string",true,null)}),
        new("environment.appEntered","进入指定应用","role","environment","","切换到指定前台应用时触发，需要开启无障碍服务。",new PickerParameter[]{new("package","string",true,null)}),
        new("environment.appLeft","离开指定应用","role","environment","","离开指定前台应用时触发，需要开启无障碍服务。",new PickerParameter[]{new("package","string",true,null)}),
        new("environment.appChanged","应用发生切换","role","environment","","手机前台应用发生切换时触发，需要开启无障碍服务。",new PickerParameter[]{new("oldPackage","string",true,null),new("package","string",true,null)}),
        new("environment.keyboardShown","输入法弹出","role","environment","","输入法弹出时触发。",new PickerParameter[]{}),
        new("environment.keyboardHidden","输入法收起","role","environment","","输入法收起时触发。",new PickerParameter[]{}),
        new("environment.orientationChanged","屏幕方向变化","role","environment","","屏幕方向发生变化时触发。",new PickerParameter[]{new("orientation","string",true,null)}),
        new("environment.screenOn","手机亮屏","role","environment","","手机亮屏时触发。",new PickerParameter[]{}),
        new("environment.screenOff","手机熄屏","role","environment","","手机熄屏时触发。",new PickerParameter[]{}),
        new("environment.chargingStarted","开始充电","role","environment","","手机开始充电时触发。",new PickerParameter[]{}),
        new("environment.chargingStopped","停止充电","role","environment","","手机停止充电时触发。",new PickerParameter[]{}),
        new("environment.batteryChanged","电量变化","role","environment","","手机剩余电量发生变化时触发。",new PickerParameter[]{new("battery","number",true,null)}),
        new("physics.edgeEntered","靠近边缘","role","physics","","角色进入指定活动边缘的距离范围时触发。",new PickerParameter[]{new("edge","string",true,null),new("threshold","number",true,null),new("unit","string",false,null)}),
        new("physics.edgeLeft","远离边缘","role","physics","","角色离开指定活动边缘的距离范围时触发。",new PickerParameter[]{new("edge","string",true,null),new("threshold","number",true,null),new("unit","string",false,null)}),
        new("physics.snapExited","退出吸附","role","physics","","角色脱离吸附边缘时触发。",new PickerParameter[]{}),
        new("physics.climbStarted","开始攀岩","role","physics","","角色开始沿边缘攀爬时触发。",new PickerParameter[]{}),
        new("physics.climbEnded","结束攀岩","role","physics","","角色结束攀爬时触发。",new PickerParameter[]{}),
        new("movement.targetReached","到达目标","role","roleInteraction","","向目标移动时，达到设定间距后触发。",new PickerParameter[]{new("target","object",true,null),new("target.name","string",false,null),new("target.packName","string",false,null),new("target.distance","number",false,null)}),
        new("movement.targetLost","失去目标","role","roleInteraction","","移动目标失去或不可用时触发。",new PickerParameter[]{new("target","object",true,null),new("target.name","string",false,null),new("target.packName","string",false,null),new("target.distance","number",false,null)}),
        new("role.instanceCreated","首次创建角色时","role","role","","每个角色首次创建时执行一次，用于设置初始大小和角色设置。",new PickerParameter[]{}),
        new("config.changed","角色设置变化","role","config","","指定角色设置的值发生变化时触发，可按修改前后的值筛选。",new PickerParameter[]{new("setting","string",true,null),new("oldValue","value",true,null),new("newValue","value",true,null)}),
        new("role.meet","主动相聚","role","roleInteraction","","附近同伴同意相聚时触发。",new PickerParameter[]{}),
        new("role.stroll","结伴散步","role","roleInteraction","","附近同伴同意短暂同行时触发。",new PickerParameter[]{}),
        new("role.observed","附近角色有动静","role","roleInteraction","","按动作和相隔的身长判断。围观不会再次触发围观。",new PickerParameter[]{}),
        new("role.nearEntered","遇到角色","role","roleInteraction","","其他角色进入设定距离范围时触发，可保存本次遇到的角色。",new PickerParameter[]{}),
        new("role.nearLeft","角色离开","role","roleInteraction","","其他角色离开设定距离范围时触发。",new PickerParameter[]{}),
        new("input.doubleTap","双击","role","input","","连续点击角色两次时触发。",new PickerParameter[]{}),
        new("menu.actionSelected","选择菜单动作","role","menu","","玩家选择角色菜单中的动作时触发，可根据所选动作区分反应。",new PickerParameter[]{new("mode","string",true,null)}),
        new("input.dragStart","开始拖动","role","input","","开始拖动角色时触发。",new PickerParameter[]{}),
        new("state.scan","持续检查条件","role","state","","持续检查条件，在条件从不满足变为满足时执行；显式使用持续检查事件时可重复执行。",new PickerParameter[]{}),
        new("animation.selection","选择下一段动画","role,preview","animation","","角色需要选择下一段动画时触发。",new PickerParameter[]{}),
        new("physics.rollEntered","开始抛掷","role","physics","","角色开始抛掷或进入翻滚时触发。",new PickerParameter[]{}),
        new("role.initialized","角色出现时","role","role","","角色本次出现并开始活动时触发。",new PickerParameter[]{}),
        new("role.reset","角色归位时","role","role","","角色归位时触发。",new PickerParameter[]{}),
        new("state.resume","恢复活动时","role","state","","角色恢复常规活动时触发。",new PickerParameter[]{}),
        new("config.movementChanged","移动设置变化","role","config","","角色移动相关设置发生变化时触发。",new PickerParameter[]{}),
        new("food.consumed","吃到食物","role","food","","角色吃到食物时触发。连续添加「设置动画」可依次播放进食和后续反应。同一个行为中的多段动画会随机选取一段。",new PickerParameter[]{new("food","object",true,null),new("food.name","string",false,null),new("food.art","string",false,null),new("food.definitionId","string",false,null),new("food.mode","string",false,null),new("food.packName","string",false,null),new("food.ownerName","string",false,null),new("relativeX","number",true,null),new("relativeY","number",true,null),new("foodOwner.config.feedGrowEnabled","boolean",true,null),new("foodOwner.config.feedGrowFactor","number",true,null)}),
        new("food.lureLost","失去食物吸引","role","food","","正在吸引角色或角色正在前往的食物目标消失、失效或结束吸引时触发。",new PickerParameter[]{}),
        new("food.forageRequested","尝试寻找食物","role","food","","角色准备寻找觅食目标时触发。",new PickerParameter[]{}),
        new("input.dragEnd","结束拖动","role","input","","松开正在拖动的角色时触发，可读取松手速度和可吸附边缘。",new PickerParameter[]{new("canSnap","boolean",true,null),new("snapSide","edge",false,null),new("vx","number",true,null),new("vy","number",true,null)}),
        new("physics.throwEnded","抛掷落地","role","physics","","本次抛掷结束时触发。若在活动边缘结束，可读取对应边缘。",new PickerParameter[]{new("landingSide","edge",false,null)}),
        new("physics.bounce","边界反弹","role","physics","","角色在边界发生反弹时触发，可读取反弹边缘和速度。",new PickerParameter[]{new("side","edge",true,null),new("speed","number",true,null)}),
        new("physics.snapEntered","进入吸附","role","physics","","角色进入吸附状态时触发。",new PickerParameter[]{}),
        new("physics.leapStarted","开始飞跃","role","physics","","角色开始飞跃时触发。",new PickerParameter[]{}),
        new("food.forageStarted","开始觅食","role","food","","角色开始向觅食目标移动时触发。",new PickerParameter[]{}),
        new("food.unreachable","当前食物长期不可达","role","food","","角色到达距离当前食物最近的位置后，持续够不着食物达到设定时长时触发一次。",new PickerParameter[]{new("seconds","number",true,null),new("food","object",true,null),new("food.name","string",false,null),new("food.art","string",false,null),new("food.definitionId","string",false,null),new("food.mode","string",false,null),new("food.packName","string",false,null),new("food.ownerName","string",false,null)}),
        new("food.lureStarted","开始吸引","role","food","","食物开始吸引角色时触发。",new PickerParameter[]{}),
        new("physics.leapLanded","飞跃落地","role","physics","","角色飞跃到达目标边缘时触发。",new PickerParameter[]{}),
        new("object.created","食物出现时","food","object","","食物出现时触发。",new PickerParameter[]{}),
        new("food.eaten","食物被吃时","food","food","","当前食物被角色吃掉时触发，行为由吃掉该食物的角色执行。",new PickerParameter[]{new("role","object",true,null),new("role.name","string",true,null),new("role.packName","string",true,null),new("role.scale","number",true,null),new("food","object",false,null),new("food.name","string",false,null),new("food.art","string",false,null),new("food.definitionId","string",false,null),new("food.mode","string",false,null),new("food.packName","string",false,null),new("food.ownerName","string",false,null),new("relativeX","number",false,null),new("relativeY","number",false,null),new("foodOwner.config.feedGrowEnabled","boolean",true,null),new("foodOwner.config.feedGrowFactor","number",true,null)}),
        new("preview.started","开始预览","preview","preview","","角色开始预览时触发。",new PickerParameter[]{}),
        new("input.tap","单击","preview","input","","在预览中单击角色时触发。",new PickerParameter[]{}),
    };
    private static readonly PickerCapability[] AndroidVariables={
        new("self.mouseFollowing","跟随鼠标中","role","mouse","boolean","角色正在跟随鼠标，包含追赶和停靠。",new PickerParameter[]{}),
        new("self.mouseWalking","追赶鼠标中","role","mouse","boolean","正在向指针旁的停靠位置移动。",new PickerParameter[]{}),
        new("self.mouseParked","已在鼠标旁停靠","role","mouse","boolean","已到达停靠位置并等待指针移动。",new PickerParameter[]{}),
        new("self.mouseDistance","指针距离","role","mouse","number","跟随时，指针与角色中心的直线距离，单位为像素。",new PickerParameter[]{}),
        new("self.mouseRelativeX","指针横向偏移","role","mouse","number","跟随时，指针相对角色中心的横向像素偏移，向右为正。",new PickerParameter[]{}),
        new("self.mouseRelativeY","指针纵向偏移","role","mouse","number","跟随时，指针相对角色中心的纵向像素偏移，向下为正。",new PickerParameter[]{}),
        new("self.pressed","按住状态","role","input","boolean","角色是否正被按住，且尚未开始拖动。",new PickerParameter[]{}),
        new("self.holdSeconds","按住时长","role","input","number","本次持续按住角色的时间，单位为秒。",new PickerParameter[]{}),
        new("self.sinceInteraction","未互动时长","role","input","number","距离上一次与角色互动经过的时间，单位为秒。",new PickerParameter[]{}),
        new("self.sinceAppeared","已出现时长","role","time","number","角色从本次出现至今经过的时间，单位为秒。",new PickerParameter[]{}),
        new("self.timeMinute","当前时间","role","time","number","手机当前时间，可按时、分设置比较值。",new PickerParameter[]{}),
        new("self.weekday","星期","role","time","number","手机当前日期对应的星期。",new PickerParameter[]{}),
        new("self.date","当前日期","role","time","string","手机当前日期。",new PickerParameter[]{}),
        new("self.timers","倒计时","role","time","object","当前角色的倒计时，可按名称查看状态和剩余时间。",new PickerParameter[]{}),
        new("self.appPackage","当前应用包名","role","environment","string","当前前台应用的包名，需要开启无障碍服务。",new PickerParameter[]{}),
        new("self.appName","当前应用","role","environment","string","当前前台应用的名称，需要开启无障碍服务。",new PickerParameter[]{}),
        new("self.appSeconds","应用停留时长","role","environment","number","停留在当前前台应用的时间，单位为秒，需要开启无障碍服务。",new PickerParameter[]{}),
        new("self.keyboard","输入法状态","role","environment","boolean","输入法当前是否弹出。",new PickerParameter[]{}),
        new("self.orientation","屏幕方向","role","environment","string","手机当前的屏幕方向。",new PickerParameter[]{}),
        new("self.screenOn","亮屏状态","role","environment","boolean","手机当前是否亮屏。",new PickerParameter[]{}),
        new("self.battery","当前电量","role","environment","number","手机剩余电量，以百分比表示。",new PickerParameter[]{}),
        new("self.charging","充电状态","role","environment","boolean","手机当前是否正在充电。",new PickerParameter[]{}),
        new("self.darkMode","系统深色模式","role","environment","boolean","手机系统当前是否开启深色模式。",new PickerParameter[]{}),
        new("self.x","横向位置","role","self","number","角色当前的横向坐标，单位为像素。",new PickerParameter[]{}),
        new("self.y","纵向位置","role","self","number","角色当前的纵向坐标，单位为像素。",new PickerParameter[]{}),
        new("self.xRatio","横向位置比例","role","self","number","角色在横向活动范围内的位置，0% 为最左侧，100% 为最右侧。",new PickerParameter[]{}),
        new("self.yRatio","纵向位置比例","role","self","number","角色在纵向活动范围内的位置，0% 为最上方，100% 为最下方。",new PickerParameter[]{}),
        new("self.facing","朝向","role","self","string","角色当前面向的方向。",new PickerParameter[]{}),
        new("self.snapSide","吸附边缘","role","self","number","角色当前吸附的活动边缘。",new PickerParameter[]{}),
        new("self.climbSide","攀岩边缘","role","self","number","角色当前攀爬的活动边缘。",new PickerParameter[]{}),
        new("self.gravitySide","重力方向","role","self","number","当前重力作用的方向。",new PickerParameter[]{}),
        new("self.edgeLeft","距左边缘","role","self","number","角色与左侧活动边缘的间距，单位为角色显示宽度。",new PickerParameter[]{}),
        new("self.edgeRight","距右边缘","role","self","number","角色与右侧活动边缘的间距，单位为角色显示宽度。",new PickerParameter[]{}),
        new("self.edgeTop","距上边缘","role","self","number","角色与上侧活动边缘的间距，单位为角色显示宽度。",new PickerParameter[]{}),
        new("self.edgeBottom","距下边缘","role","self","number","角色与下侧活动边缘的间距，单位为角色显示宽度。",new PickerParameter[]{}),
        new("self.platform","运行平台","role","self","string","Windows 为 windows，Android 为 android。",new PickerParameter[]{}),
        new("self.animation","当前动画","role","self","string","角色当前播放的动画。",new PickerParameter[]{}),
        new("self.target","当前移动目标","role","self","object","角色当前的移动目标，可以读取对象属性或将其作为行为目标。",new PickerParameter[]{}),
        new("self.targetDistance","当前目标距离","role","self","number","角色与当前移动目标的距离。",new PickerParameter[]{}),
        new("self.roleCount","其他可见角色数量","role","self","number","当前其他可见角色的数量。",new PickerParameter[]{}),
        new("self.foodCount","可见食物数量","role","self","number","当前可见食物的数量。",new PickerParameter[]{}),
        new("self.name","角色名称","role","self","string","当前角色的名称，可由玩家单独修改。",new PickerParameter[]{}),
        new("self.packName","素材包名称","role","self","string","当前角色使用的素材包名称。",new PickerParameter[]{}),
        new("self.targetMoving","正在向目标移动","role","self","boolean","角色当前是否正在向目标靠近或远离。",new PickerParameter[]{}),
        new("self.scale","大小","role","self","number","角色当前的大小倍率，1 为原始大小。",new PickerParameter[]{}),
        new("self.climbing","攀岩状态","role","self","boolean","角色当前是否正在攀岩。",new PickerParameter[]{}),
        new("self.speed","合速度","role","self","number","角色当前的移动快慢，综合横向和纵向速度计算，单位为像素每秒。",new PickerParameter[]{}),
        new("self.vy","纵向速度","role","self","number","纵向速度，单位为像素每秒。负值向上，正值向下。",new PickerParameter[]{}),
        new("self.bounds.scaleMax","大小上限","role","self","number","角色大小设置中的最大倍率。",new PickerParameter[]{}),
        new("self.visible","可见状态","role","self","boolean","角色当前是否可见。",new PickerParameter[]{}),
        new("self.relativeVx","横向速度","role","self","number","横向速度，以每秒移动的角色显示宽度数表示。负值向左，正值向右。",new PickerParameter[]{}),
        new("self.relativeVy","纵向速度","role","self","number","纵向速度，以每秒移动的角色显示高度数表示。负值向上，正值向下。",new PickerParameter[]{}),
        new("self.edgeLeftPx","距左边缘","role","self","number","角色与左侧活动边缘的间距，单位为像素。",new PickerParameter[]{}),
        new("self.edgeRightPx","距右边缘","role","self","number","角色与右侧活动边缘的间距，单位为像素。",new PickerParameter[]{}),
        new("self.edgeTopPx","距上边缘","role","self","number","角色与上侧活动边缘的间距，单位为像素。",new PickerParameter[]{}),
        new("self.edgeBottomPx","距下边缘","role","self","number","角色与下侧活动边缘的间距，单位为像素。",new PickerParameter[]{}),
        new("self.viewHeight","显示高度","role","self","number","角色当前的显示高度，单位为像素。",new PickerParameter[]{}),
        new("self.idle","普通待机状态","role","self","boolean","角色未吸附，未被拖动、抛掷或飞跃，且没有正在进行的食物吸引或觅食表现。待机时仍可移动。",new PickerParameter[]{}),
        new("self.interactionReady","可交互状态","role","self","boolean","角色未被拖动、抛掷或飞跃，可以接受一般互动。",new PickerParameter[]{}),
        new("self.snapIdle","吸附待机状态","role","self","boolean","角色吸附在活动边缘，且未被拖动、抛掷、飞跃或食物吸引。",new PickerParameter[]{}),
        new("self.foragePath","觅食路径","role","food","string","当前角色设置中的觅食路径。\\n\\n设置路径：主设置 › 觅食 › 觅食路径",new PickerParameter[]{}),
        new("self.config.forageEnabled","可自动觅食","role","self","boolean","角色当前的设置是否允许自动觅食。",new PickerParameter[]{}),
        new("self.vx","横向速度","role","self","number","横向速度，单位为像素每秒。负值向左，正值向右。",new PickerParameter[]{}),
        new("self.viewWidth","显示宽度","role","self","number","角色当前的显示宽度，单位为像素。",new PickerParameter[]{}),
        new("self.foodLureActive","吸引状态","role","self","boolean","角色当前是否受到食物吸引。",new PickerParameter[]{}),
        new("self.forageTravelActive","觅食状态","role","self","boolean","角色当前是否正在向觅食目标移动。",new PickerParameter[]{}),
        new("self.forageAvailable","存在觅食目标","role","self","boolean","当前是否存在角色可以前往觅食的食物。",new PickerParameter[]{}),
        new("self.snapped","吸附状态","role","self","boolean","角色当前是否吸附在活动边缘。",new PickerParameter[]{}),
        new("self.dragging","拖动状态","role","self","boolean","角色当前是否正在被拖动。",new PickerParameter[]{}),
        new("self.throwing","抛掷状态","role","self","boolean","角色当前是否处于抛掷状态。",new PickerParameter[]{}),
        new("self.flying","飞跃状态","role","self","boolean","角色当前是否处于飞跃状态。",new PickerParameter[]{}),
        new("self.foodName","食物名称","food","self","string","当前食物的名称。",new PickerParameter[]{}),
        new("self","自身","food","self","object","当前食物对象，可用于引用自身。",new PickerParameter[]{}),
        new("self.previewSource","首页展示方式（旧版）","preview","self","string","",new PickerParameter[]{}),
        new("self.previewStyle","首页展示方式","preview","self","string","",new PickerParameter[]{}),
        new("self.previewPatEnabled","预览交互","preview","self","boolean","当前预览是否允许点击互动。",new PickerParameter[]{}),
    };
    private static readonly PickerCapability[] AndroidActions={
        new("timer.start","开始倒计时","role","time","","开始指定名称的倒计时，时长以秒为单位。再次开始同名倒计时会重新计时。",new PickerParameter[]{new("timer","string",true,null),new("seconds","number",true,null)}),
        new("timer.stop","停止倒计时","role","time","","结束指定倒计时并清零剩余时间。",new PickerParameter[]{new("timer","string",true,null)}),
        new("timer.pause","暂停倒计时","role","time","","暂停指定倒计时，保留剩余时间。",new PickerParameter[]{new("timer","string",true,null)}),
        new("timer.resume","恢复倒计时","role","time","","继续已暂停的倒计时，从剩余时间开始计时。",new PickerParameter[]{new("timer","string",true,null)}),
        new("menu.open","打开角色菜单","role","menu","","打开当前角色的菜单。",new PickerParameter[]{}),
        new("role.freeze","生成定格画面","role","property","","将角色当前画面保存为定格画面。",new PickerParameter[]{}),
        new("role.returnHome","角色归位","role","property","","让角色回到设置中的召唤位置。",new PickerParameter[]{}),
        new("movement.position","移动到指定位置","role","movement","","向活动范围内指定位置移动。横向和纵向位置均以活动范围的百分比表示；无法到达时停止。",new PickerParameter[]{new("xRatio","number",true,null),new("yRatio","number",true,null),new("speed","number",false,"1")}),
        new("movement.stop","停止移动","role","movement","","结束当前目标移动和觅食移动，并在可自由活动时停下。",new PickerParameter[]{}),
        new("food.create","投放食物","role","food","","投放当前角色的食物。",new PickerParameter[]{}),
        new("config.set","修改角色设置","role","config","","setting:",new PickerParameter[]{new("setting","string",true,null),new("operation","string",true,null),new("value","value",false,null)}),
        new("food.name.set","设置食物名称","food","property","","为当前食物设置名称。",new PickerParameter[]{new("name","string",true,null)}),
        new("facing.target","朝向对象","role","facing","","根据目标对象所在的位置调整角色朝向。",new PickerParameter[]{new("target","object",true,null)}),
        new("movement.approach","靠近对象","role","movement","","向目标对象靠近，直到达到设定间距；间距指双方之间的距离。",new PickerParameter[]{new("target","object",true,null),new("distance","number",false,"0.5"),new("speed","number",false,"1")}),
        new("movement.retreat","远离对象","role","movement","","远离目标对象，直到达到设定间距；间距指双方之间的距离。",new PickerParameter[]{new("target","object",true,null),new("distance","number",false,"2"),new("speed","number",false,"1")}),
        new("movement.targetStop","停止目标移动","role","movement","","结束当前靠近或远离目标的移动。",new PickerParameter[]{}),
        new("physics.leapTo","向对象飞跃","role","physics","","向目标对象附近可以落脚的边缘飞跃。",new PickerParameter[]{new("target","object",true,null)}),
        new("physics.detach","退出吸附","role","physics","","让角色退出吸附状态。",new PickerParameter[]{}),
        new("physics.climbExit","退出攀岩","role","physics","","结束当前攀爬状态。",new PickerParameter[]{}),
        new("physics.leapStop","停止飞跃","role","physics","","停止当前飞跃。",new PickerParameter[]{}),
        new("movement.forageStop","停止觅食","role","movement","","停止当前觅食移动。",new PickerParameter[]{}),
        new("food.forageAbandon","放弃当前觅食目标","role","food","","放弃当前觅食目标。在该食物位置改变前，不再主动前往该食物。",new PickerParameter[]{}),
        new("food.forageSuppress","禁用自动觅食","role","food","","条件满足期间禁用自动觅食，不修改自动觅食开关。",new PickerParameter[]{}),
        new("food.refreshSuppress","禁用食物自动刷新","role","food","","条件满足期间停止自动刷新食物，不修改投食开关。已有食物和主动投食不受影响。",new PickerParameter[]{}),
        new("movement.drag","拖动","role","movement","","设置角色的拖动状态。",new PickerParameter[]{new("enabled","boolean",true,null)}),
        new("size.subtract","缩小角色","role","size","","从当前大小倍率中减去指定数值，受大小下限限制。",new PickerParameter[]{new("value","number",true,null)}),
        new("size.set","设置角色大小","role","size","","将角色大小调整为指定倍率，受大小阈值限制。",new PickerParameter[]{new("value","number",true,null)}),
        new("size.reset","恢复角色大小","role","size","","将当前实例恢复为大小滑条标记的默认倍率。",new PickerParameter[]{}),
        new("facing.reverse","反转朝向","role","facing","","反转角色当前朝向。",new PickerParameter[]{}),
        new("size.add","增加大小","role","size","","在当前大小倍率上增加指定数值，受角色大小设置约束。",new PickerParameter[]{new("value","number",true,null)}),
        new("size.multiply","按倍率缩放","role","size","","将当前大小乘以指定倍率，结果受角色大小设置约束。",new PickerParameter[]{new("value","number",true,null)}),
        new("facing.set","设置朝向","role","facing","","将角色朝向设置为指定方向。",new PickerParameter[]{new("direction","enum",true,null)}),
        new("food.lure.start","开始吸引","role","food","","让指定食物吸引角色。",new PickerParameter[]{new("target","object",true,null)}),
        new("movement.forage","开始觅食","role","movement","","让角色向指定食物移动。",new PickerParameter[]{new("target","object",true,null)}),
        new("physics.leap","飞跃","role","physics","","向指定边缘或随机其他边缘飞跃，受攀岩与飞跃设置限制。",new PickerParameter[]{new("target","enum",true,null)}),
        new("food.lure.stop","停止吸引","role","food","","结束当前食物吸引，并恢复常规活动。",new PickerParameter[]{new("resume","boolean",false,"false")}),
        new("facing.food","朝向食物","role","facing","","根据提供的食物位置调整角色朝向。",new PickerParameter[]{new("x","number",true,null),new("y","number",true,null)}),
        new("animation.set","设置动画","role,preview,food","animation","","animation",new PickerParameter[]{new("modes","animationPool",true,null),new("interrupt","boolean",false,"false"),new("avoidCurrent","boolean",false,"false")}),
        new("thinking.set","设置碎碎念","role","thinking","","thinking",new PickerParameter[]{new("policy","enum",false,"cycle"),new("pool","thinkingPool",false,null)}),
        new("physics.attach","吸附","role","physics","","让角色吸附到指定边缘。选择最近可吸附边时，从角色设置允许吸附的边缘中选择最近位置。",new PickerParameter[]{new("side","edge",true,"-1")}),
        new("physics.throw","抛掷","role","physics","","根据指定速度及系数启动抛掷。",new PickerParameter[]{new("vx","number",true,null),new("vy","number",true,null),new("coefficient","number",false,"1")}),
        new("physics.roll","翻滚","role","physics","","让角色进入翻滚状态。",new PickerParameter[]{}),
        new("animation.reselect","重新选择动画","role","animation","","重新选择角色接下来播放的动画。",new PickerParameter[]{}),
        new("velocity.set","设置速度","role","velocity","","system:velocity",new PickerParameter[]{new("x","number",true,null),new("y","number",true,null)}),
        new("physics.climb","攀岩","role","physics","","让角色在指定边缘进入攀爬状态。",new PickerParameter[]{new("side","edge",true,null)}),
        new("facing.randomize","随机朝向","role","facing","","随机选择角色朝向。",new PickerParameter[]{}),
        new("vibration.play","振动","role","vibration","","触发指定时长的振动。",new PickerParameter[]{new("duration","number",false,"30")}),
        new("vibration.bounce","反弹振动","role","vibration","","根据提供的反弹速度触发振动反馈。",new PickerParameter[]{new("speed","number",true,null)}),
        new("food.consume","消耗食物","role","food","","消耗指定食物对象。",new PickerParameter[]{new("target","object",true,null)}),
        new("variable.set","修改变量","role,preview,food","variable","","修改自定义变量的值，可直接设置或通过数值运算修改。",new PickerParameter[]{new("variable","variable",true,null),new("value","value",true,null)}),
        new("variable.clear","清除变量","role,preview,food","variable","","清除当前实例中指定变量的记录。",new PickerParameter[]{new("variable","variable",true,null)}),
    };
    private static readonly HashSet<string> HiddenPickerVariables=new(new[]{"self.previewSource","self.relativeVx","self.relativeVy","self.edgeLeft","self.edgeRight","self.edgeTop","self.edgeBottom","self.config.scale","self.targetDistance","self.config.forageEnabled","self.timers","self.appPackage","self.appName","self.timeMinute","self"});
    private static string OwnProperty(string scope)=>scope=="food"?"食物属性":scope=="preview"?"预览属性":"角色属性";
    private static string OwnSetting(string scope)=>scope=="food"?"食物设置":scope=="preview"?"预览设置":"角色设置";
    private static string EventGroup(PickerCapability d)=>d.Category switch{
        "mouse"=>"鼠标交互","input" or "menu"=>"玩家交互","physics"=>d.Id=="physics.bounce"?"移动与位置":"角色状态","roleInteraction"=>d.Id.StartsWith("movement.")?"移动与位置":"角色交互","config"=>"角色设置","time"=>"时间与计时","environment"=>"系统环境","food"=>"食物交互","animation"=>"动画与碎碎念","object"=>"食物生命周期","preview"=>"预览生命周期",_=>"角色生命周期"};
    private static string VariableGroup(PickerCapability d,string scope)
    {
        if(d.Category=="mouse")return "鼠标交互";
        if(d.Category=="input"||d.Id=="self.dragging")return "玩家交互";
        if(d.Id=="self.animation")return "动画与碎碎念";
        if(d.Category=="time")return "时间与计时";
        if(d.Category=="environment")return "系统环境";
        if(d.Id.StartsWith("self.bounds."))return OwnSetting(scope);
        if(new[]{"self.foodLureActive","self.forageTravelActive","self.forageAvailable","self.foodCount","self.foragePath"}.Contains(d.Id))return "食物交互";
        if(d.Id=="self.roleCount")return "角色交互";
        if(new[]{"self.snapSide","self.climbSide"}.Contains(d.Id))return "角色状态";
        if(new[]{"self.x","self.y","self.xRatio","self.yRatio","self.vx","self.vy","self.speed","self.gravitySide","self.target","self.targetMoving"}.Contains(d.Id))return "移动与位置";
        return d.Type=="boolean"&&d.Scopes=="role"? "角色状态":OwnProperty(scope);
    }
    private static string ActionGroup(PickerCapability d,string scope)=>d.Id switch{
        "animation.set" or "thinking.set" or "animation.reselect"=>"动画与碎碎念",
        "movement.forage" or "movement.forageStop" or "food.forageAbandon"=>"食物交互",
        "role.freeze" or "role.returnHome" or "menu.open"=>"角色操作",
        _=>d.Category switch{"physics" or "movement" or "velocity"=>"移动与物理","food"=>"食物交互","size" or "facing" or "property"=>OwnProperty(scope),"vibration"=>"反馈","variable"=>"自定义变量","config"=>OwnSetting(scope),"time"=>"时间与计时",_=>"角色操作"}};
    private sealed record PickerEntry(string Group,string Label,string Help,JsonObject Node,string? Topic=null,bool Immediate=false);
    private static string ConditionTopic(string id)=>id switch{
        "input.holdReached" or "input.holdReleased" or "self.pressed" or "self.holdSeconds"=>"长按角色",
        "input.dragStart" or "input.dragEnd" or "self.dragging"=>"拖动角色",
        "self.idle" or "self.snapIdle" or "c_idle" or "c_snap_idle"=>"待机",
        "self.snapped" or "self.snapSide" or "physics.snapEntered" or "physics.snapExited"=>"吸附",
        "self.climbing" or "self.climbSide" or "physics.climbStarted" or "physics.climbEnded"=>"攀岩",
        "self.throwing" or "physics.rollEntered" or "physics.throwEnded"=>"抛掷",
        "self.flying" or "physics.leapStarted" or "physics.leapLanded"=>"飞跃",
        "self.target" or "self.targetMoving" or "movement.targetReached" or "movement.targetLost"=>"移动目标",
        "edgeDistance" or "physics.bounce"=>"边缘",
        "food.forageRequested" or "food.forageStarted" or "food.unreachable" or "self.forageTravelActive" or "self.forageAvailable"=>"觅食",
        "food.lureStarted" or "food.lureLost" or "self.foodLureActive"=>"吸引",
        "query" or "self.foodCount"=>"食物查询","time.minute" or "timeRange"=>"时间",
        "time.dateChanged" or "self.date" or "self.weekday"=>"日期与星期","timerState" or "timer.ended"=>"倒计时",
        "environment.appEntered" or "environment.appLeft" or "environment.appChanged" or "environment.appCurrent" or "self.appSeconds"=>"应用",
        "environment.keyboardShown" or "environment.keyboardHidden" or "self.keyboard"=>"输入法",
        "environment.chargingStarted" or "environment.chargingStopped" or "self.charging"=>"充电",
        "environment.batteryChanged" or "self.battery"=>"电量",
        "environment.screenOn" or "environment.screenOff" or "environment.orientationChanged" or "self.screenOn" or "self.orientation"=>"屏幕",
        "self.name" or "self.packName"=>"角色信息",_=>""};
    private JsonObject? PickAuthored(string title,IEnumerable<PickerEntry> entries,string[] order,string[] expanded,Func<PickerEntry,JsonObject?> edit)
    {
        var dialog=EditorDialog(title,670,680);var panel=new StackPanel();var search=Input();panel.Children.Add(Ui.Search(search,"搜索"+title));var body=new StackPanel();panel.Children.Add(body);JsonObject? result=null;
        void Draw()
        {
            body.Children.Clear();var keyword=search.Text.Trim();
            var groups=entries.Where(x=>keyword.Length==0||x.Label.Contains(keyword,StringComparison.OrdinalIgnoreCase)||(x.Topic??"").Contains(keyword,StringComparison.OrdinalIgnoreCase)||x.Group.Contains(keyword,StringComparison.OrdinalIgnoreCase)).GroupBy(x=>x.Group).OrderBy(g=>{var i=Array.IndexOf(order,g.Key);return i<0?999:i;});
            FrameworkElement Row(PickerEntry item)
            {
                var tag=item.Node["type"] is JsonNode type?ActionCompatibility(type.ToString()):ConditionNotice(item.Node);
                // Synthetic picker entries are expanded into known actions/conditions by their own editor.
                if(item.Node.ContainsKey("newUserVariable")||item.Node["type"]?.ToString() is "size.modify" or "facing.modify" or "leap.modify")tag=null;
                void Choose(){if(tag!=null){ShowCompatibility(item.Label,tag);return;}var next=edit(item);if(next==null)return;result=next;dialog.DialogResult=true;}
                var label=Ui.Text(item.Label,13);label.VerticalAlignment=VerticalAlignment.Center;
                label.Inlines.Add(new System.Windows.Documents.InlineUIContainer(tag==null?Ui.Help(item.Label,item.Help):CompatibilityBadge(tag)){BaselineAlignment=BaselineAlignment.Center});
                var entry=Ui.Light(item.Immediate?"○":"›",Choose);entry.Width=32;entry.MinWidth=0;entry.Margin=new Thickness(0);entry.FontSize=item.Immediate?18:22;entry.ToolTip=item.Immediate?"直接确认选择":"打开详细设置";
                var card=Ui.EditableCard(Ui.Pair(label,entry),Choose);card.Padding=new Thickness(6,4,4,4);card.Margin=new Thickness(0,2,0,2);return card;
            }
            FrameworkElement Group(string key,string name,IEnumerable<PickerEntry> items,StackPanel children,bool initiallyOpen=false)
            {
                bool open=keyword.Length>0||expandedFolders.Contains(key)||initiallyOpen;var section=new StackPanel();
                var heading=Ui.FoldHeader(name,open,()=>{if(!expandedFolders.Add(key))expandedFolders.Remove(key);Draw();});
                section.Children.Add(Ui.Pair(heading,Ui.Text(items.Count()+" 项",11,true)));
                if(open)section.Children.Add(children);else section.Children.Add(Ui.Ellipsis(string.Join(" · ",items.Take(3).Select(x=>x.Label))));
                return Ui.Card(section);
            }
            foreach(var group in groups)
            {
                var list=new StackPanel();
                foreach(var topic in group.GroupBy(x=>string.IsNullOrEmpty(x.Topic)?"#"+x.Label:x.Topic))
                {
                    if(topic.Count()==1){list.Children.Add(Row(topic.First()));continue;}
                    var children=new StackPanel();foreach(var item in topic)children.Children.Add(Row(item));
                    list.Children.Add(Group("picker:"+title+":"+group.Key+":"+topic.Key,topic.Key,topic,children));
                }
                var key="picker:"+title+":"+group.Key;body.Children.Add(Group(key,group.Key,group,list));
            }
        }
        foreach(var group in expanded)expandedFolders.Add("picker:"+title+":"+group);
        search.TextChanged+=(_,_)=>Draw();Draw();DialogBody(dialog,panel,null);return dialog.ShowDialog()==true?result:null;
    }
    private static JsonObject Comparison(string id,string type)=>new(){["compare"]=new JsonArray(JsonValue.Create("["+id+"]"),JsonValue.Create(type=="object"?"!=":"=="),type switch{"boolean"=>JsonValue.Create(true),"number"=>JsonValue.Create(0),"object"=>null,_=>JsonValue.Create("")})};
    private static JsonObject SignalFilter(string field,JsonNode? value,string op="==")=>new(){["compare"]=new JsonArray(JsonValue.Create("[event."+field+"]"),JsonValue.Create(op),value?.DeepClone())};
    private static JsonObject SignalNode(string id)=>new(){["signal"]=new JsonObject{["event"]=id}};
    private static readonly (string Id,string Label,string Type)[] PickerObjectProperties={
        ("animation","当前动画","string"),("function","当前功能","string"),("name","名称","string"),("packName","素材包名称","string"),("ownerName","投放者名称","string"),("art","食物外观","string"),("definitionId","食物功能 ID","string"),("mode","食物展示动画","string"),("scale","大小","number"),("x","横向位置","number"),("y","纵向位置","number"),("relativeX","相对横向位置","number"),("relativeY","相对纵向位置","number"),("distance","距离","number"),("distancePx","距离（像素）","number"),("viewWidth","显示宽度","number"),("viewHeight","显示高度","number"),("alpha","透明度","number"),("held","持有状态","boolean"),("snapped","吸附状态","boolean"),("dragging","拖动状态","boolean"),("throwing","抛掷状态","boolean"),("flying","飞跃状态","boolean"),("climbing","攀岩状态","boolean"),("inActivityRange","处于活动范围","boolean"),("vx","横向速度","number"),("vy","纵向速度","number"),("facing","朝向","string"),("routeDistance","沿墙距离","number")};
    private IEnumerable<PickerEntry> ConditionEntries(string scope)
    {
        yield return new("系统环境","运行平台","区分 Windows 和 Android 的触发条件",Comparison("self.platform","string"));
        if(scope=="role"&&editor.Document["behavior"]?["parameters"] is JsonObject inputs)
            foreach(var item in inputs)yield return new("方案参数",item.Value?["name"]?.ToString()??item.Key,"由玩家在设置页调整",Comparison("self.params."+item.Key,item.Value?["type"]?.ToString()??"number"));
        foreach(var (id,label) in new[]{("all","同时满足"),("any","任一满足"),("not","不满足")})
            yield return new("逻辑组合",label,id switch{"all"=>"组合中的所有条件均满足时成立。","any"=>"组合中任一条件满足时成立。",_=>"选定条件不满足时成立。"},new JsonObject{[id]=id=="not"?(JsonNode)new JsonObject():new JsonArray()},Immediate:true);
        if(editor.Document["variables"] is JsonObject vars)foreach(var pair in vars)
        {
            var id="self.vars."+pair.Key;var name=ReferenceLabel(id);var type=pair.Value?["type"]?.ToString()??"number";
            yield return new("自定义变量",type=="object"?"对象是否存在":name,"读取自定义变量",Comparison(id,type),type=="object"?name:null);
            if(type=="object")foreach(var p in PickerObjectProperties)yield return new("自定义变量",p.Label,"读取对象属性",Comparison(id+"."+p.Id,p.Type),name);
        }
        yield return new("自定义变量","＋ 新建变量","创建供功能引用的变量。",new JsonObject{["newUserVariable"]=true});
        if(scope=="role")yield return new("玩家交互","按下并松开","Windows 即时响应单击，不等待连击结束。",new JsonObject{["event"]="input.tap"},Immediate:true);
        var excluded=new[]{"role.nearEntered","role.nearLeft","input.doubleTap","config.movementChanged","state.scan","physics.edgeEntered","physics.edgeLeft"};
        foreach(var d in AndroidEvents.Where(x=>x.Applies(scope)&&!excluded.Contains(x.Id)))
        {
            if(d.Id=="input.clicks")
            {
                for(int count=1;count<=4;count++){var node=SignalNode(d.Id);node["signal"]!["filters"]=new JsonArray(SignalFilter("count",JsonValue.Create(count)));yield return new(EventGroup(d),new[]{"单击角色","双击角色","三击角色","四击角色"}[count-1],d.Help,node,"点击角色",true);}
                yield return new(EventGroup(d),"自定义点击次数",d.Help,SignalNode(d.Id),"点击角色");continue;
            }
            var detail=d.Parameters.Length>0||d.Id=="role.observed";
            yield return new(EventGroup(d),d.Name,d.Help,detail?SignalNode(d.Id):new JsonObject{["event"]=d.Id},ConditionTopic(d.Id),!detail);
        }
        foreach(var d in AndroidVariables.Where(x=>x.Applies(scope)&&!HiddenPickerVariables.Contains(x.Id)&&!x.Id.StartsWith("self.edge")))
        {
            var aliases=new Dictionary<string,string>{{"self.idle","c_idle"},{"self.snapIdle","c_snap_idle"},{"self.interactionReady","c_ready"}};
            if(aliases.TryGetValue(d.Id,out var alias)&&editor.Document["compoundConditions"]?[alias]!=null)continue;
            var group=VariableGroup(d,scope);var topic=ConditionTopic(d.Id);
            yield return new(group,d.Type=="object"?"对象是否存在":d.Name,d.Help,Comparison(d.Id,d.Type),d.Type=="object"?d.Name:topic);
            if(d.Type=="object")foreach(var p in PickerObjectProperties)yield return new(group,p.Label,"读取对象属性",Comparison(d.Id+"."+p.Id,p.Type),d.Name);
        }
        if(scope=="role"||scope=="all")
        {
            foreach(var d in RoleSettingCapabilities.Entries.Values.Where(x=>x.Key!="scale"&&x.Key!="forageEnabled"))
                yield return new(d.Key=="alpha"?OwnProperty(scope):OwnSetting(scope),d.Name,RoleSettingCapabilities.Help(d.Key,true),Comparison("self.config."+d.Key,d.Type),d.Key=="alpha"?null:d.Group);
            yield return new("时间与计时","当前时间范围","结束时间早于开始时间时，时间范围跨越午夜。",new JsonObject{["timeRange"]=new JsonObject()},"时间");
            yield return new("移动与位置","边缘距离","判断角色与活动边缘的距离。",new JsonObject{["edgeDistance"]=new JsonObject()},"边缘");
            yield return new("时间与计时","倒计时状态","读取倒计时运行状态或剩余时间。",new JsonObject{["timerState"]=new JsonObject()},"倒计时");
            yield return new("系统环境","当前处于指定应用","判断当前应用。",SignalNode("environment.appCurrent"),"应用");
            yield return new("角色交互","角色距离","进入、离开范围或持续判断。",new JsonObject{["proximity"]=new JsonObject{["mode"]="inside",["unit"]="px",["distance"]=100}});
            yield return new("食物交互","存在食物","查找符合条件的食物。",new JsonObject{["query"]=new JsonObject{["source"]="food",["simple"]=true}},"食物查询");
        }
        if(editor.Document["compoundConditions"] is JsonObject compounds)foreach(var pair in compounds)
            if(scope=="all"||(pair.Value?["scope"]?.ToString()??"role")==scope)
                yield return new(pair.Value?["group"]?.ToString()??"自定义条件",pair.Value?["name"]?.ToString()??"复合条件","引用已定义的复合条件。",new JsonObject{["compound"]=pair.Key},ConditionTopic(pair.Key),true);
    }
    private string PickerReferenceType(string key)
    {
        key=key.Trim('[',']');if(key.StartsWith("self.params."))return editor.Document["behavior"]?["parameters"]?[key[12..]]?["type"]?.ToString()??"number";var d=AndroidVariables.FirstOrDefault(x=>x.Id==key);if(d!=null)return d.Type;
        if(key.StartsWith("self.config.")&&RoleSettingCapabilities.Entries.TryGetValue(key[12..],out var setting))return setting.Type;
        if(key.StartsWith("self.vars.")){var p=key[10..].Split('.');if(p.Length==1)return editor.Document["variables"]?[p[0]]?["type"]?.ToString()??"number";}
        return PickerObjectProperties.FirstOrDefault(x=>key.EndsWith("."+x.Id)).Type??"string";
    }
    private Func<JsonNode?> TypedValue(StackPanel fields,string label,string type,JsonNode? original,string[]? fixedIds=null,string[]? fixedLabels=null)
    {
        var initial=original?.ToString()??(type=="boolean"?"true":type=="number"?"0":"");
        if(type=="number"&&fixedIds==null)return ExpressionControl(fields,label,original??JsonValue.Create(0));
        var references=VariableReferences().Where(x=>PickerReferenceType(x)==type).Distinct().ToArray();
        var choices=new[]{"固定值","变量引用"};var mode=Choice(choices,initial.StartsWith("[")?"变量引用":"固定值");FieldRow(fields,label,mode);
        var host=new StackPanel();fields.Children.Add(host);Func<JsonNode?> read=()=>original?.DeepClone();
        void Draw()
        {
            host.Children.Clear();
            if(mode.SelectedIndex==1){var pick=LabeledChoice(references,ReferenceLabel,initial.StartsWith("[")?initial:null);FieldRow(host,"变量",pick);read=()=>string.IsNullOrEmpty(ChoiceValue(pick))?null:JsonValue.Create(ChoiceValue(pick));}
            else if(type=="object"){host.Children.Add(Ui.Text("无"));read=()=>null;}
            else if(type=="boolean"||fixedIds!=null){var ids=fixedIds??new[]{"true","false"};var labels=fixedLabels??new[]{"是","否"};var pick=LabeledChoice(ids,id=>{var i=Array.IndexOf(ids,id);return i>=0?labels[i]:"其他";},ids.Contains(initial)?initial:ids[0]);FieldRow(host,"值",pick);read=()=>type=="boolean"||type=="number"?Scalar(ChoiceValue(pick)):JsonValue.Create(ChoiceValue(pick));}
            else{var value=Input(initial.StartsWith("[")?"":initial);FieldRow(host,"值",value);read=()=>JsonValue.Create(value.Text);}
        }
        mode.SelectionChanged+=(_,_)=>Draw();Draw();return ()=>read();
    }
    private JsonObject? EditConditionLeaf(JsonObject? old,string scope="role")
    {
        if(old!=null)return EditConditionParameters(old,scope);
        return PickAuthored("添加条件",ConditionEntries(scope),new[]{"逻辑组合","方案参数","自定义变量","玩家交互","鼠标交互","角色状态","移动与位置","角色交互","食物交互",OwnProperty(scope),OwnSetting(scope),"时间与计时","系统环境","动画与碎碎念","角色生命周期","食物生命周期","预览生命周期"},Array.Empty<string>(),item=>item.Immediate?item.Node.DeepClone().AsObject():EditConditionParameters(item.Node,scope));
    }
    private JsonObject? EditConditionParameters(JsonObject old,string scope)
    {
        var node=old.DeepClone().AsObject();
        if(node.ContainsKey("newUserVariable"))
        {
            var before=(editor.Document["variables"] as JsonObject)?.Select(x=>x.Key).ToHashSet()??new HashSet<string>();EditVariables();
            var next=(editor.Document["variables"] as JsonObject)?.FirstOrDefault(x=>!before.Contains(x.Key));
            return next.HasValue&&next.Value.Key!=null?EditConditionParameters(Comparison("self.vars."+next.Value.Key,next.Value.Value?["type"]?.ToString()??"number"),scope):null;
        }
        if(node.ContainsKey("all")||node.ContainsKey("any")||node.ContainsKey("not"))return node;
        if(node.ContainsKey("compound"))return node;
        var id=node["signal"]?["event"]?.ToString()??node["event"]?.ToString()??"";
        var compare=node["compare"] as JsonArray;var lhs=compare?.FirstOrDefault()?.ToString()??"";
        var title=id.Length>0?EventLabel(id):compare!=null?ReferenceName(lhs):node.ContainsKey("proximity")?"角色距离":node.ContainsKey("query")?"存在食物":node.ContainsKey("timeRange")?"当前时间范围":node.ContainsKey("timerState")?"倒计时状态":node.ContainsKey("edgeDistance")?"边缘距离":"编辑条件";
        if(ConditionNotice(node) is string tag){ShowCompatibility(tag=="未知"?"条件":title,tag);return null;}
        var dialog=EditorDialog(title,580,580);var fields=new StackPanel();Func<JsonObject?> collect=()=>node;
        if(compare!=null&&compare.Count>=3)
        {
            var type=PickerReferenceType(lhs);var key=lhs.Trim('[',']');var family=key switch{"self.x" or "self.y" or "self.xRatio" or "self.yRatio"=>new[]{"self.x","self.y","self.xRatio","self.yRatio"},"self.speed" or "self.vx" or "self.vy"=>new[]{"self.speed","self.vx","self.vy"},"self.viewWidth" or "self.viewHeight"=>new[]{"self.viewWidth","self.viewHeight"},_=>new[]{key}};
            var left=LabeledChoice(VariableReferences().Where(x=>PickerReferenceType(x)==type).Concat(family.Select(x=>"["+x+"]")).Append(lhs),ReferenceLabel,lhs);FieldRow(fields,"变量",left);
            var numeric=type=="number"&&!new[]{"self.snapSide","self.climbSide","self.gravitySide","self.weekday"}.Contains(key);
            var op=LabeledChoice(numeric?new[]{"==","!=",">",">=","<","<="}:new[]{"==","!="},CompareDisplay,compare[1]?.ToString()??"==");FieldRow(fields,"比较方式",op);
            string[]? ids=null,labels=null;
            if(key=="self.snapSide"||key=="self.climbSide"||key=="self.gravitySide"){ids=new[]{"0","1","2","3"};labels=new[]{"下边","左边","右边","上边"};}
            else if(key=="self.weekday"){ids=new[]{"1","2","3","4","5","6","7"};labels=new[]{"周一","周二","周三","周四","周五","周六","周日"};}
            else if(key=="self.platform"){ids=new[]{"windows","android"};labels=new[]{"Windows","Android"};}
            else if(key=="self.orientation"){ids=new[]{"portrait","landscape"};labels=new[]{"竖屏","横屏"};}
            else if(key=="self.facing"||key.EndsWith(".facing")){ids=new[]{"left","right"};labels=new[]{"朝左","朝右"};}
            else if(key=="self.foragePath"){ids=new[]{"edge","track"};labels=new[]{"边缘","跟踪"};}
            else if(key=="self.animation"){ids=(editor.Document["modes"] as JsonObject)?.Select(x=>x.Key).ToArray();labels=ids;if(ids?.Length==0){ids=null;labels=null;}}
            else if(key.StartsWith("self.config.")&&type=="boolean"){ids=new[]{"true","false"};labels=new[]{"开","关"};}
            var right=TypedValue(fields,"比较值",type,compare[2],ids,labels);
            collect=()=>new JsonObject{["compare"]=new JsonArray(JsonValue.Create(ChoiceValue(left)),JsonValue.Create(ChoiceValue(op)),right())};
        }
        else if(id.Length>0)
        {
            if(id=="input.doubleTap"){id="input.clicks";node=SignalNode(id);node["signal"]!["filters"]=new JsonArray(SignalFilter("count",JsonValue.Create(2)));}
            var def=AndroidEvents.FirstOrDefault(x=>x.Id==id);var signal=node["signal"] as JsonObject??new JsonObject{["event"]=id};
            if(def!=null&&!string.IsNullOrEmpty(def.Help))fields.Children.Add(Ui.Text(def.Help,12,true));
            var filters=signal["filters"] as JsonArray??new JsonArray();
            JsonNode? Existing(string key)=>filters.OfType<JsonObject>().Select(x=>x["compare"] as JsonArray).FirstOrDefault(x=>x?.FirstOrDefault()?.ToString()=="[event."+key+"]")?.LastOrDefault();
            var readers=new Dictionary<string,Func<JsonNode?>>();
            void TextField(string key,string label,string fallback="",bool numeric=false){var input=Input(Existing(key)?.ToString()??fallback);FieldRow(fields,label,input);readers[key]=()=>string.IsNullOrWhiteSpace(input.Text)?null:numeric?Scalar(input.Text):JsonValue.Create(input.Text);}
            void Options(string key,string label,string[] ids,string[] labels,string fallback=""){var c=LabeledChoice(ids,x=>Array.IndexOf(ids,x) is int i&&i>=0?labels[i]:"其他",Existing(key)?.ToString()??fallback);FieldRow(fields,label,c);readers[key]=()=>string.IsNullOrEmpty(ChoiceValue(c))?null:Scalar(ChoiceValue(c));}
            switch(id)
            {
                case "role.observed":
                    Options("action","附近动作",new[]{"","input.dragStart","physics.rollEntered","food.consumed","input.tap","physics.throwEnded","physics.leapLanded"},new[]{"不限","被提起","开始滚动","吃东西","被点击","抛掷落地","飞跃落地"});
                    TextField("role.distance","最远距离（身长）","3",true);break;
                case "input.clicks":TextField("count","连续点击次数","1",true);break;
                case "input.holdReached":case "input.holdReleased":TextField("seconds",id=="input.holdReached"?"达到时长（秒）":"至少按住（秒）","0.5",true);break;
                case "food.unreachable":TextField("seconds","持续时间（秒）","3",true);break;
                case "food.consumed":
                    Options("food.art","食物外观",FoodArtIds,["任意外观",..FoodArtLabels.Skip(1)]);
                    TextField("food.name","食物名称（可选）");
                    TextField("food.definitionId","食物功能 ID（可选）");
                    break;
                case "menu.actionSelected":var modes=(editor.Document["modes"] as JsonObject)?.Select(x=>x.Key).ToArray()??Array.Empty<string>();Options("mode","菜单动作",new[]{""}.Concat(modes).ToArray(),new[]{"任意动作"}.Concat(modes).ToArray());break;
                case "physics.bounce":case "physics.throwEnded":Options(id=="physics.bounce"?"side":"landingSide","边缘",new[]{"","0","1","2","3"},new[]{"任意边缘","下边","左边","右边","上边"});break;
                case "environment.orientationChanged":Options("orientation","变化后方向",new[]{"","portrait","landscape"},new[]{"任意方向","竖屏","横屏"});break;
                case "timer.ended":TextField("timer","倒计时名称");break;
                case "time.minute":var time=Input(MinuteText(Existing("minute"),420));FieldRow(fields,"时间",time);readers["minute"]=()=>ParseMinute(time.Text) is int m?JsonValue.Create(m):null;break;
                case "environment.appChanged":TextField("oldPackage","原应用（留空为任意应用）");TextField("package","新应用（留空为任意应用）");break;
                case "environment.appEntered":case "environment.appLeft":case "environment.appCurrent":TextField("package","应用名称或包名");break;
                case "movement.targetReached":case "movement.targetLost":TextField("target.name","指定名称（可选）");TextField("target.packName","指定素材包（可选）");break;
                case "config.changed":var settings=RoleSettingCapabilities.Entries.Values.ToArray();Options("setting","设置项",settings.Select(x=>x.Key).ToArray(),settings.Select(x=>x.Name).ToArray(),settings.First().Key);Options("newValue","触发方式",new[]{"","true","false"},new[]{"发生变化时","被开启时","被关闭时"});break;
            }
            var captureKeys=id switch{"input.dragEnd"=>new[]{"vx","vy","snapSide"},"input.holdReleased"=>new[]{"seconds"},"physics.bounce"=>new[]{"side","speed"},"physics.throwEnded"=>new[]{"landingSide"},"food.consumed"=>new[]{"food","food.art","food.definitionId"},"food.unreachable"=>new[]{"food"},"movement.targetReached" or "movement.targetLost"=>new[]{"target"},"config.changed"=>new[]{"oldValue","newValue"},"environment.appChanged"=>new[]{"oldPackage","package"},"environment.batteryChanged"=>new[]{"battery"},_=>Array.Empty<string>()};
            var captures=new Dictionary<string,ComboBox>();
            foreach(var p in def?.Parameters.Where(x=>captureKeys.Contains(x.Id))??Enumerable.Empty<PickerParameter>())
            {
                var vars=editor.Document["variables"] as JsonObject;var choices=new[]{""}.Concat(vars?.Where(x=>p.Type=="value"||x.Value?["type"]?.ToString()==(p.Type=="edge"?"number":p.Type)).Select(x=>x.Key)??Enumerable.Empty<string>());
                var c=LabeledChoice(choices,x=>x==""?"不保存":ReferenceLabel("self.vars."+x),signal["capture"]?[p.Id]?.ToString()??"");FieldRow(fields,"保存"+ParameterLabel(p.Id)+"至",c);captures[p.Id]=c;
            }
            collect=()=>{
                var copy=signal.DeepClone().AsObject();copy["event"]=id;var updated=new JsonArray(filters.OfType<JsonObject>().Where(x=>!readers.Keys.Any(key=>x["compare"]?.AsArray().FirstOrDefault()?.ToString()=="[event."+key+"]")).Select(x=>(JsonNode?)x.DeepClone()).ToArray());
                foreach(var p in readers){var value=p.Value();if(value!=null)updated.Add(SignalFilter(p.Key,value,id=="role.observed"&&p.Key=="role.distance"?"<=":id=="input.holdReleased"&&p.Key=="seconds"?">=":"=="));}
                if(id=="environment.appCurrent"){var app=readers["package"]();return app==null?null:new JsonObject{["compare"]=new JsonArray(JsonValue.Create("[self.appPackage]"),JsonValue.Create("=="),app)};}
                if(readers.Count==0&&captures.Count==0&&node.ContainsKey("event"))return node;
                copy["filters"]=updated;var captured=copy["capture"] as JsonObject??new JsonObject();foreach(var c in captures){var value=ChoiceValue(c.Value);if(value.Length>0)captured[c.Key]=value;else captured.Remove(c.Key);}if(captured.Count>0&&captured.Parent==null)copy["capture"]=captured;else if(captured.Count==0)copy.Remove("capture");
                return new JsonObject{["signal"]=copy};
            };
        }
        else if(node.ContainsKey("timeRange"))
        {
            var start=Input(MinuteText(node["timeRange"]?["start"],1380));var end=Input(MinuteText(node["timeRange"]?["end"],420));FieldRow(fields,"开始时间",start);FieldRow(fields,"结束时间",end);fields.Children.Add(Ui.Text("结束时间早于开始时间时，时间范围跨越午夜。",12,true));collect=()=>ParseMinute(start.Text) is int a&&ParseMinute(end.Text) is int b?new JsonObject{["timeRange"]=new JsonObject{["start"]=a,["end"]=b}}:null;
        }
        else if(node.ContainsKey("timerState"))
        {
            var t=node["timerState"]!;var name=Input(t["name"]?.ToString());FieldRow(fields,"倒计时名称",name);var field=LabeledChoice(new[]{"state","remaining"},x=>x=="state"?"运行状态":"剩余时间",t["field"]?.ToString()??"state");FieldRow(fields,"判断内容",field);
            var state=LabeledChoice(new[]{"running","paused","stopped","ended"},x=>x switch{"paused"=>"已暂停","stopped"=>"已停止","ended"=>"已结束",_=>"运行中"},t["field"]?.ToString()=="state"?t["value"]?.ToString():"running");var op=LabeledChoice(new[]{"==","<=",">=","<",">"},CompareDisplay,t["op"]?.ToString()??"<=");var remain=Input(t["field"]?.ToString()=="remaining"?t["value"]?.ToString():"10");FieldRow(fields,"运行状态",state);FieldRow(fields,"比较方式",op);FieldRow(fields,"剩余时间（秒）",remain);
            collect=()=>string.IsNullOrWhiteSpace(name.Text)?null:new JsonObject{["timerState"]=new JsonObject{["name"]=name.Text.Trim(),["field"]=ChoiceValue(field),["op"]=ChoiceValue(field)=="state"?"==":ChoiceValue(op),["value"]=ChoiceValue(field)=="state"?JsonValue.Create(ChoiceValue(state)):Scalar(remain.Text)}};
        }
        else if(node.ContainsKey("edgeDistance"))
        {
            var edge=LabeledChoice(new[]{"left","right","top","bottom"},EdgeText,"bottom");var mode=LabeledChoice(new[]{"inside","enter","leave"},x=>x=="inside"?"处于范围内":x=="enter"?"进入范围时":"离开范围时","inside");var distance=Input("100");var unit=Choice(new[]{"px","rw"},"px");FieldRow(fields,"边缘",edge);FieldRow(fields,"满足方式",mode);FieldRow(fields,"距离",distance);FieldRow(fields,"单位",unit);
            collect=()=>{if(!double.TryParse(distance.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||n<0||!double.IsFinite(n))return null;var e=ChoiceValue(edge);if(ChoiceValue(mode)=="inside")return new JsonObject{["compare"]=new JsonArray(JsonValue.Create("[self.edge"+char.ToUpperInvariant(e[0])+e[1..]+(unit.Text=="px"?"Px":"")+"]"),JsonValue.Create("<="),JsonValue.Create(n))};return new JsonObject{["signal"]=new JsonObject{["event"]=ChoiceValue(mode)=="enter"?"physics.edgeEntered":"physics.edgeLeft",["unit"]=unit.Text,["filters"]=new JsonArray(SignalFilter("edge",JsonValue.Create(e)),SignalFilter("threshold",JsonValue.Create(n)))}};};
        }
        else if(node["proximity"] is JsonObject p)
        {
            var mode=LabeledChoice(new[]{"enter","leave","inside"},x=>x=="inside"?"处于范围内":x=="enter"?"进入范围时":"离开范围时",p["mode"]?.ToString()??"inside");var targetType=LabeledChoice(new[]{"any","name","pack","object"},x=>x switch{"name"=>"指定角色名称","pack"=>"指定素材包","object"=>"对象变量",_=>"任意角色"},p["targetType"]?.ToString()??"any");var target=ReferenceChoice(p["target"]?.ToString()??"");var distance=Input(p["distance"]?.ToString()??"100");var unit=Choice(new[]{"px","rw"},p["unit"]?.ToString()??"px");var save=ObjectChoice(p["saveAs"]?.ToString()??"");FieldRow(fields,"满足方式",mode);FieldRow(fields,"目标角色",targetType);FieldRow(fields,"名称／对象",target);FieldRow(fields,"距离",distance);FieldRow(fields,"单位",unit);FieldRow(fields,"保存对象至",save);
            collect=()=>{if(!double.TryParse(distance.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||n<0||!double.IsFinite(n))return null;p["mode"]=ChoiceValue(mode);p["targetType"]=ChoiceValue(targetType);p["distance"]=n;p["unit"]=unit.Text;if(ChoiceValue(targetType)=="any")p.Remove("target");else p["target"]=ReferenceValue(target);if(ChoiceValue(save).Length==0)p.Remove("saveAs");else p["saveAs"]=ChoiceValue(save);return node;};
        }
        else if(node["query"] is JsonObject query)
        {
            if(query["simple"]?.ToString()=="true"||query.Count<=1)
            {
                var all=query["where"]?["all"] as JsonArray??new JsonArray();JsonNode? Old(string key)=>all.OfType<JsonObject>().Select(x=>x["compare"] as JsonArray).FirstOrDefault(x=>x?.FirstOrDefault()?.ToString()=="[candidate."+key+"]")?.LastOrDefault();
                var name=Input(Old("name")?.ToString());var distance=Input(Old("distancePx")?.ToString());var reachable=new CheckBox{Content="仅活动范围内",IsChecked=Old("inActivityRange")?.ToString()=="true"};var held=new CheckBox{Content="仅被拿起的食物",IsChecked=Old("held")?.ToString()=="true"};FieldRow(fields,"食物名称（留空为任意食物）",name);FieldRow(fields,"最大距离（px，留空不限）",distance);fields.Children.Add(reachable);fields.Children.Add(held);var save=ObjectChoice(query["saveAs"]?.ToString()??"");var selector=LabeledChoice(new[]{"nearest","shortestWallRoute"},x=>x=="nearest"?"最近":"沿墙最短路线",query["select"]?.ToString()??"nearest");FieldRow(fields,"保存对象至",save);FieldRow(fields,"选择方式",selector);
                collect=()=>{var list=new JsonArray();void Add(string key,string op,JsonNode? val)=>list.Add(new JsonObject{["compare"]=new JsonArray(JsonValue.Create("[candidate."+key+"]"),JsonValue.Create(op),val)});if(!string.IsNullOrWhiteSpace(name.Text))Add("name","==",JsonValue.Create(name.Text.Trim()));if(!string.IsNullOrWhiteSpace(distance.Text)){if(!double.TryParse(distance.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var d)||d<0||!double.IsFinite(d))return null;Add("distancePx","<=",JsonValue.Create(d));}if(reachable.IsChecked==true)Add("inActivityRange","==",JsonValue.Create(true));if(held.IsChecked==true)Add("held","==",JsonValue.Create(true));var q=new JsonObject{["source"]="food",["simple"]=true,["as"]="candidate",["select"]=ChoiceValue(selector),["where"]=new JsonObject{["all"]=list}};if(ChoiceValue(save).Length>0)q["saveAs"]=ChoiceValue(save);return new JsonObject{["query"]=q};};
            }
            else{var save=ObjectChoice(query["saveAs"]?.ToString()??"");FieldRow(fields,"保存结果",save);var where=query["where"]?.DeepClone();fields.Children.Add(Ui.Light("编辑筛选条件",()=>{var next=EditConditionTree("筛选条件",where);if(next!=null)where=next;}));collect=()=>{query["where"]=where?.DeepClone();if(ChoiceValue(save).Length==0)query.Remove("saveAs");else query["saveAs"]=ChoiceValue(save);return node;};}
        }
        else fields.Children.Add(Ui.Caption("当前条件","保留现有配置。"));
        JsonObject? result=null;DialogBody(dialog,fields,()=>{result=collect();if(result!=null)dialog.DialogResult=true;else Notice.Show("请检查条件参数。");});return dialog.ShowDialog()==true?result:null;
    }
    private static string EdgeText(string x)=>x switch{"left"=>"左边","right"=>"右边","top"=>"上边","bottom"=>"下边",_=>"最近可吸附边"};
    private static string MinuteText(JsonNode? node,int fallback){var n=int.TryParse(node?.ToString(),out var m)?m:fallback;return $"{n/60:00}:{n%60:00}";}
    private static int? ParseMinute(string value){var p=value.Split(':');return p.Length==2&&int.TryParse(p[0],out var h)&&int.TryParse(p[1],out var m)&&h>=0&&h<24&&m>=0&&m<60?h*60+m:null;}
    private static string ParameterLabel(string id)=>id switch{"vx"=>"横向速度","vy"=>"纵向速度","snapSide"=>"吸附边缘","side"=>"边缘","landingSide"=>"落地边缘","seconds"=>"时长","speed"=>"速度","food"=>"食物","food.art"=>"食物外观","food.definitionId"=>"食物功能 ID","target"=>"目标对象","oldValue"=>"修改前的值","newValue"=>"修改后的值","oldPackage"=>"原应用","package"=>"新应用","battery"=>"电量","x"=>"横向速度","y"=>"纵向速度","duration"=>"时长","coefficient"=>"抛掷系数","distance"=>"距离",_=>"值"};
    private string ExpressionLabel(JsonNode? value)
    {
        if(value is JsonObject o)
        {
            if(o["calc"] is JsonObject c)return "（"+ExpressionLabel(c["left"])+" "+CompareDisplay(c["op"]?.ToString())+" "+ExpressionLabel(c["right"])+"）";
            if(o["random"] is JsonObject r)return "随机数（"+ExpressionLabel(r["min"])+" ～ "+ExpressionLabel(r["max"])+"）";
        }
        if(value is JsonObject or JsonArray)return "未知";var raw=value?.ToString()??"0";return raw.StartsWith("[")&&raw.EndsWith("]")?ReferenceLabel(raw):LiteralDisplay(raw);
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
                var op=LabeledChoice(new[]{"+","-","*","/"},CompareDisplay,calc?["op"]?.ToString()??"+");FieldRow(content,"运算",op);
                var right=ExpressionControl(content,"右值",calc?["right"],depth+1);
                collect=()=>{var l=left();var r=right();return l==null||r==null?null:new JsonObject{["calc"]=new JsonObject{["left"]=l,["op"]=ChoiceValue(op),["right"]=r}};};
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

    private static string ActionPickerName(string id)=>id switch{"actions.sequence"=>"顺序执行","actions.priority"=>"按优先顺序选择","actions.random"=>"随机选择","size.modify"=>"修改大小","facing.modify"=>"修改朝向","leap.modify"=>"飞跃","timer.start" or "timer.pause" or "timer.resume" or "timer.stop" or "timer.cancel"=>"管理倒计时","movement.approach" or "movement.retreat"=>"靠近／远离对象",_=>AndroidActions.FirstOrDefault(x=>x.Id==id)?.Name??"编辑行为"};
    private IEnumerable<PickerEntry> ActionEntries(string scope,JsonNode? context)
    {
        foreach(var id in new[]{"actions.sequence","actions.priority","actions.random"})
            yield return new("行为组合",ActionPickerName(id),id switch{"actions.sequence"=>"依次判断并执行内部行为。前面的变量修改会影响后面的条件。","actions.priority"=>"从上到下选择第一个满足自身执行条件的行为。",_=>"从满足自身执行条件的行为中按权重选择一个。"},new JsonObject{["type"]=id,["actions"]=new JsonArray()},Immediate:true);
        var excluded=new[]{"facing.target","variable.clear","size.add","size.subtract","size.set","size.reset","size.multiply","facing.reverse","facing.randomize","facing.set","facing.food","movement.drag","vibration.bounce","physics.roll","food.consume","physics.leapTo","movement.retreat","timer.stop","timer.pause","timer.resume"};
        var initializing=context?.ToJsonString().Contains("role.instanceCreated",StringComparison.Ordinal)==true;
        if(scope=="role")
        {
            yield return new(OwnProperty(scope),"修改大小","实际大小受角色大小设置约束。",new JsonObject{["type"]="size.modify"});
            if(!initializing)yield return new(OwnProperty(scope),"修改朝向","调整当前角色朝向。",new JsonObject{["type"]="facing.modify"});
        }
        foreach(var d in AndroidActions.Where(x=>x.Applies(scope)&&!excluded.Contains(x.Id)))
        {
            if(initializing&&d.Id!="config.set"&&d.Id!="variable.set")continue;
            var type=d.Id=="physics.leap"?"leap.modify":d.Id;
            yield return new(ActionGroup(d,scope),ActionPickerName(d.Id),d.Help,new JsonObject{["type"]=type},Immediate:d.Parameters.Length==0||d.Id=="food.lure.stop");
        }
        if(scope=="role")yield return new(OwnProperty(scope),"修改透明度","修改当前角色的透明度。",new JsonObject{["type"]="config.set",["setting"]="alpha"});
    }
    private Func<JsonNode?> ObjectTargetControl(StackPanel fields,string label,JsonNode? original,string scope,string? forcedKind=null)
    {
        var target=original?.DeepClone();var previous=target as JsonObject;var spec=previous?["objectTarget"] as JsonObject;
        var references=VariableReferences().Where(x=>PickerReferenceType(x)=="object").Concat(new[]{"[event.role]","[event.food]","[event.target]","[self.target]"}).Distinct().ToArray();
        var sourceMode=LabeledChoice(new[]{"reference","search"},x=>x=="reference"?"对象变量":"查找对象",spec!=null||target==null?"search":"reference");FieldRow(fields,label,sourceMode);
        var host=new StackPanel();fields.Children.Add(host);Func<JsonNode?> read=()=>target?.DeepClone();
        void Draw()
        {
            host.Children.Clear();
            if(ChoiceValue(sourceMode)=="reference")
            {
                var pick=LabeledChoice(references,ReferenceLabel,target is JsonValue?target.ToString():null);FieldRow(host,"对象",pick);read=()=>ChoiceValue(pick).Length==0?null:JsonValue.Create(ChoiceValue(pick));
            }
            else
            {
                var source=LabeledChoice(forcedKind==null?new[]{"role","food"}:new[]{forcedKind},x=>x=="food"?"食物":"角色",forcedKind??spec?["source"]?.ToString()??"role");
                var match=LabeledChoice(new[]{"nearest","name","pack"},x=>x switch{"name"=>"指定名称","pack"=>"指定素材包",_=>"最近对象"},spec?["match"]?.ToString()=="any"?"nearest":spec?["match"]?.ToString()??"nearest");var name=Input(spec?["value"]?.ToString());FieldRow(host,"对象类型",source);FieldRow(host,"选择方式",match);FieldRow(host,"名称",name);
                read=()=>{if(ChoiceValue(match)!="nearest"&&string.IsNullOrWhiteSpace(name.Text))return null;var next=spec?.DeepClone().AsObject()??new JsonObject();next["source"]=ChoiceValue(source);next["match"]=ChoiceValue(match);if(ChoiceValue(match)=="nearest")next.Remove("value");else next["value"]=name.Text.Trim();return new JsonObject{["objectTarget"]=next};};
            }
        }
        sourceMode.SelectionChanged+=(_,_)=>Draw();Draw();return ()=>read();
    }
    private JsonObject? EditActionVisual(JsonObject? old,string scope="role",JsonNode? context=null)
    {
        if(old!=null)return EditActionParameters(old,scope);
        return PickAuthored("添加行为",ActionEntries(scope,context),new[]{"行为组合","动画与碎碎念","自定义变量",OwnProperty(scope),"移动与物理","食物交互","角色操作","时间与计时",OwnSetting(scope),"反馈"},new[]{"行为组合","动画与碎碎念"},item=>item.Immediate?item.Node.DeepClone().AsObject():EditActionParameters(item.Node,scope));
    }
    private JsonObject? EditActionParameters(JsonObject old,string scope)
    {
        var node=old.DeepClone().AsObject();var type=node["type"]?.ToString()??"";
        var capability=AndroidActions.FirstOrDefault(x=>x.Id==type);var title=ActionPickerName(type);
        if(ActionCompatibility(type) is string tag){ShowCompatibility(tag=="未知"?"行为":title,tag);return null;}
        var dialog=EditorDialog(title,640,600);var fields=new StackPanel();Func<JsonObject?> collect=()=>node;
        if(capability!=null&&!string.IsNullOrWhiteSpace(capability.Help))fields.Children.Add(Ui.Text(capability.Help,12,true));
            if(type.StartsWith("size."))
            {
                var mode=LabeledChoice(new[]{"size.set","size.add","size.subtract","size.multiply","size.reset"},x=>x switch{"size.add"=>"增加数值","size.subtract"=>"减少数值","size.multiply"=>"按倍率缩放","size.reset"=>"恢复角色大小",_=>"设置大小"},type=="size.modify"?"size.set":type);
                FieldRow(fields,"修改方式",mode);var operand=new StackPanel();fields.Children.Add(operand);var value=ExpressionControl(operand,"数值",node["value"]??JsonValue.Create(1d));
                void ShowOperand()=>operand.Visibility=ChoiceValue(mode)=="size.reset"?Visibility.Collapsed:Visibility.Visible;
                mode.SelectionChanged+=(_,_)=>ShowOperand();ShowOperand();fields.Children.Add(Ui.Text("实际大小受角色大小设置约束。",12,true));
                collect=()=>{node["type"]=ChoiceValue(mode);node.Remove("limit");if(ChoiceValue(mode)=="size.reset")node.Remove("value");else node["value"]=value();return node;};
            }
            else if(type.StartsWith("facing.")&&type!="facing.food")
            {
                var current=type switch{"facing.reverse"=>"reverse","facing.randomize"=>"random","facing.target"=>"target",_=>node["direction"]?.ToString()??"left"};
                var mode=LabeledChoice(new[]{"left","right","reverse","random","target"},x=>x switch{"left"=>"朝左","right"=>"朝右","reverse"=>"反转朝向","random"=>"随机朝向",_=>"朝向对象"},current);
                FieldRow(fields,"修改方式",mode);var targetPanel=new StackPanel();fields.Children.Add(targetPanel);var target=ObjectTargetControl(targetPanel,"目标",node["target"],scope);
                void ShowTarget()=>targetPanel.Visibility=ChoiceValue(mode)=="target"?Visibility.Visible:Visibility.Collapsed;
                mode.SelectionChanged+=(_,_)=>ShowTarget();ShowTarget();
                collect=()=>{var m=ChoiceValue(mode);node.Remove("direction");node.Remove("target");if(m=="target"){var t=target();if(t==null)return null;node["type"]="facing.target";node["target"]=t;}else if(m=="reverse")node["type"]="facing.reverse";else if(m=="random")node["type"]="facing.randomize";else{node["type"]="facing.set";node["direction"]=m;}return node;};
            }
            else if(type=="config.set")
            {
                var entries=RoleSettingCapabilities.Entries.Values.ToArray();
                var setting=Choice(entries.Select(x=>x.Name),entries.FirstOrDefault(x=>x.Key==node["setting"]?.ToString())?.Name??entries[0].Name);
                var options=new StackPanel();FieldRow(fields,"角色设置",setting);fields.Children.Add(options);
                void BindSetting()
                {
                    options.Children.Clear();var selected=entries[Math.Max(0,setting.SelectedIndex)];options.Children.Add(Ui.Text(RoleSettingCapabilities.Help(selected.Key,true),12,true));
                    var op=LabeledChoice(selected.Type=="string"?new[]{"set","reset"}:selected.Type=="boolean"?new[]{"set","toggle","reset"}:new[]{"set","add","subtract","multiply","divide","reset"},OperationLabel,node["operation"]?.ToString()??"set");
                    if(op.SelectedIndex<0)op.SelectedIndex=0;FieldRow(options,"操作",op);
                    if(selected.Key=="forageStrategy"){
                        var choice=LabeledChoice(RoleSettingsPage.FlightPolicies,RoleSettingsPage.FlightPolicyName,node["value"]?.ToString()??"smart");
                        FieldRow(options,"飞跃策略",choice);
                        collect=()=>{node["setting"]=selected.Key;node["operation"]=ChoiceValue(op);if(ChoiceValue(op)=="reset")node.Remove("value");else node["value"]=ChoiceValue(choice);return node;};
                        return;
                    }
                    var value=TypedValue(options,"表达式",selected.Type,node["value"]??(selected.Type=="boolean"?JsonValue.Create(true):JsonValue.Create(1)));
                    collect=()=>{node["setting"]=selected.Key;node["operation"]=op.SelectedValue as string??"set";if(ChoiceValue(op) is "toggle" or "reset")node.Remove("value");else node["value"]=value();return node;};
                }
                setting.SelectionChanged+=(_,_)=>BindSetting();BindSetting();
            }
            else if(type is "leap.modify" or "physics.leap" or "physics.leapTo")
            {
                var mode=LabeledChoice(new[]{"random","edge","object"},x=>x switch{"edge"=>"指定边缘","object"=>"指定对象",_=>"随机其他边缘"},type=="physics.leapTo"?"object":new[]{"bottom","left","right","top"}.Contains(node["target"]?.ToString())?"edge":"random");FieldRow(fields,"目标",mode);
                var edgePanel=new StackPanel();var sides=new[]{"bottom","left","right","top"};var side=LabeledChoice(sides,EdgeText,sides.Contains(node["target"]?.ToString())?node["target"]?.ToString():"top");FieldRow(edgePanel,"边缘",side);fields.Children.Add(edgePanel);
                var targetPanel=new StackPanel();fields.Children.Add(targetPanel);var target=ObjectTargetControl(targetPanel,"目标对象",type=="physics.leapTo"?node["target"]:null,scope);
                void Update(){edgePanel.Visibility=ChoiceValue(mode)=="edge"?Visibility.Visible:Visibility.Collapsed;targetPanel.Visibility=ChoiceValue(mode)=="object"?Visibility.Visible:Visibility.Collapsed;}
                mode.SelectionChanged+=(_,_)=>Update();Update();
                collect=()=>{if(ChoiceValue(mode)=="object"){var t=target();if(t==null)return null;node["type"]="physics.leapTo";node["target"]=t;}else{node["type"]="physics.leap";node["target"]=ChoiceValue(mode)=="edge"?ChoiceValue(side):"randomOtherWall";}return node;};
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
                var interrupt=new CheckBox{Content="是否打断",IsChecked=node["interrupt"]?.GetValue<bool>()??false};
                var avoid=new CheckBox{Content="避免重复",IsChecked=node["avoidCurrent"]?.GetValue<bool>()??false};
                options.Children.Add(interrupt);options.Children.Add(Ui.Text("允许打断当前正在播放的动画。",12,true));options.Children.Add(avoid);options.Children.Add(Ui.Text("有其他动画可选时，避免再次选中当前动画。",12,true));fields.Children.Add(Ui.Card(options));
                collect=()=>{node["modes"]=StringNodes(selected);node["interrupt"]=interrupt.IsChecked==true;node["avoidCurrent"]=avoid.IsChecked==true;return node;};
            }
            else if(type.StartsWith("variable."))
            {
                var vars=editor.Document["variables"] as JsonObject;var variable=LabeledChoice(vars?.Select(x=>x.Key)??Array.Empty<string>(),id=>ReferenceLabel("self.vars."+id),node["variable"]?.ToString()?.Replace("self.vars.",""));
                var assignment=new WrapPanel{Margin=new Thickness(0,4,0,4)};assignment.Children.Add(Ui.Text("将",13));assignment.Children.Add(variable);assignment.Children.Add(Ui.Light("＋ 新建变量",()=>{EditVariables();var updated=(editor.Document["variables"] as JsonObject)?.Select(x=>new KeyValuePair<string,string>(x.Key,ReferenceLabel("self.vars."+x.Key))).ToArray();variable.ItemsSource=updated;if(variable.SelectedIndex<0)variable.SelectedIndex=0;}));fields.Children.Add(Ui.Card(assignment));
                var host=new StackPanel();fields.Children.Add(host);Func<JsonObject?> save=()=>null;
                void Draw()
                {
                    host.Children.Clear();var key=ChoiceValue(variable);var def=editor.Document["variables"]?[key];var valueType=def?["type"]?.ToString()??"number";
                    var ops=valueType=="number"?new[]{"set","add","subtract","multiply","divide","reset"}:valueType=="boolean"?new[]{"set","toggle","reset"}:new[]{"set","reset"};
                    var initial=type=="variable.clear"?"reset":node["operation"]?.ToString()??"set";var op=LabeledChoice(ops,OperationLabel,ops.Contains(initial)?initial:"set");FieldRow(host,"进行",op);
                    var valuePanel=new StackPanel();host.Children.Add(valuePanel);var val=valueType=="object"?ObjectTargetControl(valuePanel,"表达式",node["value"],scope):TypedValue(valuePanel,"表达式",valueType,node["value"]);
                    void Show()=>valuePanel.Visibility=ChoiceValue(op) is "reset" or "toggle"?Visibility.Collapsed:Visibility.Visible;op.SelectionChanged+=(_,_)=>Show();Show();
                    save=()=>{if(key.Length==0)return null;node["type"]="variable.set";node["variable"]=key;node["operation"]=ChoiceValue(op);if(ChoiceValue(op) is "reset" or "toggle")node.Remove("value");else node["value"]=val();return node;};
                }
                variable.SelectionChanged+=(_,_)=>Draw();Draw();collect=()=>save();
            }
            else if(type is "movement.approach" or "movement.retreat")
            {
                var mode=LabeledChoice(new[]{"movement.approach","movement.retreat"},x=>x=="movement.approach"?"靠近":"远离",type);FieldRow(fields,"移动方式",mode);
                var target=ObjectTargetControl(fields,"目标对象",node["target"],scope);
                var isNew=node.Count==1;var distance=ExpressionControl(fields,"距离",node["distance"]??JsonValue.Create(isNew?(type=="movement.retreat"?200:50):(type=="movement.retreat"?2d:.5d)));
                var distanceUnit=Choice(new[]{"px","rw"},node["distanceUnit"]?.ToString()??(isNew?"px":"rw"));FieldRow(fields,"距离单位",distanceUnit);
                var speed=ExpressionControl(fields,"移动速度",node["speed"]??JsonValue.Create(isNew?150:1));var speedUnit=Choice(new[]{"px/s","rw/s"},node["speedUnit"]?.ToString()??(isNew?"px/s":"rw/s"));FieldRow(fields,"速度单位",speedUnit);
                collect=()=>{var t=target();if(t==null)return null;node["type"]=ChoiceValue(mode);node["target"]=t;node["distance"]=distance();node["distanceUnit"]=distanceUnit.Text;node["speed"]=speed();node["speedUnit"]=speedUnit.Text;return node;};
            }
            else if(type=="facing.set"){var direction=LabeledChoice(new[]{"left","right"},id=>id=="left"?"左":"右",node["direction"]?.ToString()??"right");FieldRow(fields,"朝向",direction);collect=()=>{node["direction"]=direction.SelectedValue as string??"right";return node;};}
            else if(type=="food.name.set"){var value=ReferenceChoice(node["name"]?.ToString()??"");FieldRow(fields,"名称",value);collect=()=>{node["name"]=Scalar(ReferenceValue(value));return node;};}
            else if(type is "size.set" or "size.add" or "size.subtract" or "size.multiply" or "opacity.set")
            {
                var val=ExpressionControl(fields,"表达式",node["value"]??JsonValue.Create(1));collect=()=>{var expression=val();if(expression==null)return null;node["value"]=expression;return node;};
            }
            else if(type.StartsWith("timer."))
            {
                var op=LabeledChoice(new[]{"timer.start","timer.pause","timer.resume","timer.stop"},x=>x switch{"timer.pause"=>"暂停","timer.resume"=>"恢复","timer.stop"=>"停止",_=>"开始"},type=="timer.cancel"?"timer.stop":type);FieldRow(fields,"操作",op);
                var name=Input(node["timer"]?.ToString()??"");FieldRow(fields,"倒计时名称",name);
                var timePanel=new StackPanel();fields.Children.Add(timePanel);var seconds=ExpressionControl(timePanel,"时长",node["seconds"]??JsonValue.Create(60));
                var unit=LabeledChoice(new[]{"1","60","3600"},x=>x=="60"?"分钟":x=="3600"?"小时":"秒","1");FieldRow(timePanel,"单位",unit);
                void ShowTime()=>timePanel.Visibility=ChoiceValue(op)=="timer.start"?Visibility.Visible:Visibility.Collapsed;op.SelectionChanged+=(_,_)=>ShowTime();ShowTime();
                collect=()=>{if(string.IsNullOrWhiteSpace(name.Text)||name.Text.IndexOfAny(new[]{'.','[',']'})>=0)return null;node["timer"]=name.Text.Trim();node["type"]=ChoiceValue(op);if(ChoiceValue(op)=="timer.start"){var value=seconds();if(value==null)return null;var factor=int.Parse(ChoiceValue(unit),CultureInfo.InvariantCulture);node["seconds"]=factor==1?value:value is JsonValue v&&v.TryGetValue<double>(out var n)?JsonValue.Create(n*factor):new JsonObject{["calc"]=new JsonObject{["left"]=value,["op"]="*",["right"]=factor}};}else node.Remove("seconds");return node;};
            }
            else if(type.StartsWith("actions.")){if(node["actions"] is not JsonArray)node["actions"]=new JsonArray();var mode=LabeledChoice(new[]{"actions.sequence","actions.priority","actions.random"},ActionPickerName,type);FieldRow(fields,"执行方式",mode);collect=()=>{node["type"]=ChoiceValue(mode);return node;};}
            else if(capability!=null)
            {
                var readers=new Dictionary<string,Func<JsonNode?>>();
                foreach(var parameter in capability.Parameters)
                {
                    var key=parameter.Id;if(type=="food.lure.stop"&&key=="resume")continue;if(type=="physics.throw"&&key=="coefficient"&&!node.ContainsKey(key))continue;
                    if(parameter.Type=="object")readers[key]=ObjectTargetControl(fields,ParameterLabel(key),node[key],scope,type is "food.lure.start" or "movement.forage"?"food":null);
                    else if(parameter.Type=="edge")
                    {
                        var choices=type=="physics.attach"?new[]{"-1","0","1","2","3"}:new[]{"0","1","2","3"};
                        var pick=LabeledChoice(choices,x=>x switch{"-1"=>"最近可吸附边","0"=>"下边","1"=>"左边","2"=>"右边",_=>"上边"},node[key]?.ToString()??parameter.Default??choices[0]);FieldRow(fields,ParameterLabel(key),pick);readers[key]=()=>Scalar(ChoiceValue(pick));
                    }
                    else if(key is "xRatio" or "yRatio")
                    {
                        var value=ExpressionControl(fields,key=="xRatio"?"横向位置（0～100%）":"纵向位置（0～100%）",node[key]==null?JsonValue.Create(50):node[key] is JsonValue v&&double.TryParse(v.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)?JsonValue.Create(n*100):node[key]);readers[key]=()=>{var val=value();return val is JsonValue v&&double.TryParse(v.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)?JsonValue.Create(n/100):val;};
                    }
                    else readers[key]=TypedValue(fields,ParameterLabel(key),parameter.Type,node[key]??(parameter.Default!=null?Scalar(parameter.Default):null));
                }
                collect=()=>{foreach(var p in readers){var value=p.Value();if(value==null&&capability.Parameters.Any(x=>x.Id==p.Key&&x.Required))return null;node[p.Key]=value;}if(type=="movement.position"&&!node.ContainsKey("speedUnit"))node["speedUnit"]="rw/s";return node;};
            }
            var guard=new StackPanel();fields.Children.Insert(0,Ui.Card(guard));bool guardOpen=false;var guardCollapsed=new HashSet<JsonObject>();
            void DrawGuard()
            {
                guard.Children.Clear();guard.Children.Add(Ui.FoldHeader("行为执行条件",guardOpen,()=>{guardOpen=!guardOpen;DrawGuard();}));
                if(!guardOpen){guard.Children.Add(Ui.CompactText(node["conditions"] is JsonObject c?DescribeCondition(c):"无条件",12,true));return;}
                if(node["conditions"] is JsonObject condition)
                {
                    RenderConditionCards(guard,condition,0,v=>node["conditions"]=v,null,scope,guardCollapsed,DrawGuard,DrawGuard);
                    guard.Children.Add(Ui.Light("移除执行条件",()=>{node.Remove("conditions");DrawGuard();}));
                }
                else guard.Children.Add(Ui.Light("＋ 添加条件",()=>{if(EditConditionLeaf(null,scope) is JsonObject next){node["conditions"]=new JsonObject{["all"]=new JsonArray(next)};DrawGuard();}}));
            }
            DrawGuard();

        JsonObject? result=null;DialogBody(dialog,fields,()=>{result=collect();if(result!=null)dialog.DialogResult=true;else Notice.Show("请检查行为参数。");});return dialog.ShowDialog()==true?result:null;
    }
    private void EditVariables()
    {
        var dialog=EditorDialog("变量管理",620,550);var panel=new StackPanel();var draft=editor.Document["variables"]?.DeepClone() as JsonObject??new JsonObject();
        void Refresh(){panel.Children.Clear();panel.Children.Add(Ui.Caption("自定义变量","创建和管理功能中使用的变量。"));foreach(var pair in draft.ToArray()){var id=pair.Key;var node=pair.Value as JsonObject;if(node==null)continue;var buttons=new StackPanel{Orientation=Orientation.Horizontal};buttons.Children.Add(Ui.Light("编辑",()=>{if(Edit(id,node))Refresh();}));buttons.Children.Add(Ui.More(("删除",()=>{if(Notice.Show("删除变量定义？已有引用不会被自动改写。","删除变量",MessageBoxButton.YesNo)==MessageBoxResult.Yes){draft.Remove(id);Refresh();}})));panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(node["name"]?.ToString()??id,"当前引用数量："+ReferenceCount("self.vars."+id)),buttons)));}panel.Children.Add(Ui.Light("＋ 新建变量",()=>{if(Edit(null,null))Refresh();}));var system=new StackPanel();foreach(var reference in VariableReferences().Distinct().Where(x=>!x.StartsWith("[self.vars."))){var key=reference.Trim('[',']');var title=ReferenceLabel(reference);system.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(title,"当前引用数量："+ReferenceCount(key)),Ui.Light("?",()=>Notice.Show(key.StartsWith("self.config.")?RoleSettingCapabilities.Help(key[12..],true):"读取："+title,title)))));}panel.Children.Add(ResourceFolder("system-variables","系统变量",system.Children.Count+" 项",system));}
        bool Edit(string? id,JsonObject? node)
        {
            var d=EditorDialog("变量定义",480,340);var p=new StackPanel();var key=Input(id??"var_"+Guid.NewGuid().ToString("N")[..6]);key.IsReadOnly=id!=null;var name=Input(node?["name"]?.ToString()??"新变量");var kinds=new[]{"number","boolean","string","object"};var kind=Choice(kinds,node?["type"]?.ToString()??"number");var initial=Input(node?["default"]?.ToString()??"0");FieldRow(p,"标识",key);FieldRow(p,"名称",name);FieldRow(p,"类型",kind);FieldRow(p,"初始值",initial);
            DialogBody(d,p,()=>{var k=key.Text.Trim();if(k.Length==0||id==null&&draft.ContainsKey(k)||kind.SelectedItem is not string type)return;JsonNode? val=type=="object"?null:type=="string"?JsonValue.Create(initial.Text)!:Scalar(initial.Text);if(type=="number"&&(!double.TryParse(initial.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)||!double.IsFinite(number))||type=="boolean"&&!bool.TryParse(initial.Text,out _)){Notice.Show("初始值与类型不匹配。");return;}var copy=node?.DeepClone() as JsonObject??new JsonObject();copy["name"]=name.Text;copy["type"]=type;copy["default"]=val;draft[k]=copy;d.DialogResult=true;});return d.ShowDialog()==true;
        }
        Refresh();DialogBody(dialog,panel,()=>{editor.Document["variables"]=draft;Changed();dialog.DialogResult=true;});dialog.ShowDialog();
    }
    private bool EditRules()
    {
        var dialog=EditorDialog("条件组合规则",720,650);var panel=new StackPanel();var draft=editor.Document["rules"]?.DeepClone() as JsonObject??new JsonObject();
        void Refresh()
        {
            panel.Children.Clear();panel.Children.Add(Ui.Caption("执行关系","共同执行；选择组内可按顺序或随机选取一个功能。"));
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
                card.Children.Add(Ui.Light("＋ 添加选择组",()=>{if(EditGroup(null) is JsonObject g){groups.Add(g);Refresh();}}));card.Children.Add(Ui.More(("删除规则",()=>{if(Notice.Show("删除此条件组合规则？","删除",MessageBoxButton.YesNo)==MessageBoxResult.Yes){draft.Remove(id);Refresh();}})));var count=groups.OfType<JsonObject>().SelectMany(g=>g["functions"] as JsonArray??new JsonArray()).Select(x=>x is JsonObject o?o["id"]?.ToString():x?.ToString()).Distinct().Count();panel.Children.Add(Ui.Card(ResourceFolder("rule:"+id,"当以下条件满足时",count+" 项功能",card)));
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
