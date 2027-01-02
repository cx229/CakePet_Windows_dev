using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    // Only paint the fur inside the common ear silhouette.
    private void WhiteEarMarkings(GraphicsPath skin)
    {
        var state=g.Save();
        g.SetClip(skin,CombineMode.Intersect);
        using var light=new SolidBrush(look.Mark);
        using var detail=new SolidBrush(look.Line);
        for(int j=6;j<=7;j++)
        {
            PointF E(float x,float y)=>At(j,j==6?-x:x,y);
            using var tip=new GraphicsPath();
            tip.AddBezier(E(-55,-64),E(-23,-36),E(9,-11),E(49,-14));
            tip.AddLine(E(49,-14),E(50,-105));
            tip.AddLine(E(50,-105),E(-55,-105));
            tip.CloseFigure();
            g.FillPath(light,tip);
            if(j==7)g.FillPolygon(detail,new[]{E(18,8),E(25,-3),E(31,10),E(24,19)});
        }
        g.Restore(state);
    }

    private void HoneyTuft(List<PointF> rim)
    {
        // Root on the animated crown. Only the two exposed edges are inked.
        var origin=V(rim[10]);
        PointF H(float x,float y)=>P(origin+Vector2.TransformNormal(new Vector2(x,y),bones[5]));
        float bend=Math.Clamp(pose.CollarSwing,-20,20)*.35f;
        using var ink=Stroke(look.Line,7.5f);
        using var locks=new GraphicsPath();
        locks.AddBezier(H(20,1),H(-17,-3),H(-52,-15),H(-63+bend,-65));
        locks.AddBezier(H(-63+bend,-65),H(-72,-40),H(-66,-6),H(-40,4));
        locks.AddBezier(H(-40,4),H(-66,0),H(-89,-7),H(-100+bend*.5f,-18));
        locks.AddBezier(H(-100+bend*.5f,-18),H(-98,1),H(-85,14),H(-69,20));
        g.FillPath(fur,locks);
        g.DrawPath(ink,locks);
    }

    private void HoneyLeaf(PointF basePoint)
    {
        var root=V(basePoint);
        PointF E(float x,float y)=>P(root+Vector2.TransformNormal(new Vector2(x,y),bones[7]));
        using var ink=Stroke(look.Line,6);
        using var jade=new SolidBrush(Color.FromArgb(49,165,144));
        using var blue=new SolidBrush(Color.FromArgb(156,204,219));
        using var leaf=new GraphicsPath();
        leaf.AddBezier(E(9,-10),E(34,-14),E(50,19),E(79,19));
        leaf.AddBezier(E(79,19),E(59,39),E(20,18),E(9,-10));
        g.DrawLine(ink,E(-3,2),E(10,-10));
        g.FillPath(jade,leaf);
        var state=g.Save();
        g.SetClip(leaf,CombineMode.Intersect);
        g.FillPolygon(blue,new[]{E(31,22),E(39,7),E(85,14),E(78,39)});
        g.Restore(state);
        g.DrawPath(ink,leaf);
    }

    private void HoneyScarf(List<PointF> rim)
    {
        float show=1-Math.Clamp(pose.Peek+pose.Flat+pose.Dizzy+pose.RestAmount/.62f,0,1);
        if(show<.04f)return;
        var state=ProtectPaws();
        using var face=new GraphicsPath();
        face.AddPolygon(rim.ToArray());
        g.SetClip(face,CombineMode.Exclude);
        using var cloth=new SolidBrush(Fade(Color.FromArgb(49,165,144),show));
        using var gold=new SolidBrush(Fade(Color.FromArgb(213,197,108),show));
        using var ink=Stroke(Fade(look.Line,show),4.8f);
        float side=pose.Has("outing")?0:Math.Clamp(pose.Side,0,1);
        // Trace the finished jaw. Both edges meet at the ends, behind the cheeks.
        int mid=80+(int)MathF.Round(9*side);
        int span=12-(int)MathF.Round(3*side+2*pose.Hang);
        var axis=Unit(V(rim[mid-3])-V(rim[mid+3]));
        var down=new Vector2(-axis.Y,axis.X);
        PointF Band(int i,float width)=>P(V(rim[mid+i])+down*width);
        var band=new PointF[4*span+2];
        for(int i=-span;i<=span;i++)
        {
            float u=i/(float)span;
            band[span+i]=Band(i,-3);
            band[3*span+1-i]=Band(i,17*(1-u*u)-1);
        }
        g.FillPolygon(cloth,band);g.DrawPolygon(ink,band);

        // Keep the loose ends hanging down as the chest turns.
        var anchor=V(Band(0,13));
        float scale=Math.Min(.60f-.16f*side-.09f*pose.Hang,Math.Clamp((976-anchor.Y)/86,0,1));
        float sway=.75f*Math.Clamp(pose.CollarSwing,-19,19)-20*side;
        PointF D(float x,float y)=>P(anchor+new Vector2(x+sway*y*y/6400,y)*scale);
        if(scale>.12f)
        {
            using var ends=new GraphicsPath();
            ends.AddBezier(D(-8,4),D(-14,29),D(-31,51),D(-39,61));
            ends.AddBezier(D(-39,61),D(-39,72),D(-23,83),D(-12,85));
            ends.AddBezier(D(-12,85),D(-4,68),D(2,47),D(4,34));
            ends.AddLine(D(4,34),D(10,70));
            ends.AddLine(D(10,70),D(31,67));
            ends.AddBezier(D(31,67),D(28,44),D(16,12),D(7,4));
            ends.CloseFigure();
            g.FillPath(cloth,ends);g.DrawPath(ink,ends);
        }
        PointF Q(float x,float y)=>P(anchor+(axis*x+down*y)*(1-.18f*side));
        using var clasp=new GraphicsPath();
        clasp.AddBezier(Q(-11,-5),Q(-10,-9),Q(6,-11),Q(11,-8));
        clasp.AddBezier(Q(11,-8),Q(10,16),Q(-11,15),Q(-11,-5));
        g.FillPath(gold,clasp);g.DrawPath(ink,clasp);
        g.Restore(state);
    }
}
