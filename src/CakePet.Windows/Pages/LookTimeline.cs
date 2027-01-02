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
    private enum RangeKind { Whole, Action, Frames, Multiple }
    private sealed class ScopeState
    {
        public RangeKind Kind;
        public string Clip="";
        public int Anchor;
        public HashSet<int> Selected=[];
        public HashSet<string> Motions=[];
        public bool Expressions;
    }
    private readonly ScopeState appearanceScope=new();
    private readonly ScopeState expressionScope=new(){Kind=RangeKind.Action,Expressions=true};
    private sealed partial class CatPlayer
    {
        public ScopeState Scope=new(){Kind=RangeKind.Frames};
        public JsonArray? Keys=>ModeData["keyframes"] as JsonArray??ModeData["frames"] as JsonArray;
        public bool FrameEditing=>Scope.Kind==RangeKind.Frames;
        public Action<ContextMenu>? FillMenu;
        public Action? RestoreEyes;
        public Func<bool>? CanRestoreEyes;
        public Action? ScopeChanged,InvalidateStrip;
        public Func<string,JsonObject>? ResolveMode;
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
            if(Scope.Kind==RangeKind.Multiple)return Scope.Motions.Select(id=>ResolveMode!(id)).ToArray();
            if(!FrameEditing)return [ModeData];
            if(Keys is not {} keys||keys.Count!=Time.Count)return [];
            return Scope.Selected.Append(Index).Where(i=>i>=0&&i<keys.Count&&(Scope.Selected.Count<2||Scope.Selected.Contains(i))).Distinct().Order()
                .Select(i=>keys[i]).OfType<JsonObject>().ToArray();
        }
    }

    private void Timeline(CatPlayer player,bool allowWhole,StackPanel? scopePanel=null)
    {

        var strip=player.Filmstrip;strip.Visibility=Visibility.Visible;
        var bar=new DockPanel();
        var choices=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        var help=Ui.Text("编辑范围",12,true);
        help.VerticalAlignment=VerticalAlignment.Center;
        var info=Ui.Light("ⓘ",()=>Notice.Show(help.ToolTip?.ToString()??"","编辑范围"));
        info.Style=(Style)Application.Current.FindResource("ScopeHint");
        System.Windows.Automation.AutomationProperties.SetName(info,"编辑范围说明");
        info.MinHeight=0;info.MinWidth=0;info.Width=25;info.Height=25;info.FontSize=12;info.Margin=new Thickness(0);info.Padding=new Thickness(0);
        var card=new Border{Background=Ui.Brush("AccentSoft"),CornerRadius=new CornerRadius(13),
            Padding=new Thickness(6,3,3,3),Margin=new Thickness(0,0,0,5)};
        if(scopePanel!=null)
        {
            DockPanel.SetDock(help,Dock.Left);DockPanel.SetDock(info,Dock.Left);
            bar.Children.Add(help);bar.Children.Add(info);card.Child=bar;
            scopePanel.Children.Add(card);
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
            var b=Ui.Light(name,run);b.MinWidth=0;b.Padding=new Thickness(1,2,1,2);b.Margin=new Thickness(1);b.MinHeight=26;b.FontSize=12;
            b.HorizontalAlignment=HorizontalAlignment.Stretch;
            (multi?selection.Children:choices.Children).Add(b);return b;
        }
        Button all=null!,clear=null!;
        void Choose(RangeKind kind)
        {
            if(player.Scope.Kind==kind)return;
            player.Scope.Kind=kind;
            if(kind==RangeKind.Multiple&&player.Scope.Motions.Count==0&&player.Id!="")player.Scope.Motions.Add(player.Id);
            if(player.FrameEditing||kind==RangeKind.Multiple)player.SetPaused(true);
            player.ScopeChanged?.Invoke();
        }
        foreach(var (kind,name) in new[]{(RangeKind.Whole,"全部动作"),(RangeKind.Action,"当前动作"),(RangeKind.Multiple,"多个动作"),(RangeKind.Frames,"指定帧")})
        {
            if(!allowWhole&&kind is RangeKind.Whole or RangeKind.Multiple)continue;
            buttons[kind]=Add(name,()=>Choose(kind));
        }
        var more=Ui.More(("修改全部动作的表情",()=>{
            if(player.Scope.Expressions&&Notice.Show("可能改变高兴、低落、投食等动作的表现。已有动作和帧的单独设置会保留。","修改全部动作的表情？",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                Choose(RangeKind.Whole);
        }));
        var global=(MenuItem)more.ContextMenu!.Items[0];
        more.ContextMenu.Opened+=(_,_)=>{
            if(player.FrameEditing)player.SetPaused(true);
            var menu=more.ContextMenu;
            menu.Items.Clear();
            player.FillMenu?.Invoke(menu);
            if(player.Scope.Expressions&&player.Scope.Kind!=RangeKind.Whole)menu.Items.Add(global);
            if(menu.Items.Count==0)
            {
                var hint=new MenuItem{Header="查看编辑范围说明"};
                hint.Click+=(_,_)=>Notice.Show(help.ToolTip?.ToString()??"","编辑范围");
                menu.Items.Add(hint);
            }
        };
        DockPanel.SetDock(more,Dock.Right);
        more.ToolTip="编辑范围选项";more.MinWidth=22;more.Width=24;more.MinHeight=26;more.Margin=new Thickness(1,0,0,0);more.Padding=new Thickness(1);bar.Children.Add(more);
        bar.Children.Add(choices);
        all=Add("全选",()=>{
            player.SetPaused(true);player.Scope.Selected=Enumerable.Range(0,frames.Count).ToHashSet();Update(true);player.ScopeChanged?.Invoke();
        },true);
        clear=Add("取消多选",()=>{player.Scope.Selected.Clear();Update(true);player.ScopeChanged?.Invoke();},true);
        selection.Children.Add(count);
        void Draw()
        {
            if(!rail.IsVisible||player.Id==""||frames.Count!=player.Time.Count)return;
            int start=Math.Max(0,(int)(rail.HorizontalOffset/66)-1);
            var pack=player.TrackSource;
            for(int i=start;i<Math.Min(frames.Count,start+3+(int)Math.Ceiling(rail.ViewportWidth/66));i++)
            {
                if(frames[i].Shot.Source!=null)continue;
                var frame=pack.Modes[player.Id].Frames[i];
                if(!SkeletalRigAsset.IsAsset(frame.Resource))
                {
                    frames[i].Shot.Source=player.Still(frame);
                    continue;
                }
                var pose=pack.CatAt(frame);
                if(pose!=null)frames[i].Shot.Source=DrawCat(pose.Timed(player.Id,player.Time.At(i)),player.LookAt(i),player.Pack,108);
            }
        }
        void Pick(int i)
        {
            bool shift=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift),ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if(shift)
            {
                if(!ctrl)player.Scope.Selected.Clear();
                player.Scope.Selected.UnionWith(Enumerable.Range(Math.Min(player.Scope.Anchor,i),Math.Abs(player.Scope.Anchor-i)+1));
            }
            else
            {
                if(!ctrl)player.Scope.Selected.Clear();
                else if(player.Scope.Selected.Count<2)player.Scope.Selected.Add(player.Index);
                if(!player.Scope.Selected.Add(i))player.Scope.Selected.Remove(i);
                player.Scope.Anchor=i;
            }
            int next=player.Scope.Selected.Count>0&&!player.Scope.Selected.Contains(i)?player.Scope.Selected.Min():i;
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
            if(player.Scope.Clip!=player.Id)
            {
                player.Scope.Selected.Clear();player.Scope.Anchor=index;player.Scope.Clip=player.Id;
            }
            player.Scope.Selected.RemoveWhere(i=>i>=player.Time.Count);
            player.Scope.Anchor=Math.Clamp(player.Scope.Anchor,0,player.Time.Count-1);
            if(!supported&&player.FrameEditing)player.Scope.Kind=RangeKind.Action;
            if(player.Scope.Selected.Count<2){player.Scope.Selected.Clear();player.Scope.Anchor=index;}
            else if(!player.Scope.Selected.Contains(index)&&!force)player.Scope.Selected.Clear();
            last=index;lastId=player.Id;
            bool expressions=allowWhole&&player.Scope.Expressions;
            more.Visibility=allowWhole?Visibility.Visible:Visibility.Collapsed;
            if(allowWhole)
            {
                buttons[RangeKind.Whole].Visibility=expressions?Visibility.Collapsed:Visibility.Visible;
                buttons[RangeKind.Multiple].Visibility=Visibility.Visible;
            }
            bool wide=expressions&&player.Scope.Kind==RangeKind.Whole;
            card.Background=Ui.Brush(wide?"Apricot":"AccentSoft");
            help.Text=wide?"全局表情":"编辑范围";
            buttons[RangeKind.Frames].IsEnabled=supported;
            foreach(var (key,b) in buttons)
            {
                b.Background=Ui.Brush(player.Scope.Kind==key?"Primary":"Surface");
                b.Foreground=Ui.Brush(player.Scope.Kind==key?"OnPrimary":"Ink");
            }
            bool visible=player.FrameEditing&&supported;
            rail.Visibility=selection.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            clear.IsEnabled=player.Scope.Selected.Count>1;
            string target=player.Scope.Selected.Count>1?$"选中的 {player.Scope.Selected.Count} 帧":$"第 {index+1} 帧";
            info.ToolTip=help.ToolTip=player.Scope.Kind switch
            {
                RangeKind.Multiple=>"勾选左侧动作，点击缩略图只切换预览。仅修改指定属性，保留各帧设置。",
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
            count.Text=player.Scope.Selected.Count>1?$"已选 {player.Scope.Selected.Count} 帧":$"第 {index+1} 帧";
            for(int i=0;i<frames.Count;i++)
            {
                var (b,_,mark)=frames[i];
                Ui.SelectTile(b,player.Scope.Selected.Count>1?player.Scope.Selected.Contains(i):i==index);
                if(i==index)b.BorderBrush=Ui.Brush("Accent");
                if(!force&&!changed&&b.ToolTip is string t&&t.Contains(" ms"))continue;
                var key=keys![i];var labels=new HashSet<string>();
                if(CustomEyes(key))labels.Add("表情");
                if(key?["look"] is JsonObject look)
                    foreach(var (field,_) in look)labels.Add(Category(field));
                PaintBadge(mark,MotionBadge(player.Id,i));
                b.ToolTip=$"第 {i+1} 帧 · {player.Time.Length(i)} ms · Ctrl 多选 / Shift 连选"+
                    (labels.Count>0?"\n"+string.Join(" · ",labels):"");
            }
            if(index*66<rail.HorizontalOffset||index*66+66>rail.HorizontalOffset+rail.ViewportWidth)
                rail.ScrollToHorizontalOffset(Math.Max(0,index*66-rail.ViewportWidth/2));
            if(force||changed)rail.Dispatcher.InvokeAsync(Draw,DispatcherPriority.Loaded);
        }
        player.ScopeChanged+=()=>Update(true);
        player.PositionChanged+=()=>Update();
        player.InvalidateStrip=()=>{foreach(var entry in frames)entry.Shot.Source=null;Update(true);};
        rail.Loaded+=(_,_)=>Draw();rail.ScrollChanged+=(_,_)=>Draw();
        Update(true);
    }
    private static string Category(string field)=>field switch
    {
        "foodChoices" or "foodChoice" or "foodArt"=>"道具",
        "eyeLineColor" or "eyeAccentColor" or "eyeFill" or "highlightColor" or "eyeRimColor" or "eyeStyle" or "eyeSize" or "eyeSpacing" or "irisColor" or "pupilColor" or "irisTop" or "gradientEyes" or "mouthStyle" or "outingMouth" or "mouthColor"=>"五官",
        "tailWidths" or "headSize" or "headWidth" or "earSize" or "pawSize" or "bodyWidth" or "tailLength" or "lineWidth"=>"比例",
        "lightEars" or "darkEars" or "jadeEars" or "jadeScales" or "cloudTail" or "glowTail" or "jadeTail"
            or "whiteTip" or "seafoamTail" or "lilacTail" or "wolfLock"
            or "attachments" or "wear" or "visor" or "shades" or "earTag" or "bell" or "bow" or "scarf" or "fireflyClip" or "goldRibbon" or "dragonHorns"
            or "trailScarf" or "jadeBeads" or "knotCharm" or "windCharm" or "silkHat" or "jadeStreak" or "indigoTail"
            or "iceFlower" or "nightFlower" or "moonHook" or "petalCollar" or "rangerHat" or "crescentCollar" or "songHalo" or "featherWings" or "starCape"
            or "starPatch" or "rubyDrop" or "starCollar" or "brassRing"
            or "crownHorns" or "cloudEarring" or "tasselCollar" or "goldGuard" or "wrapPaw" or "wrapTail" or "stars" or "wrapColor"=>"装扮",
        _=>"外观"
    };
}
