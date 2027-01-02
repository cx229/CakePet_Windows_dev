using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace CakePet.Windows;

internal static partial class Ui
{
    internal sealed record RangeEdit(double Floor,double Ceiling,double Factory,Action<double,double,double> Commit,
        double? InitialLow=null,double? InitialHigh=null);
    internal static FrameworkElement ResetSlider(Slider slider,double value,string unit="",RangeEdit? range=null,
        Action<double,double,bool>? display=null)
    {
        double low=slider.Minimum,high=slider.Maximum,normal=Math.Clamp(value,low,high);
        var dock=new DockPanel();
        var reset=Light("↺",()=>slider.Value=normal);
        reset.Margin=new Thickness(3,0,0,0);reset.Padding=new Thickness(5,2,5,2);reset.MinWidth=26;
        DockPanel.SetDock(reset,Dock.Right);dock.Children.Add(reset);
        // Reserve distinct hit areas beside the track. The default always has its own
        // lane, so moving it onto either end never changes the height of this row.
        var group=new Grid{Margin=slider.Margin};
        slider.Margin=new Thickness(0);
        double gutter=range==null?0:20;
        group.ColumnDefinitions.Add(new(){Width=new GridLength(gutter)});
        group.ColumnDefinitions.Add(new());
        group.ColumnDefinitions.Add(new(){Width=new GridLength(gutter)});
        group.RowDefinitions.Add(new(){Height=GridLength.Auto});
        group.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var lane=new Canvas{Height=range==null?8:18};
        Grid.SetColumn(slider,1);Grid.SetColumn(lane,1);Grid.SetRow(lane,1);
        group.Children.Add(slider);group.Children.Add(lane);dock.Children.Add(group);
        string Format(double n)=>n.ToString("0.###",CultureInfo.InvariantCulture)+unit;
        var marks=new FrameworkElement[3];
        string[] names=["下界","默认值","上界"];
        double Read(int i)=>i==0?low:i==1?normal:high;
        double Travel()=>Math.Max(1,lane.ActualWidth-20);
        void Place(){
            reset.ToolTip="恢复默认值 "+Format(normal);
            for(int i=0;i<3;i++){
                if(marks[i] is not {} m)continue;
                if(i==1)Canvas.SetLeft(m,1+Travel()*(normal-low)/Math.Max(high-low,1e-9));
                if(range!=null){
                    m.ToolTip=names[i]+"  "+Format(Read(i))+" · 左右拖动或双击输入";
                    System.Windows.Automation.AutomationProperties.SetName(m,names[i]+" "+Format(Read(i)));
                }
            }
        }
        lane.SizeChanged+=(_,_)=>Place();
        if(range==null){
            marks[1]=new TextBlock{Text="◆",Width=18,FontSize=8,TextAlignment=TextAlignment.Center,Foreground=Brush("Accent"),IsHitTestVisible=false};
            lane.Children.Add(marks[1]);Place();return dock;
        }
        double step=slider.TickFrequency;
        var bubble=Text("",12);bubble.Foreground=Brush("Ink");
        var tip=new Popup{PlacementTarget=lane,Placement=PlacementMode.Relative,AllowsTransparency=true,IsHitTestVisible=false,
            Child=new Border{Background=Brush("Surface"),BorderBrush=Brush("Accent"),BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(6),Padding=new Thickness(9,4,9,4),Child=bubble}};
        (double Lo,double Hi,double Def) saved=(low,high,normal);
        void Save(){
            Place();
            if(saved!=(low,high,normal)){
                display?.Invoke(low,high,false);
                range.Commit(low,high,normal);
            }
            saved=(low,high,normal);
        }
        void Restore(){
            (low,high,normal)=saved;display?.Invoke(low,high,true);Place();
        }
        void Change(int i,double x){
            (low,high,normal)=saved;
            x=Math.Round(x,8);
            if(i==0)low=Math.Clamp(x,range.Floor,Math.Max(range.Floor,high-step));
            if(i==2)high=Math.Clamp(x,Math.Min(range.Ceiling,low+step),range.Ceiling);
            normal=Math.Clamp(i==1?x:normal,low,high);
            display?.Invoke(low,high,true);Place();
        }
        // Edit in the existing row. A popup which captures the mouse during the
        // second press can interpret the matching release as an outside click.
        void Edit(int i,FrameworkElement mark){
            if(!mark.IsVisible)return;
            var box=NumericBox(Read(i),82);
            box.Margin=new Thickness(6,0,4,0);
            System.Windows.Automation.AutomationProperties.SetName(box,names[i]);
            var label=Text(names[i],12);label.VerticalAlignment=VerticalAlignment.Center;
            var confirm=Light("✓",()=>{});
            confirm.Focusable=false;confirm.MinWidth=24;confirm.Padding=new Thickness(4,1,4,1);
            confirm.ToolTip="确定（Enter） · 取消（Esc）";
            var edit=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center,Children={label,box,confirm}};
            Grid.SetColumnSpan(edit,3);Grid.SetRowSpan(edit,2);
            var underneath=group.Children.Cast<UIElement>().ToArray();
            foreach(var child in underneath)child.Visibility=Visibility.Hidden;
            group.Children.Add(edit);
            bool closed=false;
            void Finish(bool apply,bool focus){
                if(closed)return;
                double v=0;
                if(apply&&(!double.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out v)||!double.IsFinite(v))){
                    if(focus){box.BorderBrush=Brush("Berry");box.SelectAll();box.Focus();return;}
                    apply=false;
                }
                closed=true;
                group.Children.Remove(edit);
                foreach(var child in underneath)child.Visibility=Visibility.Visible;
                if(apply){
                    v=Math.Clamp(v,range.Floor,range.Ceiling);
                    Change(i,range.Floor+Math.Round((v-range.Floor)/step)*step);Save();
                }
                if(focus)mark.Focus();
            }
            confirm.Click+=(_,_)=>Finish(true,true);
            box.PreviewKeyDown+=(_,e)=>{
                if(e.Key is Key.Enter or Key.Escape){e.Handled=true;Finish(e.Key==Key.Enter,true);}
            };
            box.LostKeyboardFocus+=(_,_)=>Finish(true,false);
            edit.Unloaded+=(_,_)=>Finish(false,false);
            box.Loaded+=(_,_)=>{if(!closed){box.Focus();box.SelectAll();}};
        }
        void Add(int i){
            var mark=new Border{Background=Brushes.Transparent,Width=18,Height=18,Focusable=true,Cursor=Cursors.SizeWE,
                Child=new System.Windows.Shapes.Path{Data=Geometry.Parse(i switch{
                    0=>"M10,0 L1,5 L10,10 Z",1=>"M5,0 L10,5 L5,10 L0,5 Z",_=>"M0,0 L9,5 L0,10 Z"}),
                    Fill=Brush(i==1?"Accent":"Muted"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
            marks[i]=mark;
            if(i==1)lane.Children.Add(mark);
            else{
                mark.Width=gutter;mark.Height=double.NaN;
                Grid.SetColumn(mark,i);group.Children.Add(mark);
                mark.MouseEnter+=(_,_)=>((System.Windows.Shapes.Path)mark.Child).Fill=Brush("Accent");
                mark.MouseLeave+=(_,_)=>((System.Windows.Shapes.Path)mark.Child).Fill=Brush("Muted");
            }
            ToolTipService.SetInitialShowDelay(mark,180);
            double start=0,origin=0;bool doubleClick=false,dragging=false;
            void End(bool cancel){
                tip.IsOpen=false;
                ToolTipService.SetIsEnabled(mark,true);mark.ReleaseMouseCapture();
                if(cancel)Restore();else Save();
            }
            mark.MouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;mark.Focus();
                doubleClick=e.ClickCount==2;dragging=false;
                if(!mark.CaptureMouse())return;
                start=e.GetPosition(lane).X;origin=Read(i);ToolTipService.SetIsEnabled(mark,false);
            };
            mark.MouseMove+=(_,e)=>{
                if(!mark.IsMouseCaptured||doubleClick)return;
                double x=e.GetPosition(lane).X,dx=x-start;
                if(!dragging&&Math.Abs(dx)<SystemParameters.MinimumHorizontalDragDistance)return;
                dragging=true;
                bool slow=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
                double delta=i==1?dx*(saved.Hi-saved.Lo)/Travel():
                    dx*Math.Max(step/4,(saved.Hi-saved.Lo)/Travel());
                if(!slow&&i!=1)delta*=1+Math.Max(0,Math.Abs(dx)-90)/90;
                Change(i,origin+Math.Round(delta/(slow?5:1)/step)*step);
                bubble.Text=names[i]+"  "+Format(Read(i));tip.HorizontalOffset=x+8;tip.VerticalOffset=-52;tip.IsOpen=true;
            };
            mark.MouseLeftButtonUp+=(_,e)=>{
                if(!mark.IsMouseCaptured)return;
                e.Handled=true;End(false);
                if(doubleClick)Edit(i,mark);
            };
            mark.LostMouseCapture+=(_,_)=>{if(!ToolTipService.GetIsEnabled(mark)){tip.IsOpen=false;Restore();ToolTipService.SetIsEnabled(mark,true);}};
            mark.KeyDown+=(_,e)=>{
                if(mark.IsMouseCaptured){if(e.Key==Key.Escape)End(true);return;}
                if(e.Key==Key.Enter){if(!e.IsRepeat)Edit(i,mark);}
                else if(e.Key is Key.Left or Key.Right){Change(i,Read(i)+(e.Key==Key.Left?-step:step));Save();}
                else return;
                e.Handled=true;
            };
            mark.MouseWheel+=(_,e)=>{if(!mark.IsMouseCaptured&&mark.IsKeyboardFocused){e.Handled=true;Change(i,Read(i)+Math.Sign(e.Delta)*step);Save();}};
            var factory=new MenuItem{Header="恢复初始范围和默认值"};
            factory.Click+=(_,_)=>{low=range.InitialLow??range.Floor;high=range.InitialHigh??range.Ceiling;normal=Math.Clamp(range.Factory,low,high);Save();};
            mark.ContextMenu=new ContextMenu{Items={factory}};
        }
        Add(0);Add(1);Add(2);Place();
        slider.AutoToolTipPlacement=AutoToolTipPlacement.TopLeft;
        slider.AutoToolTipPrecision=Math.Clamp(step.ToString("0.########",CultureInfo.InvariantCulture)
            .Split('.').Skip(1).FirstOrDefault()?.Length??0,0,8);
        return dock;
    }
}
