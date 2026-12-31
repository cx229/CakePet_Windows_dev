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
        var modes=Items(Field(action,"modes")).Select(Text).Where(package.IsPlayable).Distinct().ToArray();
        if(modes.Length==0)return false;
        if(Field(action,"avoidCurrent").ValueKind==JsonValueKind.True&&modes.Length>1&&Cursor!=null)modes=modes.Where(x=>x!=Cursor.Mode.Id).ToArray();
        Cursor=new AnimationCursor(package,modes[random.Next(modes.Length)],random);
        reaction=functions?.CurrentEvent=="input.tap";return true;
    }
    private void Select()
    {
        reaction=false;
        if(functions!=null)
        {
            Cursor=null;functions.Dispatch("animation.selection");if(Cursor==null)functions.Dispatch(refresh:true);
            if(Cursor==null&&!package.SkeletonEnabled&&package.PlayableModes.FirstOrDefault() is {} fallback)Cursor=new AnimationCursor(package,fallback,random);
            return;
        }
        var path=style switch{"summoned"=>"menu/summoned","preview"=>"menu/preview","standby"=>"standby/pool",_=>"standby/static_pool"};
        var modes=package.Candidates(path);
        if(modes.Count==0&&style!="summoned")modes=package.Candidates("standby/pool");
        if(modes.Count==0&&!package.SkeletonEnabled)modes=package.PlayableModes;
        Cursor=modes.Count>0?new AnimationCursor(package,modes[random.Next(modes.Count)],random):null;
    }
    public void Tap()
    {
        if(!tapEnabled||style=="summoned")return;
        if(functions!=null){functions.Dispatch("input.tap");return;}
        var modes=package.Candidates("pat_head/pat_head");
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
