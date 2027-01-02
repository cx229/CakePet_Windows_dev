using CakePet.Core;
using Symbol=CakePet.Windows.NativeMenu.Symbol;
namespace CakePet.Windows;

internal static class RoleMenus
{
    internal sealed record Feature(string Name,Func<RoleSettings,bool> Get,Func<RoleSettings,bool,RoleSettings> Set,Func<RolePackage?,bool> Supported,Func<GlobalFeatureLimits,bool> Allowed,Func<GlobalFeatureLimits,bool,GlobalFeatureLimits> SetLimit,string? Section=null);
    internal static readonly Feature[] Switches={
        new("点击穿透",s=>s.ClickThrough,(s,v)=>s with{ClickThrough=v},_=>true,g=>g.ClickThrough,(g,v)=>g with{ClickThrough=v}),
        new("投食",s=>s.Feed,(s,v)=>s with{Feed=v},_=>true,g=>g.Feed,(g,v)=>g with{Feed=v},"feed"),
        new("移动",s=>s.Move,(s,v)=>s with{Move=v},_=>true,g=>g.Move,(g,v)=>g with{Move=v},"motion"),
        new("鼠标跟随",s=>s.MouseFollow,(s,v)=>s with{MouseFollow=v},_=>true,g=>g.MouseFollow,(g,v)=>g with{MouseFollow=v},"mouse"),
        new("自动攀爬",s=>s.Climb,(s,v)=>s with{Climb=v},p=>p!=null,g=>g.Climb,(g,v)=>g with{Climb=v},"motion"),
        new("飞跃",s=>s.Leap,(s,v)=>s with{Leap=v},_=>true,g=>g.Leap,(g,v)=>g with{Leap=v},"motion")
    };
    // Preserve the authored action pool, including its order within each submenu.
    internal static NativeMenu.Item[] ActionMenu(RolePackage pack,IEnumerable<string> recent,Func<string,NativeMenu.Item> make)
    {
        var pool=pack.Candidates("menu/pool").Distinct(StringComparer.Ordinal).ToArray();
        if(pool.Length<=10)return pool.Select(make).ToArray();
        var available=pool.ToHashSet(StringComparer.Ordinal);
        var menu=new List<NativeMenu.Item>();
        NativeMenu.Item Folder(string title,NativeMenu.Item[] children)=>
            new(title,Enabled:children.Any(i=>i.Enabled),Children:children,Icon:Symbol.Play);
        var history=recent.Where(available.Contains).Distinct().Take(5).Select(make).ToArray();
        if(history.Length>0){menu.Add(Folder("最近播放",history));menu.Add(new(null,Enabled:false));}
        var groups=pool.GroupBy(id=>pack.ModeTags(id).LastOrDefault()??"其他动作")
            .ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.Ordinal);
        foreach(var label in pack.ModeGroupOrder.Concat(groups.Keys).Distinct()){
            if(!groups.TryGetValue(label,out var ids))continue;
            var entries=ids.Length<=14?ids.Select(make).ToArray():ids.Chunk(12)
                .Select(part=>Folder(part.Length==1?part[0]:part[0]+" … "+part[^1],part.Select(make).ToArray())).ToArray();
            menu.Add(Folder(label,entries));
        }
        return menu.ToArray();
    }
    internal static IReadOnlyList<NativeMenu.Item> Build(RoleSettings settings,GlobalFeatureLimits limits,RolePackage? pack,IReadOnlyList<PetWindow> live,PetWindow? instance,
        Action? summon,Action recall,Action openSettings,Action<Func<RoleSettings,RoleSettings>> change,Action clearFood,bool hasFood,bool thinkingAllowed=true)
    {
        var items=new List<NativeMenu.Item>();
        IReadOnlyList<PetWindow> targets=instance==null?live:new[]{instance};
        bool active=live.Count>0;
        if(instance!=null)items.Add(new(instance.RoleName+"  ·  #"+instance.InstanceNumber,Enabled:false,Heading:true,Icon:Symbol.Pet,Portrait:instance.MenuPortrait));
        void Each(Action<PetWindow> action){foreach(var p in targets.ToArray())action(p);}
        NativeMenu.Item TargetAction(string label,Action<PetWindow> action,Func<PetWindow,bool>? allowed=null,Symbol icon=Symbol.None)
        {
            allowed??=_=>true;
            var enabled=targets.Where(allowed).ToArray();
            if(instance!=null||targets.Count<=1)return new(label,()=>{foreach(var p in enabled)action(p);},enabled.Length>0,Icon:icon);
            var children=new List<NativeMenu.Item>{new("全部实例",()=>{foreach(var p in enabled)action(p);},enabled.Length>0),new(null)};
            children.AddRange(targets.Select(p=>new NativeMenu.Item("实例 "+p.InstanceNumber,()=>action(p),allowed(p))));
            return new(label,Enabled:enabled.Length>0,Children:children,Icon:icon);
        }
        if(pack?.Profiles.Active(settings) is {} profile)
            items.Add(new("玩法方案 · "+profile.Name,Children:pack.Profiles.Choices.Select(c=>
                new NativeMenu.Item(c.Name,()=>change(s=>pack.Profiles.Switch(s,c.Id)),true,c.Id==profile.Id)).ToArray(),Icon:Symbol.Play));
        if(active)
        {
            items.Add(TargetAction("摸摸头",p=>p.Pat(),p=>p.CanPat,Symbol.Pat));
            if(pack?.Profiles.Shows(settings,"feed")!=false&&pack?.HasFood(settings)!=false){
            var disabled=pack?.Profiles.Disabled(settings);
            var foodChoices=pack?.Authored?.Foods().Where(f=>disabled?.Contains(f.Id)!=true&&f.Modes.Any(pack.IsPlayable))
                .SelectMany(f=>pack.FoodOptions(f.Id,f.Name)).Where(f=>settings.DisabledFoods?.Contains(f.Id)!=true).ToArray();
            if(foodChoices is {Length:>1})
            {
                var choices=new List<NativeMenu.Item>{TargetAction("随机投食",p=>p.FeedNow(),p=>p.CanFeed)};
                choices.AddRange(foodChoices.Select(f=>TargetAction(f.Name,p=>p.FeedNow(f.Id),p=>p.CanFeed,Symbol.Fish)));
                items.Add(new("立即投食",Enabled:targets.Any(p=>p.CanFeed),Children:choices,Icon:Symbol.Fish));
            }
            else if(foodChoices is {Length:1})items.Add(TargetAction("立即投食",p=>p.FeedNow(foodChoices[0].Id),p=>p.CanFeed,Symbol.Fish));
            else items.Add(TargetAction("立即投食",p=>p.FeedNow(),p=>p.CanFeed&&foodChoices==null,Symbol.Fish));
            }
            var animations=pack==null?Array.Empty<NativeMenu.Item>():ActionMenu(pack,
                targets.SelectMany(p=>p.RecentAnimations).OrderByDescending(a=>a.When).Select(a=>a.Mode),
                mode=>TargetAction(mode,p=>p.PlayMenuAnimation(mode),p=>p.CanMenuAnimation));
            if(animations.Length>0)items.Add(new("播放动作",Enabled:animations.Any(a=>a.Enabled),Children:animations,Icon:Symbol.Play));
            items.Add(TargetAction("定格当前画面",p=>p.Freeze(),icon:Symbol.Camera));
            items.Add(new(null));
            items.Add(new("归位",()=>Each(p=>p.ReturnHome()),Icon:Symbol.Home));
            items.Add(new("恢复大小",()=>Each(p=>p.ResetSize()),Icon:Symbol.Size));
        }
        else if(summon!=null)items.Add(new("召唤",summon,Icon:Symbol.Sun));
        items.Add(new(null));
        var quick=new List<NativeMenu.Item>();
        foreach(var feature in Switches)
        {
            if(feature.Section is {} key&&(pack?.Profiles.Shows(settings,key)==false||key=="feed"&&pack?.HasFood(settings)==false))continue;
            bool supported=feature.Supported(pack);
            bool on=feature.Get(settings);
            bool allowed=feature.Allowed(limits);
            bool parentAllowed=feature.Name switch{"自动攀爬" or "鼠标跟随"=>limits.Move,"飞跃"=>limits.Move&&limits.Climb,_=>true};
            string label=feature.Name+(!allowed||!parentAllowed?"（全局限制）":"");
            quick.Add(new(label,()=>change(s=>feature.Set(s,!on)),supported&&allowed&&parentAllowed,on));
        }
        if(pack?.Profiles.Shows(settings,"forage")!=false)quick.Add(new("自动觅食",()=>change(s=>s with{Forage=!s.Forage}),limits.Move,settings.Forage));
        if(pack?.Profiles.Shows(settings,"thinking")!=false)quick.Add(new(thinkingAllowed?"碎碎念":"碎碎念（全局限制）",()=>change(s=>s with{Thinking=!s.Thinking}),thinkingAllowed,settings.Thinking));
        items.Add(new("快捷开关",Children:quick,Icon:Symbol.Switch));
        if(active)
        {
            bool frozen=targets.Any(p=>p.HasFreezes);
            items.Add(new("清理",Enabled:hasFood||frozen,Icon:Symbol.Clean,Children:[
                new("清除食物",clearFood,hasFood),
                new("清除定格",()=>Each(p=>p.ClearFreezes()),frozen)]));
        }
        items.Add(new("角色设置",openSettings,Icon:Symbol.Gear));
        if(active){items.Add(new(null));items.Add(new(live.Count>1?"召回全部实例":"召回",recall,Icon:Symbol.Moon));}
        return items;
    }
}
