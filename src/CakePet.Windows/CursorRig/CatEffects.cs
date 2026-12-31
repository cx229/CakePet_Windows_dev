using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;
using CakePet.Core;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private void Fish(PointF point,float degrees,float scale)
    {
        var state=g.Save();
        g.TranslateTransform(point.X,point.Y);g.RotateTransform(degrees);g.ScaleTransform(scale,scale);
        using var fish=new GraphicsPath();
        fish.AddBezier(-157,-9,-83,-74,167,-78,237,-17);
        fish.AddBezier(237,-17,276,32,124,57,22,49);
        fish.AddBezier(22,49,-62,46,-111,32,-157,11);
        fish.CloseFigure();g.FillPath(Brushes.White,fish);g.DrawPath(line,fish);
        using var tail=new GraphicsPath();
        tail.AddBezier(-114,-14,-147,-37,-201,-48,-240,-67);
        tail.AddBezier(-240,-67,-244,-41,-216,-21,-218,1);
        tail.AddBezier(-218,1,-219,23,-249,49,-232,68);
        tail.AddLine(-232,68,-114,10);tail.CloseFigure();
        g.FillPath(Brushes.White,tail);g.DrawPath(line,tail);
        using var fine=Stroke(Black,7);
        for(int j=-1;j<=1;j++)g.DrawLine(fine,-200,j*25,-169,j*12);
        g.FillEllipse(Brushes.Black,135,-22,43,23);
        g.Restore(state);
    }
    private void Pat(float t,Matrix3x2 m)
    {
        var state=g.Save();
        using var matrix=new Matrix(m.M11,m.M12,m.M21,m.M22,m.M31,m.M32);
        g.MultiplyTransform(matrix,MatrixOrder.Prepend);
        g.TranslateTransform(220*t-108,0);
        g.RotateTransform((t-.5f)*36);
        using var glove=new GraphicsPath();
        glove.AddBezier(-69,14,-81,-38,-50,-69,17,-61);
        glove.AddBezier(17,-61,51,-60,76,-30,67,-7);
        glove.AddBezier(67,-7,76,9,62,42,49,56);
        glove.AddBezier(49,56,13,69,-41,57,-46,34);
        glove.AddBezier(-46,34,-63,34,-69,22,-69,14);
        g.FillPath(Brushes.White,glove);g.DrawPath(line,glove);
        using var pen=Stroke(Black,9);
        g.DrawBezier(pen,-42,32,-17,1,31,0,64,25);
        g.DrawBezier(pen,-43,6,-13,-19,36,-16,65,4);
        g.DrawLine(pen,17,-2,38,31);
        g.Restore(state);
    }

    // The original six wind frames include irregular gaps, wisps and secondary
    // strokes. Recolour their luminance without rotating a repeated pattern.
    private static readonly Dictionary<string,Bitmap> Art=new();
    private void Original(string key,bool tint)
    {
        lock(Art)
        {
            if(!Art.TryGetValue(key,out var image))
            {
                using var stream=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet."+key)
                    ??throw new System.IO.InvalidDataException(key);
                using var source=new Bitmap(stream);
                Art[key]=image=new Bitmap(source,512,512);
            }
            var state=g.Save();
            using var world=g.Transform;
            if(!tint&&world.Elements[0]<0){g.TranslateTransform(1000,0);g.ScaleTransform(-1,1);}
            using var attributes=new System.Drawing.Imaging.ImageAttributes();
            if(tint&&look.Fur.ToArgb()!=Color.White.ToArgb())
            {
                var color=look.Fur;
                var edge=color.GetBrightness()<.5f?Color.FromArgb(232,235,245):look.Line;
                var map=new System.Drawing.Imaging.ColorMatrix();
                map.Matrix00=(color.R-edge.R)/255f;map.Matrix11=(color.G-edge.G)/255f;map.Matrix22=(color.B-edge.B)/255f;
                map.Matrix40=edge.R/255f;map.Matrix41=edge.G/255f;map.Matrix42=edge.B/255f;
                attributes.SetColorMatrix(map);
            }
            g.DrawImage(image,new Rectangle(0,0,1000,1000),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attributes);
            g.Restore(state);
        }
    }

    private void DrawLayer(CatLayer layer)
    {
        float t=layer.Phase;
        var mount=Mount(layer.Mount);
        var head=P(mount.Translation);
        using var fine=Stroke(Black,8);
        switch(layer.Kind)
        {
            case "still": Original("Still."+look.Still,false);break;
            case "food": Fish(head,42,1);break;
            case "wind": Original("Wind.roll-"+(1+(int)MathF.Round(t*6)%6),true);break;
            case "wait":
                for(int j=0;j<8;j++)
                {
                    float a=j*MathF.PI/4;
                    var c=head;
                    using var spoke=Stroke(Color.FromArgb(45+(j+8-(int)(8*t))%8*30,
                        look.Fur.GetBrightness()<.55f?Color.White:Color.FromArgb(29,33,39)),21);
                    g.DrawLine(spoke,Offset(c,40*MathF.Cos(a),40*MathF.Sin(a)),Offset(c,77*MathF.Cos(a),77*MathF.Sin(a)));
                }
                break;
            case "pat":Pat(t,mount);break;
            case "joy":
                for(int j=0;j<4;j++)
                {
                    float a=.5f+j*MathF.PI/2+t*.58f;
                    var c=Offset(head,316*MathF.Cos(a),240*MathF.Sin(a));
                    float r=32+9*MathF.Sin(7*t+j);
                    if(j%2==0)
                    {
                        using var dark=Stroke(Detail,15);
                        using var white=Stroke(Paper,7);
                        foreach(var pen in new[]{dark,white})
                        {
                            g.DrawLine(pen,Offset(c,-r,3),Offset(c,r,-3));
                            g.DrawLine(pen,Offset(c,-5,-r*1.4f),Offset(c,5,r*1.4f));
                        }
                    }
                    else
                    {
                        var flower=new PointF[36];
                        for(int k=0;k<36;k++)
                        {
                            float w=MathF.PI*k/18,length=r*(1-.25f*MathF.Cos(w*4));
                            flower[k]=Offset(c,length*MathF.Cos(w),length*MathF.Sin(w));
                        }
                        g.FillClosedCurve(Brushes.FloralWhite,flower);g.DrawClosedCurve(line,flower);
                    }
                }
                break;
            case "shake":
                for(int j=0;j<3;j++)g.DrawArc(fine,Box(Offset(head,0,j*27),265+j*9,42),j%2==0?5:100,74);
                break;
            case "feed":
                // Follow the moving mouth, occluding the nose of the fish as it enters.
                var saved=g.Save();
                if(t>.7f)g.SetClip(new RectangleF(-2000,-2000,4000,2000+head.Y+12),CombineMode.Intersect);
                Fish(Offset(head,282-244*t,(-320-193*pose.Peek)*(1-t)-48*t),126,.74f-.22f*t*t);
                g.Restore(saved);
                break;
            case "catch":
                Fish(Offset(head,13,55-35*t),-111,.32f);break;
            case "roll":
                for(int j=0;j<3;j++)
                {
                    float start=360*t+j*120+7;
                    g.DrawArc(line,Box(head,377,377),start,34);
                    g.DrawArc(fine,Box(head,400,400),start+5,23);
                    if(j==0)g.DrawArc(fine,Box(head,423,423),start+11,12);
                }
                break;
        }
    }
}
