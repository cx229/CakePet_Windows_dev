using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Keep recovery operations in the range menu. A frame can have its own
    // look; deleting a motion override must not touch the shared base.
    private void AddClearOptions(ContextMenu menu,CatPlayer player,IEnumerable<string> ids,
        string section,JsonObject basis,Action completed)
    {
        bool expression=section=="表情";
        bool InSection(string key)=>Category(key)==section||section=="外观"&&key=="wrapColor";
        void Option(string label,Action run)
        {
            var item=new MenuItem{Header=label};
            item.Click+=(_,_)=>run();
            menu.Items.Add(item);
        }
        if(expression&&player.CanRestoreEyes?.Invoke()==true)
            Option("恢复默认",()=>player.RestoreEyes?.Invoke());

        if(!expression&&player.Scope.Kind==RangeKind.Whole)
        {
            var original=SessionLibrary().Original(AppearanceLibrary.Name(basis));
            var keys=AppearanceLibrary.Parts.SelectMany(part=>part.Keys.Split(' '))
                .Where(key=>InSection(key)&&key!="faceStyle").Distinct().ToArray();
            if(keys.Any(key=>!JsonNode.DeepEquals(basis[key],original[key])))
                Option("恢复默认"+section,()=>{
                    if(Notice.Show($"恢复当前形象的默认{section}？各动作和帧的单独设置会保留。","恢复默认"+section,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                    foreach(string key in keys)
                        if(original[key] is {} value)basis[key]=value.DeepClone();else basis.Remove(key);
                    completed();
                });
        }
        if(section=="比例")
            Option("统一设为 100%",()=>{
                foreach(var owner in player.Targets())
                {
                    var patch=player.Patch(owner);
                    foreach(var field in new[]{"headSize","headWidth","earSize","bodyWidth","pawSize","tailLength","lineWidth"})patch[field]=1;
                }
                completed();
            });

        bool Has(JsonObject owner)=>expression
            ?owner["eyeCues"] is JsonArray {Count:>0}||Difference(owner,"eyes")!=null
            :AppearanceLayers.Layer(owner)?.Any(p=>InSection(p.Key))==true;
        IEnumerable<JsonObject> Family(JsonObject mode)
        {
            yield return mode;
            if((mode["keyframes"]??mode["frames"]) is JsonArray frames)
                foreach(var frame in frames.OfType<JsonObject>())yield return frame;
        }
        void Clear(string range,IEnumerable<JsonObject> owners,bool confirm)
        {
            var targets=owners.Distinct().Where(Has).ToArray();
            if(targets.Length==0)return;
            string label="清除"+range+"的"+section+"设置";
            Option(label,()=>{
                player.SetPaused(true);
                if(confirm&&Notice.Show($"将恢复 {targets.Length} 处动作或帧设置。保留基础形象、预设表情和上传的素材。",label,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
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
                        foreach(string key in patch.Select(p=>p.Key).Where(InSection).ToArray())patch.Remove(key);
                        if(patch.Count==0)owner.Remove("look");
                    }
                }
                completed();
            });
        }
        if(player.FrameEditing)
        {
            var frames=player.Targets();
            Clear(frames.Length>1?"所选帧":"当前帧",frames,frames.Length>1);
        }
        if(player.Scope.Kind==RangeKind.Multiple)Clear("所选动作",player.Targets().SelectMany(Family),true);
        if(player.Id!="")Clear("当前动作",Family(player.ModeData),true);
        Clear("全部动作",ids.SelectMany(id=>Family(editor.Mode(id))),true);
    }
}
