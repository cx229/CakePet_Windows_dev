using System.Text.Json;

namespace CakePet.Core;

/// <summary>Validation helpers for CakePet's portable 3D skeletal pose assets.</summary>
public static class SkeletalRigAsset
{
    public const string Extension = ".cp3d.json";

    public static bool IsAsset(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    // One validation per revision. A single skin can back hundreds of keyframes.
    private sealed record Entry(long Ticks,long Length,JsonElement Root,Dictionary<string,JsonElement> Poses);
    private static readonly Dictionary<string,Entry> Files=new(StringComparer.Ordinal);
    private static Entry? Read(string path)
    {
        try
        {
            var file=new FileInfo(path);
            long ticks=file.LastWriteTimeUtc.Ticks, length=file.Length;
            lock(Files)
            {
                if(Files.TryGetValue(file.FullName,out var cached)&&cached.Ticks==ticks&&cached.Length==length)return cached;
            }
            using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
            var root=doc.RootElement.Clone();
            if(!Validate(root))return null;
            var entry=new Entry(ticks,length,root,root.GetProperty("poses").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value));
            lock(Files)
            {
                if(Files.Count>=8)Files.Remove(Files.Keys.First());
                Files[file.FullName]=entry;
            }
            return entry;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or FormatException)
        {return null;}
    }
    public static void Invalidate(string path){lock(Files)Files.Remove(Path.GetFullPath(path));}
    public static bool HasPose(string path,string? pose)=>Read(path)?.Poses.ContainsKey(string.IsNullOrWhiteSpace(pose)?"idle":pose)==true;
    public static bool IsReadable(string path)=>Read(path)!=null;
    public static JsonElement Model(string path)=>Read(path)?.Root??throw new InvalidDataException("骨骼模型无效。");

    private static bool Validate(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || root.GetProperty("format").GetString() != "cakepet.skeletal/1") return false;
        var joints = root.GetProperty("joints");
        var bones = root.GetProperty("bones");
        var poses = root.GetProperty("poses");
        if (joints.ValueKind != JsonValueKind.Object || joints.EnumerateObject().Count() < 2 || bones.ValueKind != JsonValueKind.Array || bones.GetArrayLength() == 0 || poses.ValueKind != JsonValueKind.Object || poses.EnumerateObject().Count() == 0) return false;
        foreach (var joint in joints.EnumerateObject()) if (!Vector3(joint.Value)) return false;
        foreach (var bone in bones.EnumerateArray())
        {
            if (!bone.TryGetProperty("from", out var from) || !joints.TryGetProperty(from.GetString() ?? "", out _) || !bone.TryGetProperty("to", out var to) || !joints.TryGetProperty(to.GetString() ?? "", out _) || !bone.TryGetProperty("radius", out var radius) || !radius.TryGetSingle(out var r) || r <= 0) return false;
        }
        foreach (var pose in poses.EnumerateObject())
        {
            var values = pose.Value.GetProperty("joints");
            if (values.ValueKind != JsonValueKind.Object) return false;
            foreach (var joint in values.EnumerateObject()) if (!joints.TryGetProperty(joint.Name, out _) || !Vector3(joint.Value)) return false;
        }
        return true;
    }

    private static bool Vector3(JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 3 && value.EnumerateArray().All(x => x.TryGetSingle(out var n) && float.IsFinite(n));
}
