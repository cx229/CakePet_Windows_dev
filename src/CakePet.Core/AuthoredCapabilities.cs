using System.Text.Json.Nodes;
namespace CakePet.Core;
public sealed record AuthoredActionCapability(string Id,string Name,string Scopes,string Help)
{
    public bool AppliesTo(string scope)=>Scopes.Split(',').Contains(scope,StringComparer.Ordinal);
}
public static class AuthoredCapabilities
{
    public static IReadOnlyDictionary<string,AuthoredActionCapability> Actions {get;}=new AuthoredActionCapability[]{
        new("animation.set","播放动画","role,preview,food","从候选动画中选择播放。"),
        new("thinking.set","播放碎碎念","role","设置碎碎念的文本与播放策略。"),
        new("variable.set","修改变量","role,preview,food","修改当前对象的自定义变量。"),
        new("variable.clear","清除变量","role,preview,food","清除变量的运行时值。"),
        new("size.set","设置大小","role","将角色大小设置为指定倍率。"),
        new("size.add","增加大小","role","增加角色当前大小倍率。"),
        new("size.subtract","减小大小","role","减小角色当前大小倍率。"),
        new("size.multiply","按倍率缩放","role","将角色当前大小乘以指定倍率。"),
        new("size.reset","恢复角色大小","role","恢复当前实例至大小滑条标记的默认值。"),
        new("opacity.set","设置透明度","role,food","设置对象的透明度，数值范围 0 至 1。"),
        new("facing.randomize","随机朝向","role","随机选择角色朝向。"),
        new("facing.set","设置朝向","role","设置角色朝向左方或右方。"),
        new("facing.reverse","反转朝向","role","反转当前朝向。"),
        new("facing.target","朝向对象","role","面向选择的角色或食物。"),
        new("physics.leap","飞跃","role","从当前边缘飞向另一个边缘。"),
        new("physics.leapTo","向对象飞跃","role","向目标对象所在方向飞跃。"),
        new("food.create","投放食物","role","生成一个素材包中的食物。"),
        new("food.forageAbandon","放弃当前觅食目标","role","放弃当前目标，食物移动后可以重新选择。"),
        new("food.forageSuppress","禁用自动觅食","role","条件持续满足时暂停自动觅食。"),
        new("food.refreshSuppress","禁用食物自动刷新","role","条件持续满足时暂停自动刷新食物。"),
        new("timer.start","开始倒计时","role","按指定秒数开始或重新开始倒计时。"),
        new("timer.cancel","停止倒计时","role","取消指定倒计时。"),
        new("timer.stop","停止倒计时","role","取消指定倒计时。"),
        new("timer.pause","暂停倒计时","role","暂停指定倒计时，保留剩余时间。"),
        new("timer.resume","恢复倒计时","role","继续已暂停的倒计时。"),
        new("actions.sequence","顺序执行","role,food,preview","依次执行满足条件的子行为。"),
        new("actions.priority","按优先顺序选择","role,food,preview","选择第一个满足条件的子行为。"),
        new("actions.random","随机选择","role,food,preview","按权重随机选择一个符合条件的子行为。"),
        new("movement.approach","靠近对象","role","向目标对象移动至指定距离。"),
        new("movement.retreat","远离对象","role","远离目标对象至指定距离。"),
        new("movement.targetStop","停止目标移动","role","停止当前对象导航。"),
        new("movement.forageStop","停止觅食","role","停止当前觅食过程。"),
        new("movement.stop","停止移动","role","停止目标移动和觅食。"),
        new("food.name.set","修改食物名称","food","为当前食物设置名称。"),
        new("config.set","修改角色设置","role","修改当前角色设置中的指定设置。"),
        new("menu.open","打开角色菜单","role","打开角色的交互菜单。"),
        new("role.freeze","生成定格画面","role","在当前位置生成角色定格画面。"),
        new("role.returnHome","角色归位","role","将角色召回到初始位置。"),
    }.ToDictionary(x=>x.Id,StringComparer.Ordinal);
    public static string ActionName(string id)=>Actions.TryGetValue(id,out var a)?a.Name:id;
    public static string VariableName(string reference)
    {
        var key=reference.Trim('[',']');return key.StartsWith("self.config.",StringComparison.Ordinal)&&RoleSettingCapabilities.Entries.TryGetValue(key[12..],out var s)?s.Name:reference;
    }
    public static string? ActionIssue(JsonObject action,JsonObject document,string scope)
    {
        var id=action["type"]?.ToString()??"";
        if(!Actions.TryGetValue(id,out var capability))return "此行为尚未在 Windows 引擎实现："+id;
        if(!capability.AppliesTo(scope))return "此行为不适用于当前对象。";
        if(id=="animation.set")
        {
            var modes=action["modes"] as JsonArray;
            if(modes==null||modes.Count==0)return "未选择动画。";
            var missing=modes.Where(x=>x==null||document["modes"] is not JsonObject catalog||!catalog.ContainsKey(x.ToString())).Select(x=>x?.ToString()??"空引用").ToArray();
            if(missing.Length>0)return "动画不存在："+string.Join("、",missing);
        }
        if(id=="variable.set"||id=="variable.clear")
        {
            var key=action["variable"]?.ToString()??"";if(key.StartsWith("self.vars."))key=key[10..];
            if(document["variables"] is not JsonObject vars||!vars.ContainsKey(key))return "变量不存在："+key;
        }
        if(id=="config.set"&&!RoleSettingCapabilities.Entries.ContainsKey(action["setting"]?.ToString()??""))return "此设置不受 Windows 支持。";
        if(id.StartsWith("actions.",StringComparison.Ordinal)&&(action["actions"] is not JsonArray children||children.Count==0))return "尚未添加子行为。";
        return null;
    }
}
