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
        c.To(B(13,-24,83),B(12,-9,106),B(1,58,115));
        c.To(B(1,-39,128),B(1,-149,92),B(1,-133,17));
        c.To(B(1,-120,-80),B(1,-94,-122),top);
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

    // The local paw angle controls foreshortening independently of the gait.
    private void Pads(int joint,GraphicsPath skin,float radius,float opacity)
    {
        if(!look.Pads)return;
        float face=Math.Clamp(MathF.Sin(pose.Joint(joint).Z*MathF.PI/180),0,1);
        if(face<.03f)return;
        var state=g.Save();
        g.SetClip(skin,CombineMode.Intersect);
        using var pad=new SolidBrush(Fade(look.Pad,opacity));
        PointF Center(float x,float y)=>pose.Hang>.08f?RaisedPoint(joint,x*radius*face,y*radius,pose.Hang):B(joint,x*radius*face,y*radius);
        g.FillEllipse(pad,Box(Center(0,12),17*radius*face,12*radius));
        for(int i=-1;i<=1;i++)
            g.FillEllipse(pad,Box(Center(21*i,-15+7*i*i),6.5f*radius*face,8*radius));
        g.Restore(state);
    }

    // Build overlapping shoulder/elbow and hip/knee strokes before the
    // torso. Clip only the torso ink at each join, leaving one outer edge.
    private GraphicsPath LimbSkin(float air,float hang)
    {
        var skin=new GraphicsPath(FillMode.Winding);
        float reach=Math.Max(air,hang);
        if(reach<=.001f)return skin;
        foreach(int j in new[]{22,19,16,13})
        {
            bool rear=j>=19;
            float w=rear?reach:Math.Max(air*.8f,hang);
            if(w<=.001f)continue;
            var root=At(j-2);
            var knee=At(j-1);
            var end=At(j);
            float width=(rear?42:36)*paw;
            // Pull the tip into the torso during the first part of a blend.
            float extend=1-MathF.Pow(1-w,3);
            var tip=Mix(root,end,extend);
            var bend=Mix(root,knee,extend);
            using var limb=new GraphicsPath();
            limb.AddBezier(root,Mix(root,bend,.85f),bend,tip);
            using var brush=Stroke(look.Fur,2*width*MathF.Sqrt(w));
            limb.Widen(brush);
            skin.AddPath(limb,false);
        }
        return skin;
    }

    private PointF RaisedPoint(int j,float x,float y,float weight)
    {
        var tip=Mix(At(j-2),At(j),1-MathF.Pow(1-weight,3));
        return OffsetRoot(tip,x,y);
    }

    private void Paws(float sit,float hang)
    {
        static float Reveal(float t)
        {
            float u=Math.Clamp((t-.38f)/.52f,0,1);
            return u*u*(3-2*u);
        }
        float seated=Reveal(sit),raised=Reveal(hang);
        if(seated>0)
        {
            for(int j=13;j<=16;j+=3)
            {
                float sign=j==13?-1:1;
                PointF Q(float x,float y)=>B(j,x*sign*paw*sit,y*paw*sit);
                using var foot=new GraphicsPath();
                foot.AddBezier(Q(-49,-39),Q(-43,0),Q(-54,30),Q(-8,31));
                foot.AddBezier(Q(-8,31),Q(23,32),Q(54,30),Q(48,-21));
                using var edge=Stroke(Fade(Detail,seated),8);
                g.FillPath(fur,foot);
                if(j==16&&look.WrapPaw)Wrap(foot,Q);
                g.DrawPath(edge,foot);
                Pads(j,foot,paw*sit,seated);
            }
        }
        if(raised>0)
        {
            for(int j=19;j<=22;j+=3)
            {
                float sign=j==19?-1:1;
                float r=hang*paw;
                PointF Q(float x,float y)=>RaisedPoint(j,x*sign*r,y*r,hang);
                using var foot=new GraphicsPath();
                foot.AddBezier(Q(-48,13),Q(-57,-65),Q(37,-70),Q(51,-19));
                foot.AddBezier(Q(51,-19),Q(65,40),Q(-7,52),Q(-35,32));
                using var edge=Stroke(Fade(Detail,raised),10);
                g.FillPath(fur,foot);
                g.DrawPath(edge,foot);
                Pads(j,foot,r,raised);
            }
            for(int j=13;j<=16;j+=3)
            {
                float sign=j==13?-1:1;
                PointF Q(float x,float y)=>RaisedPoint(j,x*sign*paw*hang,y*paw*hang,hang);
                using var wrist=new GraphicsPath();
                wrist.AddBezier(Q(-49,-39),Q(-39,79),Q(41,59),Q(42,-40));
                g.FillPath(fur,wrist);
                if(j==16&&look.WrapPaw)Wrap(wrist,Q);
                using var edge=Stroke(Fade(Detail,raised),9);
                g.DrawPath(edge,wrist);
                Pads(j,wrist,paw*hang,raised);
            }
        }
        float walking=pose.Side*(1-Air)*(1-pose.Flat)*Math.Clamp(1-2*hang,0,1);
        if(walking>.08f&&look.WrapPaw)
        {
            PointF Q(float x,float y)=>RaisedPoint(13,x*walking,y*walking,walking);
            using var foot=new GraphicsPath();
            foot.AddBezier(Q(-37,-8),Q(-44,56),Q(32,62),Q(38,-8));
            Wrap(foot,Q);
            using var outline=Stroke(Fade(Detail,walking),8);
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
        Pads(13,hand,paw*w,w);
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
