using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;
using static System.MathF;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    // Coordinates of the shared dust cloud. Wrist, elbow and shoulder stay in
    // the same moving space as the rim that hides the proximal part of each arm.
    private static PointF DustOrigin(float s)=>new(480+13*Sin(17*s),199+5*Sin(23*s));
    private void Tussle(int ms,int actor,bool overlay)
    {
        float s=ms*.001f;
        var center=DustOrigin(s);
        g.TranslateTransform(center.X,center.Y);
        // The tail uses the same seven links, fur markings and tip as the walk.
        float swing=(ms-(actor==0?430:1120))/460f;
        if(swing>0&&swing<1)
        {
            var saved=g.Save();
            g.ScaleTransform(actor==0?-1:1,1);
            g.RotateTransform(-12-24*Sin(swing*PI));
            g.TranslateTransform(96*Sin(PI*swing),0);
            g.ScaleTransform(1/3f,1/3f);
            g.TranslateTransform(-500,-500);
            bones[1].Translation=new(507,500);
            for(int j=0;j<=6;j++)
            {
                float u=j/6f;
                bones[23+j].Translation=new(500+357*u,500-85*u*Sin(5*swing-2*u));
            }
            Tail(false);
            if(overlay)Overlay(true);
            g.Restore(saved);
        }
        for(int n=0;n<4;n++)
        {
            int shoulder=11+n*3;
            float beat=s*1.78f+actor*.5f+n*.25f;
            float f=beat-Floor(beat);
            if(f>.42f)continue;
            float wave=Sin(PI*f/.43f)*Ramp((ms-95)/100f)*Ramp((1900-ms)/140f);
            float angle=n*PI/2+actor*.55f+.45f+1.57f*Floor(beat)+1.85f*f+.24f*Sin(6*s+n);
            var axis=new Vector2(Cos(angle),Sin(angle));
            var across=new Vector2(-axis.Y,axis.X);
            float radius=1/Sqrt(axis.X*axis.X/(152*152)+axis.Y*axis.Y/(103*103));
            float length=radius-63+wave*(112+8*Sin(8*s+n));
            var wrist=axis*length;
            var elbow=axis*(length-48)+across*(10+15*Cos(7*f));
            var root=axis*(length-113)-across*4;
            bones[shoulder].Translation=root;
            bones[shoulder+1].Translation=elbow;
            bones[shoulder+2].Translation=wrist;
            var outwards=Unit(wrist-elbow);
            var normal=new Vector2(-outwards.Y,outwards.X);
            PointF W(float x,float y)=>P(wrist+(normal*x+outwards*y)*paw);
            PointF E(float x)=>P(elbow+across*x);
            using var limb=new GraphicsPath();
            limb.AddBezier(P(root-across*16),E(-20),W(-11,-27),W(-18,-5));
            limb.AddBezier(W(-18,-5),W(-25,19),W(15,30),W(17,1));
            limb.AddBezier(W(17,1),W(18,-19),E(22),P(root+across*16));
            limb.CloseFigure();
            g.FillPath(fur,limb);
            if(look.TintedPaws)
            {
                var save=g.Save();g.SetClip(limb,CombineMode.Intersect);
                using var tip=new SolidBrush(look.PawColor);
                g.FillEllipse(tip,Box(W(0,5),24*paw,24*paw));g.Restore(save);
            }
            using var edge=Stroke(look.Line,look.Stroke/3f);g.DrawPath(edge,limb);
            if(look.Pads&&(n+actor)%2==0)
            {
                using var pad=new SolidBrush(look.Pad);
                g.FillEllipse(pad,Box(W(0,-5),7.5f*paw,7*paw));
                for(int j=-1;j<=1;j++)g.FillEllipse(pad,Box(W(j*8,8-3*j*j),3.2f*paw,3.2f*paw));
            }
            if(overlay)
            {
                using var skeleton=Stroke(Color.DeepSkyBlue,2);
                g.DrawLines(skeleton,new[]{At(shoulder),At(shoulder+1),At(shoulder+2)});
                g.FillEllipse(Brushes.Gold,Box(W(0,0),3,3));
            }
        }
    }

    private static void Cloud(Graphics g,int ms,Color ink)
    {
        float t=ms*.001f;
        var core=DustOrigin(t);
        g.TranslateTransform(core.X,core.Y);
        float swell=Ramp((ms+315)/145f)*(1-Ramp((ms-2110)/350f));
        // Hide the rig switch completely at both contacts.
        swell*=1+.23f*(1-Ramp((ms-65)/185f))+.26f*Ramp((ms-1640)/250f)*(1-Ramp((ms-1940)/145f));
        using var outline=Stroke(ink,3.5f);
        using var white=new SolidBrush(Color.FromArgb(255,255,253));
        // A single closed scalloped contour prevents internal seams when the lobes move.
        if(swell>.001f)
        {
            var saved=g.Save();
            g.ScaleTransform(swell,swell);

            const int count=12;
            float phase=.055f*Sin(16*t);
            PointF Rim(float index,float d=0)
            {
                float b=Tau*index/count+phase+.062f*Sin(3*Tau*index/count+.65f);
                float r=d+6*Sin(index*Tau*5/count+15*t);
                return new((141+r)*Cos(b),(88+r)*Sin(b));
            }
            using var cloud=new GraphicsPath();
            for(int i=0;i<count;i++)
            {
                float h=42+10*Sin(12*t+Tau*5*i/count);
                cloud.AddBezier(Rim(i),Rim(i+.03f,h),Rim(i+.96f,h),Rim(i+1));
            }
            cloud.CloseFigure();
            g.FillPath(white,cloud);
            g.DrawPath(outline,cloud);
            // A couple of short ink strokes, independent of the outer silhouette.
            using var curl=Stroke(ink,2.55f);
            float x=8*Sin(16*t),y=6*Cos(21*t);
            g.DrawBezier(curl,-87+x,-10+y,-96+x,-33+y,-74+x,-46+y,-57+x,-39+y);
            g.DrawBezier(curl,55-x,44-y,74-x,48-y,88-x,32-y,86-x,17-y);
            g.Restore(saved);
        }
    }

    private static void DustBits(Graphics g,int ms,Color ink)
    {
        var state=g.Save();
        float t=ms*.001f;
        var core=DustOrigin(t);
        g.TranslateTransform(core.X,core.Y);
        using var white=new SolidBrush(Color.White);
        // Small independent puffs and short impact ticks, with no text or damage marks.
        for(int i=0;i<9;i++)
        {
            float cycle=1.65f*(t+.13f)-i*.113f;
            if(cycle<0||ms>2050)continue;
            float f=cycle-Floor(cycle);
            float a=Tau*i/9+Floor(cycle)*.46f;
            var p=new PointF((178+58*f)*Cos(a),(120+34*f)*Sin(a));
            float r=(11+i%4)*Sin(f*PI)*Ramp((2050-ms)/320f);
            if(r<.8f)continue;
            using var tick=Stroke(ink,Min(r*.5f,2.8f));
            if(i%3==1&&ms<1990)
            {
                for(int k=0;k<2;k++)
                {
                    float b=a+.11f*k;
                    g.DrawLine(tick,(172+32*f)*Cos(b),(124+17*f)*Sin(b),
                        (172+32*f+2.3f*r)*Cos(b),(124+17*f+2.3f*r)*Sin(b));
                }
            }
            else
            {
                g.FillEllipse(white,Box(p,r,r*.94f));g.DrawEllipse(tick,Box(p,r,r*.94f));
            }
        }
        g.Restore(state);
    }
}
