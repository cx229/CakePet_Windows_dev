using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed class WpfImageCache(RolePackage pack)
{
    private NativeSpriteCache? native;
    internal NativeSpriteCache Native=>native??=new NativeSpriteCache(pack);
    internal long CachedNativeBytes=>native?.Bytes??0;
    private const long ImageBudget=32L*1024*1024;
    private const long FoodBudget=16L*1024*1024;
    private readonly Dictionary<(string,string),(BitmapSource Bitmap,long Bytes,LinkedListNode<(string,string)> Node)> cache=new();
    private readonly LinkedList<(string,string)> recent=new();
    private long imageBytes,foodBytes;
    internal long CachedImageBytes=>imageBytes;
    internal long CachedFoodBytes=>foodBytes;
    private readonly LinkedList<string> recentFood=new();
    public void Clear(){native?.Dispose();native=null;cache.Clear();recent.Clear();geometries.Clear();sourceSizes.Clear();imageBytes=0;foodVisuals.Clear();recentFood.Clear();foodBytes=0;alpha=new();}
    private static long Bytes(BitmapSource b)=>(long)b.PixelWidth*b.PixelHeight*4;
    private static long Bytes(FoodVisual v)=>v.Frames.Values.Sum(Bytes);
    private void TrimImages()
    {
        while(imageBytes>ImageBudget&&cache.Count>1&&recent.First is {} node){var entry=cache[node.Value];cache.Remove(node.Value);recent.RemoveFirst();imageBytes-=entry.Bytes;}
    }
    public static bool IsReadable(string path)
    {
        try
        {
            using var stream=File.OpenRead(path);
            var metadata=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand).Frames[0];
            int width=metadata.PixelWidth,height=metadata.PixelHeight;
            if(width<=0||height<=0)return false;
            using var pixels=File.OpenRead(path);
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=pixels;
            if(Math.Max(width,height)>64){if(width>=height)image.DecodePixelWidth=64;else image.DecodePixelHeight=64;}
            image.EndInit();
            return image.PixelWidth>0&&image.PixelHeight>0;
        }
        catch(Exception e) when(e is IOException or NotSupportedException or ArgumentException or InvalidOperationException or FormatException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException){return false;}
    }
    private readonly Dictionary<string,FoodVisual> foodVisuals=new(StringComparer.Ordinal);
    internal sealed record FoodVisual(IReadOnlyDictionary<Frame,BitmapSource> Frames,int Width,int Height,double LogicalWidth,double LogicalHeight);
    public FoodVisual GetFoodVisual(string start)
    {
        if(foodVisuals.TryGetValue(start,out var cached)){recentFood.Remove(start);recentFood.AddLast(start);return cached;}
        var side=pack.AnchorRes;var canvasSide=Math.Clamp(pack.DecodeTarget>0?pack.DecodeTarget:side,1,2048);
        var frames=new HashSet<Frame>();var visited=new HashSet<string>();string? next=start;
        while(next!=null&&visited.Add(next)&&pack.Modes.TryGetValue(next,out var mode))
        {
            foreach(var frame in mode.Frames)frames.Add(frame);
            next=mode.Loop==LoopKind.Infinite?null:mode.Next;
        }
        if(frames.Count==0)throw new InvalidDataException("Food mode has no images.");
        RenderTargetBitmap Draw(Frame frame,int width,int height,int offsetX,int offsetY)
        {
            var bitmap=Get(frame);
            var (w,h)=SourceSize(frame.Resource);
            var g=FrameGeometry.Calculate(w,h,canvasSide,frame,pack.SourceRes);
            var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawImage(bitmap,new Rect(g.Left-offsetX,g.Top-offsetY,g.Width,g.Height));
            var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);target.Render(visual);target.Freeze();return target;
        }
        var left=canvasSide;var top=canvasSide;var right=-1;var bottom=-1;
        var scan=new byte[checked(canvasSide*canvasSide*4)];
        foreach(var frame in frames)
        {
            Draw(frame,canvasSide,canvasSide,0,0).CopyPixels(scan,canvasSide*4,0);
            for(int y=0;y<canvasSide;y++)for(int x=0;x<canvasSide;x++)if(scan[(y*canvasSide+x)*4+3]>8)
            {left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);}
        }
        var rect=right<left?new Int32Rect(0,0,canvasSide,canvasSide):new Int32Rect(left,top,right-left+1,bottom-top+1);
        var cropped=frames.ToDictionary(frame=>frame,frame=>(BitmapSource)Draw(frame,rect.Width,rect.Height,rect.X,rect.Y));
        var result=new FoodVisual(cropped,rect.Width,rect.Height,rect.Width*(double)side/canvasSide,rect.Height*(double)side/canvasSide);
        foodVisuals[start]=result;recentFood.AddLast(start);foodBytes+=Bytes(result);
        while(foodBytes>FoodBudget&&foodVisuals.Count>1&&recentFood.First is {} node){foodBytes-=Bytes(foodVisuals[node.Value]);foodVisuals.Remove(node.Value);recentFood.RemoveFirst();}
        return result;
    }
    private readonly Dictionary<Frame,FrameGeometry> geometries=new();
    private System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource,byte[]> alpha=new();
    private readonly Dictionary<string,(int W,int H)> sourceSizes=new(StringComparer.Ordinal);
    private (int W,int H) SourceSize(string resource)
    {
        if(SkeletalRigAsset.IsAsset(resource))return (pack.SourceRes,pack.SourceRes);
        if(sourceSizes.TryGetValue(resource,out var size))return size;
        using var input=File.OpenRead(pack.ResolveAsset(resource));
        var metadata=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand).Frames[0];
        return sourceSizes[resource]=(metadata.PixelWidth,metadata.PixelHeight);
    }
    public FrameGeometry Geometry(Frame frame)
    {
        if(geometries.TryGetValue(frame,out var g))return g;
        var (w,h)=SourceSize(frame.Resource);
        return geometries[frame]=FrameGeometry.Calculate(w,h,pack.AnchorRes,frame,pack.SourceRes);
    }
    public bool OpaqueAt(Frame frame,double u,double v)
    {
        if(u<0||v<0||u>=1||v>=1)return false;
        var bitmap=Get(frame);
        if(!alpha.TryGetValue(bitmap,out var mask))
        {
            var converted=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
            var bytes=new byte[checked(bitmap.PixelWidth*bitmap.PixelHeight*4)];converted.CopyPixels(bytes,bitmap.PixelWidth*4,0);
            mask=new byte[bitmap.PixelWidth*bitmap.PixelHeight];for(int i=0;i<mask.Length;i++)mask[i]=bytes[4*i+3];alpha.Add(bitmap,mask);
        }
        return mask[(int)(v*bitmap.PixelHeight)*bitmap.PixelWidth+(int)(u*bitmap.PixelWidth)]>8;
    }
    public BitmapSource Get(Frame frame)=>Get(frame,null);
    public BitmapSource Get(Frame frame,CatPose? sample)
    {
        if(sample!=null&&sample!=pack.CatAt(frame))
        {
            int pixelsWide=Math.Clamp(pack.DecodeTarget>0?pack.DecodeTarget:pack.AnchorRes,32,512);
            var liveBytes=CursorRig.CatSurface.Draw(sample,pack.Appearance,pixelsWide,1,pack:pack);
            var live=BitmapSource.Create(pixelsWide,pixelsWide,96,96,PixelFormats.Pbgra32,null,liveBytes,pixelsWide*4);
            live.Freeze();
            return live;
        }
        var key=(frame.Resource,frame.Transform+"|"+(frame.Pose??"")+"|"+frame.LayerMode+"|"+frame.EyeKey);
        if(cache.TryGetValue(key,out var cached)){recent.Remove(cached.Node);recent.AddLast(cached.Node);return cached.Bitmap;}
        var path=pack.ResolveAsset(frame.Resource);
        if(SkeletalRigAsset.IsAsset(path))
        {
            int side=Math.Clamp(pack.DecodeTarget>0?pack.DecodeTarget:pack.AnchorRes,32,512);
            var pixels=CursorRig.MotionPlayer.For(pack).Render(frame,side,1);
            var generated=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,pixels,side*4);generated.Freeze();
            var generatedBytes=(long)side*side*4;var node=recent.AddLast(key);cache[key]=(generated,generatedBytes,node);imageBytes+=generatedBytes;TrimImages();
            return generated;
        }
        var (w,h)=SourceSize(frame.Resource);
        using var stream=pack.OpenPreviewImage(frame);
        var image=new BitmapImage();
        image.BeginInit();
        image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;
        if(pack.DecodeTarget>0){double ratio=(double)pack.DecodeTarget/pack.SourceRes;if(ratio<1){if(w>=h)image.DecodePixelWidth=Math.Max(1,(int)Math.Round(w*ratio));else image.DecodePixelHeight=Math.Max(1,(int)Math.Round(h*ratio));}}
        image.EndInit();image.Freeze();
        Transform? transform=frame.Transform switch {
            "flipX"=>new ScaleTransform(-1,1),"flipY"=>new ScaleTransform(1,-1),
            "rotate90"=>new RotateTransform(90),"rotate180"=>new RotateTransform(180),"rotate270"=>new RotateTransform(270),_=>null};
        BitmapSource result=image;
        if(transform!=null){result=new TransformedBitmap(image,transform);result.Freeze();}
        var bytes=Bytes(result)*(transform==null?1:2);cache.Add(key,(result,bytes,recent.AddLast(key)));imageBytes+=bytes;TrimImages();return result;
    }
}
