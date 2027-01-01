using System.Text.Json.Nodes;

namespace CakePet.Core;

// Credits belong to the package. A later change of appearance must not replace them.
public static class CatProfiles
{
    private static readonly JsonObject Profiles = Load();
    private static JsonObject Load()
    {
        using var input = typeof(CatProfiles).Assembly.GetManifestResourceStream("CakePet.CatProfiles")!;
        var profiles=JsonNode.Parse(input)!.AsObject();
        var black=profiles["白酥"]!.DeepClone().AsObject();
        black["displayName"]="黑酥";
        black["note"]="黑酥是白酥的纯黑毛色版本。\n角色体型源自“芝麻球促销（_半江离）”。";
        profiles["黑酥"]=black;
        return profiles;
    }

    // Preset keys are stable asset IDs, independent of the localized name.
    public static string Display(string id)=>Profiles[id]?["displayName"]?.ToString()??id;
    public static string Short(string id)=>Profiles[id]?["shortName"]?.ToString()??id;
    public static string Prop(string id)=>Profiles[id=="milk"?"元咪":id]?["propName"]?.ToString()??"默认";

    public static void Apply(JsonObject doc, string preset)
    {
        var profile = Profiles[preset]?.AsObject() ?? throw new InvalidDataException("找不到角色资料");
        foreach (var field in new[]{"authors","note","usage"}) doc[field] = profile[field]?.DeepClone();
    }

    // Recognize the previous shared template text, never a display name alone.
    // Work on the in-memory document so that opening a package does not rewrite it.
    public static void UpgradeStock(JsonObject doc)
    {
        if (doc["authors"] is not JsonArray { Count: 1 } authors || authors[0]?.ToString() != "兰源" ||
            doc["usage"]?.ToString() != "functions 定义独立功能的条件与行为。行为支持顺序执行、按优先顺序选择、随机选择及嵌套执行条件；compoundConditions 定义可复用条件，rules 描述同一条件场景的功能执行关系。") return;
        var note = doc["note"]?.ToString();
        if (note == "白酥：CakePet 通用模板角色。使用 1.21 条件与嵌套行为配置，动画帧和碎碎念资源保持独立。")
        {
            if (doc["appearance"] == null) Apply(doc, "白酥");
            return;
        }
        if (note is not ("猫形骨骼模板。在「形象」中调整所有动作共用的外观与挂件。" or
                         "白酥的骨骼版。在「形象」中调整所有动作共用的身体比例。") ||
            doc["appearance"] is not JsonObject form || form["model"]?.ToString() != "baisu/2") return;
        var preset = form["preset"]?.ToString() ?? "白酥";
        if (Profiles.ContainsKey(preset)) Apply(doc, preset);
    }
}
