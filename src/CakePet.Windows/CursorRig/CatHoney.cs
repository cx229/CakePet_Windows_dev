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
            if(j==7)g.FillPolygon(detail,new[]{E(14,7),E(22,-7),E(31,10),E(21,22)});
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
        // Share the ear ridge with the short lock. The long one stops on
        // that edge, so the little fork stays open at desktop scale.
        var shortTip=rim[134];
        var fork=Mix(shortTip,H(-28,9),.52f);
        locks.AddBezier(rim[19],H(-35,-3),H(-62,-43),H(-70+bend,-68));
        locks.AddBezier(H(-70+bend,-68),H(-72+bend,-74),H(-75+bend,-74),H(-76+bend,-68));
        locks.AddBezier(H(-76+bend,-68),H(-82,-48),H(-75,-28),fork);
        locks.AddBezier(fork,H(-82,-22),Mix(shortTip,fork,.25f),shortTip);
        locks.AddBezier(shortTip,H(-98,-18),H(-79,1),H(-59,6));
        // Cover the original crown stroke below the open ends, without
        // drawing an extra seam between the lock and the forehead.
        using var fill=(GraphicsPath)locks.Clone();
        fill.AddLine(H(-59,6),H(-5,26));
        fill.AddLine(H(-5,26),rim[19]);
        fill.CloseFigure();
        g.FillPath(fur,fill);
        g.DrawPath(ink,locks);
        g.DrawBezier(ink,fork,H(-56,-13),H(-47,-11),H(-37,-10));
    }

    private void HoneyLeaf(PointF basePoint)
    {
        var root=V(basePoint);
        // The stem stays pinned to the ear. Limit the secondary motion to four degrees.
        float stride=Math.Clamp((pose.Joint(12).X+pose.Joint(13).X-63)/43,-1,1);
        float swing=Math.Clamp(.18f*pose.CollarSwing+3.2f*pose.Side*stride-2.8f*pose.HeadPitch,-4,4);
        var leafBasis=Matrix3x2.CreateRotation(swing*MathF.PI/180)*bones[7];
        PointF E(float x,float y)=>P(root+Vector2.TransformNormal(new Vector2(x,y),leafBasis));
        using var ink=Stroke(look.Line,6.5f);
        using var jade=new SolidBrush(Color.FromArgb(49,165,144));
        using var blue=new SolidBrush(Color.FromArgb(156,204,219));
        using var leaf=new GraphicsPath();
        leaf.AddBezier(E(8,-9),E(34,-19),E(46,20),E(73,12));
        leaf.AddBezier(E(73,12),E(60,40),E(17,27),E(8,-9));
        g.DrawLine(ink,E(-3,2),E(10,-7));
        g.FillPath(jade,leaf);
        var state=g.Save();
        g.SetClip(leaf,CombineMode.Intersect);
        using var sheen=new GraphicsPath();
        sheen.AddBezier(E(28,35),E(29,11),E(44,4),E(66,4));
        sheen.AddLine(E(66,4),E(86,22));
        sheen.AddLine(E(86,22),E(46,43));
        sheen.CloseFigure();
        g.FillPath(blue,sheen);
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
        int span=14-(int)MathF.Round(4*side+3*pose.Hang);
        var axis=Unit(V(rim[mid-3])-V(rim[mid+3]));
        var down=new Vector2(-axis.Y,axis.X);
        PointF Band(int i,float width)=>P(V(rim[mid+i])+down*width);
        var band=new PointF[4*span+2];
        for(int i=-span;i<=span;i++)
        {
            float u=i/(float)span;
            band[span+i]=Band(i,0);
            band[3*span+1-i]=Band(i,21*(1-u*u));
        }
        g.FillPolygon(cloth,band);g.DrawPolygon(ink,band);

        // Keep the loose ends hanging down as the chest turns.
        var anchor=V(Band(0,16));
        float scale=Math.Min(1.06f*(.69f-.19f*side-.11f*pose.Hang),Math.Clamp((976-anchor.Y)/86,0,1));
        float sway=.75f*Math.Clamp(pose.CollarSwing,-19,19)-20*side;
        // Shear both flat ribbons about the pin. Straight cuts stay straight during sway.
        PointF D(float x,float y)=>P(anchor+new Vector2(x+sway*y/80,y)*scale);
        if(scale>.12f)
        {
            using var edge=Stroke(ink.Color,ink.Width);
            edge.LineJoin=LineJoin.Miter;
            edge.MiterLimit=2;
            void Ribbon(PointF[] corners)
            {
                g.FillPolygon(cloth,corners);
                g.DrawPolygon(edge,corners);
            }
            Ribbon([D(-4,5),D(11,3),D(36,60),D(12,69)]);
            Ribbon([D(-12,3),D(7,6),D(-14,86),D(-47,61)]);
        }
        PointF Q(float x,float y)=>P(anchor+(axis*x+down*y)*(1.25f-.22f*side));
        using var clasp=new GraphicsPath();
        clasp.AddBezier(Q(-11,-5),Q(-10,-9),Q(6,-11),Q(11,-8));
        clasp.AddBezier(Q(11,-8),Q(10,16),Q(-11,15),Q(-11,-5));
        g.FillPath(gold,clasp);g.DrawPath(ink,clasp);
        g.Restore(state);
    }
}
