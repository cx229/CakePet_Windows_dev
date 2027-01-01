using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private void TravelerFace(GraphicsPath skin)
    {
        var state=g.Save();
        g.SetClip(skin,CombineMode.Intersect);
        using var mark=new SolidBrush(look.Mark);
        using var earInk=Stroke(look.Xiao?look.Line:Color.FromArgb(219,157,163),4);
        for(int j=6;j<=7;j++)
        {
            PointF E(float x,float y)=>At(j,j==6?x:-x,y);
            using var inner=new GraphicsPath();
            inner.AddBezier(E(-38,18),E(-37,-15),E(-23,-56),E(-11,-56));
            inner.AddBezier(E(-11,-56),E(0,-55),E(27,-21),E(31,-8));
            inner.AddLine(E(31,-8),E(6,-9));
            inner.AddLine(E(6,-9),E(10,1));
            inner.CloseFigure();
            g.FillPath(mark,inner);
            if(look.Wanderer)g.DrawBezier(earInk,E(-29,-25),E(-16,-24),E(-6,-17),E(2,-10));
        }
        var bridge=(bones[8].Translation+bones[9].Translation)*.5f;
        PointF M(float x,float y)=>P(bridge+Vector2.TransformNormal(new Vector2(x,y),bones[5]));
        if(look.Xiao)
        {
            using var gem=new SolidBrush(Color.FromArgb(201,181,248));
            g.FillPolygon(gem,new[]{M(0,-115),M(15,-87),M(0,-58),M(-15,-87)});
            using var gleam=Stroke(look.Mark,5);
            for(int s=-1;s<=1;s+=2)
            {
                g.DrawLine(gleam,M(132*s,62),M(173*s,50));
                g.DrawLine(gleam,M(141*s,78),M(170*s,78));
            }
        }
        else
        {
            using var edge=Stroke(look.Line,6);
            g.DrawLines(edge,new[]{M(-40,-117),M(-50,-61),M(0,-94),M(50,-61),M(40,-117)});
        }
        g.Restore(state);
    }

    private void JadeCurl()
    {
        PointF Q(float x,float y)=>Crown(x,-116+y*(1-.32f*pose.Dizzy));
        using var tuft=new GraphicsPath();
        tuft.AddBezier(Q(-8,1),Q(-45,-77),Q(39,-112),Q(72,-78));
        tuft.AddBezier(Q(72,-78),Q(26,-68),Q(5,-38),Q(9,1));
        using var edge=Stroke(look.Line,9);
        g.FillPath(fur,tuft);
        g.DrawPath(edge,tuft);
    }

    private void TravelerEye(int joint,float open,string style)
    {
        bool amber=look.EyeStyle=="amber";
        int sign=joint==8?-1:1;
        var settings=pose.Eyes?.ForJoint(joint);
        var offset=OffsetEye(joint,style);
        float pupil=settings?.Pupil??1,shine=settings?.Shine??1;
        float x=sign*(offset.X+13*pose.Gaze)-4,y=offset.Y-8*pose.Gaze;
        var state=g.Save();
        g.ScaleTransform(sign,open);
        using var accent=new SolidBrush(look.EyeAccentColor);
        using var shape=new GraphicsPath();
        if(amber)
        {
            shape.AddBezier(-54,-35,-34,-46,28,-47,54,-39);
            shape.AddBezier(54,-39,65,13,37,56,0,56);
            shape.AddBezier(0,56,-39,56,-57,14,-54,-35);
            using var flush=new GraphicsPath();
            flush.AddBezier(36,45,57,48,73,14,58,-24);
            flush.AddLine(58,-24,22,25);
            g.FillPath(accent,flush);
        }
        else
        {
            g.FillEllipse(accent,36,-38,37,32);
            shape.AddBezier(-56,-3,-15,-9,19,-17,57,-28);
            shape.AddBezier(57,-28,58,18,39,47,2,47);
            shape.AddBezier(2,47,-32,47,-50,21,-56,-3);
        }
        g.FillPath(Brushes.White,shape);
        var mask=g.Save();
        g.SetClip(shape,CombineMode.Intersect);
        using var iris=new LinearGradientBrush(new PointF(0,y-30),new PointF(0,y+45),
            look.Gradient?look.IrisTop:look.Iris,look.Iris){WrapMode=WrapMode.TileFlipXY};
        g.FillEllipse(iris,Box(new(x,y-6),44,59));
        using var dark=new SolidBrush(look.Pupil);
        g.FillEllipse(dark,Box(new(x,y-10),pupil*(amber?23:27),pupil*(amber?40:36)));
        if(shine>0)
        {
            using var light=new SolidBrush(look.Glint);
            g.FillEllipse(light,Box(new(x+17*sign,y+(amber?-18:6)),shine*(amber?11:7),shine*(amber?12:6)));
            using var reflection=Stroke(look.Glint,4*shine);
            g.DrawBezier(reflection,x-18,y+32,x-9,y+42,x+9,y+42,x+18,y+32);
        }
        g.Restore(mask);
        using var edge=Stroke(look.EyeLine,6);
        g.DrawPath(edge,shape);
        if(!amber)
        {
            using var lash=Stroke(look.EyeLine,14);
            g.DrawBezier(lash,-56,-3,-21,-5,30,-18,63,-28);
        }
        g.Restore(state);
    }

    private void RingEye(float open)
    {
        using var rim=Stroke(look.EyeLine,9);
        using var fill=new SolidBrush(look.Iris);
        var ring=Box(PointF.Empty,47,47*open);
        g.FillEllipse(fill,ring);
        g.DrawEllipse(rim,ring);
    }

    private void SilkHat()
    {
        float tuck=pose.CurledUp?1:pose.Dizzy;
        PointF H(float x,float y)=>Crown(x-14+.08f*y,-120-.08f*x+y*(1-.33f*tuck));
        using var edge=Stroke(Color.FromArgb(27,25,38),7);
        using var silk=new SolidBrush(Color.FromArgb(10,9,15));
        using var top=new GraphicsPath();
        top.AddBezier(H(-57,0),H(-55,-33),H(-66,-73),H(-67,-93));
        top.AddBezier(H(-67,-93),H(-44,-106),H(34,-107),H(67,-92));
        top.AddLine(H(67,-92),H(56,0));
        top.CloseFigure();
        g.FillPath(silk,top);g.DrawPath(edge,top);
        g.FillPolygon(Brushes.White,new[]{H(-54,-30),H(54,-30),H(52,-9),H(-54,-9)});
        using var brim=new GraphicsPath();
        brim.AddBezier(H(-89,0),H(-80,-20),H(83,-20),H(89,0));
        brim.AddBezier(H(89,0),H(86,14),H(-83,14),H(-89,0));
        g.FillPath(silk,brim);g.DrawPath(edge,brim);
    }

    private void TravelerCharm(List<PointF> rim)
    {
        float show=1-Math.Clamp(pose.Flat+pose.Peek+pose.Dizzy,0,1);
        if(show<.03f)return;
        float side=pose.Has("outing")?0:Math.Clamp(pose.Side,0,1);
        int mid=80+(int)MathF.Round(9*side);
        var axis=Unit(V(rim[mid-3])-V(rim[mid+3]));
        var down=new Vector2(-axis.Y,axis.X);
        var center=V(rim[mid]);
        float drop=Math.Min(1-.3f*pose.Hang-.3f*side,Math.Clamp((982-center.Y)/84,0,1));
        if(drop<.1f)return;
        var state=ProtectPaws();
        PointF Q(float x,float y)=>P(center+axis*x*(1-.15f*pose.Hang-.23f*side)+down*(y*drop-.0011f*x*x));
        using var outline=Stroke(Fade(look.Line,show),5);
        using var pearl=new SolidBrush(Fade(Color.FromArgb(255,248,233),show));
        using var rose=new SolidBrush(Fade(Color.FromArgb(255,187,189),show));
        using var gold=new SolidBrush(Fade(Color.FromArgb(255,201,87),show));
        using var cord=Stroke(Fade(Color.FromArgb(162,28,49),show),9);
        for(int s=-1;s<=1;s+=2)
        {
            if(look.JadeBeads)
            {
                for(int k=1;k<=4;k++)
                {
                    var bead=Box(Q(s*(24+19*k),25-4*k),k==1?15:9,k==1?15:9);
                    g.FillEllipse(k==1?rose:pearl,bead);
                    g.DrawEllipse(outline,bead);
                }
                var pendant=new[]{Q(43*s,37),Q(62*s,75),Q(34*s,80)};
                g.FillPolygon(rose,pendant);g.DrawPolygon(outline,pendant);
            }
            else
            {
                g.DrawBezier(cord,Q(0,11),Q(88*s,-28),Q(82*s,66),Q(0,15));
                g.DrawLine(cord,Q(5*s,16),Q(52*s,71));
            }
        }
        var stone=new[]{Q(0,4),Q(21,33),Q(0,82),Q(-21,33)};
        g.FillPolygon(look.JadeBeads?pearl:gold,stone);
        g.DrawPolygon(outline,stone);
        g.FillPolygon(look.JadeBeads?rose:pearl,new[]{Q(0,16),Q(13,33),Q(0,62)});
        g.Restore(state);
    }

    private void TravelerTail(List<PointF> a,List<PointF> b,PointF[] shell)
    {
        var save=g.Save();
        using var clip=new GraphicsPath();
        clip.AddPolygon(shell);
        g.SetClip(clip,CombineMode.Intersect);
        if(look.JadeStreak)
        {
            var under=new List<PointF>(b);
            for(int k=b.Count-1;k>=0;k--)
                under.Add(Mix(b[k],a[k],.32f*MathF.Sin(MathF.PI*k/(b.Count-1))));
            using var jade=new SolidBrush(look.Mark);
            g.FillPolygon(jade,under.ToArray());
        }
        else
        {
            var start=Mix(a[Math.Max(0,a.Count-28)],b[Math.Max(0,b.Count-28)],.5f);
            var tip=Mix(a[^1],b[^1],.5f);
            if(Vector2.DistanceSquared(V(start),V(tip))>1)
            {
                using var shadow=new LinearGradientBrush(start,tip,Color.Transparent,look.StripeTip){WrapMode=WrapMode.TileFlipXY};
                var section=a.TakeLast(28).Concat(shell.Skip(a.Count).Take(shell.Length-a.Count-b.Count)).Concat(b.TakeLast(28).Reverse());
                g.FillPolygon(shadow,section.ToArray());
            }
        }
        g.Restore(save);
    }
}
