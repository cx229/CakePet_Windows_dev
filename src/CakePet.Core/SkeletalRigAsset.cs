using System.Text.Json;

namespace CakePet.Core;

/// <summary>Validation helpers for CakePet's portable 3D skeletal pose assets.</summary>
public static class SkeletalRigAsset
{
    public const string Extension = ".cp3d.json";

    public static bool IsAsset(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    public static bool HasPose(string path, string? pose)
    {
        try { using var doc=JsonDocument.Parse(File.ReadAllText(path));return doc.RootElement.GetProperty("poses").TryGetProperty(string.IsNullOrWhiteSpace(pose)?"idle":pose,out _); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException) { return false; }
    }

    public static bool IsReadable(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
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
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        { return false; }
    }

    private static bool Vector3(JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 3 && value.EnumerateArray().All(x => x.TryGetSingle(out var n) && float.IsFinite(n));
}
