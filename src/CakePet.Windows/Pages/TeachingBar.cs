using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace CakePet.Windows;

// Navigation and explicit refresh are the only triggers. These tips are separate
// from the package's in-character speech and never enter the user's catalog.
internal sealed class TeachingBar:Border
{
    private const string Pref=@"HKEY_CURRENT_USER\Software\CakePet";
    private static readonly string[] common=[
        "关闭设置窗口后，桌宠仍会留在桌面上。",
        "要完全退出 CakePet，请右键点击托盘图标，选择「退出 CakePet」。",
        "找不到桌宠时，在托盘菜单里选择「归位全部」。",
        "右键点击桌宠，可以投食、定格或打开角色设置。",
        "开启穿透后，可以在托盘菜单中选择「恢复全部点击」。",
        "在全局设置中可以更换浅色或深色外观。",
        "同一个素材包可以供多个角色使用。"];
    private static readonly string[] materials=[
        "覆盖素材包会影响所有使用它的角色，保存按钮下方可以查看角色数量。",
        "从角色进入编辑器，选择「另存为新素材包」，就可以让当前角色独立使用新版本。",
        "导出素材包 ZIP，可以把图片、动画和碎碎念一起分享。",
        "想保留原来的素材包？可以先在素材管理中创建副本。"];
    private static readonly string[] settings=[
        "拖动滑条左右两端的小三角，可以调整下界和上界。双击可输入数值。",
        "拖动滑条下方的菱形，可以更改默认值，当前值会保留。",
        "预装玩法里，连续点击桌宠四次，就能恢复到大小滑条的菱形位置。",
        "拖动边界时按住 Shift 可以精调，双击标记也能直接输入数值。",
        "在「用户习惯」中调整新角色的初始设置。",
        "全局功能总开关会影响所有角色。",
        "在「个性化设置」里可以调整首页的预览方式。",
        "大幅调整设置之前，可以先从全局设置导出软件备份。"];
    private static readonly Dictionary<string,string[]> topics=new()
    {
        ["首页"]=["点击骨骼角色卡片可直接编辑形象，点击「设置」可调整角色行为。","从「素材管理」进入，可以查看所有素材包。","在「软件设置」里可以找到「用户习惯」和「全局设置」。"],
        ["素材管理"]=materials,["素材包"]=materials,["基本信息"]=materials,
        ["形象"]=["鼠标停在款式上，放大预览会跟随左边的动作。","圆点表示单选，方框里的勾表示可以叠加。","在「道具」里可以多选角色食物，点击＋添加自己的图片。","在投食设置里可以分别设置每种食物的权重。","橙色实心点表示本次修改，蓝色空心圆表示素材包中的自定义配置。","选择「指定帧」后按住 Ctrl 点击，可以选择不相邻的帧。","按住 Shift 点击另一帧，可以选中连续的一段。","选择「当前动作」，可以单独调整这个动作的装扮和比例。","在「装扮」里点击部位旁的＋，就能制作自己的装扮。","在「表情」里选择「左右眼不同」，即可分别调节两只眼睛。","拖动预览和编辑区之间的分隔条可调整左右宽度，双击恢复默认。","点「编辑范围」右侧的三点，可恢复默认或清除动作设置。","拖动预览区下方的分隔条，可以为动作列表留出更多空间。","在预览左上角的更多菜单中，可以把当前形象保存为新形象。"],
        ["功能"]=["在功能里组合条件和行为，可以让同一个动作有不同的触发方式。","一个动画可以被多个功能使用。"],
        ["动画"]=["在形象页暂停动作，可以逐帧调整表情。","在形象页的动作列表里，可以筛选已设置表情的动作。"],
        ["图片"]=["可以把素材包中的图片用作自定义装扮。","删除图片前，先检查哪些动画还在使用它。"],
        ["碎碎念"]=["可以为每个角色单独选择碎碎念的位置，默认跟随角色。","角色说的话可以随素材包一起导出。","设置窗口底部的提示可以在全局设置中单独关闭。"],
        ["设置"]=settings,["高级"]=settings,["全局设置"]=settings,
        ["关于"]=["点击版本旁的复制按钮，可以将版本信息用于问题反馈。","在这里可以查看内置角色的创作者和特别感谢。"]
    };
    private readonly TextBlock text=Ui.CompactText("",12);
    private readonly Queue<string> recent=new();
    private string topic="";
    private static readonly RoutedEvent PageEvent=EventManager.RegisterRoutedEvent("TeachingPage",RoutingStrategy.Bubble,typeof(RoutedEventHandler),typeof(TeachingBar));
    internal static void Navigate(FrameworkElement page,string section)
    {
        if(page.IsLoaded)page.RaiseEvent(new PageChange(section));
    }
    private sealed class PageChange(string topic):RoutedEventArgs(PageEvent){public string Topic=>topic;}
    public TeachingBar(FrameworkElement parent)
    {
        parent.AddHandler(PageEvent,new RoutedEventHandler((_,args)=>Visit(((PageChange)args).Topic)));
        Background=Ui.Brush("Panel");CornerRadius=new CornerRadius(12);
        Margin=new Thickness(16,0,16,9);Padding=new Thickness(11,0,3,0);Height=34;
        var row=new DockPanel();Child=row;
        var icon=Ui.Glyph("M7 14 Q7 12 5 10 A6 6 0 1 1 15 10 Q13 12 13 14 Z M8 17 H12 M9 20 H11",16);
        icon.Margin=new Thickness(0,0,9,0);icon.VerticalAlignment=VerticalAlignment.Center;
        row.Children.Add(icon);
        var next=Ui.IconButton("M16 8 A7 7 0 1 0 16 13 M16 3 V8 H11","换一条",Next);
        next.Margin=new Thickness(0);next.Padding=new Thickness(7);next.Height=30;next.Width=34;
        DockPanel.SetDock(next,Dock.Right);row.Children.Add(next);
        text.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(text);
        try{if(Registry.GetValue(Pref,"ShowTips",1) is 0)Visibility=Visibility.Collapsed;}catch{}
    }
    internal void Enable(bool show)
    {
        Visibility=show?Visibility.Visible:Visibility.Collapsed;
        try{Registry.SetValue(Pref,"ShowTips",show?1:0);}catch{Notice.Toast("本次设置仅在当前窗口生效");}
        if(show)Next();
    }
    internal void Visit(string page){topic=page;if(Visibility==Visibility.Visible)Next();}
    internal string Current=>text.Text;
    internal void Next()
    {
        var local=topics.GetValueOrDefault(topic)??common;
        var choices=(Random.Shared.Next(10)<7?local:common).Except(recent).ToArray();
        if(choices.Length==0)choices=common.Except(recent).ToArray();
        string line=choices[Random.Shared.Next(choices.Length)];
        recent.Enqueue(line);if(recent.Count>4)recent.Dequeue();
        text.Text=line;text.ToolTip=line;
        if(SystemParameters.ClientAreaAnimation)text.BeginAnimation(OpacityProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(180)));
    }
}
internal sealed class PageHost(Action<object?> changed):ContentControl
{
    protected override void OnContentChanged(object oldContent,object newContent)
    {
        base.OnContentChanged(oldContent,newContent);
        if(newContent!=null)changed(newContent);
    }
}
