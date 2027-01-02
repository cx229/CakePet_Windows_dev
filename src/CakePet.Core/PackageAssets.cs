using System.Text.Json.Nodes;

namespace CakePet.Core;

// Installed package IDs are local. Content IDs and versions travel with borrowed assets.
public static class PackageAssets
{
    public static bool Identical(string source,string installed)
    {
        static IEnumerable<string> Files(string root)
        {
            foreach(var entry in new DirectoryInfo(root).EnumerateFileSystemInfos()){
                if((entry.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("素材包包含链接");
                if(entry is DirectoryInfo folder){foreach(var file in Files(folder.FullName))yield return file;}
                else yield return entry.FullName;
            }
        }
        try{
            if(!RoleLook.SameFile(Path.Combine(source,"modes.jsonc"),Path.Combine(installed,"modes.jsonc")))return false;
            var local=Files(installed).ToDictionary(x=>Path.GetRelativePath(installed,x),StringComparer.Ordinal);
            foreach(var file in Files(source)){
                var key=Path.GetRelativePath(source,file);
                if(!local.Remove(key,out var match)||key!="modes.jsonc"&&!RoleLook.SameFile(file,match))return false;
            }
            return local.Count==0;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
    }
    public static IEnumerable<string> CustomFoods(JsonObject form)
    {
        var options=form["foodChoices"] as JsonArray??new();
        return options.Select(n=>n?.ToString()??"").Append(form["foodChoice"]?.ToString()??"")
            .Where(k=>k.StartsWith("custom-",StringComparison.Ordinal)).Distinct();
    }
    public static void CopyFoodChoices(JsonObject form,PackageEditor source,PackageEditor dest)
    {
        var ids=CustomFoods(form).ToArray();if(ids.Length==0)return;
        var choices=(source.Document["foodImages"] as JsonArray??new()).OfType<JsonObject>().ToArray();
        var imported=new Dictionary<string,string>();
        var local=dest.Document["foodImages"] as JsonArray??new();
        var additions=new List<JsonObject>();
        foreach(string id in ids){
            var definition=choices.FirstOrDefault(o=>o["id"]?.ToString()==id)
                ??throw new InvalidDataException("缺少自定义食物定义："+id);
            var item=definition.DeepClone().AsObject();
            item["res"]=dest.CopyImageFrom(source.Root,item["res"]?.ToString()??"","角色食物");
            var same=local.OfType<JsonObject>().FirstOrDefault(o=>{
                var test=o.DeepClone().AsObject();test["id"]=id;return JsonNode.DeepEquals(test,item);
            });
            if(same!=null){imported[id]=same["id"]!.ToString();continue;}
            string key=local.OfType<JsonObject>().Any(o=>o["id"]?.ToString()==id)?"custom-"+Guid.NewGuid().ToString("N"):id;
            item["id"]=key;imported[id]=key;additions.Add(item);
        }
        if(local.Parent==null)dest.Document["foodImages"]=local;
        foreach(var item in additions)local.Add(item);
        if(imported.TryGetValue(form["foodChoice"]?.ToString()??"",out var main))form["foodChoice"]=main;
        if(form["foodChoices"] is JsonArray list)
            for(int i=0;i<list.Count;i++)if(imported.TryGetValue(list[i]?.ToString()??"",out var key))list[i]=key;
    }

    public static bool CatModel(JsonObject? look)=>look?["model"]?.ToString() is "baisu/1" or "baisu/2";
    public static string Version(JsonObject doc)=>doc["contentVersion"]?.ToString()??"";
    public static void Credit(JsonObject look,JsonObject doc,string type,string resource)
    {
        var credits=(look["sourceAuthors"]??=new JsonArray()).AsArray();
        var authors=(doc["authors"] as JsonArray??new()).Concat(doc["appearance"]?["sourceAuthors"] as JsonArray??new());
        foreach(var name in authors.OfType<JsonValue>().Select(x=>x.ToString()).Where(s=>s.Length>0).Distinct().ToArray())
            if(!credits.Any(n=>n?.ToString()==name))credits.Add(name);
        var records=(look["sources"]??=new JsonArray()).AsArray();
        var info=new JsonObject{["package"]=doc["id"]?.DeepClone(),["name"]=doc["name"]?.DeepClone(),
            ["version"]=Version(doc),["kind"]=type,["resource"]=resource};
        if(!records.Any(n=>JsonNode.DeepEquals(n,info)))records.Add(info);
    }
}
