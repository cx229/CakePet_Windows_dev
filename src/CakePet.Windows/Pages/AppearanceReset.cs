using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static Button FieldMenu(CatPlayer player,string field)
    {
        var button=Ui.More();
        button.ToolTip="清除此项的动作设置";
        button.Width=24;button.Margin=new Thickness(1,0,0,0);
        var menu=button.ContextMenu!;
        menu.Opened+=(_,_)=>{menu.Items.Clear();player.FillMenu?.Invoke(menu,field);};
        return button;
    }

    // A numeric setting may be inherited from a common key. Preserve it on
    // the other side when clearing only one eye, including inside a cue.
    private static void ClearEyeSetting(JsonObject owner,string field)
    {
        if(owner["eyes"] is not JsonObject eyes)return;
        var parts=field.Split(':',2);
        string target=parts[0],key=parts[1];
        var preset=owner["defaultEyes"] as JsonObject;
        var defaults=AppearanceLayers.Eyes(preset);
        if(key=="transition")
        {
            if(preset?["transition"] is {} transition)eyes[key]=transition.DeepClone();
            else eyes.Remove(key);
        }
        else
        {
            var prior=AppearanceLayers.Eyes(eyes);
            if(key=="type"&&eyes["independent"]==null&&eyes["left"]!=null&&eyes["right"]==null)
                eyes["right"]=eyes["left"]!.DeepClone();
            if(key=="type")eyes["independent"]=true;
            foreach(string side in new[]{"left","right"})
            {
                bool selected=target=="both"||target==side;
                if(key=="type")
                {
                    if(!selected)continue;
                    if(preset?[side]!=null||side=="right"&&preset?["left"]!=null&&preset?["independent"]?.ToString()!="true")
                        eyes[side]=defaults[side]!.DeepClone();
                    else eyes.Remove(side);
                    continue;
                }
                if(!selected&&eyes[key]==null)continue;
                var value=(selected?defaults:prior)[side+"Values"]?[key];
                if(value!=null)AppearanceLayers.Ensure(eyes,side+"Values")[key]=value.DeepClone();
                else if(eyes[side+"Values"] is JsonObject overrides)
                {
                    overrides.Remove(key);
                    if(overrides.Count==0)eyes.Remove(side+"Values");
                }
            }
            if(key!="type")eyes.Remove(key);
        }
        if(!eyes.Any(p=>p.Key!="independent"))owner.Remove("eyes");
        else if(preset!=null&&JsonNode.DeepEquals(AppearanceLayers.Eyes(eyes),defaults))owner["eyes"]=preset.DeepClone();
    }

    private void AddClearOptions(ContextMenu menu,CatPlayer player,IEnumerable<string> ids,string section,string? field,Action completed)
    {
        string? wearable=field?.StartsWith("wear:")==true?field[5..]:null;
        bool Match(string key)=>field!=null?field==key:Category(key)==section;
        bool expression=section=="表情";
        bool Has(JsonObject owner)=>expression
            ?owner["eyeCues"]!=null||!JsonNode.DeepEquals(owner["eyes"],owner["defaultEyes"])
            :wearable!=null?AppearanceLayers.Layer(owner)?["wear"]?[wearable]!=null
            :AppearanceLayers.Layer(owner)?.Any(pair=>Match(pair.Key))==true;
        IEnumerable<JsonObject> Family(JsonObject mode)
        {
            yield return mode;
            if((mode["keyframes"]??mode["frames"]) is JsonArray frames)
                foreach(var frame in frames.OfType<JsonObject>())yield return frame;
        }
        void Add(string name,IEnumerable<JsonObject> owners,bool confirm)
        {
            if(expression&&field!=null)
            {
                owners=owners.SelectMany(t=>t["eyeCues"] is JsonArray points?points.OfType<JsonObject>().Prepend(t):new[]{t});
            }
            bool Affected(JsonObject owner)
            {
                if(!Has(owner))return false;
                if(!expression||field==null)return true;
                var before=owner["eyes"] as JsonObject;
                if(before==null)return false;
                var probe=new JsonObject{["eyes"]=before.DeepClone(),["defaultEyes"]=owner["defaultEyes"]?.DeepClone()};
                ClearEyeSetting(probe,field);
                if(JsonNode.DeepEquals(before,owner["defaultEyes"]))return false;
                if(probe["eyes"]==null)return true;
                var oldLook=AppearanceLayers.Eyes(before);
                var newLook=AppearanceLayers.Eyes(probe["eyes"] as JsonObject);
                if(!JsonNode.DeepEquals(oldLook,newLook))return true;
                // An explicit "auto" still masks a parent layer.
                return field.EndsWith(":type")&&new[]{"left","right"}.Any(side=>before[side]!=null&&probe["eyes"]?[side]==null);
            }
            var targets=owners.Distinct().Where(Affected).ToArray();
            var item=new MenuItem{Header="清除"+name+"的"+(field==null?section:"此项")+"设置",IsEnabled=targets.Length>0};
            item.Click+=(_,_)=>{
                player.SetPaused(true);
                if(confirm&&Notice.Show($"将恢复 {targets.Length} 处动作或帧设置。保留基础形象、预设表情和上传的素材。",item.Header.ToString()!,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                foreach(var owner in targets)
                {
                    if(expression)
                    {
                        if(field!=null){ClearEyeSetting(owner,field);continue;}
                        if(owner["defaultEyes"] is {} original)owner["eyes"]=original.DeepClone();
                        else owner.Remove("eyes");
                        owner.Remove("eyeCues");
                    }
                    else if(AppearanceLayers.Layer(owner) is {} patch)
                    {
                        if(wearable!=null&&patch["wear"] is JsonObject changes)
                        {
                            changes.Remove(wearable);
                            if(changes.Count==0)patch.Remove("wear");
                        }
                        else foreach(string key in patch.Select(p=>p.Key).Where(Match).ToArray())patch.Remove(key);
                        if(patch.Count==0)owner.Remove("look");
                    }
                }
                completed();
            };
            menu.Items.Add(item);
        }
        if(player.FrameEditing)Add("所选帧",player.Targets(),false);
        if(player.Scope.Kind==RangeKind.Multiple)Add("所选动作",player.Targets().SelectMany(Family),true);
        if(player.Id!="")Add("当前动作",Family(player.ModeData),true);
        Add("全部动作",ids.SelectMany(id=>Family(editor.Mode(id))),true);
    }
}
