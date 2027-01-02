using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private void HoneyEye(int joint,float open,string style,Brush outer,Brush pupil)
    {
        var spec=pose.Eyes?.ForJoint(joint);
        var offset=OffsetEye(joint,style);
        float x=offset.X+10*pose.Gaze,y=offset.Y-7*pose.Gaze;
        float size=spec?.Pupil??1,shine=spec?.Shine??1;
        var state=g.Save();
        g.ScaleTransform(1,open);
        using var oval=new GraphicsPath();
        oval.AddEllipse(-45,-57,90,114);
        using var blue=new SolidBrush(look.EyeRim);
        using var light=new SolidBrush(look.Glint);
        using var ink=Stroke(look.EyeLine,8);
        g.FillPath(outer,oval);
        var clip=g.Save();
        g.SetClip(oval,CombineMode.Intersect);
        g.FillEllipse(blue,Box(new(x,y),33*size+4,43*size+4));
        g.FillEllipse(pupil,Box(new(x,y),33*size,43*size));
        if(shine>0)g.FillEllipse(light,Box(new(x+6*size,y-26*size),10*shine,13*shine));
        g.Restore(clip);
        g.DrawPath(ink,oval);
        g.Restore(state);
    }

    private void HoneyEars(GraphicsPath skin)
    {
        var state=g.Save();
        g.SetClip(skin,CombineMode.Intersect);
        using var patch=new SolidBrush(look.EarMain);
        using var detail=new SolidBrush(look.EarSecond);
        using var edge=Stroke(look.EarSecond,7);
        for(int j=6;j<=7;j++)
        {
            PointF E(float x,float y)=>At(j,j==6?-x:x,y);
            using var tip=new GraphicsPath();
            tip.AddBezier(E(-42,-80),E(-41,-24),E(9,3),E(65,6));
            tip.AddLine(E(65,6),E(87,-114));
            tip.CloseFigure();
            g.FillPath(patch,tip);
            g.DrawBezier(edge,E(-24,8),E(-16,-12),E(-2,-27),E(13,-38));
            if(j==7)g.FillPolygon(detail,new[]{E(29,-4),E(38,-18),E(42,1),E(32,11)});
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
        locks.AddBezier(H(20,1),H(-17,-3),H(-52,-15),H(-63+bend,-58));
        locks.AddBezier(H(-63+bend,-58),H(-72,-40),H(-66,-6),H(-40,4));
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
        using var ink=Stroke(Fade(look.Line,show),7);
        float side=pose.Has("outing")?0:Math.Clamp(pose.Side,0,1);
        var center=V(rim[80]);
        var right=Unit(V(rim[76])-V(rim[84]));
        var down=new Vector2(-right.Y,right.X);
        float half=141-29*side-17*pose.Hang;
        PointF Q(float x,float y)=>P(center+right*(x-42*side)+down*y);
        using var collar=new GraphicsPath();
        collar.AddLine(Q(-half+38,-46),Q(-half,12));
        collar.AddBezier(Q(-half,12),Q(-half+43,41),Q(half-43,44),Q(half,12));
        collar.AddLine(Q(half,12),Q(half-37,-46));
        collar.AddLine(Q(half-37,-46),Q(10,14));
        collar.CloseFigure();
        g.FillPath(cloth,collar);g.DrawPath(ink,collar);

        // Keep the two loose ends vertical in world space, even on a head tilt.
        var anchor=V(Q(8-12*side,26));
        float scale=Math.Clamp((976-anchor.Y)/86,0,1)*(1-.27f*side);
        float sway=.9f*Math.Clamp(pose.CollarSwing,-19,19)-19*side;
        PointF D(float x,float y)=>P(anchor+new Vector2(x+sway*y*y/6400,y)*scale);
        if(scale>.12f)
        {
            using var ends=new GraphicsPath();
            ends.AddBezier(D(-8,4),D(-14,29),D(-31,51),D(-43,66));
            ends.AddBezier(D(-43,66),D(-39,72),D(-23,83),D(-12,85));
            ends.AddBezier(D(-12,85),D(-4,68),D(2,47),D(4,34));
            ends.AddLine(D(4,34),D(10,70));
            ends.AddLine(D(10,70),D(31,67));
            ends.AddBezier(D(31,67),D(28,44),D(16,12),D(7,4));
            ends.CloseFigure();
            g.FillPath(cloth,ends);g.DrawPath(ink,ends);
        }
        using var clasp=new GraphicsPath();
        clasp.AddBezier(Q(-9,21),Q(-6,15),Q(18,10),Q(24,13));
        clasp.AddBezier(Q(24,13),Q(22,49),Q(-11,48),Q(-9,21));
        g.FillPath(gold,clasp);g.DrawPath(ink,clasp);
        g.Restore(state);
    }
}
