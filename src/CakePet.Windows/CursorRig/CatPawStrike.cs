using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json;
using System.Numerics;
using CakePet.Core;
namespace CakePet.Windows.CursorRig;
internal sealed partial class CatSurface
{
    private PointF StrikePoint(int j,float x,float y)=>B(j,-3*x,-3*y);
    // Keep markings on the same anatomical wrist through the transition
    // between the shared crouch silhouette and the raised forelimbs.
    private bool StrikeHasCuff(int joint)=>look.Socks||joint==13&&(look.WrapPaw||look.GoldGuard);

    private void StrikeCuff(GraphicsPath mask,int joint)
    {
        var wrist=bones[joint].Translation;
        var along=Unit(wrist-bones[joint-1].Translation);
        var across=new Vector2(-along.Y,along.X);
        PointF Cuff(float x,float y)=>P(wrist+(across*x+along*y)*paw);
        if(look.Socks)WolfSock(mask,Cuff,1);
        if(joint!=13)return;
        if(look.GoldGuard)GoldGuard(mask,Cuff,1,-10);
        else if(look.WrapPaw)Wrap(mask,(x,y)=>Cuff(x,y-6),1);
    }

    private void StrikeCuff(Contour contour,int joint)
    {
        if(!StrikeHasCuff(joint))return;
        using var mask=new GraphicsPath();
        mask.AddPolygon(contour.Points.ToArray());
        StrikeCuff(mask,joint);
        Trace(contour.Points,line,0,contour.Points.Count-1);
    }

    private void StrikeArm(int j)
    {
        var root=bones[j].Translation;var mid=bones[j+1].Translation;
        var end=bones[j+2].Translation;
        var axis=Unit(end-root);
        Vector2 normal=new(-axis.Y,axis.X);
        PointF O(Vector2 from,float u,float v)=>P(from+3*(u*axis+v*normal));
        PointF A(float u,float v)=>O(root,u,v);
        PointF T(float u,float v)=>O(end,u*paw,v*paw);
        PointF M(float u,float v)=>O(mid,u,v);
        using var arm=new GraphicsPath();
        // Bring the shoulder seam back into the chest as the wrist crosses the face.
        float r=pose.Rearing;
        float upright=Math.Clamp(-axis.Y,0,1);

        float blend=j==11?Ramp((r-.14f)/.22f):0;
        // Two different profiles. The back paw presents a flat sole,
        // the near paw rolls from its narrow edge onto its padded tip.
        float sweep=Ramp((-axis.Y-.07f)/.64f);
        float palm=blend*(1-sweep);
        var top=Mix(A(-4,20),StrikePoint(11,-19-3*upright,-19+8*upright),blend);
        var bottom=Mix(A(-4,-21),StrikePoint(11,21-upright,21-25*upright-17*(1-r)),blend);
        if(j==14){
            arm.AddBezier(bottom,M(-14,-19),T(-7,-14),T(11,-12));
            arm.AddBezier(T(11,-12),T(17,-11),T(17,-7),T(16,-2));
            arm.AddBezier(T(16,-2),T(14,9),T(10,14),T(0,14));
            arm.AddBezier(T(0,14),T(-14,14),M(-13,19),top);
        }else{
            // Keep the two edges independent of elbow foreshortening.
            // A very shallow bend just behind the tip marks the wrist.
            var wrist=T(-9,-14+1.5f*sweep);
            var toe=T(16-1.5f*sweep,-2+4*palm);
            arm.AddBezier(bottom,M(-12,-18-palm),T(-23,-15.8f+1.5f*sweep),wrist);
            arm.AddBezier(wrist,T(2,-12.6f+1.5f*sweep),T(16-1.5f*sweep,-9+4*palm),toe);
            arm.AddBezier(toe,T(16-1.5f*sweep,9+4*palm),T(9,14+2*palm),T(0,14+2*palm));
            arm.AddBezier(T(0,14+2*palm),T(-14,14+2*palm),M(-1,19),top);
        }
        using var coat=(GraphicsPath)arm.Clone();
        // Close the fill inside the torso, but only ink the open contour.
        if(blend>.85f)coat.AddBezier(top,StrikePoint(11,8,-35),StrikePoint(11,40,-22),bottom);
        g.FillPath(fur,coat);
        if(look.TintedPaws)MintTip(arm,T(4+2*sweep,1));
        if(StrikeHasCuff(j+2))StrikeCuff(arm,j+2);
        g.DrawPath(line,arm);
    }
    private void StrikeSkin(JsonElement form,RolePackage pack)
    {
        float r=pose.Rearing;
        Layers(form,pack,-1);
        Tail(false);
        var h=new Contour(StrikePoint(20,-17,5));
        h.To(StrikePoint(21,-22,-4),StrikePoint(22,-16,-9),StrikePoint(22,1,-9));
        h.To(StrikePoint(22,18,-9),StrikePoint(22,20,-3),StrikePoint(22,14,9));
        h.To(StrikePoint(21,14,6),StrikePoint(21,10,28),h.Points[0]);
        RestCoat(h,22);
        StrikeArm(14);
        var c=new Contour(StrikePoint(2,0,53-9*r));
        c.To(StrikePoint(2,42,53-19*r),StrikePoint(1,43,29),StrikePoint(1,43,-5));
        c.To(StrikePoint(1,43,-30),StrikePoint(19,27,-7),StrikePoint(19,4,-8));
        c.To(StrikePoint(19,-3,-9),StrikePoint(19,-20,-9),StrikePoint(19,-17,1));
        var notch=StrikePoint(19,-3,18+16*r);
        c.To(StrikePoint(19,-13,10),StrikePoint(19,-6,12+12*r),notch);
        c.To(StrikePoint(18,-28,4-5*r),StrikePoint(3,-34,-44),StrikePoint(3,-39,-2));
        c.To(StrikePoint(3,-42,21),StrikePoint(3,-13,42),StrikePoint(3,6,42));
        c.To(StrikePoint(3,20,43),StrikePoint(2,-27,53),c.Points[0]);
        RestCoat(c,19);
        g.DrawBezier(line,notch,Offset(notch,7*r,-18),StrikePoint(18,-10-7*r,5+8*r),StrikePoint(18,-4-10*r,14+10*r));
        if(r<.44f) StrikeArm(11);
        Layers(form,pack,0);
        Head();
        if(r>=.44f){StrikeMarks(true); StrikeArm(11); StrikeMarks(false);}
        Layers(form,pack,1);
    }

    // Animate the leading and trailing tips of an ink stroke separately.
    // Each arc is paid out along the wrist path then erased from its tail.
    private void StrikeMarks(bool lift)
    {
        int time=(int)pose.Elapsed;
        int t=time-(time<8125?7500:8250);
        if(t < -85 || t>610) return;
        void Flick(int start,int peak,int stop,float width,PointF a,PointF b,PointF c,PointF d)
        {
            if(t<=start||t>=stop)return;
            float front=1-MathF.Pow(1-Math.Clamp((float)(t-start)/(peak-start),0,1),2);
            float back=Ramp((t-peak+20f)/(stop-peak+20));
            if(front-back<.17f)return;
            Vector2 F(float u)
            {
                float v=1-u;
                return v*v*v*V(a)+3*v*v*u*V(b)+3*u*u*v*V(c)+u*u*u*V(d);
            }
            var path=new PointF[34];
            for(int i=0;i<17;i++){
                float z=i/16f,u=back+(front-back)*z;
                var axis=Unit(F(u+.01f)-F(u-.01f));
                float thick=width*1.5f*MathF.Sqrt((front-back)*4*z*(1-z))*(.67f+.56f*z);
                Vector2 n=new(-axis.Y*thick,axis.X*thick);
                path[i]=P(F(u)+n);path[33-i]=P(F(u)-n);
            }
            using var ink=new SolidBrush(look.Line);
            g.FillPolygon(ink,path);
        }
        PointF S(float x,float y)=>StrikePoint(5,x,y);
        PointF W(float x,float y)=>StrikePoint(13,x,y);
        // Upstroke, open at both ends, with a short companion flick.
        PointF L(float x,float y)=>StrikePoint(16,x,y);
        if(lift){
            Flick(-31,32,124,2.85f,L(16,21),L(33,40),L(46,47),L(66,55));
            Flick(-26,34,121,2.25f,L(-23,-6),L(-25,-23),L(-10,-27),L(17,-21));
            return;
        }
        // The forearm sweeps out from the temple, leaving the eyes clear.
        Flick(174,299,411,2.55f,S(81,31),S(52,34),S(17,27),S(-12,13));
        Flick(222,321,390,1.9f,S(37,39),S(26,39),S(16,36),S(5,32));
        // Contact ripples stay beyond the paw's outer contour.
        Flick(414,490,596,2.65f,W(-26,48),W(-25,39),W(-20,32),W(-14,27));
        Flick(430,510,585,2.25f,W(-12,49),W(-13,44),W(-11,39),W(-8,36));
    }

    private static void DrawPawStrike(Graphics g,Pen pen,SolidBrush fill,CatLook look,
        JsonElement form,RolePackage pack,int ms,bool overlay)
    {
        float dash=Ramp((ms-3750)/750f);
        float spacing=161+182*(1-dash*dash);
        // Fit the reviewed 1240-wide scene to the shared editor viewport.
        const float scale=1.15f*PairWidth/1240;
        void Actor(CatPose pose,int dir)
        {
            var cat=new CatSurface(g,pen,pose,form,look,fill,dir);
            var state=g.Save();
            g.TranslateTransform(PairWidth*.5f-dir*spacing*scale,PairHeight*.75f);
            g.ScaleTransform(dir*scale/CatPose.ScuffleScale,scale/CatPose.ScuffleScale);
            g.TranslateTransform(-pose.Joint(0).X,-CatPose.ScuffleFloor);
            if(pose.Rearing>0)cat.StrikeSkin(form,pack);
            else cat.ScuffleActor(form,pack,false,showCuffs:true);
            if(overlay)cat.Overlay();
            g.Restore(state);
        }
        Actor(CatPose.PawBrace(ms),1);
        Actor(CatPose.PawStrike(ms),-1);
    }
}
