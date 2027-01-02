using CakePet.Core;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private string? jumpId,jumpOperation;
    private JsonObject? baseLook;
    private Button? lookSave;
    private void LoadLook(string patch,string? extras)
    {
        baseLook=editor.Document.DeepClone().AsObject();
        RoleLook.Apply(editor.Document,patch);
        if(extras!=null){
            EnsureFiles();RoleLook.CopyExtras(extras,editor.Root);
        }
    }
    private void UpdateLookSave()
    {
        if(lookSave==null)return;
        lookSave.Content=busy?"保存中…":HasUnsavedChanges?"保存":"已保存";
        lookSave.IsEnabled=HasUnsavedChanges&&!busy;
    }
    private async Task<bool> SaveRoleLook()
    {
        if(role==null||busy||OutfitPending()||baseLook==null)return false;
        if(!HasUnsavedChanges)return true;
        busy=true;host.IsEnabled=false;UpdateLookSave();
        try{
            if(editor.Preview().PlayableModes.Count==0)throw new InvalidDataException("请至少保留一个可播放的动作。");
            await role.SaveLook(editor,RoleLook.Capture(baseLook,editor.Document));
            pending=dirty=false;CaptureSaved();RefreshMarks();ResetAppearanceHistory();
            try{PublishLooks(LibraryKey,false);}catch(Exception ex){Notice.Show("形象已保存，个人形象记录同步失败。"+ex.Message);}
            Notice.Toast("角色形象已保存");return true;
        }catch(Exception e){Notice.Show(e.Message,"保存形象");return false;}
        finally{busy=false;host.IsEnabled=true;UpdateLookSave();}
    }

    // Package editing owns a separate draft. Rebase the visual edits only after a successful publish.
    private void OpenPackage(string tab,string? id=null,string? operation=null)
    {
        if(role==null||busy||OutfitPending())return;
        Safe(()=>{
            var root=role.Root();
            var d=EditorDialog("编辑素材包 · "+editor.Document["name"],1180,780);
            var applied=false;
            async Task<string> Copy(string source,string name){
                var result=await role.SaveAs(source,name);applied=true;return result;
            }
            var child=new PackageEditorPage(root,()=>{applied=true;saved();},()=>d.DialogResult=true,
                otherPacks,initialTab:tab,packageUsage:role.Usage,saveCopy:Copy,jump:id,operation:operation,bindCopy:true);
            d.Content=child;d.CanClose=child.ConfirmDiscard;
            d.ShowDialog();
            Ui.SetArea(activeTab=="形象"?Ui.Area.Material:Ui.Area.Settings);
            if(!applied)return;
            var local=RoleLook.Capture(baseLook!,editor.Document);
            var previous=draft;
            var fresh=new PackageEditor(role.Root());
            var updated=fresh.Document.DeepClone().AsObject();
            RoleLook.Apply(fresh.Document,local);
            PackageDraft? working=null;
            if(previous is {InMemory:false}){
                working=new PackageDraft(fresh.Root);
                fresh.UseDraft(working);
                var temp=Directory.CreateTempSubdirectory("CakePet-look-");
                try{
                    var original=new PackageEditor(originalRoot);
                    if(RoleLook.SaveExtras(original,editor,temp.FullName))RoleLook.CopyExtras(temp.FullName,fresh.Root);
                }finally{temp.Delete(true);}
            }
            originalRoot=role.Root();draft=working;editor=fresh;baseLook=updated;
            previous?.Dispose();thumbnailCache.Clear();ResetAppearanceHistory();
            if(feedSettings!=null)feedSettings.DialogResult=true;
            if(SettingsPage!=null&&activeTab=="设置")section=SettingsPage.SelectedSection;
            RefreshUsage();tabs[activeTab].Open();
        });
    }
    private (string Id,string Data) shownPlan;
    internal void SyncPlan()
    {
        if(role==null||busy||editorLayers.Children.Count>1||activeTab is not ("玩法细节" or "设置"))return;
        var actual=role.Current().Settings;
        if(shownPlan==(actual.ProfileId,actual.ProfileData))return;
        section=0;RefreshUsage();tabs[activeTab].Open();
    }
    private void RoleHeader()
    {
        if(role==null)return;
        var state=role.Current().Settings;shownPlan=(state.ProfileId,state.ProfileData);
        publishPanel.Children.Clear();lookSave=null;
        if(activeTab=="形象"){
            var tools=new StackPanel{Orientation=Orientation.Horizontal};
            var more=Ui.More(("恢复素材包形象",RestoreOriginalLook),("编辑素材包…",()=>OpenPackage("形象")));
            tools.Children.Add(more);
            lookSave=Ui.Button("保存",async ()=>await SaveRoleLook(),true);lookSave.MinWidth=110;
            tools.Children.Add(lookSave);publishPanel.Children.Add(tools);UpdateLookSave();
        }else if(activeTab is "设置" or "玩法细节"){
            var pack=editor.Preview();
            if(pack.Profiles.Active(role.Current().Settings) is {} active){
                var select=Ui.Button(active.Name+"  ▾",ChoosePlan,true);
                select.MinWidth=142;select.ToolTip=active.Note;
                publishPanel.Children.Add(select);
                var caption=Ui.Text("当前玩法方案",12,true);caption.TextAlignment=TextAlignment.Center;
                caption.Margin=new Thickness(0,4,0,0);publishPanel.Children.Add(caption);
            }else if(activeTab=="玩法细节")publishPanel.Children.Add(Ui.Light("编辑素材包…",()=>OpenPackage("功能")));
        }
    }
    private void RestoreOriginalLook()
    {
        if(role==null||baseLook==null||OutfitPending()||busy)return;
        if(Notice.Show("恢复素材包提供的形象？点击保存后才会应用。","恢复形象",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        draft?.Dispose();draft=null;editor=new PackageEditor(originalRoot);
        baseLook=editor.Document.DeepClone().AsObject();
        lookChanges.Clear();recentChanges.Clear();thumbnailCache.Clear();
        Changed();ResetAppearanceHistory();AppearancePage();
    }
    private void ChoosePlan()
    {
        if(role==null)return;
        var plans=editor.Preview().Profiles;var state=role.Current().Settings;
        var current=plans.Active(state);if(current==null)return;
        var dialog=EditorDialog("选择玩法方案",660,515);dialog.Compact=true;
        var panel=new StackPanel{Margin=new Thickness(16,0,16,16)};
        var manage=false;
        void Pick(string id,bool reset=false){
            role.Update(plans.Switch(role.Current().Settings,id,reset));dialog.DialogResult=true;
        }
        var hint=Ui.Text("切换会应用所选方案的行为和设置，仅影响当前角色。",13,true);
        hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(4,0,4,10);panel.Children.Add(hint);
        var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        cards.SizeChanged+=(_,e)=>{int count=e.NewSize.Width<440?1:2;if(cards.Columns!=count)cards.Columns=count;};
        panel.Children.Add(cards);
        foreach(var choice in plans.Choices){
            bool selected=choice.Id==current.Id;
            var row=Ui.Light("",()=>Pick(choice.Id));
            row.HorizontalContentAlignment=HorizontalAlignment.Stretch;row.VerticalContentAlignment=VerticalAlignment.Top;
            row.Margin=new Thickness(4);row.MinHeight=112;row.Padding=new Thickness(14);
            row.Background=Ui.Brush(selected?"AccentSoft":"Surface");
            var title=Ui.Text(choice.Name,16);title.FontWeight=FontWeights.SemiBold;title.TextWrapping=TextWrapping.Wrap;
            var note=Ui.Text(choice.Note,13,true);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,8,0,0);
            var tag=Ui.Text(selected?"✓ 当前":choice.Id==plans.DefaultId?"推荐":"",12,true);
            row.Content=new StackPanel{Children={Ui.Pair(title,tag),note}};
            cards.Children.Add(row);
        }
        var actions=new WrapPanel{Margin=new Thickness(0,10,0,0)};
        actions.Children.Add(Ui.Light("恢复当前方案预设",()=>{
            if(Notice.Show("仅恢复当前角色的「"+current.Name+"」玩法参数？","恢复预设",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Pick(current.Id,true);
        }));
        actions.Children.Add(Ui.Light("管理素材包方案…",()=>{manage=true;dialog.DialogResult=true;}));
        panel.Children.Add(actions);dialog.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        if(dialog.ShowDialog()!=true)return;
        if(manage){OpenPackage("功能",null,"plans");return;}
        section=0;RefreshUsage();tabs[activeTab].Open();
    }
}
