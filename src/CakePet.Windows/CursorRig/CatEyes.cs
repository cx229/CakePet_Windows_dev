using System.Drawing;
using System.Drawing.Drawing2D;
using CakePet.Core;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    private string Expression(int joint,EyeExpression? spec)
    {
        string? eye=joint==8?spec?.Left:spec?.Right;
        if(eye=="wink")return joint==8?"normal":"closed";
        if(eye!=null&&eye!="auto")return eye;
        if(pose.Dizzy>.5f)return "spiral";
        if(pose.Has("wait")&&Low)return "sad";
        if(pose.Has("joy"))return "smile";
        if(look.EyeStyle=="yuan")return Missed?"sad":"yuan";
        return "auto";
    }
    private float OpenAmount(string style,EyeExpression? value)=>style switch
    {
        "auto"=>Math.Max(0,1-pose.Blink)*(value?.Open??1),
        "half"=>.43f*(value?.Open??1),
        "closed" or "smile" or "sad" or "yuan"=>0,
        _=>value?.Open??1
    };
    private static bool Natural(string type)=>type is "normal" or "auto" or "half" or "closed" or "smile" or "sad" or "yuan" or "up" or "down" or "left" or "right";
    private PointF OffsetEye(int joint,string style)=>new((pose.Eyes?.ForJoint(joint).X??0)+(style switch{"left"=>-24,"right"=>24,_=>0}),
        (pose.Eyes?.ForJoint(joint).Y??0)+(style switch{"up"=>-26,"down"=>26,_=>0}));

    private bool PaintExpression(int joint,string style,bool accent,ref float open)
    {
        var spec=pose.Eyes?.ForJoint(joint);
        float sign=joint==8?-1:1;
        bool yuan=look.EyeStyle=="yuan";
        float t=pose.EyeProgress;
        string old=t<1?Expression(joint,pose.PreviousEyes):style;
        if(t<1&&Natural(style)&&Natural(old))
            open=open*t+OpenAmount(old,pose.PreviousEyes?.ForJoint(joint))*(1-t);
        else if(t<1&&spec?.Transition=="smooth")g.ScaleTransform(1,.35f+.65f*t);
        if(Natural(style))
        {
            if(open>=.16f)return false;
            // Y coordinates in eye space. With a 90-unit chord the smile rises just 3 units.
            (float inner,float outer,float curve) Lid(string type)=>type switch
            {
                "smile"=>yuan?(2,0,-3):(1.5f,1.5f,-4),
                "sad"=>(-4,4,-1.4f),
                "yuan"=>(7,-7,0),
                _=>(0,0,0)
            };
            var a=Lid(old);var b=Lid(style);
            float inner=a.inner+(b.inner-a.inner)*t,outer=a.outer+(b.outer-a.outer)*t;
            float bend=a.curve+(b.curve-a.curve)*t-(spec?.Curve??0);
            float width=yuan?41:pose.Has("pat")?37:style=="sad"?40:style=="smile"?45:49;
            var start=new PointF(-sign*width,inner);var end=new PointF(sign*width,outer);
            var left=new PointF(-sign*width/3,(2*inner+outer)/3+bend);
            var right=new PointF(sign*width/3,(inner+2*outer)/3+bend);
            if(accent)EyeAccent(end,new(width*.7f,outer*.67f+inner*.33f+bend*.55f),
                new(width*.33f,outer*.5f+inner*.5f+bend*.75f),new(0,(outer+inner)/2+bend*.75f),14,28);
            using var lid=Stroke(look.Coffee?look.Line:look.Pupil,yuan?22:16);
            g.DrawBezier(lid,start,left,right,end);
            return true;
        }
        using var ink=Stroke(look.Line,15);
        using var dot=new SolidBrush(look.Pupil);
        if(style=="spiral")
        {
            var swirl=new PointF[42];
            for(int i=0;i<swirl.Length;i++)
            {
                float angle=i*.234f,r=4+1.41f*i;
                swirl[i]=new PointF(r*MathF.Cos(angle),1.04f*r*MathF.Sin(angle));
            }
            if(accent)EyeAccent(swirl[27],swirl[29],swirl[31],swirl[33],28,23);
            g.DrawLines(line,swirl);
            return true;
        }
        if(accent)EyeAccent(new(43,16),new(36,38),new(20,46),new(0,46),14,24);
        switch(style)
        {
            case "squeeze":g.DrawLines(ink,new PointF[]{new(sign*39,-33),new(-sign*36,0),new(sign*39,33)});break;
            case "cross":g.DrawLine(ink,-33,-33,33,33);g.DrawLine(ink,-33,33,33,-33);break;
            case "dot":g.FillEllipse(dot,-13,-13,26,26);break;
            case "angry":
                using(var path=new GraphicsPath())
                {
                    path.AddLine(-50*sign,-12,48*sign,-48);
                    path.AddBezier(48*sign,-48,68*sign,55,-48*sign,81,-50*sign,-12);
                    g.FillPath(Brushes.White,path);g.DrawPath(line,path);
                }
                break;
            case "heart":
                using(var heart=new GraphicsPath())
                {
                    heart.AddBezier(0,48,-95,-13,-29,-75,0,-29);
                    heart.AddBezier(0,-29,29,-75,95,-13,0,48);
                    g.FillPath(Brushes.HotPink,heart);g.DrawPath(line,heart);
                }
                break;
            case "star":
                PointF[] points=new PointF[10];
                for(int i=0;i<10;i++){float r=i%2==0?54:25;points[i]=new(r*MathF.Sin(i*MathF.PI/5),-r*MathF.Cos(i*MathF.PI/5));}
                g.FillPolygon(Brushes.Gold,points);g.DrawPolygon(line,points);break;
            default:
                g.FillEllipse(Brushes.White,-47,-47,94,94);g.DrawEllipse(line,-47,-47,94,94);
                if(style=="goofy")g.FillEllipse(dot,sign*15-18,sign*20-18,36,36);
                if(style=="tears")
                {
                    using var ring=Stroke(look.Line,7);
                    g.DrawEllipse(ring,-sign*14-12,-28,24,24);
                    float depth=spec?.Tears??1;
                    if(depth>0)
                    {
                        using var water=Stroke(Color.SkyBlue,11);
                        g.DrawBezier(water,-32,28,0,26-depth*12,12,23-depth*8,32,28);
                        g.DrawLine(water,sign*24,28,sign*24,28+depth*35);
                    }
                }
                break;
        }
        return true;
    }
}
