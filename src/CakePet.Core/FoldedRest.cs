using System.Numerics;

namespace CakePet.Core;

public sealed partial class CatPose
{
    public bool FoldedRest=>RestStyle is "loaf" or "coil" or "flop";

    // The wrists and ankles belong to the support plane, even when tucked
    // out of sight. Let the ribcage move between them and the head.
    private CatPose FoldOnFloor(string style,float t)
    {
        bool coil=style=="coil",flop=style=="flop";
        float phase=(t+(coil?1450:0))%(flop?5000:6000);
        float breath=MathF.Sin(MathF.Tau*phase/(flop?5000:3000));
        float nod=Pulse(phase,760,1880,3260);
        float ear=flop?Pulse(phase,1250,1460,2120):Pulse(phase,3280,3410,3720);
        float tip=flop?Pulse(phase,3130,3480,4270):Pulse(phase,3690,4110,4780);
        var face=style switch
        {
            "loaf"=>new HeadGesture(.21f,-.22f-.1f*nod,0,.32f),
            "coil"=>new HeadGesture(-.77f,-.28f-.08f*nod,0,.46f),
            _=>new HeadGesture(0,-.16f,0,.9f+.1f*nod)
        };
        var q=TurnHead(face);
        q.RestAmount=1;q.RestStyle=style;q.Breath=breath;
        q.shape[0]=flop?.58f+.1f*nod+.42f*Pulse(phase,2520,2810,3230):1;
        q.shape[5]=coil?1:0;
        q.shape[6]=flop?.9f-.035f*nod:.97f;
        q.local[6].Z-=ear*11+2*breath;
        q.local[7].Z+=3*breath+5*nod;
        switch(style)
        {
            case "loaf":
            {
                var hip=new Vector2(386,826);
                var chest=new Vector2(565,830-6*breath);
                var head=new Vector2(587,714-5*breath+12*nod);
                q.RestChain(hip,new(464,792-9*breath),chest,head,1.6f*nod);
                q.RestLimb(11,chest,new(490,821),new(451,922),new(525,943));
                q.RestLimb(14,chest,new(627,822),new(678,918),new(608,943));
                q.RestLimb(17,hip,new(330,842),new(300,911),new(386,942));
                q.RestLimb(20,hip,new(420,849),new(443,909),new(474,930));
                q.RestPlume(new(-43,4),[151,144,158,180,198,221],42,16*tip);
                break;
            }
            case "coil":
            {
                // The spine arcs up the back, across the shoulders, then
                // in toward the tucked hind feet. The tail cradles the jaw.
                var hip=new Vector2(360,755);
                var chest=new Vector2(581,709-4*breath);
                var head=new Vector2(597-9*nod,741+10*nod-2*breath);
                q.RestChain(hip,new(442,704-9*breath),chest,head,19+2*nod);
                q.RestLimb(11,chest,new(521,763),new(504,864),new(434,894));
                q.RestLimb(14,chest,new(631,769),new(675,873),new(595,914));
                q.RestLimb(17,hip,new(313,786),new(357,845),new(410,891));
                q.RestLimb(20,hip,new(411,787),new(421,868),new(502,909));
                q.RestPlume(new(-103,-12),[94,58,28,5,-7,-23],79,0);
                // The lower arc stays planted while the tuft nuzzles the cheek.
                q.local[27].Z-=3*tip;
                q.local[28].Z-=4*tip-2*nod;
                break;
            }
            default:
            {
                var hip=new Vector2(517,813);
                var chest=new Vector2(546,879+5*nod);
                var head=new Vector2(547,850+6*nod);
                q.RestChain(hip,new(509,877-7*breath+12*nod),chest,head,0);
                q.RestLimb(11,chest,new(435,855),new(362,916),new(269,949));
                q.RestLimb(14,chest,new(655,855),new(730,916),new(825,949));
                q.RestLimb(17,hip,new(408,825),new(307,863),new(370,921));
                q.RestLimb(20,hip,new(623,826),new(733,863),new(685,921));
                q.RestPlume(new(-98,25),[168,155,150,162,179,183],55,8*tip-1.5f*nod);
                break;
            }
        }
        return q;
    }
}
