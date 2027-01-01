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
    // A package revision owns its file stamp. Identical rigs may share the
    // parsed, read-only model without ever linking user-editable files.
    private static readonly Dictionary<string,Entry> Models=new(StringComparer.Ordinal);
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
            var bytes=File.ReadAllBytes(path);
            // Upgrade the two line-ending variants of the original bundled rig in memory.
            // User-edited rigs remain intact, including their original joint data.
            if((bytes.Length is 71348 or 71349 or 70199 or 70200 or 70691 or 70692 or 74533 or 74534 or 71399 or 71400 || bytes.Length>=911248 && bytes.Length<970000) &&
               Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) is
                 "7FC1CC9E23030E52F9184A0A6844B6676F3B733F766839342420998069750BB5" or
                 "0D50628CBE00FA4CF94A2967ED9F0131B8C8CC335C4C182EEB412E48DD1DE21C" or
                 "A3C71E850278990ADB19683AF6DB826B506B974911C4832250CA00CE42F9BC60" or
                 "25452A75A95517B44A0DA61336E5FF1B62F357027D4BDDDD186ED3DF1318A87C" or
                 "FC367296CBED97D053574B9AB14D79A79A3173603ECD384188AA8136865A5CC4" or
                 "D5D737C7EFEB85A3F29E8373EECAB0249A830744A53E6A65B84FC720CCBFCBA1" or
                 "6BD442F54318841CB2AF66925BB093793B0780E46F7A5F41966AA45DCA2EB805" or
                 "2C3369A9606B62E73D2F1D3EF7A7B7A144BCF57715EC12117B9A0D292265999B" or
                 "E10ECD7892EFABAF03576B7BCD13151737D59B00F7381A1BF97C60DF2CF60B9F" or
                 "D30F26DA7FAE9BF03C20688CAC25E1705C807AA27D893DDC32E9EF237BD565E0" or
                 "9EFD5AEECCBD35EC4B1B988C0B1515CDFB646752E6A5DDAE7DDBE93C1E12D534")
            {
                using var rig=typeof(SkeletalRigAsset).Assembly.GetManifestResourceStream("CakePet.CatRig")!;
                using var buffer=new MemoryStream();
                rig.CopyTo(buffer);bytes=buffer.ToArray();
            }
            var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
            lock(Files)
            {
                if(Models.TryGetValue(digest,out var model))
                {
                    var shared=model with {Ticks=ticks,Length=length};
                    if(Files.Count>=64)Files.Remove(Files.Keys.First());
                    Files[file.FullName]=shared;
                    return shared;
                }
            }
            using var doc=JsonDocument.Parse(bytes);
            var root=doc.RootElement.Clone();
            if(!Validate(root))return null;
            var entry=new Entry(ticks,length,root,root.GetProperty("poses").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value));
            lock(Files)
            {
                if(Models.Count>=8)Models.Remove(Models.Keys.First());
                Models[digest]=entry;
                if(Files.Count>=64)Files.Remove(Files.Keys.First());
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
            if(CatPose.IsCat(root)&&pose.Value.TryGetProperty("scene",out var scene)&&scene.ValueKind==JsonValueKind.True)continue;
            var values = pose.Value.GetProperty("joints");
            if (values.ValueKind != JsonValueKind.Object) return false;
            foreach (var joint in values.EnumerateObject()) if (!joints.TryGetProperty(joint.Name, out _) || !Vector3(joint.Value)) return false;
        }
        return !CatPose.IsCat(root)||CatPose.Validate(root);
    }

    private static bool Vector3(JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 3 && value.EnumerateArray().All(x => x.TryGetSingle(out var n) && float.IsFinite(n));
}
