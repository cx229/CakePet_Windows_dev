using System.Drawing;
using System.Drawing.Drawing2D;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    // Glass jar in local units, with the straw socket at the origin.
    private void MilkJar(PointF socket,float scale,float angle,PointF? mouth=null)
    {
        var state=g.Save();
        g.TranslateTransform(socket.X,socket.Y);
        g.RotateTransform(angle);
        g.ScaleTransform(scale,scale);
        using var ink=Stroke(Black,13);
        using var glass=new SolidBrush(Color.FromArgb(196,226,239));
        using var lid=new SolidBrush(Color.FromArgb(255,198,82));
        using var red=new SolidBrush(Color.FromArgb(227,69,59));
        using var body=new GraphicsPath();
        body.AddBezier(-94,26,-95,92,-151,66,-151,158);
        body.AddLine(-151,158,-151,331);
        body.AddBezier(-151,331,-151,392,-133,398,0,398);
        body.AddBezier(0,398,133,398,151,392,151,331);
        body.AddLine(151,331,151,158);
        body.AddBezier(151,158,151,66,94,92,94,26);
        body.CloseFigure();
        g.FillPath(glass,body);
        using var milk=new GraphicsPath();
        milk.AddBezier(-133,129,-51,160,52,100,133,128);
        milk.AddLine(133,128,133,332);
        milk.AddBezier(133,332,133,376,126,380,0,380);
        milk.AddBezier(0,380,-126,380,-133,376,-133,332);
        milk.CloseFigure();
        g.FillPath(Brushes.White,milk);
        g.DrawPath(ink,body);
        using var cap=new GraphicsPath();
        cap.AddBezier(-107,0,-131,0,-131,53,-107,53);
        cap.AddLine(-107,53,107,53);
        cap.AddBezier(107,53,131,53,131,0,107,0);
        cap.CloseFigure();
        g.FillPath(lid,cap);
        g.DrawPath(ink,cap);
        using var band=Stroke(red.Color,18);
        g.DrawLine(band,-92,67,92,67);
        // A paw seal stays legible without tiny lettering at tray scale.
        g.FillEllipse(red,-48,248,96,67);
        for(int i=-1;i<=1;i++)g.FillEllipse(red,54*i-20,188+21*Math.Abs(i),40,45);
        g.Restore(state);
        if(mouth is not PointF lip)return;
        var bend=Offset(socket,-10,pose.Sip>0?-19:-39);
        using var straw=new GraphicsPath();
        straw.AddBezier(socket,Offset(socket,-4,pose.Sip>0?-14:-30),bend,Offset(bend,-14,1));
        var elbow=Offset(bend,-14,1);
        // On the ledge the muzzle is below the lid. Route down the outside
        // of the cheek, then enter the mouth nearly horizontally.
        float drop=Math.Max(0,lip.Y-elbow.Y);
        straw.AddBezier(elbow,Offset(elbow,-12,drop*.92f),Offset(lip,62+drop*.18f,drop*.10f),lip);
        using var edge=Stroke(Black,17);
        using var fill=Stroke(red.Color,8);
        g.DrawPath(edge,straw);
        g.DrawPath(fill,straw);
    }

    private void GroundMilk()
    {
        PointF lip=At(10);
        var jar=new PointF(931,859);
        MilkJar(jar,.32f,0,Mix(Offset(jar,-44,70),lip,pose.Sip));
        if(pose.Sip<.95f)return;
        using var mouth=Stroke(Black,8);
        g.DrawBezier(mouth,Offset(lip,-17,-6),Offset(lip,-10,8),Offset(lip,0,8),Offset(lip,6,3));
    }

    private void SipMilk(PointF lip,float phase,bool pull)
    {
        // Keep the bottle inside the canvas even when the pet is on the ledge.
        float t=Math.Clamp(phase,0,1);
        float size=pull?.32f:.51f-.12f*pose.Peek;
        float x=Math.Min(990-214*size,lip.X+(pull?144:224)+36*(1-t));
        float y=Math.Min(986-425*size,lip.Y+(pull?27:47)-(pull?0:242)*(1-t));
        var socket=new PointF(x,y);
        var tip=Mix(Offset(socket,-103,-44),lip,pull?1:t);
        MilkJar(socket,size,pull?6-11*t:6-14*t+3*pose.Chew,tip);
        if(pull||t>.85f)
        {
            using var lips=Stroke(Black,8);
            g.DrawBezier(lips,Offset(lip,-16,-7),Offset(lip,-12,9),Offset(lip,-3,11),Offset(lip,4,5));
        }
    }
}
