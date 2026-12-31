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
    private static readonly Color Ink=Color.FromArgb(4,5,7);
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
                5=>Size("headSize")*(1-.13f*pose.Dizzy),6 or 7=>Size("earSize"),8 or 9=>Size("eyeSize"),_=>1
            };
            var m=Matrix3x2.CreateScale(scale,scale*(i==5?pose.Squash:1))*
                Matrix3x2.CreateRotation(v.Z*MathF.PI/180)*Matrix3x2.CreateTranslation(v.X,v.Y);
            if(i==0)m=Matrix3x2.CreateScale(1-.52f*pose.Wind)*m;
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
                if(pose.Effect=="out")cat.Carton();
                cat.Body();cat.Head();cat.Props();
                if(overlay)cat.Overlay();
            }
        }
        return buffer;
    }

    // A closed cage of cubic spans. Keep the same sample order along every
    // contour so the breaks in the pen line travel with the material.
    private sealed class Contour(PointF start)
    {
        public readonly List<PointF> Points=[start];
        public void To(PointF a,PointF b,PointF c,int count=20)
        {
            var p=Points[^1];
            for(int i=1;i<=count;i++)
            {
                float t=i/(float)count;
                Points.Add(Mix(Mix(Mix(p,a,t),Mix(a,b,t),t),Mix(Mix(a,b,t),Mix(b,c,t),t),t));
            }
        }
    }
    private static PointF Mix(PointF a,PointF b,float t)=>new(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
    private static Vector2 V(PointF p)=>new(p.X,p.Y);
    private static Color Fade(Color ink,float t)=>Color.FromArgb((int)(255*Math.Clamp(t,0,1)),ink);
    private static readonly Color Detail=Color.FromArgb(42,52,68);
    private static readonly Color Black=Color.FromArgb(5,5,6);
    private PointF B(int j,float x,float y)=>P(bones[j].Translation+Vector2.TransformNormal(new Vector2(x,y),bones[0]));
    private void Trace(List<PointF> p,Pen pen,int first,int last)
    {
        if(last>first)g.DrawLines(pen,p.GetRange(first,last-first+1).ToArray());
    }
    private void Dot(PointF c,float r=5)
    {
        g.FillEllipse(Brushes.Black,Box(c,r,r*.93f));
    }
    private static Vector2 Unit(Vector2 v)=>v.LengthSquared()>.001f?Vector2.Normalize(v):Vector2.UnitX;

    // Displace the existing material normals. Tufts are uneven and clustered
    // along cheeks and flanks, leaving the forehead and chin readable.
    private void Ruff(List<PointF> p,float amount,bool head)
    {
        if(amount<=0)return;
        var original=p.ToArray();
        for(int i=1;i<p.Count-1;i++)
        {
            if(head && (i<19 || i>139 || i>=68 && i<=92))continue;
            if(!head && i>29 && i<original.Length-32)continue;
            var d=Unit(V(original[i+1])-V(original[i-1]));
            float wave=MathF.Sin(i*1.06f+.58f*MathF.Sin(i*.76f));
            float h=amount*(6+13*wave+4*MathF.Cos(i*1.14f));
            p[i]=Offset(p[i],d.Y*h,-d.X*h);
        }
    }

    private void Body()
    {
        float side=pose.Side,peek=pose.Peek,hang=pose.Hang,flat=pose.Flat,leap=pose.Reach,curl=pose.Dizzy;
        float upright=Math.Max(0,1-side-peek-hang-curl);
        Tail(false);

        // The spine carries the back. The free edges are weighted to the
        // pelvis, shoulder girdle and knees, including when the limbs fold.
        var top=B(2,4-25*peek,-147-27*side+14*flat+24*peek+30*hang);
        top=Mix(top,B(3,-170,-156),curl);
        var right=Mix(B(1,226,45),B(3,180,66),side+peek);
        right=Mix(right,B(1,183,3),hang);
        right=Mix(right,B(3,169,-179),curl);
        var lowerR=Mix(B(22,0,59),B(16,31,-23),side);
        lowerR=Mix(lowerR,B(16,56,42),flat);
        lowerR=Mix(lowerR,B(3,233,82),peek);
        lowerR=Mix(lowerR,B(1,75,136),hang);
        lowerR=Mix(lowerR,B(1,80,160),curl);
        var lowerL=Mix(B(19,9,60),B(19,-51,-26),side);
        lowerL=Mix(lowerL,B(19,-23,35),flat);
        lowerL=Mix(lowerL,B(1,-123,99),peek);
        lowerL=Mix(lowerL,B(19,35,54),hang);
        lowerL=Mix(lowerL,B(1,-193,24),curl);
        var left=B(1,-187+57*side+60*peek+35*hang,9+30*side+69*peek-29*hang);
        left=Mix(left,B(19,-59,-14),hang);
        left=Mix(left,B(1,-253,-136),curl);
        var c=new Contour(top);
        c.To(Mix(B(2,108+31*side,-144-32*side+15*flat),B(3,-51,-161),curl),
             Mix(Mix(B(1,225,-85),B(3,185,-122),side+peek),B(3,110,-330),curl),right);
        c.To(OffsetRoot(right,0,56-34*side+151*curl),OffsetRoot(lowerR,61-51*side+144*curl,0),lowerR);

        // The same lower contour is bound to all four paws. Each foot owns a
        // span and contracts back to the belly as the limb folds. No alpha
        // blending between different shapes, even on interrupted transitions.
        float step=Math.Max(0,side-flat);
        PointF Base(float t)
        {
            var p=Mix(lowerR,lowerL,t);
            return OffsetRoot(p,0,t*(1-t)*(17*upright+43*step+20*hang+155*curl));
        }
        int[] feet=[16,13,22,19];
        for(int k=0;k<4;k++)
        {
            int j=feet[k];
            float u=k*.25f;
            float weight=step+(k<2?peek:0);
            // Retract the far pair first as the chest turns, retaining the
            // near paws at full extension longer.
            if(k==0||k==2)weight*=1-.7f*hang;
            float width=(k==0?44:k==1?47:k==2?37:53)*paw;
            float lift=k==2?31:47;
            // As the chest turns toward the viewer, paws can overlap in projection.
            // Bound each projected pad to its share of the underside. Tangential
            // displacement comes from the joint, depth from its distance to the floor.
            var middle=Base(u+.125f);
            var offset=V(At(j))-V(middle);
            var axis=Unit(V(lowerR)-V(lowerL));
            var normal=new Vector2(-axis.Y,axis.X);
            float gap=Vector2.Distance(V(lowerL),V(lowerR))/8;
            float stride=Math.Clamp(Vector2.Dot(offset,axis),-.55f*gap,.55f*gap);
            float contact=Math.Clamp(Vector2.Dot(offset,normal),-6,23);
            float separate=1-Math.Clamp((step-.70f)/.30f,0,1);
            var pivot=P(V(middle)+axis*stride+normal*contact);
            pivot=Mix(At(j),pivot,Math.Max(peek,separate));
            if(k<2)pivot=Mix(pivot,At(j),peek*peek);
            width=Math.Min(width,gap*.88f+step*3);
            float spread=(k%2==0?1:-1)*leap*26;
            spread+=step*(k==0?4:k==3?-6:0);
            var toe=OffsetRoot(pivot,spread+(k==0?7:k==3?-8:0),lift*paw);
            var entry=OffsetRoot(pivot,width,-2-12*leap);
            var exit=OffsetRoot(pivot,-width,-2-12*leap);
            if(k==0)entry=lowerR;
            if(k==3)exit=lowerL;
            if(k==3)entry=OffsetRoot(pivot,width*.76f,3);
            var start=Mix(Base(u+.036f),entry,weight);
            if(k!=0)
            {
                var last=c.Points[^1];
                c.To(OffsetRoot(Mix(last,start,.33f),0,3*step),
                     OffsetRoot(Mix(last,start,.67f),0,3*step),start,6);
            }
            // Three weights tie the pad to its elbow, ankle and belly.
            var rightKnuckle=Mix(OffsetRoot(entry,2,23),At(j-1),.06f);
            var leftKnuckle=Mix(OffsetRoot(exit,-3,22),At(j-1),.06f);
            var tip=Mix(Base(u+.125f),toe,weight);
            c.To(Mix(Base(u+.06f),rightKnuckle,weight),
                 Mix(Base(u+.09f),OffsetRoot(toe,width*.66f,-1),weight),tip,10);
            c.To(Mix(Base(u+.16f),OffsetRoot(toe,-width*.68f,0),weight),
                 Mix(Base(u+.20f),leftKnuckle,weight),
                 k==3?lowerL:Mix(Base(u+.214f),exit,weight),10);
        }
        int end=c.Points.Count-1;
        c.To(Mix(OffsetRoot(lowerL,-48+47*peek+42*step-12*curl,-5+6*peek-63*curl-31*step),B(19,-10,51),hang),
             Mix(OffsetRoot(left,-8,62-46*peek+27*curl-25*step),B(19,-61,14),hang),left);
        c.To(Mix(OffsetRoot(left,10-11*side+104*curl,-95-47*side-46*peek+76*curl),B(19,-56,-93),hang),
             Mix(OffsetRoot(top,-140-16*side,-6-61*curl),B(19,45,-20),hang),top);
        Ruff(c.Points,pose.Fur*.75f,false);
        g.FillPolygon(Brushes.White,c.Points.ToArray());
        Trace(c.Points,line,0,31);Dot(c.Points[33]);Trace(c.Points,line,35,end+16);
        Trace(c.Points,line,end+17,end+36);Dot(c.Points[end+37],4);Trace(c.Points,line,end+39,end+40);
        if(flat>.01f)
        {
            using var fold=Stroke(Fade(Detail,flat),8);
            g.DrawBezier(fold,B(13,16,-60),B(13,-44,-35),B(13,-89,-3),B(13,-37,37));
        }
        // Interior marks follow their articulated limb but can never escape
        // the skin. The silhouette is already complete before these strokes.
        var saved=g.Save();
        using var mask=new GraphicsPath();
        mask.AddPolygon(c.Points.ToArray());g.SetClip(mask,CombineMode.Intersect);
        if(hang>.63f)
        {
            using var seam=Stroke(Detail,Math.Max(.5f,10*(hang-.63f)/.37f));
            g.DrawBezier(seam,B(19,0,-48),B(19,25,-50),B(19,38,-36),B(19,45,-21));
            g.DrawBezier(seam,B(22,-44,21),B(22,-81,-78),B(22,79,-83),B(22,56,2));
            for(int j=13;j<=16;j+=3)
                g.DrawBezier(seam,B(j,-50,-42),B(j,-30,31*paw),B(j,32,54*paw),B(j,51,-46));
        }
        g.Restore(saved);
        if(curl>.01f)
        {
            var back=new Contour(B(19,-6,14));
            back.To(B(19,17,-149),B(19,24,-148),B(19,122,-38));
            Fold(back,curl,B(1,-55,-58));
        }
        if(upright>.01f)
        {
            using var mark=Stroke(Fade(Detail,upright),7);
            g.DrawLine(mark,B(13,-19,-55),B(13,-12,-32));
            g.DrawLine(mark,B(16,-42,-65),B(16,-41,-41));
            g.DrawLine(mark,B(16,53,-36),B(16,46,4));
        }
        if(pose.TailFront>.01f)Tail(true);
    }

    private void Fold(Contour contour,float factor,PointF center)
    {
        if(factor<.45f)return;
        factor=(factor-.45f)/.55f;
        var points=contour.Points.Select(p=>Mix(center,p,factor)).ToArray();
        g.FillPolygon(Brushes.White,points);
        g.DrawLines(line,points);
    }

    private PointF OffsetRoot(PointF p,float x,float y)=>P(V(p)+Vector2.TransformNormal(new Vector2(x,y),bones[0]));

    // A tapered ribbon, with its two edges bound to the same seven joints.
    // Catmull-Rom weights blend the tangent and radius across each joint.
    private void Tail(bool front)
    {
        if(!front && pose.TailFront>=.92f)return;
        int begin=front?Math.Clamp((int)(59-54*pose.TailFront),5,56):0;
        var edgeA=new List<PointF>();var edgeB=new List<PointF>();
        Vector2 T(int k)=>bones[Math.Clamp(23+k,23,29)].Translation;
        Vector2 dir=default;
        float radius=0;
        for(int i=begin;i<=60;i++)
        {
            int k=Math.Min(5,i/10);float t=(i-k*10)/10f;
            var a=T(k-1);var b=T(k);var c=T(k+1);var d=T(k+2);
            var u=c-a;var v=2*a-5*b+4*c-d;var w=3*(b-c)+d-a;
            var center=b+.5f*t*(u+t*(v+t*w));
            dir=Unit(u+2*t*v+3*t*t*w);
            var normal=new Vector2(-dir.Y,dir.X);
            float f=i/60f;
            radius=33+23*f+6*MathF.Sin(f*MathF.PI)+pose.TailFront*(9-10*f)+pose.Dizzy*8;
            var p=center+normal*radius;var q=center-normal*radius;
            edgeA.Add(P(p));edgeB.Add(P(q));
        }
        using var stroke=Stroke(Black,11);
        using var ink=Stroke(Detail,7);
        using var fill=new SolidBrush(Paper);
        var cap=new Contour(edgeA[^1]);
        var handle=dir*(1.31f*radius);
        cap.To(P(V(edgeA[^1])+handle),P(V(edgeB[^1])+handle),edgeB[^1]);
        var shell=edgeA.Concat(cap.Points).Concat(edgeB.AsEnumerable().Reverse()).ToArray();
        g.FillPolygon(fill,shell);
        if(front && pose.TailFront>.85f)
        {
            var root=B(23,-27,6);
            g.DrawBezier(stroke,root,OffsetRoot(root,-21,2),OffsetRoot(edgeA[3],-1,-14),edgeA[3]);
            Trace(edgeA,stroke,3,edgeA.Count-1);
            var inner=B(23,-13,39);
            g.DrawBezier(ink,inner,OffsetRoot(inner,17,25),OffsetRoot(edgeB[16],-36,1),edgeB[16]);
            Trace(edgeB,ink,16,edgeB.Count-1);
        }
        else
        {
            Trace(edgeA,stroke,0,edgeA.Count-1);
            Trace(edgeB,stroke,0,edgeB.Count-1);
        }
        Trace(cap.Points,stroke,0,6);Trace(cap.Points,stroke,9,20);
        Dot(cap.Points[7],4);
    }

    private void Head()
    {
        // One weighted face cage. Ear bases also follow the temple so moving
        // an ear preserves the cheek and the short bridge above the eyes.
        float yaw=pose.Yaw,side=pose.Side,down=pose.Flat,raised=pose.Hang;
        PointF H(float x,float y)=>At(5,x,y);
        PointF E(int ear,float x,float y,float weight)=>Mix(H((ear==6?-123:123)+x,-119+y),At(ear,x,y),weight);
        var l=Mix(H(-24,-130),E(6,91,-12,1),.35f);
        var r=Mix(H(34,-131),E(7,-87,-12,1),.35f);
        var edgeR=E(7,48-10*yaw,25,.8f);
        var edgeL=E(6,-47+6*yaw,23,.82f);
        var chinR=H(136+14*side,137+9*down);
        var chinL=H(-151,128-28*side);
        var c=new Contour(l);
        c.To(H(-10,-132),H(10,-131),r);
        c.To(E(7,-28,-94,1),E(7,11,-111,1),edgeR);
        c.To(H(213,3),H(218+10*yaw,114),chinR);
        c.To(H(97,150+down*4),H(47,151+down*4),H(0,151+down*4));
        c.To(H(-65,151+down*4),H(-116,148-12*side),chinL);
        c.To(H(-222,98-25*side),H(-213,-3),edgeL);
        c.To(E(6,-11,-111,1),E(6,25,-107,1),l);
        Ruff(c.Points,pose.Fur,true);
        g.FillPolygon(Brushes.White,c.Points.ToArray());
        using var fine=Stroke(Detail,7.3f);
        using var thin=Stroke(Black,8);
        Trace(c.Points,line,0,39);
        Trace(c.Points,line,39,57);Dot(c.Points[58],4.5f);
        Trace(c.Points,line,59,61);
        Trace(c.Points,fine,61,68);
        if(raised+down+pose.Dizzy>.01f)
        {
            using var bridge=Stroke(Fade(Detail,raised+down+pose.Dizzy),9);
            Trace(c.Points,bridge,68,90);
        }
        Trace(c.Points,fine,90,99);Dot(c.Points[88],3.8f);
        Trace(c.Points,line,99,101);Dot(c.Points[102],4.5f);
        Trace(c.Points,side>.5f?fine:line,103,117);
        Dot(c.Points[118],4.5f);Dot(c.Points[119],4.1f);
        Trace(c.Points,line,120,140);
        if(pose.Fur<.9f)
        {
            g.DrawBezier(fine,E(6,8,-25,1),E(6,13,-20,1),E(6,18,-9,1),E(6,20,1,1));
            g.DrawBezier(fine,E(7,-20,0,1),E(7,-18,-7,1),E(7,-17,-14,1),E(7,-11,-21,1));
        }
        if(raised>.25f||side>.3f)
        {
            int j=raised>side?39:118;
            var a=c.Points[j];
            g.DrawLine(thin,OffsetRoot(a,-6,0),OffsetRoot(a,4,-1));
        }
        for(int j=8;j<=9;j++)Eye(j);
        if(pose.Dizzy>.01f)
        {
            var fore=new Contour(B(13,16,39));
            fore.To(B(13,6,-68),B(13,39,-103),B(13,115,-4));
            Fold(fore,pose.Dizzy,At(3));
        }
        if(pose.Mouth>.01f)
        {
            var m=pose.Mouth;
            using var mouth=new GraphicsPath();
            mouth.AddBezier(At(10,-49,-21),At(10,-31,59*m),At(10,21,82*m),At(10,55,-23));
            mouth.AddBezier(At(10,55,-23),At(10,22,-30),At(10,-20,-34),At(10,-49,-21));
            g.FillPath(Brushes.White,mouth);g.DrawPath(line,mouth);
            if(m>.45f)g.DrawBezier(thin,At(10,-24,-22),At(10,-23,-8),At(10,-28,1),At(10,-39,1));
        }
        if(pose.Effect=="out")
        {
            g.DrawBezier(thin,H(-23,105),H(-15,135),H(0,127),H(0,112));
            g.DrawBezier(thin,H(0,112),H(4,129),H(21,127),H(24,106));
        }
    }

    private void Eye(int j)
    {
        var state=g.Save();
        var m=bones[j];
        using var transform=new Matrix(m.M11,m.M12,m.M21,m.M22,m.M31,m.M32);
        g.MultiplyTransform(transform,MatrixOrder.Prepend);
        float far=j==9?pose.Yaw:-pose.Yaw;
        g.ScaleTransform(1-.1f*far,1+.105f*pose.Flat);
        g.RotateTransform(-14*pose.Gaze);
        if(pose.Dizzy>.5f)
        {
            PointF[] swirl=new PointF[42];
            for(int i=0;i<swirl.Length;i++)
            {
                float angle=i*.226f,r=3+1.14f*i;
                swirl[i]=new PointF(r*MathF.Cos(angle),1.04f*r*MathF.Sin(angle));
            }
            g.DrawLines(line,swirl);
        }
        else
        {
            float open=Math.Max(0,1-pose.Blink);
            if(open<.16f)
            {
                float w=pose.Effect=="pat"?37:49;
                if(pose.Effect=="joy")g.FillEllipse(Brushes.Black,-54,-16,108,32);
                else
                {
                    using var shut=Stroke(Black,16);
                    g.DrawBezier(shut,-w,0,-w*.3f,1,w*.3f,1,w,0);
                }
            }
            else
            {
                float h=67*open;
                using var ring=new GraphicsPath();
                ring.AddBezier(-54,1,-54,-h*.57f,-32,-h,1,-h);
                ring.AddBezier(1,-h,33,-h,54,-h*.57f,54,0);
                ring.AddBezier(54,0,54,h*.58f,31,h+1,0,h);
                ring.AddBezier(0,h,-31,h,-54,h*.56f,-54,1);
                g.FillPath(Brushes.White,ring);g.DrawPath(line,ring);
                float pupil=34+pose.Hang*5+pose.Gaze*4;
                float x=17*pose.Gaze+(j==8?12:-12)*pose.Hang;
                float y=-12*pose.Gaze-8*pose.Hang;
                g.SetClip(ring,CombineMode.Intersect);
                g.FillEllipse(Brushes.Black,x-pupil,(y-42-pose.Hang*10-pose.Gaze*10)*open,
                    pupil*2,(85+pose.Hang*20+pose.Gaze*20)*open);
            }
        }
        g.Restore(state);
    }

    private void Fish(PointF point,float degrees,float scale)
    {
        var state=g.Save();
        g.TranslateTransform(point.X,point.Y);g.RotateTransform(degrees);g.ScaleTransform(scale,scale);
        using var fish=new GraphicsPath();
        fish.AddBezier(-157,-9,-83,-74,167,-78,237,-17);
        fish.AddBezier(237,-17,276,32,124,57,22,49);
        fish.AddBezier(22,49,-62,46,-111,32,-157,11);
        fish.CloseFigure();g.FillPath(Brushes.White,fish);g.DrawPath(line,fish);
        using var tail=new GraphicsPath();
        tail.AddBezier(-114,-14,-147,-37,-201,-48,-240,-67);
        tail.AddBezier(-240,-67,-244,-41,-216,-21,-218,1);
        tail.AddBezier(-218,1,-219,23,-249,49,-232,68);
        tail.AddLine(-232,68,-114,10);tail.CloseFigure();
        g.FillPath(Brushes.White,tail);g.DrawPath(line,tail);
        using var fine=Stroke(Black,7);
        for(int j=-1;j<=1;j++)g.DrawLine(fine,-200,j*25,-169,j*12);
        g.FillEllipse(Brushes.Black,135,-22,43,23);
        g.Restore(state);
    }
    private void Pat(float t)
    {
        var state=g.Save();
        var m=bones[5];
        using var matrix=new Matrix(m.M11,m.M12,m.M21,m.M22,m.M31,m.M32);
        g.MultiplyTransform(matrix,MatrixOrder.Prepend);
        g.TranslateTransform(220*t-108,-153);
        g.RotateTransform((t-.5f)*36);
        using var glove=new GraphicsPath();
        glove.AddBezier(-69,14,-81,-38,-50,-69,17,-61);
        glove.AddBezier(17,-61,51,-60,76,-30,67,-7);
        glove.AddBezier(67,-7,76,9,62,42,49,56);
        glove.AddBezier(49,56,13,69,-41,57,-46,34);
        glove.AddBezier(-46,34,-63,34,-69,22,-69,14);
        g.FillPath(Brushes.White,glove);g.DrawPath(line,glove);
        using var pen=Stroke(Black,9);
        g.DrawBezier(pen,-42,32,-17,1,31,0,64,25);
        g.DrawBezier(pen,-43,6,-13,-19,36,-16,65,4);
        g.DrawLine(pen,17,-2,38,31);
        g.Restore(state);
    }

    private void Carton()
    {
        using var brown=new SolidBrush(Color.FromArgb(171,150,130));
        using var depth=new SolidBrush(Color.FromArgb(99,69,42));
        using var flap=new SolidBrush(Color.FromArgb(218,197,178));
        g.FillRectangle(brown,115,186,768,420);g.DrawRectangle(line,115,186,768,420);
        g.FillRectangle(Brushes.Tan,392,187,188,73);g.DrawRectangle(line,392,187,188,73);
        PointF[] hole=[new(239,395),new(311,391),new(272,323),new(411,365),new(484,254),new(499,303),
            new(595,222),new(573,312),new(756,276),new(673,376),new(771,401),new(719,416),new(772,560),
            new(642,534),new(530,621),new(310,578)];
        g.FillPolygon(depth,hole);g.DrawPolygon(line,hole);
        PointF[] centers=[new(105,211),new(357,164),new(235,317),new(774,100),new(906,404),new(80,608),new(642,98)];
        for(int j=0;j<centers.Length;j++)
        {
            var c=centers[j];float a=.7f+j*1.74f;
            var d=new Vector2(MathF.Cos(a),MathF.Sin(a));var n=new Vector2(-d.Y,d.X);
            PointF[] shard=[P(V(c)+d*79),P(V(c)-d*47-n*21),P(V(c)-d*36+n*18)];
            g.FillPolygon(flap,shard);g.DrawPolygon(line,shard);
        }
    }

    private void Gust(float phase)
    {
        var state=g.Save();
        g.TranslateTransform(At(0).X,At(0).Y);g.RotateTransform(360*phase);
        g.ScaleTransform(pose.Wind,pose.Wind);
        g.FillEllipse(Brushes.White,-206,-206,412,412);
        for(int i=0;i<9;i++)
        {
            g.RotateTransform(360/9f);
            using var plume=new GraphicsPath();
            plume.AddBezier(0,-249,112,-258,261,-100,239,-12);
            plume.AddBezier(246,-12,208,-85,83,-138,23,-101);
            plume.AddBezier(23,-101,15,-142,32,-194,0,-249);
            g.FillPath(Brushes.White,plume);
            using var sweep=Stroke(Paper,20);
            g.DrawBezier(sweep,4,-252,84,-259,164,-186,201,-122);
            g.DrawBezier(sweep,5,-231,56,-191,81,-168,117,-124);
            using var edge=Stroke(Color.FromArgb(77,77,77),13);
            g.DrawBezier(edge,27,-228,100,-217,153,-161,159,-136);
            g.DrawBezier(edge,44,-247,66,-241,88,-230,99,-220);
            g.DrawBezier(edge,4,-72,56,-100,97,-98,129,-72);
        }
        g.Restore(state);
    }

    private void Props()
    {
        float t=pose.Phase;
        if(pose.Wind>.04f)Gust(t);
        var head=At(5);
        using var fine=Stroke(Black,8);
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
            case "pat":Pat(t);break;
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
                        g.FillClosedCurve(Brushes.FloralWhite,flower);g.DrawClosedCurve(line,flower);
                    }
                }
                break;
            case "shake":
                for(int j=0;j<3;j++)g.DrawArc(fine,Box(Offset(head,0,j*27),265+j*9,42),j%2==0?5:100,74);
                break;
            case "feed":
                Fish(Offset(At(10),282-216*t,-320-193*pose.Peek+(237+193*pose.Peek)*t),126,.74f);break;
            case "catch":
                Fish(Offset(At(10),13,55-35*t),-111,.32f);break;
            case "roll":
                for(int j=0;j<4;j++)
                {
                    var center=At(0);
                    float start=360*t+j*90;
                    g.DrawArc(line,Box(center,362,362),start,47);
                    g.DrawArc(fine,Box(center,389,389),start+12,33);
                }
                break;

            case "out":
                using(var font=new Font("Microsoft YaHei",92,FontStyle.Bold,GraphicsUnit.Pixel))
                {
                    var state=g.Save();
                    using var world=g.Transform;
                    if(world.Elements[0]<0){g.TranslateTransform(1000,0);g.ScaleTransform(-1,1);}
                    using var bar=Stroke(Paper,151);
                    g.DrawLine(bar,106,876,883,876);
                    using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
                    g.DrawString("酥已离家出走！",font,Brushes.Black,new PointF(500,873),format);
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
