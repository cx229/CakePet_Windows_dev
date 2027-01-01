using System.Globalization;
using CakePet.Core;
using static CakePet.Core.FunctionProgram;
namespace CakePet.Windows;

// Capture on the host loop. Both UIs consume the same detached, text-only snapshot.
internal sealed record PetDebugSection(string Title,string[] Lines);
internal sealed record PetDebugSnapshot(Guid InstanceId,int InstanceNumber,string RoleName,long CapturedAt,bool WindowOpen,PetDebugSection[] Sections)
{
    public string ToText(bool includeSystemVariables=true)=>RoleName+" · 实例 "+InstanceNumber+"\n\n"+string.Join("\n\n",Sections.Where(section=>includeSystemVariables||!section.Title.StartsWith("系统变量",StringComparison.Ordinal)).Select(section=>"· "+section.Title+"\n"+string.Join("\n",section.Lines)));
}
internal static class PetDiagnostics
{
    private static string Number(double value)=>double.IsFinite(value)?value.ToString("0.##",CultureInfo.InvariantCulture):"—";
    private static string Position(Point? point)=>point is Point p?"("+Number(p.X)+", "+Number(p.Y)+")":"—";
    private static string Yes(bool value)=>value?"是":"否";
    private static string Side(Edge value)=>value==Edge.None?"无":string.Join("／",SurfaceMotion.Sides.Where(side=>value.HasFlag(side)).Select(side=>side switch{Edge.Bottom=>"下边",Edge.Left=>"左边",Edge.Right=>"右边",_=>"上边"}));
    private static string State(PhysicalState state)=>state switch{PhysicalState.Dragging=>"拖动",PhysicalState.Throwing=>"抛掷",PhysicalState.Climbing=>"攀岩",PhysicalState.Flying=>"飞跃",_=>"普通"};
    private static string Value(object? value)=>value switch
    {
        null=>"无",bool flag=>Yes(flag),PetEngine pet=>pet.InstanceName,FoodInstance food=>food.Name,
        IReadOnlyDictionary<string,object?> facts=>facts.TryGetValue("name",out var name)?name?.ToString()??"无":"对象",
        double number=>Number(number),float number=>Number(number),IFormattable number=>number.ToString(null,CultureInfo.InvariantCulture)??"—",string text=>text.Length==0?"空文本":text,_=>"对象"
    };
    private static string FunctionName(RoleRuntime role,string? id)
    {
        if(string.IsNullOrEmpty(id))return "无";
        if(role.Package.Authored?.Functions.TryGetValue(id,out var function)==true)return Text(Field(function,"name")) is {Length:>0} name?name:"未命名功能";
        return id switch
        {
            "standby/pool"=>"待机","standby/static_pool"=>"静止待机","snap/pool"=>"吸附待机","snap/snap_head"=>"吸附探头",
            "pat_head/pat_head" or "snap/pat_head/pat_head"=>"摸摸头","feed/lure" or "snap/feed/lure"=>"食物吸引",
            "feed/lure_fail" or "snap/feed/lure_fail"=>"失去食物吸引","feed/eat" or "snap/feed/eat"=>"吃到食物",
            "touch/roll"=>"滚动","touch/jump_down"=>"抛掷落地","climb/leap/leap"=>"飞跃","climb/leap/landing"=>"飞跃落地",
            PetEngine.ForagePath=>"自动觅食","menu/pool"=>"手动选择动画","menu/preview"=>"首页预览","external"=>"外部动画",
            _ when id.StartsWith("touch/lift_up/",StringComparison.Ordinal)=>"提起",_=>"未命名功能"
        };
    }
    private static readonly (string Group,string Id,string Name)[] SystemVariables={
        ("角色与交互","self.name","角色名称"),("角色与交互","self.packName","素材包名称"),
        ("角色与交互","self.pressed","按住状态"),("角色与交互","self.holdSeconds","按住时长"),
        ("角色与交互","self.sinceInteraction","未互动时长"),("角色与交互","self.sinceAppeared","已出现时长"),
        ("角色与交互","self.visible","显示状态"),("角色与交互","self.alpha","透明度（%）"),
        ("角色与交互","self.interactionReady","可交互状态"),("角色与交互","self.idle","待机状态"),
        ("角色与交互","self.snapIdle","吸附待机状态"),("角色与交互","self.animation","当前动画"),
        ("位置与物理","self.x","横向位置"),("位置与物理","self.y","纵向位置"),
        ("位置与物理","self.scale","大小倍率"),("位置与物理","self.viewWidth","显示宽度"),("位置与物理","self.viewHeight","显示高度"),
        ("位置与物理","self.speed","移动速度"),("位置与物理","self.vx","横向速度"),("位置与物理","self.vy","纵向速度"),
        ("位置与物理","self.relativeVx","相对横向速度"),("位置与物理","self.relativeVy","相对纵向速度"),
        ("位置与物理","self.facing","朝向"),("位置与物理","self.dragging","拖动状态"),("位置与物理","self.throwing","抛掷状态"),
        ("位置与物理","self.snapped","吸附状态"),("位置与物理","self.climbing","攀岩状态"),("位置与物理","self.flying","飞跃状态"),
        ("位置与物理","self.edgeLeftPx","距左边缘（像素）"),("位置与物理","self.edgeRightPx","距右边缘（像素）"),
        ("位置与物理","self.edgeTopPx","距上边缘（像素）"),("位置与物理","self.edgeBottomPx","距下边缘（像素）"),
        ("对象与觅食","self.target","移动目标"),("对象与觅食","self.targetMoving","向目标移动中"),("对象与觅食","self.targetDistance","目标距离"),
        ("对象与觅食","self.roleCount","其他角色数量"),("对象与觅食","self.foodCount","食物数量"),
        ("对象与觅食","self.forageTravelActive","觅食状态"),("对象与觅食","self.forageAvailable","存在觅食目标"),("对象与觅食","self.foodLureActive","食物吸引状态"),
        ("鼠标交互","self.mouseFollowing","跟随鼠标中"),
        ("鼠标交互","self.mouseWalking","追赶鼠标中"),
        ("鼠标交互","self.mouseParked","已在鼠标旁停靠"),
        ("鼠标交互","self.mouseDistance","指针距离"),
        ("鼠标交互","self.mouseRelativeX","指针横向偏移"),
        ("鼠标交互","self.mouseRelativeY","指针纵向偏移"),
        ("时间","self.timeMinute","当前时间（分钟）"),("时间","self.weekday","星期"),("时间","self.date","当前日期")
    };
    public static PetDebugSnapshot Capture(PetEngine engine,string monitor,double dpi,int foodCount,bool pass,bool pixel,Guid instanceId,int number,double baseScale,int count,bool windowOpen,string? forageFood=null)
    {
        var role=engine.Role;var animation=role.Animation;var body=engine.Body;var frame=animation.Current;
        var geometry=engine.CaptureRenderGeometry();var bounds=engine.Bounds;
        var sections=new List<PetDebugSection>();
        void Add(string title,params string[] lines)=>sections.Add(new(title,lines));
        Add("功能与状态",$"实例：{number}/{count} · {instanceId.ToString("N")[..8]}","素材包："+role.Package.Name+" · "+role.Package.Version,
            "当前功能："+FunctionName(role,role.FunctionPath),"持续功能："+FunctionName(role,role.StateFunction),
            "状态："+State(body.State)+" · 吸附 "+Side(body.SnappedEdge)+" · 静止 "+Yes(role.StaticStandby),
            "交互动画保护："+Yes(role.PresentationProtected)+" · 使用后备动画："+Yes(role.UsesFallback));
        Add("动画与帧","动画链："+string.Join(" > ",animation.Chain.Concat(role.QueuedModes)),$"当前动画：{animation.Mode.Id} · {animation.FrameIndex+1}/{animation.Mode.Frames.Count} 帧",
            $"帧计时：{animation.FrameElapsed}/{animation.FrameDuration} ms · 动画计时：{animation.ModeElapsed}/{animation.TargetDuration?.ToString()??"不限"} ms",
            "播放循环："+(animation.Mode.Loop switch{LoopKind.Infinite=>"无限循环",LoopKind.Timed=>"定时循环",_=>"播放一次"})+" · "+(animation.Ended?"已结束":"播放中")+" · 后续动画："+(animation.Mode.Next??role.QueuedModes.FirstOrDefault()??"无"),
            "当前图片："+frame.Resource,"帧位移："+Position(new Point(frame.Dx,frame.Dy))+" · 图片变换："+(frame.Transform switch{"flipX"=>"左右镜像","flipY"=>"上下镜像","rotate90"=>"旋转90°","rotate180"=>"旋转180°","rotate270"=>"旋转270°",_=>"无"}));
        Add("位置与物理","世界锚点："+Position(engine.AnchorWorld)+" · 窗口左上角："+Position(geometry.Origin),
            "渲染锚点偏移："+Position(geometry.Offset)+$" · 渲染画布：{geometry.Size}×{geometry.Size} px",
            $"大小：基础 {Number(baseScale)} / 当前 {Number(engine.DisplaySize/role.Package.AnchorRes)} 倍 · 参考宽度 {Number(engine.DisplaySize)} px",
            "速度："+Position(body.Velocity)+" px/s · 重力方向："+Side(body.GravitySurface)+" · 朝向："+(engine.Facing<0?"左":"右"),
            $"活动范围外框：({Number(bounds.Left)}, {Number(bounds.Top)}) — ({Number(bounds.Right)}, {Number(bounds.Bottom)})",
            "有效区域："+(engine.Space==null?"单一矩形":string.Join("；",engine.Space.Areas.Select(area=>$"({Number(area.Left)}, {Number(area.Top)}) — ({Number(area.Right)}, {Number(area.Bottom)})"))),
            "攀岩边缘："+Side(body.ClimbEdge)+" · 飞跃起点："+Position(engine.FlightLaunchAnchor),
            "飞跃目标："+Side(body.LeapTargetEdge)+" "+Position(body.LeapTarget)+" · 最近落点："+Side(engine.LastFlightImpact));
        Add("屏幕与交互",$"显示器：{monitor} · DPI：{Number(dpi*96)}", "点击穿透："+Yes(pass)+" · 像素命中："+Yes(pixel),
            "角色旋转方向："+Side(engine.RenderEdge)+" · 可交互："+Yes(engine.CanInteract));
        Add("食物与碎碎念",$"本角色食物：{foodCount} · 觅食：{Yes(engine.Foraging)} · 吸引：{Yes(engine.IsLuring)}",
            "觅食目标："+(engine.ForageTargetPosition is Point target?(forageFood??"食物")+" "+Position(target):"无"),
            "碎碎念策略："+(role.CurrentThinking.Policy switch{"hold"=>"持续","cycle"=>"轮播",_=>"不播放"})+" · 隐藏："+Yes(role.Thoughts.Suppressed),
            "当前文本："+(role.Thoughts.CurrentText??"无"));
        var custom=new List<string>();
        if(role.Package.Authored is {} program&&role.Functions is {} runtime)
            foreach(var definition in program.Variables)
            {
                var name=Text(Field(definition.Value,"name"));if(name.Length==0)name=definition.Key;
                runtime.Values.TryGetValue(definition.Key,out var value);
                if(Text(Field(definition.Value,"type"))=="object"&&value!=null&&runtime.LiveObject is {} resolve)value=resolve(value);
                custom.Add(name+"："+Value(value));
            }
        Add("自定义变量",custom.Count==0?new[]{"暂无自定义变量"}:custom.ToArray());
        foreach(var group in SystemVariables.GroupBy(variable=>variable.Group))
            Add("系统变量 · "+group.Key,group.Select(variable=>{
                var value=role.ReadDebugValue(variable.Id);var text=variable.Id=="self.facing"?(engine.Facing<0?"左":"右"):Value(value);
                return "_"+variable.Name+"："+text;
            }).ToArray());
        var timers=role.Functions?.DebugTimers()??Array.Empty<(string Name,bool Running,double RemainingSeconds)>();
        Add("系统变量 · 倒计时",timers.Length==0?new[]{"暂无倒计时"}:timers.Select(timer=>timer.Name+"："+(timer.Running?"运行中":"已暂停")+" · 剩余 "+Number(timer.RemainingSeconds)+" 秒").ToArray());
        Add("系统变量 · 角色设置",RoleSettingCapabilities.Entries.Values.Select(setting=>{
            var value=role.ReadDebugValue("self.config."+setting.Key);
            return "_"+setting.Name+"："+(value is bool flag?(flag?"开":"关"):Value(value));
        }).ToArray());
        return new(instanceId,number,engine.InstanceName,Environment.TickCount64,windowOpen,sections.ToArray());
    }
}
