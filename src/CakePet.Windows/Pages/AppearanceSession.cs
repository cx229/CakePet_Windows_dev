using CakePet.Core;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Only touched looks participate in the transaction. Favorites and explicit
    // personal templates have their own lifetime and must survive cancellation.
    private JsonObject lookChanges=new(),recentChanges=new();
    private AppearanceLibrary SessionLibrary()
    {
        var lib=Library();lib.MergeSession(lookChanges,recentChanges);return lib;
    }
    private void PublishLooks(string destination,bool copy)
    {
        if(!copy&&lookChanges.Count==0&&recentChanges.Count==0)return;
        var lib=new AppearanceLibrary(LibraryRoot,destination);
        lib.MergeSession(lookChanges,recentChanges,copy?Library():null);
        lib.Save();lookChanges.Clear();recentChanges.Clear();
    }

    private sealed record EditState(string Document,string Looks,string Recent);
    private sealed record EditStep(EditState State,string Clip,long Position,int Tab);
    private readonly List<EditStep> undoLooks=[],redoLooks=[];
    private EditState? lastState,cleanState;
    private long historyRevision=-1;
    private bool mergingGesture;
    private Action? updateHistoryTools;
    private readonly Dictionary<string,int[]> previewLengths=new();
    private EditState SnapshotEdit()=>new(editor.Document.ToJsonString(),lookChanges.ToJsonString(),recentChanges.ToJsonString());
    // Keep the saved values independent of undo/redo and of whichever
    // action happens to be previewed when a range is selected.
    private JsonObject? resetSource;
    private event Action? refreshResets;
    private JsonNode? BeforeEdit(JsonNode node)
    {
        if(node==editor.Document)return resetSource;
        if(node.Parent is not {} parent)return null;
        var before=BeforeEdit(parent);
        if(parent is JsonObject)return (before as JsonObject)?[node.GetPropertyName()];
        if(before is not JsonArray items)return null;
        if(node is JsonObject cue&&cue["at"] is {} at&&parent.Parent is JsonObject&&parent.GetPropertyName()=="eyeCues")
            return items.OfType<JsonObject>().FirstOrDefault(x=>JsonNode.DeepEquals(x["at"],at));
        int i=node.GetElementIndex();
        return i<items.Count?items[i]:null;
    }
    private static bool DifferentField(JsonObject? now,JsonObject? old,string key)=>
        (now?.ContainsKey(key)==true)!=(old?.ContainsKey(key)==true)||!JsonNode.DeepEquals(now?[key],old?[key]);
    private static void PutBack(JsonObject dest,JsonObject? old,string key)
    {
        if(old?.ContainsKey(key)==true)dest[key]=old[key]?.DeepClone();
        else dest.Remove(key);
    }
    private Button ItemReset(string label,Func<bool> changed,Action apply)
    {
        var button=Ui.Light("↺",()=>{if(changed())apply();});
        button.Width=button.Height=22;button.MinWidth=button.MinHeight=0;
        button.FontSize=15;button.Padding=new Thickness(0);button.Margin=new Thickness(4,0,0,0);
        button.ToolTip="重置"+label;
        System.Windows.Automation.AutomationProperties.SetName(button,"重置"+label);
        button.BorderThickness=new Thickness(0);
        void Check(){
            if(!button.IsVisible)return;
            var dirty=changed();button.IsEnabled=dirty;
            button.Background=dirty?Ui.Brush("AccentSoft"):System.Windows.Media.Brushes.Transparent;
            button.Foreground=Ui.Brush(dirty?"Accent":"Muted");
            button.Opacity=dirty?1:0;button.IsHitTestVisible=dirty;
        }
        button.IsVisibleChanged+=(_,_)=>Check();
        button.Loaded+=(_,_)=>{refreshResets+=Check;Check();};
        button.Unloaded+=(_,_)=>refreshResets-=Check;
        return button;
    }
    private static StackPanel Beside(FrameworkElement control,Button reset)=>
        new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Children={control,reset}};
    private Button LookReset(CatPlayer player,string label,Action done,params string[] fields)
    {
        bool Process(bool write)
        {
            bool whole=player.Scope.Kind==RangeKind.Whole;
            bool any=false;
            foreach(var owner in player.Targets())
            {
                var original=BeforeEdit(owner) as JsonObject;
                var old=whole?original:original?["look"] as JsonObject;
                var now=whole?owner:owner["look"] as JsonObject;
                foreach(string key in fields)
                {
                    if(!DifferentField(now,old,key))continue;
                    if(!write)return true;
                    now??=player.Patch(owner);
                    PutBack(now,old,key);any=true;
                }
                if(write&&!whole&&now?.Count==0&&old==null)owner.Remove("look");
            }
            return any;
        }
        return ItemReset(label,()=>Process(false),()=>{
            if(player.FrameEditing)player.SetPaused(true);
            if(Process(true))done();
        });
    }
    private void TrackAppearance(JsonObject data)
    {
        string name=AppearanceLibrary.Name(data);
        if(JsonNode.DeepEquals(data,resetSource?["appearance"])&&cleanState!=null)
            lookChanges.Remove(name);
        else lookChanges[name]=data.DeepClone();
    }
    private void ResetAppearanceHistory()
    {
        resetSource=new JsonObject {
            ["appearance"]=editor.Document["appearance"]?.DeepClone(),
            ["modes"]=editor.Modes.DeepClone()
        };
        undoLooks.Clear();redoLooks.Clear();mergingGesture=false;
        lastState=SnapshotEdit();cleanState=HasUnsavedChanges?null:lastState;historyRevision=editorRevision;updateHistoryTools?.Invoke();
    }
    private void BeginAppearanceHistory()
    {
        if(historyRevision!=editorRevision||lastState!=SnapshotEdit())ResetAppearanceHistory();
    }
    private void RememberEdit()
    {
        var state=SnapshotEdit();
        if(state==lastState)return;
        bool dragging=Mouse.LeftButton==MouseButtonState.Pressed;
        if(lastState!=null&&(!dragging||!mergingGesture))
        {
            undoLooks.Add(new(lastState,appearanceClip??"",appearancePosition,appearanceTab));
            if(undoLooks.Count>48)undoLooks.RemoveAt(0);
        }
        mergingGesture=dragging;
        lastState=state;redoLooks.Clear();refreshResets?.Invoke();
        Changed();historyRevision=editorRevision;
        if(!pending&&state==cleanState){dirty=false;status.Text="";RefreshMarks();}
        updateHistoryTools?.Invoke();
    }
    private void NavigateEdit(bool redo)
    {
        var source=redo?redoLooks:undoLooks;
        var target=redo?undoLooks:redoLooks;
        if(editingOutfit||source.Count==0||lastState==null||busy||historyRevision!=editorRevision)return;
        var step=source[^1];source.RemoveAt(source.Count-1);
        target.Add(step with {State=lastState});
        var doc=JsonNode.Parse(step.State.Document)!.AsObject();
        editor.Document.Clear();
        foreach(var (key,value) in doc)editor.Document[key]=value?.DeepClone();
        lookChanges=JsonNode.Parse(step.State.Looks)!.AsObject();
        recentChanges=JsonNode.Parse(step.State.Recent)!.AsObject();
        lastState=step.State;mergingGesture=false;
        appearanceClip=step.Clip;appearancePosition=step.Position;appearanceTab=step.Tab;appearancePaused=true;
        thumbnailCache.Clear();Changed();historyRevision=editorRevision;
        if(!pending&&lastState==cleanState){dirty=false;status.Text="";RefreshMarks();}
        BaiSuAppearance();
    }
    private void HistoryControls(Panel bar,Grid layout,CatPlayer player)
    {
        var undo=Ui.Light("撤销",()=>Safe(()=>NavigateEdit(false)));
        var redo=Ui.Light("重做",()=>Safe(()=>NavigateEdit(true)));
        undo.ToolTip="撤销  Ctrl+Z";redo.ToolTip="重做  Ctrl+Y";
        foreach(var button in new[]{undo,redo})
        {
            button.Padding=new Thickness(6,3,6,3);button.Margin=new Thickness(0,0,5,0);
            bar.Children.Add(button);
        }
        void Update(){undo.IsEnabled=undoLooks.Count>0;redo.IsEnabled=redoLooks.Count>0;}
        updateHistoryTools=Update;Update();
        layout.PreviewMouseDown+=(_,_)=>mergingGesture=false;
        layout.Unloaded+=(_,_)=>{if(updateHistoryTools==Update)updateHistoryTools=null;};
        void Keys(object sender,KeyEventArgs e)
        {
            if(editingOutfit||e.Handled||busy||editorLayers.Children.Count!=1||!ReferenceEquals(host.Content,layout)||
                Keyboard.FocusedElement is TextBoxBase or ComboBox or PasswordBox)return;
            if(Keyboard.Modifiers==ModifierKeys.Control)
            {
                if(e.Key==Key.Z||e.Key==Key.Y)Safe(()=>NavigateEdit(e.Key==Key.Y));
                else if(e.Key==Key.S)Save();
                else return;
            }
            else if(Keyboard.Modifiers==ModifierKeys.None&&Keyboard.FocusedElement is not Slider)
            {
                if(!player.TransportKey(e.Key))return;
            }
            else return;
            e.Handled=true;
        }
        layout.Loaded+=(_,_)=>{PreviewKeyDown+=Keys;layout.Focusable=true;layout.Focus();};
        layout.Unloaded+=(_,_)=>PreviewKeyDown-=Keys;
    }
}
