using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;
using CakePet.Core;
using static System.MathF;

namespace CakePet.Windows.CursorRig;

internal enum PairMotion { Scuffle, PawStrike }

internal sealed partial class CatSurface
{
    private void ScuffleSkin(bool showCuffs)
    {
        Tail(false);
        float a=pose.Arch;
        PointF F(int j,float x,float y)=>B(j,-3*x,3*y);
        // Draw the distant feet first. The belly and near wrists cover their roots.
        foreach(int foot in new[]{16,22})
        {
            var leg=new Contour(F(foot-1,-14,-21));
            leg.To(F(foot-1,-20,4),F(foot,-14-3*a,9),F(foot,1,9));
            leg.To(F(foot,14+2*a,9),F(foot,14+2*a,4),F(foot,13+2*a,-8));
            leg.To(F(foot-1,19,-5),F(foot-1,11,-36),leg.Points[0]);
            RestCoat(leg,foot);
            if(showCuffs&&foot==16)StrikeCuff(leg,foot);
        }
        var skin=new Contour(F(2,0,-48-5*a));
        skin.To(F(2,42,-48-5*a),F(1,43,-29),F(1,43,5));
        // Keep the toe thickness in the paw's local frame. A moving knee must
        // not pull the upper edge down onto the sole during the long stride.
        skin.To(F(1,43,30),F(19,21+6*a,7),F(19,4,8));
        skin.To(F(19,-3,9),F(19,-17-3*a,9),F(19,-13-4*a,3-4*a));
        var notch=Mix(F(18,-13,11),F(19,-3,-18),a);
        skin.To(F(19,-10-3*a,-1-7*a),Mix(F(18,-14,22),F(19,-6,-12),a),notch);
        skin.To(F(18,-28,4-7*a),F(12,32+10*a,10-4*a),F(12,11+9*a,17-2*a));
        skin.To(F(13,18+9*a,3-5*a),F(13,14+4*a,8),F(13,-1,8));
        skin.To(F(13,-11-3*a,8),F(13,-18-4*a,6),F(13,-12-6*a,-2));
        skin.To(F(13,-11-5*a,-6),F(12,-14-3*a,9),F(11,-13+9*a,-5+14*a));
        skin.To(F(3,-19,-32),F(2,-58,-48),skin.Points[0]);
        RestCoat(skin,13,19);
        if(showCuffs)StrikeCuff(skin,13);
        g.DrawBezier(line,notch,Mix(F(18,-13,5),Offset(notch,-1,-18),a),F(18,-10+2*a,-5),F(18,-4+3*a,-14));
    }

    private void ScuffleActor(JsonElement form,RolePackage? pack,bool overlay,bool showCuffs=false)
    {
        Layers(form,pack,-1);
        if(pose.Mode=="走路")Body();
        else ScuffleSkin(showCuffs);
        Layers(form,pack,0);
        Head();
        if(pose.Mode=="走路")Forelimbs();
        Layers(form,pack,1);
        if(overlay)Overlay();
    }

    private static float Ramp(float t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
    internal const int PairWidth=960, PairHeight=400;
    internal static unsafe void DrawPair(PairMotion motion,JsonElement form,int ms,bool overlay,RolePackage pack,byte[] buffer)
    {
        if(buffer.Length!=PairWidth*PairHeight*4)throw new ArgumentException("Invalid preview buffer",nameof(buffer));
        Array.Clear(buffer);
        fixed(byte* bytes=buffer)
        {
            using var bitmap=new Bitmap(PairWidth,PairHeight,PairWidth*4,PixelFormat.Format32bppPArgb,(IntPtr)bytes);
            using var g=Graphics.FromImage(bitmap);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;
            var look=CatLook.Read(form);
            using var pen=Stroke(look.Line,look.Stroke);
            using var fill=new SolidBrush(look.Fur);
            if(motion==PairMotion.PawStrike)
            {
                DrawPawStrike(g,pen,fill,look,form,pack,ms,overlay);
                return;
            }
            const int impact=CatPose.ScuffleImpact, exit=CatPose.ScuffleExit;
            float dash=Pow(Ramp((ms-3750)/750f),2);
            bool leaving=ms>=exit-200;
            int walkAge=ms-(exit-200);
            // Uncover the actors in the dust, then walk apart at a steady pace.
            float distance=leaving?136*Ramp(walkAge/500f)+.069f*walkAge:292-292*dash;
            if(ms>=impact-130&&ms<exit)DustBits(g,ms-impact,look.Line);
            for(int k=0;k<2;k++)
            {
                var pose=leaving?CatPose.ScuffleWalk(pack,walkAge+k*80):CatPose.Scuffle(ms,k==1);
                int side=k==0?-1:1, facing=leaving?side:-side;
                var cat=new CatSurface(g,pen,pose,form,look,fill,facing);
                var state=g.Save();
                if(ms<impact+95||ms>=exit-200)
                {
                    g.TranslateTransform(480+distance*side,285);
                    g.ScaleTransform(facing/CatPose.ScuffleScale,1/CatPose.ScuffleScale);
                    g.TranslateTransform(-500,leaving?-992:-CatPose.ScuffleFloor);
                    cat.ScuffleActor(form,pack,overlay);
                }
                else cat.Tussle(ms-impact,k,overlay);
                g.Restore(state);
            }
            if(ms>=impact-315&&ms<exit+650)Cloud(g,ms-impact,look.Line);
        }
    }
}
