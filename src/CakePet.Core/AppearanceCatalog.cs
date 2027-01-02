using System.Text.Json.Nodes;

namespace CakePet.Core;

// Stable renderer keys, independent of display labels and the installed package list.
public static class AppearanceCatalog
{
    public static readonly string[] Foods=["","白酥","芝麻酥","milk","糯米团","雪花酥","狼咪","咖啡喵","萤绒绒","薄荷猫","谐乐小喵","不死途","焦糖糕","冰糕","璃花猫","蜂蜜猫"];
    public static readonly (string Id,string Name)[] Eyes=new[]{("","圆眼"),("yuan","弯弯眼"),("nuomi","红边眼"),("yue","双红边眼"),("snow","水光眼"),("wolf","平顶眼"),("coffee","椭圆眼"),("firefly","萤光眼"),("bicolor","双色半睁眼"),("song","歌羽眼"),("ranger","暮红眼"),("crimson","绯夜眼"),("marchStar","冰晶星瞳"),("goldFlower","琉金花瞳"),("amber","琥珀眼"),("indigo","靛紫斜眼"),("storybook","童话圆眼"),("ring","圆环眼"),("stelle","星·翘睫眼"),("caelus","穹·斜圆眼")};
    public static readonly string[] EarTips=["lightEars","darkEars","jadeEars","whiteEarTips"];
    public static readonly string[] TailPatterns=["cloudTail","jadeTail","glowTail","whiteTip","lilacTail","seafoamTail","jadeStreak","indigoTail"];
    public static bool BodyDetail(string key)=>key is "stars" or "jadeScales"||EarTips.Contains(key)||TailPatterns.Contains(key);
    public static readonly (string Group,string Key,string Name,string Origin)[] Details=OfficialOutfits().Where(x=>BodyDetail(x.Key)).ToArray();
    public static readonly (string Group,string Key,string Name,string Origin)[] Outfits=OfficialOutfits().Where(x=>!BodyDetail(x.Key)).ToArray();
    private static (string Group,string Key,string Name,string Origin)[] OfficialOutfits()
    {
        var yue=CatProfiles.Display("月咪");
        var teng=CatProfiles.Display("腾咪");
        var dice=CatProfiles.Display("蜂蜜猫");
        return new (string Group,string Key,string Name,string Origin)[]{
            ("头部","visor","反光护目镜","游戏糕手"),("头部","shades","圆墨镜","墨镜猫咪"),
            ("耳部","lightEars","浅蓝耳尖","糯米团"),("耳部","darkEars","深色耳尖",teng),("耳部","jadeEars","青耳",yue),("耳部","whiteEarTips","白尖菱纹",dice),
            ("身体","jadeScales","龙鳞",yue),
            ("尾巴","cloudTail","云纹尾巴",teng),("尾巴","jadeTail","青尾",yue),
            ("尾巴","glowTail","萤光尾纹","萤绒绒"),("尾巴","whiteTip","浅色尾尖",$"不死喵、冰糕、魈、流浪者、童话猫、{dice}"),
            ("尾巴","lilacTail","淡紫尾纹","谐乐小喵"),("尾巴","seafoamTail","薄荷尾纹","薄荷猫"),
            ("耳部","wolfLock","蓝色耳饰","游戏糕手（银狼）"),
            ("耳部","honeyLeaf","青叶耳饰",dice),("颈部","honeyScarf","金扣领巾",dice),
            ("颈部","trailScarf","开拓者围巾","星、穹"),
            ("颈部","jadeBeads","降魔珠链","魈"),("颈部","windCharm","青绿金扣","流浪者"),
            ("颈部","knotCharm","白珠金羽","童话猫"),
            ("头部","silkHat","黑色礼帽","克猫猫"),("尾巴","jadeStreak","青玉尾纹","魈"),
            ("尾巴","indigoTail","靛紫渐变","流浪者"),
            ("头部","liCrown","琉璃花冠","璃花猫"),("颈部","liBell","朱红金铃","璃花猫"),
            ("耳部","iceFlower","冰花耳饰","冰糕"),
            ("头部","nightFlower","夜花","焦糖糕"),("耳部","moonHook","弯月耳坠","焦糖糕"),
            ("颈部","petalCollar","红花翻领","焦糖糕"),
            ("头部","rangerHat","白色牛仔帽",CatProfiles.Display("不死途")),("颈部","crescentCollar","红月领饰",CatProfiles.Display("不死途")),
            ("头部","songHalo","金色天环","谐乐小喵"),("背部","featherWings","白羽双翼","谐乐小喵"),
            ("颈部","starCape","星羽披肩","谐乐小喵"),("头部","starPatch","星纹眼罩","薄荷猫"),
            ("头部","dragonHorns","小龙角",yue),("头部","crownHorns","金色龙角",teng),
            ("耳部","earTag","红色耳饰","雪花酥"),("耳部","fireflyClip","青紫耳结","萤绒绒"),
            ("耳部","cloudEarring","青蓝耳饰",teng),("耳部","rubyDrop","红宝石耳坠","薄荷猫"),
            ("颈部","bell","铃铛项圈","元咪"),("颈部","bow","银灰蝴蝶结","糯米团"),("颈部","scarf","黑色三角围巾","墨镜猫咪"),
            ("颈部","goldRibbon","金黄领结","萤绒绒"),("颈部","tasselCollar","金扣流苏项圈",teng),
            ("颈部","starCollar","蓝星领饰","薄荷猫"),("尾巴","brassRing","黄铜尾环","薄荷猫"),
            ("前爪","goldGuard","金色护手",teng),
            ("前爪","wrapPaw","前爪绷带","芝麻酥"),("尾巴","wrapTail","尾巴绷带","芝麻酥"),("尾巴","stars","尾巴星座","糯米团")};

    }

    public static readonly string[] EyeFields=AppearanceLibrary.Parts.Where(p=>p.Keys.Split(' ').Contains("eyeStyle")||
        p.Keys.Split(' ').Contains("irisColor")).SelectMany(p=>p.Keys.Split(' ')).ToArray();
    public static JsonObject EyePreset(JsonObject form)
    {
        var result=new JsonObject();
        var look=AppearanceLibrary.Snapshot(form);
        foreach(var key in EyeFields)if(look[key] is {} v)result[key]=v.DeepClone();
        return result;
    }
    public sealed record Part(string Kind,string Id,string Name,JsonObject Data);
    public static IEnumerable<Part> List(JsonObject doc,string kind)
    {
        if(doc["appearance"] is not JsonObject form||!PackageAssets.CatModel(form))yield break;
        bool Available(JsonObject item)=>item["shared"]?.ToString()!="false"&&
            item["platform"]?.ToString() is null or "" or "windows" or "all";
        IEnumerable<JsonObject> Items(JsonNode? n)=>(n as JsonArray??new()).OfType<JsonObject>().Where(Available);
        if(kind=="eyes"){
            foreach(var preset in Items(doc["eyePresets"]))if(preset["look"] is JsonObject look&&
                Eyes.Any(e=>e.Id==look["eyeStyle"]?.ToString()))
                yield return new(kind,preset["id"]?.ToString()??"",preset["name"]?.ToString()??"自定义眼型",EyePreset(look));
            if(Available(form))yield return new(kind,"appearance","当前眼型",EyePreset(form));
        }else if(kind=="wear"){
            var seen=new HashSet<string>();
            foreach(var item in Items(doc["wardrobe"]).Concat(Items(form["attachments"]))){
                var uid=item["uid"]?.ToString()??item.ToJsonString();
                if(!seen.Add(uid)||!CatLayer.Mounts.Contains(item["mount"]?.ToString())||
                    item["res"]==null&&item["clip"]==null)continue;
                yield return new(kind,uid,item["name"]?.ToString()??item["clip"]?.ToString()??"装扮",item);
            }
        }else if(kind=="food"){
            foreach(var item in Items(doc["foodImages"]))if(item["id"]?.ToString() is string id&&id.StartsWith("custom-")&&item["res"]!=null)
                yield return new(kind,id,item["name"]?.ToString()??"食物",item);
        }
    }
}
