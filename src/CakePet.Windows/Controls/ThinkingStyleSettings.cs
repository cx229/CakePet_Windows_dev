using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;
namespace CakePet.Windows;
internal static class ThinkingStyleSettings
{
    public static Color ColorOf(uint v, double alpha=1)=>Color.FromArgb((byte)Math.Round(Math.Clamp(alpha,0,1)*255),(byte)(v>>16),(byte)(v>>8),(byte)v);
    public static void Add(StackPanel page,Func<ThinkingStyle> current,Action<Func<ThinkingStyle,ThinkingStyle>> change,string sample,Func<bool> available,List<Action> dependencies,Func<RoleSettings>? settings=null,Action<string>? applyItem=null,bool androidLayout=false,FrameworkElement? frequency=null,Func<string,double,Ui.RangeEdit?>? rangeFor=null)
    {
        var previewText=new TextBlock{Text=sample,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
        var preview=new Border{CornerRadius=new CornerRadius(7),Padding=new Thickness(10,5,10,5),Child=previewText,HorizontalAlignment=HorizontalAlignment.Center};
        var backdrop=new Border{Background=new SolidColorBrush(Color.FromRgb(52,59,69)),Padding=new Thickness(12),CornerRadius=new CornerRadius(8),MinHeight=70,Child=preview};
        void Refresh(){var s=current().Normalize();previewText.FontSize=Math.Max(1,s.Size);previewText.Foreground=new SolidColorBrush(ColorOf(s.Color,s.Alpha));preview.Background=s.Background?new SolidColorBrush(ColorOf(s.BackgroundColor,s.BackgroundAlpha)):Brushes.Transparent;}
        void Set(Func<ThinkingStyle,ThinkingStyle> patch){change(patch);Refresh();foreach(var d in dependencies)d();}
        SettingCard Card(string title,string note,bool? on=null,Action<bool>? toggle=null,Func<bool>? extra=null)
        {var c=new SettingCard(title,note,on,toggle,collapsible:!androidLayout||on.HasValue,androidLayout:androidLayout,headerless:androidLayout&&!on.HasValue);if(androidLayout){var label=Ui.Text(title=="气泡背景"?"背景":title,14,true);label.Margin=new Thickness(4,18,0,6);page.Children.Add(label);}page.Children.Add(c);void Update(){c.Visibility=androidLayout||available()?Visibility.Visible:Visibility.Collapsed;c.SetAvailable(extra?.Invoke()??true);if(androidLayout)c.Opacity=available()?1:0.48;}dependencies.Add(Update);Update();return c;}
        void Number(SettingCard c,string title,string note,double val,double min,double max,double step,string unit,Func<ThinkingStyle,double,ThinkingStyle> patch,string key,double factor=1)
        {if(settings!=null&&SettingLimits.Specs.FirstOrDefault(s=>s.Key==key) is NumericSetting spec){var limit=SettingLimits.Get(settings(),spec);min=limit.Min*factor;max=limit.Max*factor;}var row=Ui.NumberRow(title,note,val,min,max,step,unit,v=>Set(s=>patch(s,v)),androidLayout:androidLayout,defaultValue:SettingLimits.ResetValue(settings?.Invoke()??new RoleSettings(),key)*factor,range:rangeFor?.Invoke(key,factor));c.Add(applyItem!=null?Ui.Pair(row,Ui.Light("应用本项",()=>applyItem(key))):row);}
        void Flag(SettingCard c,string title,string note,bool val,Func<ThinkingStyle,bool,ThinkingStyle> patch){var sw=Ui.Switch(val);sw.Click+=(_,_)=>Set(s=>patch(s,sw.IsChecked==true));c.Add(Ui.Pair(Ui.Caption(title,note),sw));}
        void ColorRow(SettingCard c,string title,string note,uint value,Func<ThinkingStyle,uint,ThinkingStyle> patch)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal};var dot=new Border{Width=24,Height=24,CornerRadius=new CornerRadius(12),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),Background=new SolidColorBrush(ColorOf(value)),Margin=new Thickness(0,0,8,0)};
            row.Children.Add(dot);row.Children.Add(Ui.Button("选择颜色",()=>{if(!NativeColorDialog.TryChoose(Window.GetWindow(page),value,out var selected))return;value=selected;dot.Background=new SolidColorBrush(ColorOf(value));Set(s=>patch(s,value));}));
            c.Add(Ui.Pair(Ui.Caption(title,note),row));
        }
        var s=current().Normalize();var display=Card("显示","");display.Add(backdrop);
        Number(display,"字号","碎碎念文字的大小",s.Size,8,48,1,"DIP",(x,v)=>x with{Size=v},"ThoughtStyle.Size",1);
        Number(display,"透明度","碎碎念文字的可见程度",s.Alpha*100,0,100,1,"%",(x,v)=>x with{Alpha=v/100},"ThoughtStyle.Alpha",100);
        Number(display,"位置偏移","角色下方调整间距，屏幕底部向上偏移，任务栏向内留白。",s.Offset,-200,300,1,"px",(x,v)=>x with{Offset=v},"ThoughtStyle.Offset",1);
        if(frequency!=null)display.Add(frequency);ColorRow(display,"颜色","碎碎念文字颜色",s.Color,(x,v)=>x with{Color=v});
        var flash=Card("闪回","");Flag(flash,"文字闪现","碎碎念显示前的文字特效",s.FlashIn,(x,v)=>x with{FlashIn=v});Flag(flash,"文字闪回","碎碎念消失时的文字特效",s.FlashOut,(x,v)=>x with{FlashOut=v});
        var bg=Card("气泡背景","碎碎念是否显示气泡背景",s.Background,v=>Set(x=>x with{Background=v}));
        Number(bg,"背景透明度","气泡背景的可见程度",s.BackgroundAlpha*100,0,100,1,"%",(x,v)=>x with{BackgroundAlpha=v/100},"ThoughtStyle.BackgroundAlpha",100);ColorRow(bg,"背景颜色","气泡背景颜色",s.BackgroundColor,(x,v)=>x with{BackgroundColor=v});
        Refresh();
    }
}
