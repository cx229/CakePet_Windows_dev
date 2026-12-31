using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;
using CakePet.Core;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    // Two smear exposures replace the facial features entirely.
    private void ShakeHead(PointF center,float phase)
    {
        float sign=phase<.5f?1:-1;
        PointF Q(float x,float y)=>Offset(center,sign*x,y);
        using var ink=Stroke(Black,11);
        using var light=Stroke(look.Fur,25);
        g.FillEllipse(fur,Box(center,210,112));
        for(int side=-1;side<=1;side+=2)
        {
            var peak=Q(116*side,-134);
            g.FillPolygon(fur,new PointF[]{Q(16*side,-91),peak,Q(182*side,-42)});
            g.DrawBezier(ink,Q(38*side,-105),Q(102*side,-130),peak,Q(152*side,-72));
        }
        for(int k=0;k<5;k++)
        {
            float y=-69+40*k;
            float dx=(k%2==0?1:-1)*(26+7*k);
            float w=202+39*MathF.Sin(k*2+phase);
            g.DrawBezier(light,Q(dx-w,y-28),Q(dx-w-28,y+12),Q(dx+w+32,y+17),Q(dx+w,y-22));
            g.DrawBezier(ink,Q(dx-w-14,y-21),Q(dx-w-21,y+5),Q(dx-w+8,y+6),Q(dx-w+64+k*9,y+9));
            g.DrawBezier(ink,Q(dx+w-75,y+8),Q(dx+w-16,y+6),Q(dx+w,y+2),Q(dx+w-9,y-23));
            if(k%2==1)g.DrawBezier(ink,Q(-49+dx,y+7),Q(-25+dx,y+12),Q(8+dx,y+12),Q(64+dx,y+8));
        }
        if(look.Yuan)
        {
            using var blush=new SolidBrush(look.Mark);
            using var mole=new SolidBrush(look.Pupil);
            for(int j=-1;j<=1;j+=2)g.FillEllipse(blush,Box(Q(113*j,50),43,21));
            g.FillEllipse(mole,Box(Offset(center,144+sign*12,39),6,6));
            using var cord=Stroke(Color.FromArgb(220,48,35),10);
            g.DrawBezier(cord,Q(-77,120),Q(-45,129),Q(35,133),Q(67,121));
            Bell(Q(-12,141),Vector2.UnitY,1);
        }
        g.DrawBezier(ink,Q(-108,102),Q(-24,133),Q(69,115),Q(97,106));
    }

    private void Fish(PointF point,float degrees,float scale)
    {
        var state=g.Save();
        g.TranslateTransform(point.X,point.Y);g.RotateTransform(degrees);g.ScaleTransform(scale,scale);
        if(look.Food=="糯米团")
        {
            GreenFish(scale,degrees);
            g.Restore(state);
            return;
        }
        if(look.SesameFood)
        {
            // The v1.12 prop already points down-right. Align the painted
            // axis and centre to the jaw-relative coordinates used by Fish.
            g.RotateTransform(-43);
            g.ScaleTransform(.76f,.76f);
            g.TranslateTransform(-478,-488);
            Original("Food.Sesame",false,true);
            g.Restore(state);
            return;
        }
        using var fishInk=Stroke(Black,line.Width/Math.Clamp(scale,.5f,1f));
        using var fish=new GraphicsPath();
        fish.AddBezier(-157,-9,-83,-74,167,-78,237,-17);
        fish.AddBezier(237,-17,276,32,124,57,22,49);
        fish.AddBezier(22,49,-62,46,-111,32,-157,11);
        fish.CloseFigure();g.FillPath(Brushes.White,fish);g.DrawPath(fishInk,fish);
        using var tail=new GraphicsPath();
        tail.AddBezier(-114,-14,-147,-37,-201,-48,-240,-67);
        tail.AddBezier(-240,-67,-244,-41,-216,-21,-218,1);
        tail.AddBezier(-218,1,-219,23,-249,49,-232,68);
        tail.AddLine(-232,68,-114,10);tail.CloseFigure();
        g.FillPath(Brushes.White,tail);g.DrawPath(fishInk,tail);
        using var fine=Stroke(Black,7);
        for(int j=-1;j<=1;j++)g.DrawLine(fine,-200,j*25,-169,j*12);
        g.FillEllipse(Brushes.Black,135,-22,43,23);
        g.Restore(state);
    }
    private void Pat(float t,Matrix3x2 m)
    {
        var state=g.Save();
        using var matrix=new Matrix(m.M11,m.M12,m.M21,m.M22,m.M31,m.M32);
        g.MultiplyTransform(matrix,MatrixOrder.Prepend);
        g.TranslateTransform(220*t-108,0);
        g.RotateTransform((t-.5f)*36);
        using var glove=new GraphicsPath();
        glove.AddBezier(-69,14,-81,-38,-50,-69,17,-61);
        glove.AddBezier(17,-61,51,-60,76,-30,67,-7);
        glove.AddBezier(67,-7,76,9,62,42,49,56);
        glove.AddBezier(49,56,13,69,-41,57,-46,34);
        glove.AddBezier(-46,34,-63,34,-69,22,-69,14);
        bool sesame=look.Still=="芝麻酥"&&pose.Peek>0;
        using var fabric=new SolidBrush(sesame?Color.FromArgb(68,66,66):Color.White);
        g.FillPath(fabric,glove);
        if(sesame)
        {
            var clip=g.Save();
            g.SetClip(glove,CombineMode.Intersect);
            using var trim=new SolidBrush(Color.FromArgb(222,164,40));
            g.FillEllipse(trim,-47,8,119,63);
            using var seam=Stroke(trim.Color,8);
            g.DrawBezier(seam,-41,-20,-17,-40,6,-45,35,-36);
            g.Restore(clip);
        }
        g.DrawPath(line,glove);
        using var pen=Stroke(Black,9);
        g.DrawBezier(pen,-42,32,-17,1,31,0,64,25);
        g.DrawBezier(pen,-43,6,-13,-19,36,-16,65,4);
        g.DrawLine(pen,17,-2,38,31);
        g.Restore(state);
    }

    // The original six wind frames include irregular gaps, wisps and secondary
    // strokes. Recolour their luminance without rotating a repeated pattern.
    private static readonly Dictionary<string,Bitmap> Art=new();
    private void Original(string key,bool tint,bool followFacing=false)
    {
        lock(Art)
        {
            if(!Art.TryGetValue(key,out var image))
            {
                using var stream=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet."+key)
                    ??throw new System.IO.InvalidDataException(key);
                using var source=new Bitmap(stream);
                Art[key]=image=new Bitmap(source,512,512);
            }
            var state=g.Save();
            using var world=g.Transform;
            if(!followFacing&&!tint&&world.Elements[0]<0){g.TranslateTransform(1000,0);g.ScaleTransform(-1,1);}
            using var attributes=new System.Drawing.Imaging.ImageAttributes();
            if(tint&&look.Fur.ToArgb()!=Color.White.ToArgb())
            {
                var color=look.Fur;
                var edge=color.GetBrightness()<.5f?Color.FromArgb(232,235,245):look.Line;
                var map=new System.Drawing.Imaging.ColorMatrix();
                map.Matrix00=(color.R-edge.R)/255f;map.Matrix11=(color.G-edge.G)/255f;map.Matrix22=(color.B-edge.B)/255f;
                map.Matrix40=edge.R/255f;map.Matrix41=edge.G/255f;map.Matrix42=edge.B/255f;
                attributes.SetColorMatrix(map);
            }
            g.DrawImage(image,new Rectangle(0,0,1000,1000),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attributes);
            g.Restore(state);
        }
    }

    private void DrawLayer(CatLayer layer)
    {
        float t=layer.Phase;
        var mount=Mount(layer.Mount);
        var head=P(mount.Translation);
        using var fine=Stroke(Black,8);
        switch(layer.Kind)
        {
            case "still": Original("Still."+look.Still,false);break;
            case "food":
                if(look.Milk){MilkJar(new PointF(500,285),1.08f,0);break;}
                if(look.SesameFood)Original("Food.Sesame",false,true);
                else Fish(head,42,1);
                break;
            case "wind": Original("Wind.roll-"+(1+(int)MathF.Round(t*6)%6),true);break;
            case "wait":
                if(Missed||Low){ReactionMark(head,t);break;}
                for(int j=0;j<8;j++)
                {
                    float a=j*MathF.PI/4;
                    var c=head;
                    using var spoke=Stroke(Color.FromArgb(45+(j+8-(int)(8*t))%8*30,
                        look.Fur.GetBrightness()<.55f?Color.White:Color.FromArgb(29,33,39)),21);
                    g.DrawLine(spoke,Offset(c,40*MathF.Cos(a),40*MathF.Sin(a)),Offset(c,77*MathF.Cos(a),77*MathF.Sin(a)));
                }
                break;
            case "pat":Pat(t,mount);break;
            case "joy":
                for(int j=0;j<4;j++)
                {
                    float a=.5f+j*MathF.PI/2+t*.58f;
                    var c=Offset(head,316*MathF.Cos(a),240*MathF.Sin(a));
                    float r=32+9*MathF.Sin(7*t+j);
                    if(j%2==0)
                    {
                        using var dark=Stroke(Detail,15);
                        using var white=Stroke(Paper,7);
                        foreach(var pen in new[]{dark,white})
                        {
                            g.DrawLine(pen,Offset(c,-r,3),Offset(c,r,-3));
                            g.DrawLine(pen,Offset(c,-5,-r*1.4f),Offset(c,5,r*1.4f));
                        }
                    }
                    else
                    {
                        var flower=new PointF[36];
                        for(int k=0;k<36;k++)
                        {
                            float w=MathF.PI*k/18,length=r*(1-.25f*MathF.Cos(w*4));
                            flower[k]=Offset(c,length*MathF.Cos(w),length*MathF.Sin(w));
                        }
                        using var petals=new SolidBrush(look.Still=="芝麻酥"
                            ?(j==1?Color.FromArgb(255,194,91):Color.FromArgb(142,36,45)):Color.FloralWhite);
                        g.FillClosedCurve(petals,flower);g.DrawClosedCurve(line,flower);
                    }
                }
                break;
            case "shake":
                ShakeHead(head,t);
                break;
            case "feed":
                if(look.Milk){SipMilk(head,t,false);break;}
                // Follow the moving mouth, occluding the nose of the fish as it enters.
                var saved=g.Save();
                if(t>.7f)g.SetClip(new RectangleF(-2000,-2000,4000,2000+head.Y+12),CombineMode.Intersect);
                float startX=look.SesameFood?Math.Min(282,839-head.X):282;
                // The original fish retains its size until its nose enters
                // the open mouth. Place its centre one half-length upstream.
                float biteX=look.SesameFood?108:38;
                float biteY=look.SesameFood?134:48;
                Fish(Offset(head,startX*(1-t)+biteX*t,(-320-193*pose.Peek)*(1-t)-biteY*t),
                    126,look.SesameFood?.80f:.74f-.22f*t*t);
                g.Restore(saved);
                break;
            case "catch":
                if(look.Milk){SipMilk(head,t,true);break;}
                // Keep the nose of the fish at the jaw. The tail stays low as
                // the head leans back, then swings free on the last pull.
                float angle=-99-14*t;
                float size=.51f;
                float axis=angle*MathF.PI/180;
                Fish(Offset(head,-204*size*MathF.Cos(axis),-204*size*MathF.Sin(axis)),angle,size);
                break;
            case "roll":
                for(int j=0;j<3;j++)
                {
                    float start=360*t+j*120+7;
                    g.DrawArc(line,Box(head,377,377),start,34);
                    g.DrawArc(fine,Box(head,400,400),start+5,23);
                    if(j==0)g.DrawArc(fine,Box(head,423,423),start+11,12);
                }
                break;
        }
    }
}
