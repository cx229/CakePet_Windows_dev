using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private void RestTail(float length)
    {
        float w=pose.RestAmount;
        if(w<=0)return;
        Vector2[] guide=pose.RestStyle switch
        {
            "coil"=>[new(271,733),new(248,805),new(272,875),new(346,922),new(439,936),new(521,929),new(606,899)],
            "loaf"=>[new(302,832),new(295,889),new(349,925),new(420,935),new(495,937),new(570,934),new(637,925)],
            "stretch"=>[new(253,651),new(208,598),new(178,524),new(169,442),new(186,372),new(234,330),new(292,336)],
            "flop"=>[new(383,859),new(315,868),new(249,873),new(188,867),new(133,836),new(103,791),new(110,734)],
            "sprawl"=>[new(311,870),new(260,879),new(213,895),new(172,917),new(134,926),new(100,920),new(68,904)],
            _=>[new(318,851),new(243,872),new(174,897),new(117,891),new(83,849),new(80,793),new(104,741)]
        };
        float t=pose.ComicTime%6400;
        float flick=t<560?MathF.Sin(t*MathF.PI/280)*MathF.Sin(t*MathF.PI/560):0;
        for(int i=0;i<=6;i++)
        {
            float u=i/6f;
            var target=guide[i];
            target.X+=(target.X-guide[0].X)*(length-1)*.42f;
            target.Y+=u*u*(flick*14+pose.Breath*4);
            if(pose.RestStyle=="stretch")target.X+=28*u*u*pose.Breath;
            if(pose.RestStyle=="flop")target.Y+=166*u*u;
            target.X=Math.Clamp(target.X,79,922);
            target.Y=Math.Clamp(target.Y,75,933);
            ref var bone=ref bones[23+i];
            bone.Translation=Vector2.Lerp(bone.Translation,V(B(0,target.X-500,target.Y-802)),w);
            bone.Translation=Vector2.Clamp(bone.Translation,new Vector2(68),new Vector2(932));
        }
    }

    private void RestOutline(List<PointF> points)
    {
        string style=pose.RestStyle;
        float w=pose.RestAmount;
        if(w<=0)return;
        PointF C(float x,float y)=>B(0,x-500,y-802);
        float rise=9*pose.Breath;
        Contour edge;
        if(style=="stretch")
        {
            edge=new(C(341,543-rise));
            edge.To(C(472,543-rise),C(483,727),C(664,763));
            edge.To(C(779,794),C(794,905),C(732,933));
            edge.To(C(602,980),C(515,867),C(446,831),60);
            edge.To(C(421,861),C(416,974),C(367,981));
            edge.To(C(305,992),C(247,979),C(237,947));
            edge.To(C(218,865),C(130,546-rise),C(341,543-rise));
        }
        else
        {
            (float x,float rx,float top,float bottom)=style switch
            {
                "coil"=>(471,245,540,974),
                "loaf"=>(493,229,633,979),
                "sideNap"=>(474,277,674,980),
                "sprawl"=>(477,247,749,980),
                "flop"=>(498,221,720,982),
                _=>(483,258,670,980)
            };
            top-=rise;float mid=(top+bottom)*.5f;
            edge=new(C(x,top));
            edge.To(C(x+rx*.65f,top),C(x+rx,mid-79),C(x+rx,mid));
            edge.To(C(x+rx,mid+106),C(x+rx*.90f,bottom),C(x+rx*.53f,bottom-2));
            edge.To(C(x+rx*.21f,bottom+2),C(x-rx*.22f,bottom+2),C(x-rx*.55f,bottom-2),60);
            edge.To(C(x-rx*.86f,bottom),C(x-rx,mid+91),C(x-rx,mid+17));
            edge.To(C(x-rx,mid-64),C(x-rx*.86f,top+40),C(x-rx*.55f,top+17));
            edge.To(C(x-rx*.39f,top+4),C(x-rx*.21f,top),C(x,top));
        }
        Fit(points,edge,w);
    }

    // Each forepaw owns its sole and inner edge. In particular, the raised
    // paw must not move the seam or the ground contact of its partner.
    private void IndependentPaw(int joint,PointF root,float radius,float opacity,bool filled=true)
    {
        var tip=V(At(joint));
        var along=Unit(tip-V(root));
        var cross=new Vector2(along.Y,-along.X);
        float extent=Math.Max(radius,Vector2.Distance(tip,V(root)));
        float r=radius*paw;
        PointF Q(float x,float y)=>P(tip+cross*(x*r/40)+along*y);
        using var path=new GraphicsPath();
        path.AddBezier(Q(-47,-extent),Q(-43,-extent*.61f),Q(-41,-32),Q(-39,0));
        path.AddBezier(Q(-39,0),Q(-36,39),Q(30,43),Q(39,2));
        path.AddBezier(Q(39,2),Q(44,-25),Q(39,-extent*.63f),Q(46,-extent));
        using var body=new SolidBrush(Fade(look.Fur,opacity));
        using var pen=Stroke(Fade(Detail,opacity),9);
        if(filled)g.FillPath(body,path);
        if(look.Firefly)MintTip(path,Q(0,-12),opacity);
        else if(look.Wolf||look.FineStripes)WolfSock(path,Q,opacity,true);
        if(joint==13)
        {
            if(look.GoldGuard)GoldGuard(path,Q,opacity,-Math.Min(54,extent*.43f));
            else if(look.WrapPaw)Wrap(path,(x,y)=>Q(x,y-Math.Min(51,extent*.45f)),opacity,16);
        }
        g.DrawPath(pen,path);
    }

    private void SleepingPaws()
    {
        float w=pose.RestAmount;
        if(w<.01f||pose.RestStyle is "loaf" or "coil")return;
        foreach(int j in new[]{16,13})
        {
            bool left=j==13;
            if(pose.RestStyle=="cover"&&left)continue;
            PointF root=pose.RestStyle switch
            {
                "stretch"=>B(j,-188,left?-26:-43),
                "flop"=>B(j,left?114:-114,-49),
                "sprawl"=>B(j,-122,-24),
                "sideNap"=>B(j,60,-72),
                _=>B(j,0,-91)
            };
            IndependentPaw(j,root,44,w);
        }
        if(pose.RestStyle=="stretch")
        {
            using var ink=Stroke(Fade(Detail,w),9);
            g.DrawBezier(ink,B(19,26,-108),B(19,42,-67),B(19,30,16),B(19,61,28));
        }
    }

    private void YawningMouth()
    {
        float y=pose.Yawn;
        var c=At(10,0,-12-6*y);
        using var mouth=new GraphicsPath();
        PointF Q(float x,float dy)=>Offset(c,x*(.58f+.42f*y),dy*y);
        mouth.AddBezier(Q(-35,-9),Q(-43,-55),Q(43,-55),Q(35,-9));
        mouth.AddBezier(Q(35,-9),Q(32,62),Q(-32,62),Q(-35,-9));
        using var deep=new SolidBrush(Color.FromArgb(95,53,68));
        using var pink=new SolidBrush(Color.FromArgb(251,143,158));
        using var ink=Stroke(Black,8);
        g.FillPath(deep,mouth);
        if(y>.38f)
        {
            var state=g.Save();g.SetClip(mouth,CombineMode.Intersect);
            g.FillEllipse(pink,Box(Q(0,33),27,24*y));
            g.FillPolygon(Brushes.White,new[]{Q(-28,-34),Q(-11,-39),Q(-20,-17)});
            g.Restore(state);
        }
        g.DrawPath(ink,mouth);
    }
}
