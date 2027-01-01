using System.Text.Json.Nodes;
using CakePet.Core;
using System.Windows;
using System.Windows.Controls;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private JsonObject savedModes=new();
    private Action? repaintBadges;
    private void CaptureSaved()
    {
        savedModes=editor.Modes.DeepClone().AsObject();
        repaintBadges?.Invoke();
    }

    private enum Badge { None, Saved, Pending }
    private static JsonNode? Difference(JsonNode? item,string field)
    {
        var value=item?[field];
        if(field=="comic"&&JsonNode.DeepEquals(value,item?["defaultComic"]))return null;
        if(field=="eyes"&&value is JsonObject eyes)
        {
            if(JsonNode.DeepEquals(value,item?["defaultEyes"]))return null;
            var effective=AppearanceLayers.Eyes(eyes);
            if(item?["defaultEyes"] is JsonObject original&&JsonNode.DeepEquals(effective,AppearanceLayers.Eyes(original)))return null;
            return effective;
        }
        return value is JsonObject {Count:0} or JsonArray {Count:0}?null:value;
    }
    private static Badge CompareBadge(JsonNode? item,JsonNode? saved)
    {
        var result=Badge.None;
        foreach(var field in new[]{"eyes","look","eyeCues","comic"})
        {
            var value=Difference(item,field);
            if(!JsonNode.DeepEquals(value,Difference(saved,field)))return Badge.Pending;
            if(value!=null)result=Badge.Saved;
        }
        return result;
    }
    private Badge MotionBadge(string id,int? frame=null)
    {
        var item=editor.Modes[id];var saved=savedModes[id];
        var keys=(item?["keyframes"]??item?["frames"]) as JsonArray;
        var old=(saved?["keyframes"]??saved?["frames"]) as JsonArray;
        Badge At(int i)=>CompareBadge(keys!=null&&i<keys.Count?keys[i]:null,old!=null&&i<old.Count?old[i]:null);
        if(frame is int index)return At(index);
        var result=CompareBadge(item,saved);
        for(int i=0;result!=Badge.Pending&&i<Math.Max(keys?.Count??0,old?.Count??0);i++)
            {var mark=At(i);if((int)mark>(int)result)result=mark;}
        return result;
    }
    private static void PaintBadge(TextBlock badge,Badge state)
    {
        badge.Visibility=state==Badge.None?Visibility.Collapsed:Visibility.Visible;
        badge.Text=state==Badge.Pending?"●":"○";
        badge.FontSize=13;badge.FontWeight=FontWeights.Bold;
        badge.Foreground=Ui.Brush(state==Badge.Pending?"ApricotInk":"SkyInk");
        badge.ToolTip=state==Badge.Pending?"本次修改":"素材包中的自定义配置";
    }
}
