using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace CakePet.Windows;

internal static class Notice
{
    internal static bool FailOnUnexpectedDialog {get;set;}
    private static Grid? layers;
    private static Border? banner;
    private static readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(2)};
    static Notice()
    {
        timer.Tick+=(_,_)=>{timer.Stop();if(banner!=null)banner.Visibility=Visibility.Collapsed;};
    }
    public static Grid Attach(Grid host)
    {
        layers=host;
        banner=new Border{IsHitTestVisible=false,CornerRadius=new CornerRadius(9),Background=Ui.Brush("Ink"),
            VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,
            Margin=new Thickness(16,16,16,30),Padding=new Thickness(18,9,18,9),Visibility=Visibility.Collapsed};
        return new Grid{Children={host,banner}};
    }
    public static void Toast(string text)
    {
        if(banner==null)return;
        var label=Ui.Text(text);label.Foreground=Ui.Brush("Canvas");
        banner.Child=label;banner.Visibility=Visibility.Visible;timer.Stop();timer.Start();
    }
    public static PackageEditorPage.InlineEditorDialog Dialog(string title,double width=390)=>
        new(layers!,title){PreferredWidth=width,Compact=true};

    public static MessageBoxResult Show(string text,string title="提示",MessageBoxButton buttons=MessageBoxButton.OK)
    {
        if(FailOnUnexpectedDialog)throw new InvalidOperationException(title+" / "+text);
        if(layers?.IsLoaded!=true)
        {
            if(buttons==MessageBoxButton.OK)NativeMessage.Show(text,title);
            return MessageBoxResult.Cancel;
        }
        var result=MessageBoxResult.Cancel;
        bool question=buttons!=MessageBoxButton.OK;
        bool discard=title is "还有未保存的修改" or "无法保存素材包" or "保存设置";
        bool danger=title.StartsWith("删除")||title=="重置软件"||text.StartsWith("删除");
        string verb=title switch
        {
            "还有未保存的修改" or "无法保存素材包"=>"放弃修改",
            "保存设置"=>"放弃并关闭","删除"=>"删除","投食"=>"删除食物",
            "确认解绑" or "取消绑定"=>"解除绑定","GIF 覆盖"=>"替换全部帧",
            "功能编辑" or "碎碎念"=>"保存","解散动画组"=>"解散","恢复初始设置"=>"恢复",
            _=>title
        };
        var dialog=Dialog(title,question?424:380);
        var panel=new StackPanel{Margin=new Thickness(18,2,18,16)};
        var parts=text.Split('\n',2);
        var accent=danger||text.Contains("失败")?Ui.Brush("Berry"):question?Ui.Brush("ApricotInk"):Ui.Brush("Accent");
        var summary=Ui.Text(parts[0].TrimEnd(),14);
        summary.Foreground=accent;var body=new StackPanel();
        body.Children.Add(new Border{Background=Ui.Brush(danger||text.Contains("失败")?"Peach":question?"Apricot":"Sky"),
            CornerRadius=new CornerRadius(13),Padding=new Thickness(13,10,13,10),Child=summary});
        if(parts.Length>1)
        {
            var details=Ui.Text(parts[1],13,true);
            var copy=Ui.Light("复制详情",()=>{try{Clipboard.SetText(text);Toast("已复制");}catch{Toast("暂时无法复制");}});
            body.Children.Add(new Expander{Header=title=="删除素材包"?"受影响的角色":"查看详情",
                Margin=new Thickness(0,10,0,0),Content=new StackPanel{Children={details,copy}}});
        }
        panel.Children.Add(new ScrollViewer{Content=body,MaxHeight=Math.Max(100,layers.ActualHeight*.55),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
        void Choose(MessageBoxResult value){result=value;dialog.DialogResult=true;}
        if(question)row.Children.Add(Ui.Light(discard?"继续编辑":"取消",()=>dialog.DialogResult=false));
        if(buttons==MessageBoxButton.YesNoCancel)
            row.Children.Add(Ui.Light("放弃修改",()=>Choose(MessageBoxResult.No)));
        var action=Ui.Button(question?verb:"知道了",()=>Choose(buttons is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel
            ?MessageBoxResult.Yes:MessageBoxResult.OK),true);
        if(danger||discard){action.Background=Ui.Brush(danger?"BerrySolid":"AmberSolid");action.Foreground=Brushes.White;}
        action.Margin=new Thickness(0);row.Children.Add(action);panel.Children.Add(row);
        dialog.Content=panel;dialog.Loaded+=(_,_)=>row.Children[0].Focus();
        dialog.ShowDialog();return result;
    }
}
