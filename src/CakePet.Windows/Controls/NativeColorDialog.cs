using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;
namespace CakePet.Windows;

internal static class NativeColorDialog
{
    private static readonly List<uint> recent=new();
    internal static bool TryChoose(Window? owner,uint initial,out uint color,IEnumerable<uint>? palette=null)
    {
        var d=Notice.Dialog("选择颜色",392);
        var panel=new StackPanel{Margin=new Thickness(18,0,18,18)};
        var swatch=new Border{Height=50,CornerRadius=new CornerRadius(6)};
        var hex=new TextBox{MaxLength=7,Width=104};
        var chips=new WrapPanel{Margin=new Thickness(0,10,0,10)};
        var sliders=new List<Slider>();
        bool syncing=false;
        uint value=initial;
        var apply=Ui.Button("应用",()=>d.DialogResult=true,true);
        void Set(uint rgb,bool fromText=false)
        {
            syncing=true;value=rgb|0xff000000;apply.IsEnabled=true;
            var c=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
            swatch.Background=new SolidColorBrush(c);
            if(!fromText)hex.Text=$"#{rgb&0xffffff:X6}";
            sliders[0].Value=c.R;sliders[1].Value=c.G;sliders[2].Value=c.B;syncing=false;
        }
        var before=new Border{Height=50,Width=100,CornerRadius=new CornerRadius(6),Background=new SolidColorBrush(Color.FromRgb((byte)(initial>>16),(byte)(initial>>8),(byte)initial)),ToolTip="修改前 · 点击还原"};
        before.MouseLeftButtonDown+=(_,_)=>Set(initial);
        panel.Children.Add(new DockPanel{Children={before,swatch}});panel.Children.Add(chips);
        foreach(uint v in (palette??Array.Empty<uint>()).Concat(recent).Concat(new uint[]{0xffffff,0x191923,0x455770,0xffcad5,0xd94848,0xf0bc57,0x63ba9d,0x97d7f4,0xb7afd9,0x924574}).Distinct())
        {
            var chip=Ui.Light("",()=>Set(v));chip.Content=new Border{Background=new SolidColorBrush(Color.FromRgb((byte)(v>>16),(byte)(v>>8),(byte)v)),Width=23,Height=23};
            chip.ToolTip=$"#{v&0xffffff:X6}";chip.Margin=new Thickness(2);chip.MinWidth=0;chip.MinHeight=0;chip.Padding=new Thickness(2);chips.Children.Add(chip);
        }
        foreach(var label in new[]{"红","绿","蓝"})
        {
            var slider=new Slider{Minimum=0,Maximum=255,IsSnapToTickEnabled=true,Width=288};
            slider.Width=255;
            var channel=(initial>>(16-sliders.Count*8))&255;
            sliders.Add(slider);panel.Children.Add(Ui.Pair(Ui.Text(label),Ui.ResetSlider(slider,channel)));
            slider.ValueChanged+=(_,_)=>{if(!syncing)Set((uint)sliders[0].Value<<16|(uint)sliders[1].Value<<8|(uint)sliders[2].Value);};
        }
        hex.TextChanged+=(_,_)=>{
            if(syncing)return;
            var code=hex.Text.TrimStart('#');
            if(code.Length==6&&uint.TryParse(code,NumberStyles.HexNumber,null,out var rgb))Set(rgb,true);
            else apply.IsEnabled=false;
        };
        Set(initial);
        panel.Children.Add(Ui.Pair(Ui.Text("色值"),hex));
        panel.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,
            Margin=new Thickness(0,12,0,0),Children={Ui.Light("取消",()=>d.DialogResult=false),apply}});
        d.Content=panel;
        color=initial;if(d.ShowDialog()!=true)return false;
        color=value;recent.Remove(value);recent.Insert(0,value);if(recent.Count>10)recent.RemoveAt(10);return true;
    }
}
