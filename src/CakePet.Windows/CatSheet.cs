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
        const int side=220,columns=6,rows=9;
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
        string[] modes=["静坐","走路","跳起","轻晃提起","快速向右提起","炸毛-立毛"];
        CatPose Key(string name,int index=0)=>pack.CatAt(pack.Modes[name].Frames[index])!;
        for(int n=0;n<2;n++)
        {
            var data=new JsonObject();
            CatTemplates.Apply(data,n==0?"白酥":"芝麻酥");
            using var form=JsonDocument.Parse(data.ToJsonString());
            var look=form.RootElement;
            for(int i=0;i<columns;i++)
            {
                Put(n,i,Key(modes[i]),look);
                Put(2+n,i,Key("翻滚",i),look);
                Put(4+n,i,Key("风滚草",i),look);
            }
            var flight=Key("跳起");
            Put(6+n,0,flight.Flight(1,0),look);
            Put(6+n,1,flight,look,true);
            Put(6+n,2,flight.Flight(0,1),look);
            var still=new BitmapImage();
            still.BeginInit();still.CacheOption=BitmapCacheOption.OnLoad;
            still.DecodePixelWidth=side;
            still.UriSource=new Uri(pack.ResolveAsset("外出/"+look.GetProperty("still").GetString()+".png"));
            still.EndInit();
            var rgba=new FormatConvertedBitmap(still,PixelFormats.Pbgra32,null,0);
            var buffer=new byte[side*side*4];
            rgba.CopyPixels(buffer,side*4,0);
            sheet.WritePixels(new System.Windows.Int32Rect(side*5,(6+n)*side,side,side),buffer,side*4,0);
            data["attachments"]=new JsonArray(new JsonObject{["kind"]="bell",["mount"]="脖子",["width"]=72,["z"]=0});
            using var dressed=JsonDocument.Parse(data.ToJsonString());
            Put(6+n,3,Key("走路",1),dressed.RootElement);
            Put(6+n,4,Key("静坐"),dressed.RootElement);
            foreach(var frame in pack.Modes.Values.SelectMany(m=>m.Frames).Distinct())
            {
                if(pack.CatAt(frame) is not {} key)continue;
                var dataBytes=CursorRig.CatSurface.Draw(key,look,128,-1,false,pack);
                if(!dataBytes.Any(x=>x!=0))throw new InvalidDataException(frame.Pose);
            }
        }
        var track=new CatTransition();
        track.Sample(Key("走路"),"走路",200,0,0);
        for(int i=0;i<columns;i++)
            Put(8,i,track.Sample(Key("快速向左提起"),"提起",200,0,27*i)!,pack.Appearance);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(sheet));
        using var file=File.Create(output);
        encoder.Save(file);
    }
}
