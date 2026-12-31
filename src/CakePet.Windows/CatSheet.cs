using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CakePet.Core;

namespace CakePet.Windows;

// Render the same live transition with and without the skeleton overlay.
internal static class CatSheet
{
    public static void Write(RolePackage pack,string output)
    {
        const int side=240,columns=6,rows=7;
        var sheet=new WriteableBitmap(side*columns,side*rows,96,96,PixelFormats.Pbgra32,null);
        void Put(int row,int column,CatPose p,bool overlay=false)
        {
            var data=CursorRig.CatSurface.Draw(p,pack.Appearance,side,1,overlay);
            // Neutral backing keeps white fur and fine ink visible in both themes.
            for(int i=0;i<data.Length;i+=4)
            {
                int rest=255-data[i+3];
                data[i]+=(byte)(rest*217/255);
                data[i+1]+=(byte)(rest*210/255);
                data[i+2]+=(byte)(rest*205/255);
                data[i+3]=255;
            }
            sheet.WritePixels(new System.Windows.Int32Rect(column*side,row*side,side,side),data,side*4,0);
        }
        string[] modes=["静坐","趴着","探头","提起","摸摸头","走路","炸毛","跳起","投食","翻滚","风滚草","外出"];
        for(int i=0;i<modes.Length;i++)
        {
            var m=modes[i]=="提起"?"轻晃提起":modes[i];
            var pose=pack.CatAt(pack.Modes[m].Frames[0])!;
            Put(i/columns,i%columns,pose);
            if(i<columns)Put(2,i,pose,true);
        }
        var track=new CatTransition();
        CatPose Sample(string id,long now)=>track.Sample(pack.CatAt(pack.Modes[id].Frames[0]),id,200,0,now)!;
        Sample("走路",0);Sample("快速向左提起",0);
        for(int i=0;i<columns;i++)
        {
            var pose=Sample("快速向左提起",i*27);
            Put(3,i,pose);Put(4,i,pose,true);
        }
        // Reverse the pickup mid-flight and show the exact pose at interruption.
        track=new CatTransition();
        Sample("走路",0);Sample("快速向左提起",0);
        for(int i=0;i<3;i++)Put(5,i,Sample("快速向左提起",i*30),true);
        Sample("静坐",60);
        for(int i=3;i<columns;i++)Put(5,i,Sample("静坐",60+(i-2)*45),true);
        string[] samples=["安静·2","安静·3","走路·2","走路·3","提起·5","探头摸摸头·2"];
        var frames=pack.Modes.Values.SelectMany(m=>m.Frames).ToArray();
        for(int i=0;i<columns;i++)
            Put(6,i,pack.CatAt(frames.First(f=>f.Pose==samples[i]))!);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(sheet));
        using var file=File.Create(output);
        encoder.Save(file);
    }
}
