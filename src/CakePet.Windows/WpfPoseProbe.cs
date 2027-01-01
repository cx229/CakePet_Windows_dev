using System.Drawing;
using System.IO;
using System.Numerics;
using CakePet.Core;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    // Validate the final transformed joints, after both FK and the render-only
    // contact corrections. The asset key alone does not contain the sweep.
    internal static void ValidateContacts(RolePackage pack)
    {
        using var image=new Bitmap(1,1);
        using var graphics=Graphics.FromImage(image);
        using var pen=Stroke(Color.Black,8);
        using var coat=new SolidBrush(Color.White);
        var form=pack.Appearance;
        var style=CatLook.Read(form);
        CatSurface Sample(string id,int age,int facing)
        {
            var cursor=new AnimationCursor(pack,id,new Random(1));
            cursor.Advance(age);
            var pose=new CatTransition().Sample(pack,cursor,age,null,facing)??throw new InvalidDataException(id);
            return new CatSurface(graphics,pen,pose,form,style,coat,facing);
        }
        foreach(var id in new[]{"侧尾","拍尾","不满","闹脾气","很生气","暴怒","气得发抖","气急败坏","气消了"})
        {
            Vector2? previous=null;
            var start=Sample(id,0,1).bones;
            var anchor=start[23].Translation-start[1].Translation;
            for(int ms=0;ms<=3200;ms+=16)
            {
                var cat=Sample(id,ms,ms%32==0?1:-1);
                var root=cat.bones[23].Translation;
                var tip=cat.bones[29].Translation;
                if(Vector2.Distance(root-cat.bones[1].Translation,anchor)>1||
                    previous is {} last&&Vector2.Distance(tip,last)>96||
                    !float.IsFinite(tip.X+tip.Y)||ms==800&&tip.X>=root.X)
                    throw new InvalidDataException($"Tail discontinuity {id} {ms}ms {root} {tip} after {previous}");
                previous=tip;
            }
        }
        foreach(var (id,age) in new[]{("盘成一团",3000),("睡觉",8100),("纸箱睡",3800),
            ("香箱睡",3000),("摊平睡",3200),("伸懒腰",1530)})
        {
            var cat=Sample(id,age,1);
            if(!cat.BackVisible||cat.BackFrame().M11<=0)throw new InvalidDataException("Rest back "+id);
            if(cat.pose.CurledUp)
            {
                var ears=(cat.bones[6].Translation+cat.bones[7].Translation)*.5f;
                if(Vector2.Distance(ears,V(cat.Crown(0,-122)))>86)throw new InvalidDataException("Crown "+id);
            }
            foreach(var key in new[]{"rangerHat","songHalo","featherWings"})
            {
                var look=AppearanceLibrary.Builtin("白酥");
                byte[] Render(bool on)
                {
                    look[key]=on;
                    return Draw(cat.pose,AppearanceLayers.Freeze(look),144,1,pack:pack,useTrack:false);
                }
                if(Render(false).SequenceEqual(Render(true)))throw new InvalidDataException($"Invisible {key} in {id}");
            }
        }
    }
}
