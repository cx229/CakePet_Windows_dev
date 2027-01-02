using System.Numerics;
using System.Text.Json;

namespace CakePet.Core;

// Preview clip in cat/1 space. The two actors share a clock, never mutable joints.
public sealed partial class CatPose
{
    public const int ScuffleLength=8650;
    public const int ScuffleImpact=4500;
    public const int ScuffleExit=6600;
    public const float ScuffleScale=3.0f;
    public const float ScuffleFloor=842;
    public float Challenge { get; private set; }
    public float Arch { get; private set; }

    // Near front, far front, near hind, far hind. X measured from the nose,
    // Y up from the contact line. Four push-off keys after the three tail cycles.
    private static readonly Vector2[][] ChargeFeet=[
        [new(69,8),new(89,8),new(167,8),new(194,9)],
        [new(68,8),new(89,9),new(167,8),new(207,10)],
        [new(75,8),new(101,10),new(180,8),new(213,11)],
        [new(71,8),new(94,9),new(154,8),new(195,9)],
        [new(79,8),new(101,9),new(161,8),new(201,8)]
    ];

    // Scrubbing the preview must select the same walk pose going both ways.
    // Use the pack's normal walk keys and motor, with the midpoint of each delay.
    private static readonly Lazy<CatPose[]> StockWalk=new(()=>
    {
        using var stream=typeof(CatPose).Assembly.GetManifestResourceStream("CakePet.CatRig")!;
        using var model=JsonDocument.Parse(stream);
        var poses=model.RootElement.GetProperty("poses");
        return Enumerable.Range(1,3).Select(i=>Read(poses.GetProperty($"走路·{i}"))).ToArray();
    });

    public static CatPose ScuffleWalk(RolePackage? pack,int elapsed)
    {
        static int Duration(Frame f)=>Math.Max(20,f.Delay.Min+(f.Delay.Max-f.Delay.Min)/2);
        CatPose Sample(CatPose key,int duration,int age)=>
            new CatTransition().Sample(key,"走路",duration,age,elapsed,true,elapsed)!.Timed("走路",elapsed);
        if(pack!=null&&pack.Modes.TryGetValue("走路",out var walk)&&walk.Frames.Count>0&&
            walk.Frames.All(f=>pack.CatAt(f) is {HasBody:true}))
        {
            long age=elapsed%walk.Frames.Sum(f=>(long)Duration(f));
            foreach(var frame in walk.Frames)
            {
                int duration=Duration(frame);
                if(age<duration)return Sample(pack.CatAt(frame)!,duration,(int)age);
                age-=duration;
            }
        }
        return Sample(StockWalk.Value[elapsed/80%3],80,elapsed%80);
    }

    public static CatPose Scuffle(int ms,bool second)
    {
        var p=new CatPose { Mode="打成一团",Elapsed=ms };
        static float Ease(float n){n=Math.Clamp(n,0,1);return n*n*(3-2*n);}
        static float Mix(float a,float b,float k)=>a+(b-a)*k;
        int t=ms-(second?75:0);
        float arch=p.Arch=Ease((t-1350)/150f)*(1-Ease((ms-6080)/300f));
        p.Challenge=Ease((t-215)/60f)*(1-Ease((ms-6100)/250f));
        p.shape[6]=1;p.shape[8]=1;
        float dash=Math.Clamp((ms-3750)/187.5f,0,4);
        int key=Math.Min((int)dash,3);
        float u=Ease(dash-key);
        float lift=3*MathF.Sin(dash*MathF.PI/2);
        // Map the measured screen targets to parent-relative rig coordinates.
        Span<Vector2> xy=stackalloc Vector2[Count];
        xy[0]=new(155,78);
        xy[1]=new(167+8*arch,76+lift+arch*6);
        xy[2]=new(145,83+lift+arch*9);
        xy[3]=new(103,69+lift-arch*8);
        xy[4]=new(93,80+lift-arch*9);
        xy[5]=new(67+2*arch,88+lift-11*arch);
        for(int l=0;l<4;l++)
        {
            int j=11+3*l;
            bool front=l<2,near=(l&1)==0;
            var hold=new Vector2(l switch{0=>64,1=>99,2=>151,_=>192},9);
            var step=Vector2.Lerp(ChargeFeet[key][l],ChargeFeet[key+1][l],u);
            xy[j+2]=Vector2.Lerp(hold,step,arch);
            xy[j]=new(front?(near?91:100):(near?183:196),front?64+lift:79+lift);
            xy[j+1]=Vector2.Lerp(xy[j],xy[j+2],.57f)+new Vector2(front?6:-6+14*arch,0);
        }
        float idlePhase=t*MathF.Tau/800;
        float cycle=(ms-1500-(second?30:0))*MathF.Tau/750;
        for(int k=0;k<=6;k++)
        {
            float f=k/6f;
            float phase=cycle+.55f*(1-f);
            float whip=-MathF.Sin(phase)*.86f+MathF.Cos(phase)*.18f-.18f;
            float rise=Mix(10*MathF.Sin(idlePhase-f*1.2f),
                whip*52+20+Ease((ms-4190)/310f)*49,arch);
            xy[23+k]=new(191+f*(99-13*MathF.Abs(rise)/65)+arch*7,
                96+lift-17*f-9*MathF.Sin(f*MathF.PI)+rise*f*f);
        }
        for(int i=0;i<Count;i++)
        {
            Vector2 v=i==0?xy[0]:xy[i]-xy[Parent(i)];
            p.local[i]=new Vector3(i==0?500:-v.X*ScuffleScale,
                (i==0?ScuffleFloor:0)-v.Y*ScuffleScale,0);
        }
        p.local[5].Z=20.2f*arch;
        p.local[6]=new(-119,-119,0);p.local[7]=new(118,-119,0);
        p.local[8]=new(-61,31,0);p.local[9]=new(104,31,0);p.local[10]=new(22,109,0);
        return p;
    }
}
