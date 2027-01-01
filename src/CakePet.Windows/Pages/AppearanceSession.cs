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
    private void ApplyChanges(AppearanceLibrary lib)
    {
        foreach(var (name,value) in lookChanges)
            if(value is JsonObject form)lib.Stage(form);else lib.Drafts.Remove(name);
        foreach(var (name,value) in recentChanges)lib.Recent[name]=value?.DeepClone();
    }
    private AppearanceLibrary SessionLibrary()
    {
        var lib=Library();ApplyChanges(lib);return lib;
    }
    private void PublishLooks(string destination,bool copy)
    {
        if(!copy&&lookChanges.Count==0&&recentChanges.Count==0)return;
        var lib=new AppearanceLibrary(LibraryRoot,destination);
        if(copy)
            foreach(var (name,draft) in Library().Drafts)lib.Drafts[name]=draft?.DeepClone();
        ApplyChanges(lib);lib.Save();lookChanges.Clear();recentChanges.Clear();
    }

    private sealed record EditState(string Document,string Looks,string Recent);
    private sealed record EditStep(EditState State,string Clip,long Position,int Tab);
    private readonly List<EditStep> undoLooks=[],redoLooks=[];
    private EditState? lastState;
    private long historyRevision=-1;
    private bool mergingGesture;
    private Action? updateHistoryTools;
    private readonly Dictionary<string,int[]> previewLengths=new();
    private EditState SnapshotEdit()=>new(editor.Document.ToJsonString(),lookChanges.ToJsonString(),recentChanges.ToJsonString());
    private void ResetAppearanceHistory()
    {
        undoLooks.Clear();redoLooks.Clear();mergingGesture=false;
        lastState=SnapshotEdit();historyRevision=editorRevision;updateHistoryTools?.Invoke();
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
        lastState=state;redoLooks.Clear();
        Changed();historyRevision=editorRevision;updateHistoryTools?.Invoke();
    }
    private void NavigateEdit(bool redo)
    {
        var source=redo?redoLooks:undoLooks;
        var target=redo?undoLooks:redoLooks;
        if(source.Count==0||lastState==null||busy||historyRevision!=editorRevision)return;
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
        updateHistoryTools=()=>{undo.IsEnabled=undoLooks.Count>0;redo.IsEnabled=redoLooks.Count>0;};
        updateHistoryTools();
        layout.PreviewMouseDown+=(_,_)=>mergingGesture=false;
        layout.Unloaded+=(_,_)=>{if(!ReferenceEquals(host.Content,layout)&&host.Content is not Grid)updateHistoryTools=null;};
        void Keys(object sender,KeyEventArgs e)
        {
            if(e.Handled||busy||editorLayers.Children.Count!=1||!ReferenceEquals(host.Content,layout)||
                Keyboard.FocusedElement is TextBoxBase or ComboBox or PasswordBox)return;
            if(Keyboard.Modifiers==ModifierKeys.Control)
            {
                if(e.Key==Key.Z||e.Key==Key.Y)Safe(()=>NavigateEdit(e.Key==Key.Y));
                else if(e.Key==Key.S)Save();
                else if(e.Key is Key.C or Key.V && player.CopyPaste!=null)player.CopyPaste(e.Key==Key.V);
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
