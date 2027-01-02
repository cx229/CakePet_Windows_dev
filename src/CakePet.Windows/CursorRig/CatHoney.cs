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

    // The four arcs are fitted to the ink in the seated drawing, after
    // levelling the eye line. Keep their ends on the moving face cage.
    private void SingleCheeks(List<PointF> rim)
    {
        PointF Move(PointF point,float x,float y)=>
            P(V(point)+Vector2.TransformNormal(new Vector2(x,y),bones[5]));
        var chin=rim[80];
        for(int side=-1;side<=1;side+=2)
        {
            bool left=side<0;
            int AtSide(int i)=>80-side*(80-i);
            var temple=rim[AtSide(46)];
            var basePoint=rim[AtSide(51)];
            var tip=left?Move(basePoint,-24.5f,-1):Move(basePoint,20.5f,-15);
            var cheek=new Contour(temple);
            cheek.To(left?Move(temple,-8,23):Move(temple,6,18),
                left?Move(tip,10,-21):Move(tip,-13,-13),tip,5);
            // Split the long lower arc at its midpoint so the collar still
            // samples the same part of the chin in the shared 140-point rim.
            var a=left?Move(tip,36,98):Move(tip,-26,113);
            var b=left?Move(chin,-92,-5):Move(chin,101,0);
            var ab=Mix(a,b,.5f);
            var first=Mix(tip,a,.5f);
            var last=Mix(b,chin,.5f);
            var u=Mix(first,ab,.5f);
            var v=Mix(ab,last,.5f);
            cheek.To(first,u,Mix(u,v,.5f),9);
            cheek.To(v,last,chin,20);
            for(int i=1;i<34;i++)rim[AtSide(46+i)]=cheek.Points[i];
        }
    }

    // The short lock overlaps the tall one. Keep both on the same
    // closed rim as the ears so the fill meets the ink at every scale.
    private void TuftContour(List<PointF> rim)
    {
        var origin=V(rim[10]);
        PointF H(float x,float y)=>P(origin+Vector2.TransformNormal(new Vector2(x,y),bones[5]));
        var top=new Contour(rim[130]);
        var small=H(-96,-22);
        float bend=Math.Clamp(pose.CollarSwing,-20,20)*.16f;
        var large=H(-50+bend,-69);
        top.To(Mix(rim[130],rim[132],.8f),H(-116,-36),small,6);
        top.To(H(-81,-10),H(-61,-3),H(-41,2),4);
        top.To(H(-56,-16),H(-64+bend,-48),large,7);
        top.To(H(-34+bend,-13),H(29,-2),H(70,4),13);
        top.To(H(86,-19),rim[28],rim[30],10);
        for(int i=1;i<top.Points.Count;i++)rim[(130+i)%140]=top.Points[i];
        rim[140]=rim[0];
    }

    private void HoneyTuft(List<PointF> rim)
    {
        // Continue the two lines inside the forehead. Stop short of the
        // template's ear creases, which move independently of the skull.
        var origin=V(rim[0]);
        PointF H(float x,float y)=>P(origin+Vector2.TransformNormal(new Vector2(x,y),bones[5]));
        using var ink=Stroke(look.Line,7.5f);
        g.DrawBezier(ink,rim[136],H(-54,-2),H(-42,15),H(-20,21));
        g.DrawBezier(ink,rim[0],H(6,1),H(12,3),H(19,4));
        g.DrawBezier(ink,H(-39,12),H(-45,14),H(-49,18),H(-53,23));
        g.DrawBezier(ink,rim[20],H(119,9),H(127,13),H(133,18));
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
