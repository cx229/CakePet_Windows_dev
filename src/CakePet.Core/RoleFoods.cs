using System.Text.Json;

namespace CakePet.Core;

public sealed record FoodPicture(string Id,string Name,string Path,float Scale,float Angle);
public sealed record FoodOption(string Id,string Name,string? Art);

public sealed partial class RolePackage
{
    private readonly Dictionary<string,FoodPicture> pictures=new(StringComparer.Ordinal);
    public IEnumerable<FoodPicture> FoodPictures=>pictures.Values;
    public FoodPicture? Picture(string? id)=>id==null?null:pictures.GetValueOrDefault(id);
    private void LoadFoodPictures(JsonElement doc,List<string> warnings)
    {
        if(Prop(doc,"foodImages") is not {ValueKind:JsonValueKind.Array} list)return;
        foreach(var item in list.EnumerateArray())
        {
            if(item.ValueKind!=JsonValueKind.Object)continue;
            var id=Str(item,"id","");
            if(!id.StartsWith("custom-",StringComparison.Ordinal))continue;
            float Number(string field,float fallback)=>item.TryGetProperty(field,out var value)&&value.ValueKind==JsonValueKind.Number&&
                value.TryGetSingle(out var n)&&float.IsFinite(n)?n:fallback;
            try
            {
                var path=ResolveAsset(Str(item,"res",""));
                if(!File.Exists(path))throw new InvalidDataException();
                pictures.TryAdd(id,new(id,Str(item,"name","自定义食物"),path,
                    Math.Clamp(Number("scale",1),.4f,1.5f),Math.Clamp(Number("angle",0),-180,180)));
            }
            catch(Exception e) when(e is IOException or ArgumentException or InvalidDataException or UnauthorizedAccessException)
            {warnings.Add("无法加载角色食物 "+id);}
        }
    }
    public string FoodLabel(string art)=>Picture(art)?.Name??CatProfiles.Prop(art);
    public IEnumerable<string> SelectedFoods()
    {
        if(Appearance.ValueKind==JsonValueKind.Object&&Appearance.TryGetProperty("foodChoices",out var list)&&list.ValueKind==JsonValueKind.Array)
            foreach(var art in list.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()!).Distinct())
                if(CatTemplates.IsFoodArt(art)||Picture(art)!=null)yield return art;
    }
    // Only the template food function shares its lifecycle across visual choices.
    public IEnumerable<FoodOption> FoodOptions(string id,string name)
    {
        if(HasSkeletalAppearance&&SkeletonEnabled&&Authored?.Functions.TryGetValue(id,out var fn)==true&&
           (FunctionProgram.Field(fn,"useFoodChoices").ValueKind==JsonValueKind.True||
            FunctionProgram.Field(fn,"useFoodChoices").ValueKind==JsonValueKind.Undefined&&id=="f022"))
        {
            bool found=false;
            foreach(string art in SelectedFoods())
            {
                found=true;
                yield return new(id+"@"+art,FoodLabel(art),art);
            }
            if(found)yield break;
        }
        yield return new(id,name,null);
    }
}
