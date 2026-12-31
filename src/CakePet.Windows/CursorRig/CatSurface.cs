using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Text.Json;
using CakePet.Core;

namespace CakePet.Windows.CursorRig;

// One procedural surface in bone space for every cat/1 motion. All control
// points (including the ear tips and the tail spline) follow the same FK pass.
internal sealed class CatSurface
{
    private readonly Matrix3x2[] bones=new Matrix3x2[CatPose.Count];
    private readonly CatPose pose;
    private readonly Graphics g;
    private readonly Pen line;
    private readonly float paw;
    private static readonly Color Ink=Color.FromArgb(21,23,28);
    private static readonly Color Paper=Color.White;
    private static Pen Stroke(Color color,float width)=>new(color,width)
        {LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
    private static PointF P(Vector2 v)=>new(v.X,v.Y);
    private PointF At(int j,float x=0,float y=0)=>P(Vector2.Transform(new Vector2(x,y),bones[j]));
    private static RectangleF Box(PointF point,float rx,float ry)=>new(point.X-rx,point.Y-ry,rx*2,ry*2);
    private static PointF Offset(PointF p,float x,float y)=>new(p.X+x,p.Y+y);

    private CatSurface(Graphics g,Pen line,CatPose pose,JsonElement form)
    {
        this.g=g;this.line=line;this.pose=pose;
        float Size(string name)=>form.ValueKind==JsonValueKind.Object && form.TryGetProperty(name,out var value)
            && value.ValueKind==JsonValueKind.Number && value.TryGetSingle(out float n) && float.IsFinite(n)
            ? Math.Clamp(n,.65f,1.35f) : 1;
        paw=Size("pawSize");
        for(int i=0;i<bones.Length;i++)
        {
            var v=pose.Joint(i);
            if(i is 8 or 9)v.X*=Size("eyeSpacing");
            if(i>=24)v.X*=Size("tailLength");
            float scale=i switch
            {
                5=>Size("headSize"),6 or 7=>Size("earSize"),8 or 9=>Size("eyeSize"),_=>1
            };
            var m=Matrix3x2.CreateScale(scale,scale*(i==5?pose.Squash:1))*
                Matrix3x2.CreateRotation(v.Z*MathF.PI/180)*Matrix3x2.CreateTranslation(v.X,v.Y);
            bones[i]=i==0?m:m*bones[CatPose.Parent(i)];
            if(i>=24)ConstrainTail(i);
        }
    }

    // A sweep between two in-bounds poses may take the tip below the floor.
    // Slide each link along the boundary before solving its child. Smooth the
    // choice of direction near a perpendicular impact to avoid a sudden flip.
    private void ConstrainTail(int index)
    {
        Vector2 start=bones[index-1].Translation;
        Vector2 end=bones[index].Translation;
        if(end.X is >=60 and <=940 && end.Y is >=60 and <=940)return;
        Vector2 step=end-start;
        float length2=step.LengthSquared();
        float Slide(float normal,float tangent)
        {
            float available=MathF.Sqrt(Math.Max(0,length2-normal*normal));
            float excess=Math.Max(0,available-MathF.Abs(tangent));
            return tangent+excess*MathF.Tanh(tangent/12);
        }
        if(end.Y is <60 or >940)
        {
            end.Y=Math.Clamp(end.Y,60,940);
            end.X=start.X+Slide(end.Y-start.Y,step.X);
        }
        else
        {
            end.X=Math.Clamp(end.X,60,940);
            end.Y=start.Y+Slide(end.X-start.X,step.Y);
        }
        bones[index].Translation=Vector2.Clamp(end,new Vector2(60),new Vector2(940));
    }

    public static unsafe byte[] Draw(CatPose pose,JsonElement form,int side,int facing,bool overlay=false)
    {
        var buffer=new byte[checked(side*side*4)];
        fixed(byte* ptr=buffer)
        {
            using var bitmap=new Bitmap(side,side,side*4,PixelFormat.Format32bppPArgb,(IntPtr)ptr);
            using var graphics=Graphics.FromImage(bitmap);
            using var pen=Stroke(Ink,11);
            graphics.SmoothingMode=SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode=PixelOffsetMode.Half;
            float scale=side/1000f;
            using var view=new Matrix(facing<0?-scale:scale,0,0,scale,facing<0?side:0,0);
            graphics.Transform=view;
            var cat=new CatSurface(graphics,pen,pose,form);
            if(pose.Effect=="food")cat.Fish(new PointF(500,500),42,1);
            else
            {
                cat.Body();cat.Head();cat.Props();
                if(overlay)cat.Overlay();
            }
        }
        return buffer;
    }

    private void Body()
    {
        PointF[] tail=Enumerable.Range(23,7).Select(i=>At(i)).ToArray();
        void Tail(PointF[] curve,float depth)
        {
            using var border=Stroke(Color.FromArgb((int)(255*Math.Clamp(depth,0,1)),Ink),116);
            using var fill=Stroke(Paper,94);
            g.DrawCurve(border,curve,.46f);
            g.DrawCurve(fill,curve,.46f);
        }
        Tail(tail,1);
        // Overlapping radial envelopes: outline the union first and then fill
        // the same geometry. No seams at the shoulders, hips or neck.
        void Envelope(Color color,float margin)
        {
            using var fill=new SolidBrush(color);
            using var torso=Stroke(color,220+margin);
            using var neck=Stroke(color,156+margin);
            g.DrawCurve(torso,new PointF[]{At(1),At(2),At(3)});
            g.DrawCurve(neck,new PointF[]{At(3),At(4),At(5)});
            g.FillEllipse(fill,Box(At(1),152+margin/2+pose.Fur*13,111+margin/2));
            g.FillEllipse(fill,Box(At(3),131+margin/2+pose.Fur*12,96+margin/2));
            for(int j=11;j<=20;j+=3)
            {
                using var leg=Stroke(color,(j>=17?112:92)+margin);
                g.DrawCurve(leg,new PointF[]{At(j),At(j+1),At(j+2)},.28f);
                g.FillEllipse(fill,Box(At(j+2),53*paw+margin/2,42*paw+margin/2));
            }
        }
        Envelope(Ink,22);Envelope(Paper,0);
        using var seam=Stroke(Color.FromArgb(46,54,66),7);
        foreach(int j in new[]{13,16})
            g.DrawBezier(seam,At(j,-46,-20),At(j,-52,10),At(j,-30,34),At(j,6,32));
        // The tail base stays behind the pelvis. Only its distal section
        // wraps forward over the paws as it curls into the sitting pose.
        if(pose.TailFront>.01f)
        {
            // Reveal the distal section progressively, always at the same girth.
            var clip=g.Save();
            var tip=tail[^1];
            float reach=320*pose.TailFront;
            using var region=new GraphicsPath();
            region.AddEllipse(Box(tip,reach,reach));
            g.SetClip(region,CombineMode.Intersect);
            Tail(tail[2..],pose.TailFront);
            g.Restore(clip);
        }
    }

    private void Head()
    {
        // The same closed Bezier cage joins both ears to the cheeks.
        var path=new GraphicsPath();
        using(path)
        {
            var l=At(6,59,-8);var r=At(7,-59,-8);
            path.AddBezier(l,At(5,-37,-138),At(5,37,-138),r);
            path.AddBezier(r,At(7,-12,-107),At(7,25,-107),At(7,47,4));
            path.AddBezier(At(7,47,4),At(5,209,-28),At(5,229,90),At(5,149,125));
            path.AddBezier(At(5,149,125),At(5,93,151),At(5,-93,151),At(5,-149,125));
            path.AddBezier(At(5,-149,125),At(5,-229,90),At(5,-209,-28),At(6,-47,4));
            path.AddBezier(At(6,-47,4),At(6,-25,-107),At(6,12,-107),l);
            path.CloseFigure();
            if(pose.Fur>.02f)
            {
                path.Flatten(null,1.65f);
                var center=At(5);var target=new List<PointF>();
                var points=path.PathPoints;
                for(int k=0;k<points.Length;k++)
                {
                    var a=points[k];var b=points[(k+1)%points.Length];
                    var d=new Vector2(b.X-a.X,b.Y-a.Y);
                    int count=Math.Max(1,(int)(d.Length()/20));
                    for(int step=0;step<count;step++)
                    {
                        var p=new Vector2(a.X,a.Y)+d*(step/(float)count);
                        var radial=p-new Vector2(center.X,center.Y);
                        target.Add(P(p));
                        if(radial.LengthSquared()>1)
                            target.Add(P(p+d*(.46f/count)+Vector2.Normalize(radial)*pose.Fur*20));
                    }
                }
                path.Reset();path.AddPolygon(target.ToArray());
            }
            g.FillPath(Brushes.White,path);g.DrawPath(line,path);
        }
        using var detail=Stroke(Color.FromArgb(59,61,66),6);
        g.DrawLine(detail,At(6,-14,-10),At(6,-9,-32));
        g.DrawLine(detail,At(7,14,-10),At(7,9,-32));
        for(int j=8;j<=9;j++)Eye(j);
        if(pose.Mouth>.01f)
        {
            float h=58*pose.Mouth;
            using var mouth=new GraphicsPath();
            mouth.AddBezier(At(10,-41,-18),At(10,-34,h),At(10,34,h),At(10,41,-18));
            mouth.CloseFigure();g.FillPath(Brushes.White,mouth);g.DrawPath(line,mouth);
        }
    }

    private void Eye(int j)
    {
        var state=g.Save();
        var m=bones[j];
        using var transform=new Matrix(m.M11,m.M12,m.M21,m.M22,m.M31,m.M32);
        g.MultiplyTransform(transform,MatrixOrder.Prepend);
        if(pose.Dizzy>.5f)
        {
            PointF[] swirl=new PointF[44];
            for(int i=0;i<swirl.Length;i++)
            {
                float angle=i*.25f,r=2+1.25f*i;
                swirl[i]=new PointF(r*MathF.Cos(angle),r*MathF.Sin(angle));
            }
            g.DrawLines(line,swirl);
        }
        else
        {
            float open=Math.Max(0,1-pose.Blink);
            if(open<.12f)
            {
                using var shut=Stroke(Ink,18);
                g.DrawBezier(shut,-48,0,-12,6-10*pose.Anger,12,6-10*pose.Anger,48,0);
            }
            else
            {
                float h=68*open;
                g.FillEllipse(Brushes.White,-55,-h,110,h*2);
                g.DrawEllipse(line,-55,-h,110,h*2);
                g.FillEllipse(Brushes.Black,-34+14*pose.Gaze,(-42-13*pose.Gaze)*open,68,84*open);
            }
        }
        g.Restore(state);
    }

    private void Fish(PointF point,float degrees,float scale)
    {
        var state=g.Save();
        g.TranslateTransform(point.X,point.Y);g.RotateTransform(degrees);g.ScaleTransform(scale,scale);
        PointF[] fin=[new(-110,0),new(-247,-75),new(-219,0),new(-247,75)];
        g.FillPolygon(Brushes.White,fin);g.DrawPolygon(line,fin);
        g.FillEllipse(Brushes.White,-158,-67,405,134);g.DrawEllipse(line,-158,-67,405,134);
        g.FillEllipse(Brushes.Black,129,-23,32,36);
        g.Restore(state);
    }
    private void Props()
    {
        float t=pose.Phase;
        var head=At(5);
        using var fine=Stroke(Ink,7);
        switch(pose.Effect)
        {
            case "wait":
                for(int j=0;j<8;j++)
                {
                    float a=j*MathF.PI/4;
                    var c=At(6,-8,-4);
                    using var spoke=Stroke(Color.FromArgb(45+(j+8-(int)(8*t))%8*30,29,33,39),21);
                    g.DrawLine(spoke,Offset(c,40*MathF.Cos(a),40*MathF.Sin(a)),Offset(c,77*MathF.Cos(a),77*MathF.Sin(a)));
                }
                break;
            case "pat":
                var hand=At(5,223*t-112,-149);
                for(int j=0;j<3;j++)
                {
                    var box=Box(Offset(hand,36*j-36,9*Math.Abs(j-1)),51,39);
                    g.FillEllipse(Brushes.White,box);g.DrawEllipse(line,box);
                }
                g.DrawArc(fine,Box(Offset(hand,0,38),99,62),188,116);
                break;
            case "joy":
                for(int j=0;j<4;j++)
                {
                    float a=.5f+j*MathF.PI/2+t*.58f;
                    var c=Offset(head,327*MathF.Cos(a),258*MathF.Sin(a));
                    float r=23+11*MathF.Sin(7*t+j);
                    g.DrawLine(fine,Offset(c,-r,0),Offset(c,r,0));
                    g.DrawLine(fine,Offset(c,0,-r),Offset(c,0,r));
                }
                break;
            case "shake":
                for(int j=0;j<3;j++)g.DrawArc(fine,Box(Offset(head,0,j*27),265+j*9,42),j%2==0?5:100,74);
                break;
            case "feed":
                Fish(Offset(At(10),286-216*t,-309+224*t),131,.46f);break;
            case "catch":
                Fish(Offset(At(10),13,55-35*t),-111,.32f);break;
            case "roll":
            case "wind":
                for(int j=0;j<6;j++)
                {
                    var center=At(0);
                    float start=360*t+j*60;
                    g.DrawArc(fine,Box(center,359,359),start,32);
                    if(pose.Effect=="wind")
                    {
                        using var gust=Stroke(Color.FromArgb(135,66,70,77),16);
                        g.DrawArc(gust,Box(center,321,321),start+6,45);
                        g.DrawArc(fine,Box(center,388,388),start-9,17);
                    }
                }
                break;
            case "out":
                // Broken carton flaps and a departure sign in the same illustration style.
                for(int j=0;j<7;j++)
                {
                    float a=j*.84f;
                    var c=Offset(head,293*MathF.Cos(a),276*MathF.Sin(a));
                    PointF[] shard=[c,Offset(c,57,-26),Offset(c,46,30)];
                    g.FillPolygon(Brushes.BurlyWood,shard);g.DrawPolygon(fine,shard);
                }
                using(var font=new Font("Microsoft YaHei",71,FontStyle.Bold,GraphicsUnit.Pixel))
                {
                    var state=g.Save();
                    using var world=g.Transform;
                    if(world.Elements[0]<0){g.TranslateTransform(1000,0);g.ScaleTransform(-1,1);}
                    g.FillRectangle(Brushes.White,106,816,788,123);
                    g.DrawString("酥已离家出走！",font,Brushes.Black,218,826);
                    g.Restore(state);
                }
                break;
        }
    }

    private void Overlay()
    {
        using var link=Stroke(Color.FromArgb(220,0,145,192),6);
        using var dot=new SolidBrush(Color.FromArgb(255,101,48));
        for(int i=1;i<bones.Length;i++)g.DrawLine(link,At(CatPose.Parent(i)),At(i));
        for(int i=0;i<bones.Length;i++)
        {
            g.FillEllipse(dot,Box(At(i),9,9));
            g.DrawEllipse(Pens.White,Box(At(i),9,9));
        }
    }
}
