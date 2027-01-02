using System.Drawing;
namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private float Grip=>Math.Min(1,pose.Peek)*pose.LedgeGrip;

    // Keep the 140 samples of the regular head. The lowered ear roots are
    // skinned to their own joints, not to the ground or the paw anchors.
    private void FitGripFace(List<PointF> face)
    {
        PointF H(float x,float y)=>At(5,x,y);
        PointF L(float x,float y)=>At(6,x+123,y+119);
        PointF R(float x,float y)=>At(7,x-123,y+119);
        var start=H(-66,-134);
        var c=new Contour(start);
        c.To(H(-46,-149),H(-7,-158),H(9,-152));
        c.To(R(57,-242),R(95,-151),R(124,-115));
        c.To(H(193,-26),H(234,67),H(142,139));
        c.To(H(141,145),H(138,153),H(134,157),4);
        c.To(H(98,157),H(57,152),H(0,142),16);
        c.To(H(-75,134),H(-164,125),H(-206,72));
        c.To(H(-209,8),H(-205,-33),L(-183,-57));
        c.To(L(-225,-160),L(-171,-166),start);
        Fit(face,c,Grip);
    }
    private void GripInk(List<PointF> p,Pen fine)
    {
        Trace(p,line,0,20);Trace(p,line,21,40);Dot(p[41],5);Dot(p[42],4);
        Trace(p,line,44,64);
        Trace(p,line,120,140);
        using var side=Stroke(Fade(Black,Math.Min(1,Grip*2)),look.Stroke);
        Trace(p,side,100,120);
        using var crease=Stroke(Fade(Detail,Grip),8);
        PointF A(int j,float x,float y,float tx,float ty)=>Mix(At(j,x,y),At(j,tx,ty),Grip);
        g.DrawBezier(fine,A(6,8,-25,-41,-7),A(6,13,-20,-28,-2),A(6,18,-9,-18,3),A(6,20,1,-15,16));
        g.DrawLine(side,p[20],At(7,-90,-28));
        g.DrawLine(crease,At(7,-90,-28),At(7,-70,-24));
        g.DrawLine(side,p[120],At(6,-38,51));
        if(Grip<1)
        {
            using var ink=Stroke(Fade(Black,1-Grip),look.Stroke);
            Trace(p,ink,20,22);Trace(p,ink,40,44);Trace(p,ink,64,91);
            using var soft=Stroke(Fade(Detail,1-Grip),fine.Width);
            Trace(p,soft,96,113);

            g.DrawBezier(soft,At(7,-20,0),At(7,-18,-7),At(7,-17,-14),At(7,-11,-21));
        }
    }
    private void FitGripBody(List<PointF> body)
    {
        PointF R(float x,float y)=>B(0,x,y);
        var c=new Contour(R(50,-91));
        c.To(R(104,-122),R(183,-94),R(226,-67));
        c.To(R(294,-45),R(303,-9),R(289,0));
        c.To(R(189,0),R(20,0),R(-71,0),60);
        c.To(R(-70,-8),R(-65,-25),R(-55,-36));
        c.To(R(-41,-87),R(28,-91),R(50,-91));
        Fit(body,c,Grip);
    }
    private void GripTips()
    {
        float w=Math.Clamp((Grip-.48f)*1.93f,0,1);
        if(w<=0)return;
        using var ink=Stroke(Fade(Black,w),look.Stroke);
        using var seam=Stroke(Fade(Detail,w),8);
        using var coat=new SolidBrush(Fade(look.Fur,w));
        foreach(int i in new[]{13,16})
        {
            float k=paw*(i==13?1:.84f);
            PointF Finger(float x,float y)=>B(i,x*k,y*k*w+(At(0).Y-At(i).Y));
            using var tip=new System.Drawing.Drawing2D.GraphicsPath();
            tip.AddBezier(Finger(-53,-3),Finger(-4,-68),Finger(29,-68),Finger(50,-3));
            g.FillPath(coat,tip);
            if(look.WrapPaw&&i==13)Wrap(tip,(x,y)=>Finger(x,y-15),w,13);
            if(look.GoldGuard&&i==13)GoldGuard(tip,Finger,w,-20);
            g.DrawPath(seam,tip);
        }
        g.DrawLine(ink,B(0,-71,0),B(0,289,0));
        g.DrawLine(ink,B(0,-38,-3),B(0,-38,-42));
        g.DrawLine(ink,B(0,-14,-3),B(0,-14,-73));
        g.DrawLine(ink,B(0,357,-10),B(0,359,-69));
        g.DrawLine(ink,B(0,381,-7),B(0,381,-30));
    }
}
