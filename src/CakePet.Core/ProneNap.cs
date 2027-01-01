using System.Numerics;

namespace CakePet.Core;

public sealed partial class CatPose
{
    private CatPose? proneKey;
    internal CatPose WithProneKey(CatPose down)
    {
        var p=(CatPose)MemberwiseClone();
        if(down.HasBody&&down.Flat>.95f)p.proneKey=down;
        return p;
    }

    // The tucked wrists, hocks, chin and projected face are authored on the
    // first crawl key. Only the weight transfer and breathing are procedural.
    private CatPose ProneNap(float t,bool sustain,CatPose down)
    {
        static float Ease(float u)
        {
            u=Math.Clamp(u,0,1);
            return u*u*(3-2*u);
        }
        float Phase(float start,float end)=>Ease((t-start)/(end-start));
        float Hold(float start,float end,float wake,float finish)=>
            Phase(start,end)*(sustain?1:1-Phase(wake,finish));
        float turn=Hold(90,1030,10860,11750);
        float sweep=Hold(140,1380,10670,11890);
        float settle=Hold(460,1790,10420,11490);
        float chin=Hold(670,2030,10090,11280);
        float asleep=Hold(1560,2160,9910,10440);
        float eyes=Hold(610,1630,9750,10380);
        if(turn+sweep+settle+chin<=0)return this;
        var p=TargetCopy();
        p.RestStyle="proneNap";
        p.RestAmount=settle;
        p.Breath=MathF.Sin(MathF.Tau*((t-1870)%3540)/3540)*asleep;
        float inhale=p.Breath;
        float flick=Phase(4930,5050)-Phase(5050,5310);
        float lift=Phase(10080,10510)-Phase(10510,11110);
        if(sustain)lift=0;
        p.shape[0]=Math.Max(Blink,eyes);
        p.shape[6]=float.Lerp(Squash,down.Squash,chin)-.014f*asleep;
        p.shape[8]=p.shape[11]=settle;
        p.shape[13]=float.Lerp(Yaw,down.Yaw,turn);
        for(int i=1;i<=22;i++)
        {
            float weight=i switch {4 or 5=>chin,>=6 and <=10=>turn,_=>settle};
            p.local[i]=Vector3.Lerp(local[i],down.local[i],weight);
        }
        // The back rises on inhalation. Keep the sleeping jaw and soles on
        // the floor and uncouple the first waking head lift from the chest.
        p.local[2].Y-=10*inhale;
        p.local[3].Y+=10*inhale;
        p.local[5].Y-=4*asleep+24*lift;
        p.local[5].Z+=2.5f*(turn-chin)-2*lift;
        p.local[6].Z-=7*asleep+12*flick;
        p.local[7].Z+=6*asleep+2*inhale;
        p.local[8].Y+=10*asleep;
        p.local[9].Y+=10*asleep;
        p.local[10].Y+=6*asleep;
        p.NapTail(this,down,sweep,asleep,t);
        return p;
    }

    // Unwrap the tail from the hip outwards. Interpolate link directions,
    // not world positions: opposite-facing sections must not pass through zero.
    private void NapTail(CatPose sit,CatPose down,float sweep,float asleep,float t)
    {
        if(sweep<=0)return;
        float tap=MathF.Sin(MathF.PI*Math.Clamp((t%6800-3500)/980,0,1));
        float bend=0,rest=0,last=0;
        float drop=0,maxDrop=0;
        float mid=4*sweep*(1-sweep);
        local[23]=Vector3.Lerp(sit.local[23],down.local[23],sweep);
        for(int i=0;i<6;i++)
        {
            int j=23+i;
            float u=i/5f;
            bend+=sit.local[j].Z;
            rest+=down.local[j].Z;
            float f=Math.Clamp(sweep*1.45f-.45f*u,0,1);
            f=f*f*(3-2*f);
            float angle=float.Lerp(bend,rest+8,f)+asleep*u*u*(12*tap+2*Breath);
            local[j].Z=angle-last;
            last=angle;
            float length=float.Lerp(sit.local[j+1].X,down.local[j+1].X,sweep)*(1-.25f*mid);
            local[j+1]=new(length,0,0);
            drop+=length*MathF.Sin(angle*MathF.PI/180);
            maxDrop=Math.Max(maxDrop,drop);
        }
        local[23].Y-=Math.Max(0,local[0].Y+local[1].Y+local[23].Y+maxDrop-940)*Math.Min(1,sweep*9);
        shape[5]=1-sweep;
    }
}
