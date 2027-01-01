using System.Text.Json;
using static CakePet.Core.FunctionProgram;

namespace CakePet.Core;

// Preview is an independent authored scope, not a running physical role.
public sealed class PreviewPlayer
{
    private readonly RolePackage package;
    private readonly Random random;
    private readonly FunctionRuntime? functions;
    private readonly string style;
    private readonly bool tapEnabled;
    private bool reaction;
    public AnimationCursor? Cursor {get;private set;}
    public PreviewPlayer(RolePackage package,string style,bool tapEnabled=true,Random? random=null)
    {
        this.package=package;this.style=style;this.tapEnabled=tapEnabled;this.random=random??new Random();
        if(package.Authored!=null)
        {
            functions=new FunctionRuntime(package.Authored,this.random,"preview"){ReadSystem=Read,ExecuteAction=Execute};
            functions.Dispatch("preview.started");if(Cursor==null)Select();
        }
        else Select();
    }
    private object? Read(string key)=>key switch{"self.previewStyle" or "self.previewSource"=>style,"self.previewPatEnabled"=>tapEnabled,_=>null};
    private bool Execute(string id,JsonElement action,bool refresh)
    {
        if(Text(Field(action,"type"))!="animation.set")return false;
        if(reaction&&Cursor is {Ended:false}&&functions?.CurrentEvent!="input.tap"&&Field(action,"interrupt").ValueKind!=JsonValueKind.True)return false;
        var modes=Items(Field(action,"modes")).Select(Text).Where(CanShow).Distinct().ToArray();
        if(modes.Length==0)return false;
        if(Field(action,"avoidCurrent").ValueKind==JsonValueKind.True&&modes.Length>1&&Cursor!=null)modes=modes.Where(x=>x!=Cursor.Mode.Id).ToArray();
        Cursor=new AnimationCursor(package,modes[random.Next(modes.Length)],random);
        reaction=functions?.CurrentEvent=="input.tap";return true;
    }
    // A demonstration rig in a classic image pack is not its character.
    private bool CanShow(string id)
    {
        if(!package.IsPlayable(id))return false;
        if(package.HasSkeletalAppearance&&package.SkeletonEnabled)return true;
        var seen=new HashSet<string>();
        while(seen.Add(id)&&package.Modes.TryGetValue(id,out var m))
        {
            if(RolePackage.IsSkeletal(m))return false;
            if(m.Loop==LoopKind.Infinite||m.Next==null)break;
            id=m.Next;
        }
        return true;
    }
    private void Select()
    {
        reaction=false;
        Cursor=null;
        if(style=="blank")return;
        if(functions!=null)
        {
            functions.Dispatch("animation.selection");
            if(Cursor==null)functions.Dispatch(refresh:true);
            if(Cursor!=null)return;
        }
        var path=style switch{"summoned"=>"menu/summoned","preview"=>"menu/preview","standby"=>"standby/pool",_=>"standby/static_pool"};
        foreach(var candidate in new[]{path,"standby/static_pool","standby/pool"}.Distinct())
        {
            var modes=package.Candidates(candidate).Where(CanShow).ToArray();
            if(modes.Length==0&&candidate=="menu/summoned"&&CanShow("外出")&&
                package.CatAt(package.Modes["外出"].Frames[0])?.Has("outing")==true)
                modes=["外出"];
            if(modes.Length==0)continue;
            // Creation cards are stable across repeated visits.
            Cursor=new AnimationCursor(package,style=="preview"?modes[0]:modes[random.Next(modes.Length)],random);
            return;
        }
        var fallback=new[]{"静坐","静态形象","趴着","走路"}.Concat(package.PlayableModes)
            .Where(id=>id!="食物"&&!id.StartsWith("骨骼")&&CanShow(id))
            .FirstOrDefault(id=>package.CatAt(package.Modes[id].Frames[0])?.HasBody!=false);
        if(fallback!=null)Cursor=new AnimationCursor(package,fallback,random);
    }
    public void Tap()
    {
        if(!tapEnabled||style=="summoned")return;
        if(functions!=null){functions.Dispatch("input.tap");return;}
        IReadOnlyList<string> modes=package.Candidates("pat_head/pat_head").Where(CanShow).ToArray();
        if(modes.Count>0){Cursor=new AnimationCursor(package,modes[random.Next(modes.Count)],random);reaction=true;}
    }
    public void Advance(long ms)
    {
        if(ms<0)throw new ArgumentOutOfRangeException(nameof(ms));
        int budget=64;
        while(Cursor!=null&&ms>0&&budget-->0)
        {
            ms=Cursor.Advance(ms);
            if(!Cursor.Ended)return;
            Select();
        }
    }
}
