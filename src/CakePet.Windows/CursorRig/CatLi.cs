using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private static readonly Color LiCord=Color.FromArgb(194,74,28);

    private void BlushLines(Func<float,float,PointF> at)
    {
        using var pink=Stroke(look.Mark,5.5f);
        for(int i=-1;i<=1;i++)
        {
            float x=13*i,h=i==0?11:8;
            g.DrawLine(pink,at(x-4,h),at(x+4,-h));
        }
    }

    private void GoldFlowerEye(int joint,float open,string style)
    {
        // Positive x points towards the outside of each eye. Only the aperture
        // closes during a blink. The flower stays full size behind the lid.
        float side=joint==8?-1:1;
        g.ScaleTransform(side,1);
        float h=51*open;
        using var rim=Stroke(look.EyeLine,7);
        using var lid=Stroke(look.EyeLine,13);
        using var eye=new GraphicsPath();
        eye.AddBezier(-48,-.78f*h,-21,-1.07f*h,23,-1.07f*h,48,-.78f*h);
        eye.AddBezier(48,-.78f*h,47,.42f*h,34,1.03f*h,0,1.03f*h);
        eye.AddBezier(0,1.03f*h,-35,1.03f*h,-46,.39f*h,-48,-.78f*h);
        eye.CloseFigure();
        var clip=g.Save();
        g.SetClip(eye,CombineMode.Intersect);
        using var iris=new SolidBrush(look.Iris);
        using Brush upper=look.Gradient
            ?new LinearGradientBrush(new PointF(0,-56),new PointF(0,36),look.IrisTop,look.Iris)
            :new SolidBrush(look.SplitIris?look.IrisTop:look.Iris);
        g.FillPath(upper,eye);
        g.FillEllipse(iris,-100,-17,200,160);
        using var petal=new SolidBrush(look.Pupil);
        using var light=new SolidBrush(look.Glint);
        var settings=pose.Eyes?.ForJoint(joint);
        float size=settings?.Pupil??1,shine=settings?.Shine??1;
        if(shine>0)g.FillEllipse(Brushes.White,-22,54-20*shine,44,40*shine);
        var offset=OffsetEye(joint,style);
        var center=g.Save();
        g.TranslateTransform(-3+side*(offset.X+12*pose.Gaze),5+offset.Y-9*pose.Gaze);
        if(size>0)
        {
            g.ScaleTransform(size,size);
            g.RotateTransform(7);
            using var flower=new GraphicsPath();
            flower.AddBezier(0,-39,9,-39,13,-22,14,-13);
            flower.AddBezier(14,-13,39,-10,39,9,14,13);
            flower.AddBezier(14,13,11,44,-11,44,-14,13);
            flower.AddBezier(-14,13,-39,9,-39,-10,-14,-13);
            flower.AddBezier(-14,-13,-13,-22,-9,-39,0,-39);
            g.FillPath(petal,flower);
            g.FillEllipse(light,-13,-17,26,34);
        }
        g.Restore(center);
        if(shine>0)
        {
            var corner=g.Save();
            g.TranslateTransform(28,-22);
            g.ScaleTransform(shine,shine);
            using var heart=new GraphicsPath();
            heart.AddBezier(0,10,-22,-1,-8,-16,0,-8);
            heart.AddBezier(0,-8,9,-16,20,-1,0,10);
            g.FillPath(light,heart);
            using var edge=Stroke(look.Pupil,3);
            g.DrawPath(edge,heart);
            g.Restore(corner);
            g.TranslateTransform(-31,-22);
            g.ScaleTransform(shine,shine);
            g.RotateTransform(20);
            using var spark=Stroke(look.Glint,5);
            g.DrawLine(spark,-5,0,5,0);
            g.DrawLine(spark,0,-6,0,6);
        }
        g.Restore(clip);
        g.DrawPath(rim,eye);
        g.DrawBezier(lid,-57,-.7f*h,-25,-1.17f*h,24,-1.17f*h,59,-.65f*h);
    }

    private void LiCrown()
    {
        var state=g.Save();
        var m=CrownFrame();
        using var frame=new Matrix(m.M11,m.M12,m.M21,m.M22,m.M31,m.M32);
        g.MultiplyTransform(frame,MatrixOrder.Prepend);
        g.TranslateTransform(0,-123);
        using var leaf=new GraphicsPath();
        leaf.AddBezier(-1,-79,-14,-70,-32,-53,-25,-33);
        leaf.AddBezier(-25,-33,-36,-34,-52,-33,-59,-31);
        leaf.AddBezier(-59,-31,-58,-8,-44,5,-27,5);
        leaf.AddLine(-27,5,27,5);
        leaf.AddBezier(27,5,47,5,58,-12,59,-33);
        leaf.AddBezier(59,-33,49,-34,35,-34,26,-32);
        leaf.AddBezier(26,-32,30,-54,15,-69,-1,-79);
        leaf.CloseFigure();
        using var brown=new SolidBrush(Color.FromArgb(117,77,41));
        using var gold=Stroke(Color.FromArgb(207,154,63),8);
        g.FillPath(brown,leaf);g.DrawPath(gold,leaf);
        using var jewel=new LinearGradientBrush(new PointF(0,-25),new PointF(0,8),
            Color.FromArgb(156,193,98),Color.FromArgb(136,198,198));
        using var rim=Stroke(Color.FromArgb(141,179,100),3);
        using var shine=new SolidBrush(Color.FromArgb(191,238,226));
        using var glint=new SolidBrush(Color.FromArgb(218,244,144));
        g.FillEllipse(jewel,-20,-27,40,44);g.DrawEllipse(rim,-20,-27,40,44);
        g.FillEllipse(shine,-13,-10,9,12);
        g.FillEllipse(glint,3,-23,8,6);
        g.Restore(state);
    }

    private void LiBell(PointF center,Vector2 axis,float opacity)
    {
        PointF AtBell(float x,float y)=>P(V(center)+new Vector2(axis.Y,-axis.X)*x+axis*y);
        using var yellow=new SolidBrush(Fade(Color.FromArgb(255,217,104),opacity));
        using var gold=new SolidBrush(Fade(Color.FromArgb(233,179,48),opacity));
        using var seam=Stroke(gold.Color,3.4f);
        g.FillEllipse(gold,Box(center,24,24));
        g.FillEllipse(yellow,Box(center,20.5f,20.5f));
        g.DrawBezier(seam,AtBell(-21,-3),AtBell(-12,0),AtBell(12,0),AtBell(21,-3));
        g.FillEllipse(gold,Box(AtBell(0,10),4,4));
        g.DrawLine(seam,AtBell(0,10),AtBell(0,22));
    }

    private void FeedSkewer(PointF jaw,float t,int bites)
    {
        // Bring the next berry to the same bite point. Exposed stick retreats
        // with the handle instead of extending through the face.
        float scale=.91f-.25f*t;
        float angle=-36+52*t;
        float distance=(80-60*Math.Min(3,bites))*scale;
        float rad=angle*MathF.PI/180;
        var start=Offset(jaw,Math.Min(252,845-jaw.X),-55-40*pose.Peek);
        var end=Offset(jaw,28+distance*MathF.Cos(rad),2+distance*MathF.Sin(rad));
        if(bites==4)end=Offset(jaw,176,62);
        Skewer(Mix(start,end,t),angle,scale,4-bites);
    }

    private void Skewer(PointF center,float angle,float scale,int count)
    {
        var state=g.Save();
        g.TranslateTransform(center.X,center.Y);
        g.RotateTransform(angle);
        g.ScaleTransform(scale,scale);
        using var stick=Stroke(Color.FromArgb(68,67,72),13);
        using var edge=Stroke(stick.Color,4);
        using var fruit=new SolidBrush(Color.FromArgb(168,58,38));
        using var shade=new SolidBrush(Color.FromArgb(150,45,30));
        using var light=new SolidBrush(Color.FromArgb(213,151,141));
        using var glaze=Stroke(Color.FromArgb(255,220,200),2.5f);
        float tip=count==4?-142:count==0?-75:100-60*(count-1);
        g.DrawLine(stick,tip,0,180,0);
        for(int i=0;i<count;i++)
        {
            float x=100-i*60;
            g.FillEllipse(shade,x-40,-40,80,80);
            g.FillEllipse(fruit,x-39,-40,76,73);
            g.DrawEllipse(edge,x-40,-40,80,80);
            g.FillEllipse(light,x+1,-32,20,14);
            if(i!=1)g.FillEllipse(light,x+21,-13,7,7);
            g.DrawBezier(glaze,x-20,31,x-6,39,x+14,38,x+24,28);
        }
        g.Restore(state);
    }
}
