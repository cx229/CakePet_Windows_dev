using System.Numerics;
namespace CakePet.Core;
public sealed partial class CatPose
{
    public const int PawStrikeLength=9500;
    public float Rearing {get;private set;}
    public static CatPose PawStrike(int ms)
    {
        float E(float a,float b,float t){float f=Math.Clamp((t-a)/(b-a),0,1);return f*f*(3-2*f);}
        float R(float a,float b)=>E(a,b,ms);
        var p=Scuffle(Math.Min(ms,4500),false);
        p.Mode="猫猫拳";p.Elapsed=ms;
        if(ms<=4500)return p;
        // Work in projected, left-facing cat space, y up from the contact line.
        var v=new Vector2[Count];
        v[0]=new(155,78);
        for(int k=1;k<Count;k++)v[k]=v[Parent(k)]-new Vector2(p.local[k].X,p.local[k].Y)/ScuffleScale;
        void Pull(int j,float x,float y,float blend)=>v[j]=Vector2.Lerp(v[j],new(x,y),blend);
        float stand=R(8980,9310);
        float rear=p.Rearing=R(7360,7560)*(1-R(8910,9120));
        float settle=R(4500,4690);
        float anticip=R(7210,7360)*(1-R(7360,7450));
        float bob=settle*(1-rear)*(1-stand)*(1.2f*MathF.Sin((ms-4500)*MathF.Tau/1320)-4*anticip);
        p.Challenge=1-R(9170,9260);
        p.Arch=1-stand;
        var rest=Scuffle(0,false);
        Span<Vector2> end=stackalloc Vector2[Count];end[0]=v[0];
        for(int k=1;k<Count;k++)end[k]=end[Parent(k)]-new Vector2(rest.local[k].X,rest.local[k].Y)/ScuffleScale;
        for(int k=1;k<23;k++){
            v[k]=Vector2.Lerp(v[k],end[k],stand);
            if(k<=5)v[k].Y+=bob;
        }
        // Wind-up, crossing the eyes, contact, and follow-through. Return on
        // a folded path under the jaw so the backswing isn't a third strike.
        int a=ms-7500;
        float fold=E(540,648,a)*(1-E(648,796,a));
        float first=E(155,315,a)*(1-E(570,765,a));
        float down=E(320,490,a)*(1-E(575,698,a));
        float second=E(905,1065,a);
        float hit=E(1070,1240,a);
        float contact=down+hit;
        float reach=first+second;
        float kick=MathF.Sin(MathF.PI*contact);
        // The elbow follows through after the tip stops. Let the trailing
        // arm drop a little on each tap and recover as the wrist recoils.
        float rebound=E(490,550,a)*(1-E(550,640,a))+E(1240,1300,a)*(1-E(1300,1420,a));
        float press=E(425,505,a)*(1-E(505,612,a))+E(1175,1255,a)*(1-E(1255,1362,a));
        float tilt=1.8f*contact-2.3f*kick;
        Pull(1,166,61+tilt,rear);
        Pull(2,138,78+tilt,rear);
        Pull(3,91-4*contact,108+tilt,rear);
        Pull(4,86,129+tilt,rear);
        Pull(5,73-5*contact,160+tilt,rear);
        Pull(17,171,61,rear); Pull(18,168,35,rear);Pull(19,156,9,rear);
        Pull(20,184,57,rear); Pull(21,182,32,rear);Pull(22,187,10,rear);
        Pull(14,92,104+tilt,rear);
        Pull(15,55,82+tilt-3*contact,rear);
        Pull(16,15-2*press,73+tilt-5*contact+2*rebound,rear);
        var tip=Vector2.Lerp(new(110,159),new(53,147),reach);
        tip.Y+=11*MathF.Sin(reach*MathF.PI);
        tip=Vector2.Lerp(tip,new(17,104),contact);
        tip.X-=9*kick;
        tip.X+=4*rebound;
        tip.Y+=4.5f*rebound;
        tip=Vector2.Lerp(tip,new(61,112),fold);
        Pull(11,110-9*contact,101+tilt,rear);
        var elbow=Vector2.Lerp(new(116,128),new(89,121),reach);
        elbow=Vector2.Lerp(elbow,new(61,105-5*press),contact);
        elbow=Vector2.Lerp(elbow,new(94,94),fold);
        Pull(12,elbow.X,elbow.Y+tilt,rear);
        Pull(13,tip.X,tip.Y+tilt,rear);
        if(ms<7550){
            float arc=4*rear*(1-rear);
            v[13].X-=42*arc;v[12].X-=16*arc;v[16].X-=16*arc;
        }
        else if(ms>8900){
            float arc=4*rear*(1-rear);v[13].X-=22*arc;v[16].X-=6*arc;
        }
        // Reach over the remaining face-off gap without sliding the planted feet.
        float lean=(E(240,490,a)*(1-E(524,700,a))+E(990,1240,a)*(1-E(1285,1440,a)))*rear;
        v[2].X-=6*lean;
        v[3].X-=16*lean;
        v[4].X-=17*lean;
        v[5].X-=17*lean;
        v[11].X-=19*lean;
        v[12].X-=24*lean;
        v[13]-=new Vector2(30,6)*lean;
        v[14].X-=12*lean;
        v[15].X-=3*lean;
        // Fixed-length curved chain. The root turns first, the tip follows it.
        Vector2 tail=new(198-15*rear,95-30*rear+bob);
        float q=ms-4500;
        for(int i=0;i<=6;i++){
            float f=i/6f;
            float t=q-65*f;
            float high=1-E(600,800,t)+E(1050,1270,t)-E(1840,2040,t)+E(2310,2530,t);
            float wind=.02f*MathF.Sin(q*.007f-1.3f*f);
            float slope=-.26f+.85f*f+(.38f+.62f*f)*high+wind;
            slope+=(-.54f+1.15f*f+.06f*MathF.Sin(q*.012f-1.9f*f)-slope)*R(7380+80*f,7590+80*f);
            if(i>0)tail+=new Vector2(MathF.Cos(slope),MathF.Sin(slope))*(18.8f+1.8f*high*(1-rear));
            v[23+i]=Vector2.Lerp(v[23+i],tail,settle);
            v[23+i]=Vector2.Lerp(v[23+i],end[23+i]+new Vector2(0,-26*f*R(8830,9070)*(1-R(9070,9400))),R(8890,9120));
        }
        for(int j=1;j<Count;j++){
            if(j>=6&&j<=10)continue;
            Vector2 d=(v[Parent(j)]-v[j])*ScuffleScale;
            p.local[j]=new(d.X,d.Y,0);
        }
        p.local[5].Z=(20.2f-3*rear+2*contact*rear)*(1-stand);
        return p;
    }

    private static readonly EyeExpression GuardEyes=new("squeeze","squeeze","auto",1.09f,.70f,1,0,0,0,0,0,1,1);
    public static CatPose PawBrace(int ms)
    {
        // The drawings coincide through frame 29. Sample the same motor
        // up to that point and use the last facing pose as the brace key.
        if(ms<7140)return PawStrike(ms);
        var p=PawStrike(7140);
        p.Elapsed=ms;
        // Reserve room on the tail side of the rig bounds for the extended low sweep.
        p.local[0].X+=90;
        float Ease(float start,float finish,float delay=0){
            float f=Math.Clamp((ms-delay-start)/(finish-start),0f,1f);
            return f*f*(3f-2f*f);
        }
        float Tap(float lag=0){
            float Beat(float at)=>Ease(at-78,at+35,lag)*(1-Ease(at+107,at+265,lag));
            return Beat(7990)+Beat(8740);
        }
        float brace=Ease(7140,7340);
        float rise=Ease(8890,9260);
        float crouch=brace*(1-rise);
        float impact=Tap();
        var idle=Scuffle(0,false);
        Span<Vector2> v=stackalloc Vector2[Count];
        Span<Vector2> rest=stackalloc Vector2[Count];
        rest[0]=v[0]=new(155,78);
        static Vector2 Part(Vector3 a)=>new(-a.X/ScuffleScale,-a.Y/ScuffleScale);
        for(int k=1;k<Count;k++){
            v[k]=v[Parent(k)]+Part(p.local[k]);
            rest[k]=rest[Parent(k)]+Part(idle.local[k]);
        }
        // Foot anchors stay on the floor while the back sinks one contour
        // width. The head stays level until the two contact keys.
        for(int k=1;k<23;k++)v[k]=Vector2.Lerp(v[k],rest[k],rise);
        v[1]+=new Vector2(2,-15)*crouch;
        v[2]+=new Vector2(0,-16)*crouch;
        v[3]+=new Vector2(0,-7*crouch-3*impact);
        v[4]+=new Vector2(0,-2*crouch-6*impact);
        v[5]+=new Vector2(1.3f*impact,-8*impact-6*rise*(1-rise)*4);
        for(int shoulder=11;shoulder<=20;shoulder+=3){
            bool front=shoulder<17;
            v[shoulder].Y-=(front?7:14)*crouch;
            v[shoulder+1]+=new Vector2(front?3:2,front?-2:-6)*crouch;
        }
        for(int j=23;j<=29;j++){
            float f=(j-23)/6f;
            float lower=Ease(7140,7300,64*f);
            float lift=Ease(8910,9280,50*f);
            float y=77-34*f-12*MathF.Sin(MathF.PI*f)-8*Tap(45*f);
            Vector2 low=new(194+126*f-5*f*impact,y);
            v[j]=Vector2.Lerp(Vector2.Lerp(v[j],low,lower),rest[j],lift);
        }
        for(int k=1;k<Count;k++){
            if(k>=6&&k<=10)continue;
            Vector2 diff=(v[Parent(k)]-v[k])*ScuffleScale;
            p.local[k]=new(diff,0);
        }
        p.local[5].Z=20.2f*(1-Ease(8960,9280));
        p.Arch=1-rise;
        if(ms>=7250){
            p.Challenge=0;
            if(ms<9250)p.Eyes=GuardEyes;
        }
        return p;
    }
}
