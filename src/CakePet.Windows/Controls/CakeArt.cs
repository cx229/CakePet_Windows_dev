using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CakePet.Windows;

// Small, resolution-independent accents. Keep the pet itself on a separate layer.
internal static class CakeArt
{
    internal static LinearGradientBrush Wash(string from,string to)
    {
        var result=new LinearGradientBrush{StartPoint=new Point(0,.1),EndPoint=new Point(1,.85)};
        void Add(string name,double offset)
        {
            var stop=new GradientStop{Offset=offset};
            BindingOperations.SetBinding(stop,GradientStop.ColorProperty,new Binding("Color"){Source=Ui.Brush(name),Mode=BindingMode.OneWay});
            result.GradientStops.Add(stop);
        }
        Add(from,0);Add(to,1);return result;
    }

    private static System.Windows.Shapes.Path Shape(string data,string fill)=>new()
    {
        Data=Geometry.Parse(data),Fill=Ui.Brush(fill),Stretch=Stretch.Fill,IsHitTestVisible=false
    };

    internal static FrameworkElement Mark()
    {
        var icon=System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory,"..","assets","CakePet.ico"));
        if(System.IO.File.Exists(icon))
        {
            var frames=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(icon),System.Windows.Media.Imaging.BitmapCreateOptions.None,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Decoder?.Frames;
            if(frames?.OrderByDescending(x=>x.PixelWidth).FirstOrDefault() is {} image)
                return new Image{Width=60,Height=60,Source=image,IsHitTestVisible=false};
        }
        var art=new Grid{Width=60,Height=60,IsHitTestVisible=false};
        art.Children.Add(new Border{Background=Ui.Brush("Primary"),CornerRadius=new CornerRadius(21)});
        var drawing=new Canvas{Width=60,Height=60};
        void Paint(string path,string color)=>drawing.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Fill=Ui.Brush(color)});
        Paint("M11 31 Q11 23 15 13 Q16 10 20 13 L26 18 Q30 17 34 18 L41 13 Q45 10 46 16 L49 31 Q52 46 30 46 Q9 46 11 31Z","OnPrimary");
        Paint("M18 30 A2 2 0 1 0 22 30 A2 2 0 1 0 18 30 M38 30 A2 2 0 1 0 42 30 A2 2 0 1 0 38 30 M27 31 Q30 36 33 31Z","Primary");
        Paint("M12 42 Q21 47 30 44 Q40 47 48 42 L48 46 Q31 54 12 46Z","OnPrimary");
        Paint("M27 14 A4 4 0 1 0 35 14 A4 4 0 1 0 27 14","Peach");
        art.Children.Add(drawing);
        return art;
    }

    internal static FrameworkElement HomeStars()
    {
        var group=new Canvas{Width=42,Height=30,IsHitTestVisible=false};
        foreach(var (x,y,size,tint) in new[]{(3,7,19,"Primary"),(24,2,11,"Accent"),(28,18,7,"Cloud")})
        {
            var star=Shape("M12 0 Q13 10 24 12 Q13 13 12 24 Q11 13 0 12 Q11 10 12 0 Z",tint);
            star.Width=star.Height=size;
            Canvas.SetLeft(star,x);Canvas.SetTop(star,y);group.Children.Add(star);
        }
        return group;
    }

    internal static FrameworkElement Sparkles()
    {
        var layer=new Grid{IsHitTestVisible=false};
        void Star(int size,int dx,int dy,bool right,bool bottom)
        {
            var path=Shape("M12,0 Q13,10 24,12 Q13,13 12,24 Q11,13 0,12 Q11,10 12,0 Z","Cloud");
            path.Width=path.Height=size;
            path.HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left;
            path.VerticalAlignment=bottom?VerticalAlignment.Bottom:VerticalAlignment.Top;
            path.Margin=new Thickness(right?0:dx,bottom?0:dy,right?dx:0,bottom?dy:0);
            layer.Children.Add(path);
        }
        Star(19,34,56,false,false);Star(9,54,48,false,false);
        Star(15,74,54,true,true);Star(11,30,30,true,false);
        return layer;
    }

    internal static Border Portrait(Image image,Guid id,bool material)
    {
        string tint=material?"Sky":(id.ToByteArray()[0]%5) switch
        {
            0=>"Peach",1=>"Panel",2=>"Apricot",3=>"Control",_=>"AccentSoft"
        };
        var panel=new Grid{Width=image.Width,Height=image.Height};
        var star=Shape("M9 0 Q10 8 18 9 Q10 10 9 18 Q8 10 0 9 Q8 8 9 0 Z","Cloud");
        star.Width=star.Height=14;star.HorizontalAlignment=HorizontalAlignment.Left;star.VerticalAlignment=VerticalAlignment.Top;
        star.Margin=new Thickness(7);panel.Children.Add(star);
        panel.Children.Add(image);
        return new Border{Background=Ui.Brush(tint),CornerRadius=new CornerRadius(18),Child=panel,Padding=new Thickness(4),Margin=new Thickness(0,0,14,0)};
    }

    internal static FrameworkElement Grip()
    {
        var grid=new System.Windows.Controls.Primitives.UniformGrid
        {
            Rows=3,Columns=2,Width=14,Height=21,Margin=new Thickness(5,0,4,0),
            Cursor=System.Windows.Input.Cursors.SizeAll,ToolTip="拖动排序",Background=Brushes.Transparent
        };
        for(int i=0;i<6;i++)grid.Children.Add(new Ellipse{Fill=Ui.Brush("Grip"),Width=3,Height=3});
        return grid;
    }
}
