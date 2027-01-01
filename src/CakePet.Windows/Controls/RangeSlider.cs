using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Globalization;
namespace CakePet.Windows;
// Both handles share one track. The ends never cross; the value pair is committed together.
internal sealed class RangeSlider:Grid
{
    private readonly Canvas track=new(){Height=28,MinWidth=48,Background=Brushes.Transparent};
    private readonly Border rail=new(){Height=6,CornerRadius=new CornerRadius(3),Background=Ui.Brush("Rail")};
    private readonly Border fill=new(){Height=6,CornerRadius=new CornerRadius(3),Background=Ui.Brush("Accent")};
    private readonly Thumb lower=Handle(),upper=Handle();
    private readonly TextBox lowBox=new(),highBox=new();private readonly StackPanel values;
    private readonly double min,max,step;private double lo,hi,dragValue;private bool dragLow;private readonly Action<double,double> changed;
    private static Thumb Handle()=>new(){Width=20,Height=20,Cursor=System.Windows.Input.Cursors.SizeWE,Template=(ControlTemplate)Application.Current.FindResource("RangeThumb")};
    public RangeSlider(double min,double max,double low,double high,Action<double,double> changed,string unit="秒",double step=1,double defaultLow=30,double defaultHigh=120)
    {
        this.min=min;this.max=Math.Max(min,max);this.step=Math.Max(.000001,step);lo=Math.Clamp(low,min,this.max);hi=Math.Clamp(high,lo,this.max);this.changed=changed;
        ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        track.Children.Add(rail);track.Children.Add(fill);track.Children.Add(lower);track.Children.Add(upper);Children.Add(track);
        values=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        foreach(var box in new[]{lowBox,highBox}){box.Width=64;box.Padding=new Thickness(5,4,5,4);box.MinHeight=26;box.HorizontalContentAlignment=HorizontalAlignment.Right;}values.Children.Add(lowBox);values.Children.Add(Ui.Text(" — "));values.Children.Add(highBox);values.Children.Add(Ui.Text(" "+unit,12,true));SetColumn(values,1);Children.Add(values);
        defaultLow=Math.Clamp(defaultLow,min,this.max);defaultHigh=Math.Clamp(defaultHigh,defaultLow,this.max);
        var reset=Ui.Light("↺",()=>{lo=defaultLow;hi=defaultHigh;Draw();changed(lo,hi);});
        reset.ToolTip=$"恢复默认值 {defaultLow} – {defaultHigh}";reset.Padding=new Thickness(4);values.Children.Add(reset);
        foreach(double point in new[]{defaultLow,defaultHigh})
        {
            var tick=new Border{Width=3,Height=6,Background=Ui.Brush("Accent"),IsHitTestVisible=false};
            track.Children.Add(tick);Canvas.SetTop(tick,22);
            track.SizeChanged+=(_,_)=>Canvas.SetLeft(tick,X(point)-1.5);
        }
        track.SizeChanged+=(_,_)=>Draw();lower.DragStarted+=(_,_)=>StartDrag(true);upper.DragStarted+=(_,_)=>StartDrag(false);lower.DragDelta+=(_,e)=>Move(e.HorizontalChange);upper.DragDelta+=(_,e)=>Move(e.HorizontalChange);lower.GotKeyboardFocus+=(_,_)=>Panel.SetZIndex(lower,2);upper.GotKeyboardFocus+=(_,_)=>{Panel.SetZIndex(lower,0);Panel.SetZIndex(upper,2);};
        lower.KeyDown+=(_,e)=>Key(true,e);upper.KeyDown+=(_,e)=>Key(false,e);
        lower.Focusable=upper.Focusable=true;lowBox.LostKeyboardFocus+=(_,_)=>Commit(true);highBox.LostKeyboardFocus+=(_,_)=>Commit(false);
        lowBox.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Commit(true);e.Handled=true;}};highBox.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Commit(false);e.Handled=true;}};
        Draw();
    }
    public FrameworkElement SettingsRow(string title,string note)
    {
        Children.Remove(values);ColumnDefinitions.Clear();ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});SetColumn(values,0);values.Margin=new Thickness(0);var p=new StackPanel();p.Children.Add(Ui.Pair(Ui.Caption(title,note),values));p.Children.Add(this);return p;
    }
    private double WidthOfTrack=>Math.Max(1,track.ActualWidth-20);
    private double X(double v)=>10+(v-min)/Math.Max(.000001,max-min)*WidthOfTrack;
    private void Draw(){var a=X(lo);var b=X(hi);Canvas.SetLeft(rail,10);Canvas.SetTop(rail,11);rail.Width=WidthOfTrack;Canvas.SetLeft(fill,a);Canvas.SetTop(fill,11);fill.Width=Math.Max(0,b-a);Canvas.SetLeft(lower,a-10);Canvas.SetTop(lower,4);Canvas.SetLeft(upper,b-10);Canvas.SetTop(upper,4);lowBox.Text=lo.ToString("0.######",CultureInfo.InvariantCulture);highBox.Text=hi.ToString("0.######",CultureInfo.InvariantCulture);}
    private void Set(bool low,double value){var a=lo;var b=hi;value=min+Math.Round((value-min)/step)*step;if(low)lo=Math.Clamp(value,min,hi);else hi=Math.Clamp(value,lo,max);Draw();if(a!=lo||b!=hi)changed(lo,hi);}
    private void StartDrag(bool low){dragLow=low;dragValue=low?lo:hi;}
    private void Move(double dx){if(lo==hi&&((dragLow&&dx>0)||(!dragLow&&dx<0))){dragLow=dx<0;dragValue=dragLow?lo:hi;}dragValue=Math.Clamp(dragValue+dx/WidthOfTrack*(max-min),min,max);Set(dragLow,dragValue);}
    private void Commit(bool low){var box=low?lowBox:highBox;if(double.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v))Set(low,v);else Draw();}
    private void Key(bool low,System.Windows.Input.KeyEventArgs e){if(e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right){Set(low,(low?lo:hi)+(e.Key==System.Windows.Input.Key.Left?-step:step));e.Handled=true;}}
}
