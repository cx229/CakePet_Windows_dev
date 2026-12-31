using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private float Air=>Math.Clamp((pose.Reach-.3f)/.7f,0,1);

    // Deform the same closed body contour. Both cages start at the spine and
    // follow the leading paw, abdomen and hindquarters in clockwise order.
    private static void Fit(List<PointF> points,Contour target,float weight)
    {
        for(int i=0;i<points.Count;i++)
        {
            float t=i*(target.Points.Count-1f)/(points.Count-1);
            int j=Math.Min((int)t,target.Points.Count-2);
            points[i]=Mix(points[i],Mix(target.Points[j],target.Points[j+1],t-j),weight);
        }
    }

    private Contour AirBody()
    {
        var top=B(2,-10,-119);
        var c=new Contour(top);
        c.To(B(2,79,-132),B(3,89,-58),B(16,32,-46));
        c.To(B(16,68,30),B(16,22,58),B(13,11,43));
        c.To(B(13,-24,83),B(12,-9,106),B(1,58,133));
        c.To(B(22,20,48),B(19,48,40),B(19,-20,24));
        c.To(B(19,-55,21),B(18,-44,40),B(1,-112,88));
        c.To(B(1,-167,1),B(1,-94,-122),top);
        return c;
    }

    private Contour Coil()
    {
        var nape=B(3,-60,-122);
        var c=new Contour(nape);
        c.To(B(3,58,-219),B(3,163,-225),B(3,136,-32));
        c.To(B(3,128,126),B(1,280,126),B(1,141,128));
        c.To(B(1,6,132),B(1,-190,15),B(1,-259,-176));
        c.To(B(1,-239,-180),B(1,-210,-169),B(19,-80,-9));
        c.To(B(19,-67,-158),B(19,-44,-223),B(19,62,-70));
        c.To(B(22,-40,-138),B(13,-78,29),B(13,-8,-30));
        c.To(B(13,30,-67),B(3,-75,-92),nape);
        return c;
    }

    private void Bristle(List<PointF> p,int from,int to,float amount)
    {
        float next=4;
        using var hair=Stroke(look.Line,look.Stroke*1.06f);
        for(int i=from;i<to;i++)
        {
            Vector2 start=V(p[i]),span=V(p[i+1])-start;
            float length=span.Length();
            if(length<.01f)continue;
            var along=span/length;
            var normal=new Vector2(along.Y,-along.X);
            while(next<=length)
            {
                var root=start+along*next;
                float size=amount*(20+4*MathF.Sin(2.28f*i));
                g.DrawLine(hair,P(root-normal*5),P(root+normal*size+along*(2*MathF.Cos(i))));
                next+=26+2*MathF.Sin(i*1.82f);
            }
            next-=length;
        }
    }

    private void TailWrap(List<PointF> a,List<PointF> b,int begin,PointF[] shell)
    {
        if(begin>=56)return;
        var state=g.Save();
        using var skin=new GraphicsPath();
        skin.AddPolygon(shell);
        g.SetClip(skin,CombineMode.Intersect);
        using var seam=Stroke(Color.FromArgb(155,163,172),6);
        PointF Edge(List<PointF> side,int i)=>side[Math.Clamp(i-begin,0,side.Count-1)];
        for(int i=39;i<=49;i+=5)
        {
            var start=Edge(a,i+2);
            var end=Edge(b,i-2);
            var bend=V(Edge(a,i+6))-V(Edge(a,i));
            using var tape=new GraphicsPath();
            tape.AddBezier(start,P(V(start)+bend*.33f),P(V(end)+bend*.56f),end);
            tape.AddLine(end,Edge(b,i+5));
            tape.AddBezier(Edge(b,i+5),P(V(Edge(b,i+5))+bend*.56f),P(V(Edge(a,i+9))+bend*.33f),Edge(a,i+9));
            tape.CloseFigure();
            g.FillPath(Brushes.White,tape);
            g.DrawBezier(seam,start,P(V(start)+bend*.33f),P(V(end)+bend*.56f),end);
        }
        g.Restore(state);
    }

    private void Paws(float sit,float hang,float curl)
    {
        if(sit>.05f)
        {
            for(int j=13;j<=16;j+=3)
            {
                float sign=j==13?-1:1;
                PointF Q(float x,float y)=>B(j,x*sign*paw*sit,y*paw*sit);
                using var foot=new GraphicsPath();
                foot.AddBezier(Q(-49,-39),Q(-43,0),Q(-54,30),Q(-8,31));
                foot.AddBezier(Q(-8,31),Q(23,32),Q(54,30),Q(48,-21));
                using var edge=Stroke(Fade(Detail,sit),8);
                g.FillPath(fur,foot);
                if(j==16&&look.WrapPaw)Wrap(foot,Q);
                g.DrawPath(edge,foot);
            }
        }
        if(hang>.08f)
        {
            for(int j=19;j<=22;j+=3)
            {
                float sign=j==19?-1:1;
                float r=hang*paw;
                PointF Q(float x,float y)=>B(j,x*sign*r,y*r);
                using var foot=new GraphicsPath();
                foot.AddBezier(Q(-48,13),Q(-57,-65),Q(37,-70),Q(51,-19));
                foot.AddBezier(Q(51,-19),Q(65,40),Q(-7,52),Q(-35,32));
                using var edge=Stroke(Fade(Detail,hang),10);
                g.FillPath(fur,foot);
                g.DrawPath(edge,foot);
                float facing=Math.Clamp(MathF.Sin(pose.Joint(j).Z*MathF.PI/180),0,1);
                if(look.Pads&&facing>.03f)
                {
                    using var pad=new SolidBrush(Fade(look.Pad,hang));
                    g.FillEllipse(pad,Box(Q(5,12),17*r*facing,12*r));
                    for(int t=-1;t<=1;t++)
                        g.FillEllipse(pad,Box(Q(5+21*t*facing,-15+7*t*t),6.5f*r*facing,8*r));
                }
            }
            for(int j=13;j<=16;j+=3)
            {
                float sign=j==13?-1:1;
                PointF Q(float x,float y)=>B(j,x*sign*paw*hang,y*paw*hang);
                using var wrist=new GraphicsPath();
                wrist.AddBezier(Q(-49,-39),Q(-39,79),Q(41,59),Q(42,-40));
                g.FillPath(fur,wrist);
                if(j==16&&look.WrapPaw)Wrap(wrist,Q);
                using var edge=Stroke(Fade(Detail,hang),9);
                g.DrawPath(edge,wrist);
            }
        }
        if(curl>.03f)
        {
            using var seam=Stroke(Fade(Detail,curl),10);
            g.DrawBezier(seam,B(19,-61,-19),B(19,-48,-195),B(19,14,-109),B(19,52,-66));
        }
        float walking=pose.Side*(1-Air)*(1-pose.Flat);
        if(walking>.01f&&look.WrapPaw)
        {
            PointF Q(float x,float y)=>B(13,x*walking,y*walking);
            using var foot=new GraphicsPath();
            foot.AddBezier(Q(-37,-8),Q(-44,56),Q(32,62),Q(38,-8));
            Wrap(foot,Q);
            using var outline=Stroke(Detail,8);
            g.DrawPath(outline,foot);
        }
    }

    // The tucked forepaw crosses the lower cheek while the rear legs trail.
    private void Forelimbs()
    {
        float air=Air,roll=pose.Dizzy;
        float w=Math.Max(air,roll);
        if(w<.06f)return;
        PointF Q(float x,float y)=>B(13,x*paw*w,y*paw*w);
        using var hand=new GraphicsPath();
        if(air>roll)
        {
            hand.AddBezier(Q(-7,-18),Q(62,16),Q(48,61),Q(-49,62));
            hand.AddBezier(Q(-49,62),Q(-89,62),Q(-94,56),Q(-109,46));
        }
        else hand.AddBezier(Q(57,83),Q(49,-78),Q(83,-90),Q(158,39));
        g.FillPath(fur,hand);
        if(look.WrapPaw)Wrap(hand,Q);
        using var stroke=Stroke(Fade(look.Line,w),10);
        g.DrawPath(stroke,hand);
    }

    private void Wrap(GraphicsPath shape,Func<float,float,PointF> at)
    {
        var state=g.Save();
        g.SetClip(shape,CombineMode.Intersect);
        g.FillPath(Brushes.White,shape);
        using var thread=Stroke(Color.FromArgb(146,153,161),6);
        for(int i=-4;i<=5;i++)
            g.DrawBezier(thread,at(i*29-14,-66),at(i*29-20,-12),at(i*29,27),at(i*29+20,67));
        g.Restore(state);
    }
}
