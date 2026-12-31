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

    private void Carton()
    {
        using var brown=new SolidBrush(Color.FromArgb(171,150,130));
        using var depth=new SolidBrush(Color.FromArgb(99,69,42));
        g.FillRectangle(brown,115,186,768,420);g.DrawRectangle(line,115,186,768,420);
        g.FillRectangle(Brushes.Tan,392,187,188,73);g.DrawRectangle(line,392,187,188,73);
        PointF[] hole=[new(239,395),new(311,391),new(272,323),new(411,365),new(484,254),new(499,303),
            new(595,222),new(573,312),new(756,276),new(673,376),new(771,401),new(719,416),new(772,560),
            new(642,534),new(530,621),new(310,578)];
        g.FillPolygon(depth,hole);g.DrawPolygon(line,hole);
    }

    private void Shards()
    {
        using var flap=new SolidBrush(Color.FromArgb(218,197,178));
        PointF[] centers=[new(105,211),new(357,164),new(235,317),new(774,100),new(906,404),new(80,608),new(642,98)];
        for(int j=0;j<centers.Length;j++)
        {
            var c=centers[j];float a=.7f+j*1.74f;
            var d=new Vector2(MathF.Cos(a),MathF.Sin(a));var n=new Vector2(-d.Y,d.X);
            PointF[] shard=[P(V(c)+d*79),P(V(c)-d*47-n*21),P(V(c)-d*36+n*18)];
            g.FillPolygon(flap,shard);g.DrawPolygon(line,shard);
        }
    }

    private void Gust(PointF center,float phase)
    {
        var state=g.Save();
        g.TranslateTransform(center.X,center.Y);g.RotateTransform(360*phase);
        g.FillEllipse(fur,-206,-206,412,412);
        for(int i=0;i<9;i++)
        {
            g.RotateTransform(360/9f);
            using var plume=new GraphicsPath();
            plume.AddBezier(0,-249,112,-258,261,-100,239,-12);
            plume.AddBezier(246,-12,208,-85,83,-138,23,-101);
            plume.AddBezier(23,-101,15,-142,32,-194,0,-249);
            g.FillPath(fur,plume);
            using var sweep=Stroke(look.Fur,20);
            g.DrawBezier(sweep,4,-252,84,-259,164,-186,201,-122);
            g.DrawBezier(sweep,5,-231,56,-191,81,-168,117,-124);
            using var edge=Stroke(look.Fur.GetBrightness()<.55f?look.Mark:Color.FromArgb(77,77,77),13);
            g.DrawBezier(edge,27,-228,100,-217,153,-161,159,-136);
            g.DrawBezier(edge,44,-247,66,-241,88,-230,99,-220);
            g.DrawBezier(edge,4,-72,56,-100,97,-98,129,-72);
        }
        g.Restore(state);
    }

    private void DrawLayer(CatLayer layer)
    {
        float t=layer.Phase;
        var mount=Mount(layer.Mount);
        var head=P(mount.Translation);
        using var fine=Stroke(Black,8);
        switch(layer.Kind)
        {
            case "box": Carton();break;
            case "shards": Shards();break;
            case "food": Fish(head,42,1);break;
            case "wind": Gust(head,t);break;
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
                for(int j=0;j<4;j++)
                {
                    var center=head;
                    float start=360*t+j*90;
                    g.DrawArc(line,Box(center,362,362),start,47);
                    g.DrawArc(fine,Box(center,389,389),start+12,33);
                }
                break;

            case "caption":
                using(var font=new Font("Microsoft YaHei",Math.Min(92,690f/Math.Max(1,look.Caption.Length)),FontStyle.Bold,GraphicsUnit.Pixel))
                {
                    var state=g.Save();
                    using var world=g.Transform;
                    if(world.Elements[0]<0){g.TranslateTransform(1000,0);g.ScaleTransform(-1,1);}
                    using var bar=Stroke(Paper,151);
                    g.DrawLine(bar,106,876,883,876);
                    using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
                    g.DrawString(look.Caption,font,Brushes.Black,new PointF(500,873),format);
                    g.Restore(state);
                }
                break;
        }
    }

}
