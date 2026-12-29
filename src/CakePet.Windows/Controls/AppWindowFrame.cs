using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace CakePet.Windows;

internal static class AppWindowFrame
{
    public static void Attach(Window window,FrameworkElement content)
    {
        window.WindowStyle=WindowStyle.None;
        bool resizable=window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
        WindowChrome.SetWindowChrome(window,new WindowChrome{CaptionHeight=34,ResizeBorderThickness=resizable?new Thickness(6):new Thickness(0),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        var root=new DockPanel();var header=new DockPanel{Height=34,Background=Ui.Brush("Sidebar")};var controls=new StackPanel{Orientation=Orientation.Horizontal};
        Button Control(string glyph,string hint,Action action){var button=Ui.IconButton(glyph,hint,action);button.Width=42;button.Height=32;button.Margin=new Thickness(0);button.Padding=new Thickness(10);WindowChrome.SetIsHitTestVisibleInChrome(button,true);controls.Children.Add(button);return button;}
        if(resizable)
        {
            Control("M4,12 H16","最小化",()=>SystemCommands.MinimizeWindow(window));
            var max=Control("M4,4 H16 V16 H4 Z","最大化",()=>{if(window.WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(window);else SystemCommands.MaximizeWindow(window);});
            void Update(){bool restored=window.WindowState==WindowState.Maximized;max.Content=Ui.Glyph(restored?"M4,7 H13 V16 H4 Z M7,7 V4 H16 V13 H13":"M4,4 H16 V16 H4 Z",13);max.ToolTip=restored?"还原":"最大化";root.Margin=restored?new Thickness(7):new Thickness(0);}
            window.StateChanged+=(_,_)=>Update();Update();
        }
        var close=Control("M4,4 L16,16 M16,4 L4,16","关闭",()=>SystemCommands.CloseWindow(window));
        close.MouseEnter+=(_,_)=>close.Background=new SolidColorBrush(Color.FromRgb(180,47,52));close.MouseLeave+=(_,_)=>close.Background=Brushes.Transparent;
        DockPanel.SetDock(controls,Dock.Right);header.Children.Add(controls);
        var title=Ui.Text(window.Title,12);title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new Thickness(12,0,4,0);title.TextTrimming=TextTrimming.CharacterEllipsis;header.Children.Add(title);
        DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);root.Children.Add(content);window.Content=root;
    }
}
