using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private enum RangeKind { Whole, Action, Frames }
    private sealed class ScopeState
    {
        public RangeKind Kind;
        public string Clip="";
        public int Anchor;
        public HashSet<int> Selected=[];
        public bool Left=true,Right=true;
    }
    private readonly ScopeState appearanceScope=new();
    private sealed partial class CatPlayer
    {
        public ScopeState Scope=new(){Kind=RangeKind.Frames};
        public JsonArray? Keys=>ModeData["keyframes"] as JsonArray??ModeData["frames"] as JsonArray;
        public bool FrameEditing=>Scope.Kind==RangeKind.Frames;
        public Action? ScopeChanged,InvalidateStrip;
        public Func<int,JsonObject>? FrameForm;
        public JsonObject ScopedForm(JsonObject basis,JsonArray? wardrobe,int index,bool playback=false)
        {
            var mode=playback||Scope.Kind!=RangeKind.Whole?AppearanceLayers.Layer(ModeData):null;
            var key=(playback||FrameEditing)&&Keys is {} keys&&index>=0&&index<keys.Count?AppearanceLayers.Layer(keys[index] as JsonObject):null;
            return AppearanceLayers.Resolve(basis,wardrobe,mode,key);
        }
        public JsonObject Patch(JsonObject owner)=>Scope.Kind==RangeKind.Whole?owner:AppearanceLayers.Ensure(owner,"look");
        public readonly ScrollViewer Rail=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        private readonly Dictionary<int,JsonElement> effective=[];
        public JsonElement LookAt(int index)
        {
            if(FrameForm==null)return appearance;
            if(!effective.TryGetValue(index,out var value))
            {
                var look=FrameForm(index);
                effective[index]=value=AppearanceLayers.Freeze(look);
            }
            return value;
        }
        public JsonObject[] Targets()
        {
            if(Scope.Kind==RangeKind.Whole)return [form()];
            if(Id=="")return [];
            if(!FrameEditing)return [ModeData];
            if(Keys is not {} keys||keys.Count!=Time.Count)return [];
            return Scope.Selected.Append(Index).Where(i=>i>=0&&i<keys.Count&&(Scope.Selected.Count<2||Scope.Selected.Contains(i))).Distinct().Order()
                .Select(i=>keys[i]).OfType<JsonObject>().ToArray();
        }
    }

    private void Timeline(CatPlayer player,bool allowWhole,StackPanel? scopePanel=null)
    {
        var state=player.Scope;
        var strip=player.Filmstrip;strip.Visibility=Visibility.Visible;
        var bar=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        var hint=Ui.Text("",12,true);
        hint.Margin=new Thickness(5,3,4,7);
        if(scopePanel!=null)
        {
            scopePanel.Children.Add(Ui.Pair(Ui.Text("编辑范围",13),bar));
            scopePanel.Children.Add(hint);
        }
        else strip.Children.Add(bar);
        var selection=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        strip.Children.Add(selection);
        var rail=player.Rail;var row=new StackPanel{Orientation=Orientation.Horizontal};
        rail.Content=row;strip.Children.Add(rail);
        var buttons=new Dictionary<RangeKind,Button>();
        var frames=new List<(Button Tile,Image Shot,TextBlock Mark)>();
        var count=Ui.Text("",11,true);count.VerticalAlignment=VerticalAlignment.Center;
        int last=-1;
        string lastId="";
        Button Add(string name,Action run,bool multi=false)
        {
            var b=Ui.Light(name,run);b.Padding=new Thickness(8,4,8,4);b.Margin=new Thickness(2,1,2,1);b.FontSize=12;(multi?selection:bar).Children.Add(b);return b;
        }
        Button all=null!,clear=null!;
        foreach(var (kind,name) in new[]{(RangeKind.Whole,"全部动作"),(RangeKind.Action,"仅当前动作"),(RangeKind.Frames,"指定帧")})
        {
            if(!allowWhole&&kind==RangeKind.Whole)continue;
            buttons[kind]=Add(name,()=>{
                if(state.Kind==kind)return;
                state.Kind=kind;
                if(player.FrameEditing)player.SetPaused(true);
                Update(true);player.ScopeChanged?.Invoke();
            });
        }
        all=Add("全选",()=>{
            player.SetPaused(true);state.Selected=Enumerable.Range(0,frames.Count).ToHashSet();Update(true);player.ScopeChanged?.Invoke();
        },true);
        clear=Add("取消多选",()=>{state.Selected.Clear();Update(true);player.ScopeChanged?.Invoke();},true);
        selection.Children.Add(count);
        void Draw()
        {
            if(!rail.IsVisible||player.Id==""||frames.Count!=player.Time.Count)return;
            int start=Math.Max(0,(int)(rail.HorizontalOffset/66)-1);
            var pack=player.TrackSource;
            for(int i=start;i<Math.Min(frames.Count,start+3+(int)Math.Ceiling(rail.ViewportWidth/66));i++)
            {
                if(frames[i].Shot.Source!=null)continue;
                var pose=pack.CatAt(pack.Modes[player.Id].Frames[i]);
                if(pose!=null)frames[i].Shot.Source=DrawCat(pose.Timed(player.Id,player.Time.At(i)),player.LookAt(i),player.Pack,108);
            }
        }
        void Pick(int i)
        {
            bool shift=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift),ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if(shift)
            {
                if(!ctrl)state.Selected.Clear();
                state.Selected.UnionWith(Enumerable.Range(Math.Min(state.Anchor,i),Math.Abs(state.Anchor-i)+1));
            }
            else
            {
                if(!ctrl)state.Selected.Clear();
                else if(state.Selected.Count<2)state.Selected.Add(player.Index);
                if(!state.Selected.Add(i))state.Selected.Remove(i);
                state.Anchor=i;
            }
            int next=state.Selected.Count>0&&!state.Selected.Contains(i)?state.Selected.Min():i;
            player.Seek(player.Time.At(next));Update(true);player.ScopeChanged?.Invoke();
        }
        void Update(bool force=false)
        {
            if(player.Id=="")return;
            int index=player.Index;
            var keys=player.Keys;
            bool supported=keys!=null&&keys.Count==player.Time.Count;
            bool changed=lastId!=player.Id;
            if(!force&&!changed&&last==index)return;
            if(state.Clip!=player.Id)
            {
                state.Selected.Clear();state.Anchor=index;state.Clip=player.Id;
            }
            state.Selected.RemoveWhere(i=>i>=player.Time.Count);
            state.Anchor=Math.Clamp(state.Anchor,0,player.Time.Count-1);
            if(!supported&&player.FrameEditing)state.Kind=RangeKind.Action;
            if(state.Selected.Count<2){state.Selected.Clear();state.Anchor=index;}
            else if(!state.Selected.Contains(index)&&!force)state.Selected.Clear();
            last=index;lastId=player.Id;
            buttons[RangeKind.Frames].IsEnabled=supported;
            foreach(var (key,b) in buttons)
            {
                b.Background=Ui.Brush(state.Kind==key?"Primary":"Surface");
                b.Foreground=Ui.Brush(state.Kind==key?"OnPrimary":"Ink");
            }
            bool visible=player.FrameEditing&&supported;
            rail.Visibility=selection.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            clear.IsEnabled=state.Selected.Count>1;
            string target=state.Selected.Count>1?$"选中的 {state.Selected.Count} 帧":$"第 {index+1} 帧";
            hint.Text=state.Kind switch
            {
                RangeKind.Whole=>"修改基础形象，保留动作和帧的单独设置。",
                RangeKind.Action=>$"仅修改「{player.Id}」，保留各帧的单独设置。",
                _=>$"仅修改「{player.Id}」的{target}。"
            };
            if(changed||!supported||frames.Count!=player.Time.Count){frames.Clear();row.Children.Clear();}
            if(!visible)return;
            if(frames.Count==0)
            {
                for(int i=0;i<keys!.Count;i++)
                {
                    int k=i;var shot=new Image{Height=38};
                    var tile=Ui.PreviewTile(shot,(i+1).ToString(),60,()=>Pick(k));
                    var badge=Ui.Text("",10);badge.Foreground=Ui.Brush("Accent");
                    badge.HorizontalAlignment=HorizontalAlignment.Right;badge.VerticalAlignment=VerticalAlignment.Top;
                    var stack=(StackPanel)tile.Content;tile.Content=null;
                    tile.Content=new Grid{Children={stack,badge}};
                    frames.Add((tile,shot,badge));row.Children.Add(tile);
                }
            }
            count.Text=state.Selected.Count>1?$"已选 {state.Selected.Count} 帧":$"第 {index+1} 帧";
            for(int i=0;i<frames.Count;i++)
            {
                var (b,_,mark)=frames[i];
                Ui.SelectTile(b,state.Selected.Count>1?state.Selected.Contains(i):i==index);
                if(i==index)b.BorderBrush=Ui.Brush("Accent");
                if(!force&&!changed&&b.ToolTip is string t&&t.Contains(" ms"))continue;
                var key=keys![i];var labels=new HashSet<string>();
                if(key?["eyes"]!=null||key?["eyeCues"]!=null)labels.Add("表情");
                if(key?["look"] is JsonObject look)
                    foreach(var (field,_) in look)labels.Add(Category(field));
                mark.Text=key?["eyeCues"]!=null?"◆":labels.Count==0?"":labels.Count>1?"●●":"●";
                mark.Foreground=Ui.Brush(labels.FirstOrDefault() switch{"表情"=>"Berry","五官"=>"SkyInk","比例"=>"MintInk","外观"=>"ApricotInk",_=>"Accent"});
                b.ToolTip=$"第 {i+1} 帧 · {player.Time.Length(i)} ms · Ctrl 多选 / Shift 连选"+
                    (labels.Count>0?"\n"+string.Join(" · ",labels):"");
            }
            if(index*66<rail.HorizontalOffset||index*66+66>rail.HorizontalOffset+rail.ViewportWidth)
                rail.ScrollToHorizontalOffset(Math.Max(0,index*66-rail.ViewportWidth/2));
            if(force||changed)rail.Dispatcher.InvokeAsync(Draw,DispatcherPriority.Loaded);
        }
        player.PositionChanged+=()=>Update();
        player.InvalidateStrip=()=>{foreach(var entry in frames)entry.Shot.Source=null;Update(true);};
        rail.Loaded+=(_,_)=>Draw();rail.ScrollChanged+=(_,_)=>Draw();
        Update(true);
    }
    private static string Category(string field)=>field switch
    {
        "foodChoice" or "foodArt"=>"道具",
        "eyeStyle" or "eyeSize" or "eyeSpacing" or "irisColor" or "pupilColor" or "irisTop" or "gradientEyes" or "mouthColor"=>"五官",
        "headSize" or "headWidth" or "earSize" or "pawSize" or "bodyWidth" or "tailLength" or "lineWidth"=>"比例",
        "wear" or "visor" or "shades" or "earTag" or "bell" or "bow" or "scarf" or "wrapPaw" or "wrapTail" or "stars" or "wrapColor"=>"装扮",
        _=>"外观"
    };
}
