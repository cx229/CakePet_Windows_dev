using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CakePet.Core;

namespace CakePet.Windows;

// Render the two palette presets against identical motion data.
internal static class CatSheet
{
    public static void Write(RolePackage pack,string output)
    {
        const int side=240,columns=6,rows=7;
        var sheet=new WriteableBitmap(side*columns,side*rows,96,96,PixelFormats.Pbgra32,null);
        void Put(int row,int column,CatPose p,JsonElement form,bool overlay=false)
        {
            var data=CursorRig.CatSurface.Draw(p,form,side,1,overlay,pack);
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
        string[] modes=["静坐","走路","趴着","轻晃提起","炸毛","摸摸头",
            "投食","高兴","宕机","翻滚","风滚草","外出"];
        CatPose Key(string name,int index=0)=>pack.CatAt(pack.Modes[name].Frames[index])!;
        for(int n=0;n<2;n++)
        {
            var data=new JsonObject();
            CatTemplates.Apply(data,n==0?"白酥":"芝麻酥");
            using var form=JsonDocument.Parse(data.ToJsonString());
            var look=form.RootElement;
            for(int i=0;i<modes.Length;i++)
                Put(n+2*(i/columns),i%columns,Key(modes[i]),look);
            var track=new CatTransition();
            CatPose Sample(string id,long now)=>track.Sample(Key(id),id,200,0,now)!;
            Sample("走路",0);Sample("快速向左提起",0);
            for(int i=0;i<columns;i++)Put(4+n,i,Sample("快速向左提起",i*27),look,i==2);
            data["attachments"]=new JsonArray(
                new JsonObject{["kind"]="bell",["mount"]="脖子",["width"]=76,["y"]=30,["z"]=0},
                new JsonObject{["clip"]="食物",["mount"]="头顶",["x"]=106,["y"]=-90,["width"]=340});
            using var dressed=JsonDocument.Parse(data.ToJsonString());
            for(int i=0;i<3;i++)Put(6,n*3+i,Key(modes[i]),dressed.RootElement);
            foreach(var frame in pack.Modes.Values.SelectMany(m=>m.Frames).Distinct())
            {
                var dataBytes=CursorRig.CatSurface.Draw(pack.CatAt(frame)!,look,128,-1,false,pack);
                if(!dataBytes.Any(x=>x!=0))throw new InvalidDataException(frame.Pose);
            }
        }
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(sheet));
        using var file=File.Create(output);
        encoder.Save(file);
    }
}
