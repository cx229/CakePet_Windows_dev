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
            var targets=owners.Distinct().Where(Has).ToArray();
            var item=new MenuItem{Header="清除"+name+"的"+(field==null?section:"此项")+"设置",IsEnabled=targets.Length>0};
            item.Click+=(_,_)=>{
                player.SetPaused(true);
                if(confirm&&Notice.Show($"将恢复 {targets.Length} 处动作或帧设置。保留基础形象、预设表情和上传的素材。",item.Header.ToString()!,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                foreach(var owner in targets)
                {
                    if(expression)
                    {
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
