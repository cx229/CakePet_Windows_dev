using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private void RestTail(float length)
    {
        float w=pose.RestAmount;
        if(w<=0||pose.IsProneNap)return;
        Vector2[] guide=pose.RestStyle switch
        {
            "coil"=>[new(271,733),new(248,805),new(272,875),new(346,922),new(439,931),new(530,915),new(616,870)],
            "loaf"=>[new(302,832),new(295,889),new(349,925),new(420,935),new(495,937),new(570,934),new(637,925)],
            "stretch"=>[new(253,651),new(208,598),new(178,524),new(169,442),new(186,372),new(234,330),new(292,336)],
            "flop"=>[new(383,859),new(320,879),new(261,901),new(202,918),new(146,923),new(108,916),new(77,896)],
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

            target.X=Math.Clamp(target.X,79,922);
            target.Y=Math.Clamp(target.Y,75,933);
            if(pose.RestStyle=="stretch"&&w<.8f)
            {
                float v=1-w/.8f;
                target.Y+=253*u*v;
                target.X-=113*u*v;
            }
            ref var bone=ref bones[23+i];
            float follow=pose.RestStyle is "loaf" or "coil"?w:Math.Clamp((w-.21f)*1.32f,0,1);
            bone.Translation=Vector2.Lerp(bone.Translation,V(B(0,target.X-500,target.Y-802)),follow);
            bone.Translation=Vector2.Clamp(bone.Translation,new Vector2(68),new Vector2(932));
        }
    }

    private void RestOutline(List<PointF> points)
    {
        string style=pose.RestStyle;
        float w=pose.RestAmount;
        if(w<=0||pose.IsProneNap)return;
        PointF C(float x,float y)=>B(0,x-500,y-802);
        float rise=9*pose.Breath;
        Contour edge;
        if(style=="stretch")
        {
            edge=new(C(341,543-rise));
            edge.To(C(467,543-rise),C(468,699),C(646,730),19);
            edge.To(C(752,751),C(760,846),C(855,864),15);
            edge.To(C(907,872),C(929,929),C(872,934),10);
            edge.To(C(880,957),C(868,978),C(826,980),9);
            edge.To(C(656,983),C(566,955),C(476,848),24);
            edge.To(C(438,801),C(447,940),C(396,972),21);
            edge.To(C(356,997),C(254,984),C(237,947),22);
            edge.To(C(218,865),C(130,546-rise),C(341,543-rise),40);
        }
        else
        {
            (float x,float rx,float top,float bottom)=style switch
            {
                "coil"=>(462,238,534,952),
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
        if(joint==13&&pose.RestStyle=="cover")
            g.DrawBezier(pen,Q(-47,-extent),Q(-48,-extent-25),Q(41,-extent-35),Q(46,-extent));
    }

    private void SleepingPaws()
    {
        float w=pose.RestAmount;
        if(w<.01f||pose.IsProneNap||pose.RestStyle is "loaf" or "coil")return;
        if(pose.RestStyle=="stretch")
        {
            using var ink=Stroke(Fade(Detail,w*w),8);
            PointF Foot(float x,float y)=>B(13,x,y);
            var state=g.Save();
            using var shape=new GraphicsPath();
            shape.AddBezier(Foot(-191,-86),Foot(-90,-17),Foot(28,-56),Foot(32,-7));
            shape.AddBezier(Foot(32,-7),Foot(37,22),Foot(12,33),Foot(-18,31));
            shape.AddBezier(Foot(-18,31),Foot(-150,33),Foot(-184,9),Foot(-232,-20));
            if(w>.76f)
            {
                float strength=(w-.76f)/.24f;
                PointF Across(float x,float y)=>Foot(-78+y,-4+x);
                if(look.WrapPaw)Wrap(shape,Across,strength,17);
                else if(look.GoldGuard)GoldGuard(shape,Across,strength,-2);
                else if(look.Firefly)MintTip(shape,Foot(-12,1),strength);
                else if(look.FineStripes||look.Wolf)WolfSock(shape,Across,strength,true);
                g.DrawBezier(ink,Foot(-128,-39),Foot(-68,-17),Foot(23,-46),Foot(33,-13));
                g.DrawBezier(ink,B(19,26,-108),B(19,42,-67),B(19,30,16),B(19,61,28));
            }
            g.Restore(state);
            return;
        }
        foreach(int j in new[]{16,13})
        {
            bool left=j==13;
            if(pose.RestStyle=="cover"&&left)continue;
            PointF root=pose.RestStyle switch
            {
                "flop"=>B(j,left?114:-114,-49),
                "sprawl"=>B(j,-122,-24),
                "sideNap"=>B(j,60,-72),
                _=>B(j,0,-91)
            };
            IndependentPaw(j,root,44,w);
        }
    }

    private void NapPaws()
    {
        float w=pose.Flat;
        if(w<=0){RestingPaws(1);return;}
        float tuck=Math.Clamp(w*1.35f,0,1);
        PointF L(float x,float y)=>B(13,x*paw,y);
        PointF R(float x,float y)=>B(16,x*paw,y);
        PointF M(float x,float y)=>Mix(L(x,y),R(x,y),.5f);
        var join=M(0,15);
        // The far wrist is progressively hidden by the near shoulder.
        float far=1-tuck*tuck;
        float sink=68*tuck;
        // Shorten the visible part of the receding wrist as the chest turns.
        // Both sides still share the planted toe crease.
        using var pen=Stroke(Fade(Detail,far),9);
        using var sleeve=new GraphicsPath();
        sleeve.AddBezier(join,M(9,26),R(-19,29),R(0,29));
        sleeve.AddBezier(R(0,29),R(20,29),R(34,24),R(38,7));
        sleeve.AddBezier(R(38,7),R(45,-24),R(40,-84+sink*.65f),R(53,-120+sink));
        if(look.Firefly)
        {
            using var mask=(GraphicsPath)sleeve.Clone();
            mask.AddLine(R(53,-120+sink),M(-3,-132+sink));
            MintTip(mask,R(0,-16),far);
        }
        g.DrawPath(pen,sleeve);
        g.DrawBezier(pen,M(-2,-132+sink),M(0,-100+sink),M(-2,-23),join);
        g.DrawBezier(pen,L(0,29),L(19,29),M(-9,26),join);
        if(w<=.99f)NapWrist();
    }

    // One contour changes from the straight planted wrist to the inward
    // curl on the first crawl frame. Its uninked edge meets the chest.
    private void NapWrist()
    {
        float w=pose.Flat;
        PointF L(float x,float y)=>B(13,x*paw,y);
        PointF Q(float x,float y,float u,float v)=>Mix(L(x,y),L(u,v),w);
        var start=Q(-54,-125,48,-57);
        var end=Q(0,29,12,28);
        var toe=Q(-38,7,-11,0);
        using var edge=new GraphicsPath();
        edge.AddBezier(start,Q(-40,-84,20,-46),Q(-45,-24,-11,-23),toe);
        edge.AddBezier(toe,Q(-38,24,-12,13),Q(-20,29,-4,22),end);
        using var area=(GraphicsPath)edge.Clone();
        area.AddBezier(end,Q(30,29,53,28),Q(47,-12,55,-23),Q(47,-126,48,-57));
        using var paint=new SolidBrush(Fade(look.Fur,w));
        g.FillPath(paint,area);
        if(look.Firefly)MintTip(area,Q(0,-16,12,28));
        else if(look.Wolf||look.FineStripes)WolfSock(area,L,1,true);
        if(look.GoldGuard)GoldGuard(area,L,1,-78+64*w);
        else if(look.WrapPaw)Wrap(area,(x,y)=>L(x+30*w,y-62+53*w),1);
        using var ink=Stroke(Detail,10-2*w);
        g.DrawPath(ink,edge);
    }

    private void YawningMouth()
    {
        float y=pose.Yawn;
        var c=At(10,0,5+3*y);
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
