using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed class DebugWindow : Window
{
    private readonly TextBlock text=new(){FontFamily=new FontFamily("Consolas"),FontSize=12,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap};
    public DebugWindow(string name)
    {
        Ui.EnsureTheme();Title=name+" · 实时调试";Width=480;SizeToContent=SizeToContent.Height;MaxHeight=800;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        ShowInTaskbar=false;Topmost=true;
        var panel=new StackPanel();
        var header=new DockPanel{Margin=new Thickness(0,0,0,8)};
        var close=new Button{Content="×",Width=28,Height=24};close.Click+=(_,_)=>Close();DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        var label=new TextBlock{Text=Title,Foreground=Brushes.White,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};header.Children.Add(label);
        label.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==System.Windows.Input.MouseButtonState.Pressed)DragMove();};
        panel.Children.Add(header);panel.Children.Add(text);
        Content=new Border{Background=new SolidColorBrush(Color.FromArgb(225,25,28,33)),Padding=new Thickness(12),CornerRadius=new CornerRadius(8),Child=panel};
    }
    public void Refresh(PetEngine e,string monitor,double dpi,int foodCount,bool pass,bool pixel,Guid instanceId,int number,double baseScale,double actualScale,int count)
    {
        text.Text=PetDiagnostics.Capture(e,monitor,dpi,foodCount,pass,pixel,instanceId,number,baseScale,count,true).ToText(includeSystemVariables:false);
    }
}
