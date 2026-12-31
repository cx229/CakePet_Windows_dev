using System.Text.Json;
using System.Text.Json.Nodes;

namespace CakePet.Core;

public static class CatTemplates
{
    private static readonly JsonObject Palettes=Load();
    private static JsonObject Load()
    {
        using var stream=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.CatTemplates")!;
        return JsonNode.Parse(stream)!.AsObject();
    }
    public static string[] Names=>Palettes.Select(p=>p.Key).ToArray();
    public static string Default(string field)=>Palettes["白酥"]![field]!.ToString();

    // Export a complete palette with the package, independent of installed presets.
    public static void Apply(JsonObject form,string name)
    {
        var palette=Palettes[name]?.AsObject()??throw new InvalidDataException("找不到形象模板");
        form["model"]="baisu/2";
        form["preset"]=name;
        foreach(var pair in palette)form[pair.Key]=pair.Value?.DeepClone();
    }
    public static bool NeedsClock(JsonElement form,string mode)
    {
        if(!HasAttachments(form))return false;
        foreach(var item in form.GetProperty("attachments").EnumerateArray())
        {
            if(item.ValueKind!=JsonValueKind.Object)continue;
            if(item.TryGetProperty("mode",out var filter)&&filter.ValueKind==JsonValueKind.String&&
                !filter.ValueEquals("")&&!filter.ValueEquals(mode))continue;
            if(item.TryGetProperty("clip",out _)||
                item.TryGetProperty("res",out var res)&&res.ValueKind==JsonValueKind.String&&
                res.GetString()!.EndsWith(".gif",StringComparison.OrdinalIgnoreCase))return true;
            foreach(string key in new[]{"start","duration"})
                if(item.TryGetProperty(key,out var n)&&n.ValueKind==JsonValueKind.Number&&n.TryGetDouble(out var ms)&&ms>0)return true;
        }
        return false;
    }
    public static bool HasAttachments(JsonElement form)=>form.ValueKind==JsonValueKind.Object &&
        form.TryGetProperty("attachments",out var items)&&items.ValueKind==JsonValueKind.Array&&items.GetArrayLength()>0;
}
