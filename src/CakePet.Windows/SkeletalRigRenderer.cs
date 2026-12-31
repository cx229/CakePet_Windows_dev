using System.IO;
using System.Text.Json;
using CakePet.Core;

namespace CakePet.Windows;

/// <summary>Rasterizes an authored 3D bone pose into the same transparent BGRA canvas as a sprite frame.</summary>
internal static class SkeletalRigRenderer
{
    private readonly record struct V(float X, float Y, float Z)
    {
        public static V Read(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    }
    private sealed record Bone(string From, string To, float Radius, byte R, byte G, byte B, float Depth);
    private sealed record Model(Dictionary<string,V> Joints, Bone[] Bones, float Yaw, float Focal, float Scale);
    private readonly record struct Segment(float Ax,float Ay,float Bx,float By,float Radius,byte R,byte G,byte B,float Depth);

    private static readonly Dictionary<string,Model> Models = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<(string,string,int,int),byte[]> Cache = new();

    public static byte[] Render(string path, string? pose, int side, int facing)
    {
        pose = string.IsNullOrWhiteSpace(pose) ? "idle" : pose;
        var key=(Path.GetFullPath(path),pose,side,facing);
        if(Cache.TryGetValue(key,out var hit)) return hit;
        var model=Load(key.Item1);
        using var doc=JsonDocument.Parse(File.ReadAllText(key.Item1));
        var poseRoot=doc.RootElement.GetProperty("poses").GetProperty(pose);
        var joints=new Dictionary<string,V>(model.Joints,StringComparer.Ordinal);
        if(poseRoot.TryGetProperty("joints",out var changed)) foreach(var joint in changed.EnumerateObject()) joints[joint.Name]=V.Read(joint.Value);
        var yaw=model.Yaw+(poseRoot.TryGetProperty("yaw",out var yawElement)?yawElement.GetSingle():0)+(facing<0?MathF.PI:0);
        var segments=new List<Segment>(model.Bones.Length);
        foreach(var bone in model.Bones)
        {
            var a=Project(joints[bone.From],yaw,model.Focal,model.Scale,side);
            var b=Project(joints[bone.To],yaw,model.Focal,model.Scale,side);
            segments.Add(new(a.X,a.Y,b.X,b.Y,bone.Radius*model.Scale*side/2,bone.R,bone.G,bone.B,(a.Z+b.Z)/2+bone.Depth));
        }
        segments.Sort((a,b)=>a.Depth.CompareTo(b.Depth));
        var pixels=new byte[checked(side*side*4)];
        foreach(var segment in segments) DrawCapsule(pixels,side,segment);
        if(Cache.Count>256) Cache.Clear();
        Cache[key]=pixels;
        return pixels;
    }

    private static Model Load(string path)
    {
        if(Models.TryGetValue(path,out var found)) return found;
        using var doc=JsonDocument.Parse(File.ReadAllText(path));var root=doc.RootElement;
        var joints=root.GetProperty("joints").EnumerateObject().ToDictionary(x=>x.Name,x=>V.Read(x.Value),StringComparer.Ordinal);
        var bones=root.GetProperty("bones").EnumerateArray().Select(x=>
        {
            var color=x.TryGetProperty("color",out var c)?c:default;
            byte R=255,G=255,B=255;
            if(color.ValueKind==JsonValueKind.Array&&color.GetArrayLength()>=3){R=(byte)Math.Clamp(color[0].GetInt32(),0,255);G=(byte)Math.Clamp(color[1].GetInt32(),0,255);B=(byte)Math.Clamp(color[2].GetInt32(),0,255);}
            return new Bone(x.GetProperty("from").GetString()!,x.GetProperty("to").GetString()!,x.GetProperty("radius").GetSingle(),R,G,B,x.TryGetProperty("depth",out var d)?d.GetSingle():0);
        }).ToArray();
        var focal=root.TryGetProperty("focalLength",out var f)?f.GetSingle():3.4f;
        var scale=root.TryGetProperty("scale",out var s)?s.GetSingle():.43f;
        var yaw=root.TryGetProperty("yaw",out var y)?y.GetSingle():0;
        return Models[path]=new Model(joints,bones,yaw,focal,scale);
    }

    private static (float X,float Y,float Z) Project(V p,float yaw,float focal,float scale,int side)
    {
        float x=p.X*MathF.Cos(yaw)-p.Z*MathF.Sin(yaw), z=p.X*MathF.Sin(yaw)+p.Z*MathF.Cos(yaw);
        float perspective=focal/(focal-z);
        return (side*.5f+x*scale*side*perspective,side*.52f-p.Y*scale*side*perspective,z);
    }

    private static void DrawCapsule(byte[] pixels,int side,Segment s)
    {
        float dx=s.Bx-s.Ax,dy=s.By-s.Ay,den=MathF.Max(.001f,dx*dx+dy*dy),r=MathF.Max(1,s.Radius);
        int l=Math.Clamp((int)(MathF.Min(s.Ax,s.Bx)-r-1),0,side-1),rr=Math.Clamp((int)(MathF.Max(s.Ax,s.Bx)+r+1),0,side-1);
        int t=Math.Clamp((int)(MathF.Min(s.Ay,s.By)-r-1),0,side-1),bb=Math.Clamp((int)(MathF.Max(s.Ay,s.By)+r+1),0,side-1);
        for(int y=t;y<=bb;y++)for(int x=l;x<=rr;x++)
        {
            float q=Math.Clamp(((x-s.Ax)*dx+(y-s.Ay)*dy)/den,0,1),ex=s.Ax+q*dx,ey=s.Ay+q*dy;
            float d=MathF.Sqrt((x-ex)*(x-ex)+(y-ey)*(y-ey));if(d>r)continue;
            byte a=255;float shade=.79f+.21f*MathF.Sqrt(MathF.Max(0,1-d*d/(r*r)));
            int i=(y*side+x)*4;pixels[i]=(byte)(s.B*shade);pixels[i+1]=(byte)(s.G*shade);pixels[i+2]=(byte)(s.R*shade);pixels[i+3]=a;
        }
    }
    public static void Invalidate(string path)
    {
        var full=Path.GetFullPath(path);Models.Remove(full);
        foreach(var key in Cache.Keys.Where(k=>string.Equals(k.Item1,full,StringComparison.OrdinalIgnoreCase)).ToArray())Cache.Remove(key);
    }
}
