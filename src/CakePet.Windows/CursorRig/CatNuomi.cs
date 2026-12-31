using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private void NuomiEars(List<PointF> rim)
    {
        var state=g.Save();
        using var face=new GraphicsPath();
        face.AddPolygon(rim.ToArray());
        g.SetClip(face,CombineMode.Intersect);
        using var blue=new SolidBrush(Color.FromArgb(189,228,232));
        for(int j=6;j<=7;j++)
        {
            PointF E(float x,float y)=>At(j,j==6?x:-x,y);
            using var ear=new GraphicsPath();
            ear.AddBezier(E(-22,19),E(-23,-5),E(-13,-46),E(-4,-40));
            ear.AddBezier(E(-4,-40),E(6,-36),E(17,-16),E(20,1));
            ear.CloseFigure();
            g.FillPath(blue,ear);
        }
        g.Restore(state);
    }

    // Paint behind the lower outer lid in eye space. The inner edge shares
    // its curve with the lid, so even a closed eye has no gap above the mark.
    private void EyeAccent(PointF start,PointF a,PointF b,PointF end,float width,float depth)
    {
        using var mark=new GraphicsPath();
        mark.AddBezier(start,a,b,end);
        mark.AddBezier(end,Offset(b,width*.25f,depth),Offset(a,width,depth*.65f),start);
        using var red=new SolidBrush(look.Mark);
        g.FillPath(red,mark);
    }

    private void Bow(List<PointF> rim)
    {
        float visible=1-Math.Clamp(pose.Flat+pose.Peek+pose.Dizzy,0,1);
        if(visible<=0)return;
        // Small knot on the final jaw curve. Follow its tangent as the head turns.
        int mid=80+(int)MathF.Round(3*pose.Side);
        var axis=Unit(V(rim[mid-3])-V(rim[mid+3]));
        var down=new Vector2(-axis.Y,axis.X);
        var center=V(rim[mid])+down*9;
        PointF Q(float x,float y)=>P(center+axis*x+down*y);
        using var silver=new SolidBrush(Fade(Color.FromArgb(200,198,211),visible));
        using var border=Stroke(Fade(look.Line,visible),6);
        for(int s=-1;s<=1;s+=2)
        {
            PointF B(float x,float y)=>Q(s*x,y);
            var ribbon=new[]{B(1,5),B(10,5),B(20,29),B(8,33)};
            g.FillPolygon(silver,ribbon);
            g.DrawPolygon(border,ribbon);
            using var loop=new GraphicsPath();
            loop.AddBezier(B(4,-5),B(31,-17),B(41,-14),B(36,1));
            loop.AddBezier(B(36,1),B(32,18),B(27,15),B(4,5));
            loop.CloseFigure();
            g.FillPath(silver,loop);
            g.DrawPath(border,loop);
        }
        var knot=new[]{Q(-8,-7),Q(8,-7),Q(7,7),Q(-7,7)};
        g.FillPolygon(silver,knot);
        g.DrawPolygon(border,knot);
    }

    private void Constellation(List<PointF> a,List<PointF> b,int begin,PointF[] shell)
    {
        // Indices refer to the whole 60-step tail, including hidden sections.
        ReadOnlySpan<int> stars=[21,33,45,57];
        ReadOnlySpan<float> across=[.54f,.33f,.66f,.47f];
        var state=g.Save();
        using var clip=new GraphicsPath();
        clip.AddPolygon(shell);
        g.SetClip(clip,CombineMode.Intersect);
        using var gold=new SolidBrush(Color.FromArgb(242,208,133));
        using var link=Stroke(Color.FromArgb(225,196,138),5);
        PointF On(int i,float t)=>Mix(a[i-begin],b[i-begin],t);
        for(int n=1;n<stars.Length;n++)
        {
            int start=stars[n-1],end=stars[n];
            float acrossStart=across[n-1],acrossEnd=across[n];
            PointF Sample(int i)=>On(i,acrossStart+(acrossEnd-acrossStart)*(i-start)/(end-start));
            for(int k=Math.Max(begin,start);k<end;k++)
                g.DrawLine(link,Sample(k),Sample(k+1));
        }
        for(int n=0;n<stars.Length;n++)
            if(stars[n]>=begin)g.FillEllipse(gold,Box(On(stars[n],across[n]),11,11));
        g.Restore(state);
    }

    private void GreenFish(float scale,float degrees)
    {
        using var body=new GraphicsPath();
        body.AddBezier(-144,-19,-66,-71,148,-93,239,-9);
        body.AddBezier(239,-9,261,19,116,94,-36,53);
        body.AddBezier(-36,53,-84,41,-107,22,-144,19);
        body.AddBezier(-144,19,-176,64,-241,88,-237,51);
        body.AddBezier(-237,51,-232,21,-214,9,-208,0);
        body.AddBezier(-208,0,-225,-10,-262,-64,-218,-63);
        body.AddBezier(-218,-63,-188,-63,-157,-37,-144,-19);
        body.CloseFigure();
        using var green=new SolidBrush(Color.FromArgb(96,151,139));
        using var red=new SolidBrush(Color.FromArgb(200,50,50));
        using var outline=Stroke(Black,line.Width/Math.Clamp(scale,.5f,1f));
        using var cross=Stroke(Color.FromArgb(23,78,70),9);
        g.FillPath(green,body);
        g.FillPolygon(red,new PointF[]{new(-144,-19),new(-110,-36),new(-110,26),new(-144,19)});
        g.DrawPath(outline,body);
        // Keep the X legible even when the fish is tilted by 45 degrees.
        g.TranslateTransform(174,-9);
        g.RotateTransform(-degrees);
        g.DrawLine(cross,-15,-15,15,15);
        g.DrawLine(cross,-15,15,15,-15);
    }
}
