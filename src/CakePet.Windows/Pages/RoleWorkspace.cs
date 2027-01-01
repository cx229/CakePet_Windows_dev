using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed record RoleWorkspace(string Name,Func<int> Usage,Func<int> Instances,Func<bool,Task> ToggleSummon,
    Func<RolePackage,int,bool,RoleSettingsPage> Settings,Func<string,string,Task<string>> SaveAs,Action<string> Reopen,Action? Rename=null);

internal sealed partial class PackageEditorPage
{
    private readonly RoleWorkspace? role;
    private readonly Func<int>? packageUsage;
    private bool Staged=>role!=null||packageUsage!=null;
    private readonly Dictionary<string,(Button Button,Action Open)> tabs=new();
    private readonly StackPanel publishPanel=new();
    private readonly TextBlock title=Ui.Text("",20);
    private readonly TextBlock usage=Ui.Text("",12,true);
    private PackageDraft? draft;
    private bool pending,busy;
    private string activeTab="";
    internal Grid DialogRoot=>editorLayers;
    private int section;
    internal RoleSettingsPage? SettingsPage=>host.Content as RoleSettingsPage;

    private Button? summonBadge,packLink;
    private readonly ContentControl skeletonSlot=new(){VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,12,0)};
    private readonly TextBlock modified=Ui.Text("",11);
    private readonly HashSet<string> modifiedPages=new();
    private void MarkPage(string name)
    {
        modifiedPages.Add(name);
        RefreshMarks();
    }
    private void RefreshMarks()
    {
        if(!HasUnsavedChanges)modifiedPages.Clear();
        foreach(var (name,tab) in tabs)
            tab.Button.Content=name+(modifiedPages.Contains(name)?"  ●":"");
        modified.Visibility=HasUnsavedChanges?Visibility.Visible:Visibility.Hidden;
        if(packLink!=null)packLink.Content="素材包 · "+editor.Document["name"]+(modifiedPages.Contains("素材包信息")?" ●":"")+"  ›";
    }
    internal void RefreshSummon()
    {
        if(summonBadge==null||role==null)return;
        int count=role.Instances();
        string text=count>0?"已召唤":"未召唤";
        if(!Equals(summonBadge.Content,text))
        {
            summonBadge.Content=text;
            summonBadge.Background=Ui.Brush(count>0?"Mint":"Panel");
            summonBadge.Foreground=Ui.Brush(count>0?"MintInk":"Muted");
        }
        summonBadge.ToolTip=count>0?$"{count} 个实例 · 点击召回":"点击召唤";
        System.Windows.Automation.AutomationProperties.SetName(summonBadge,text+"，"+summonBadge.ToolTip);
    }
    private async void ToggleSummon()
    {
        if(role==null||summonBadge==null||!summonBadge.IsEnabled)return;
        summonBadge.IsEnabled=false;
        try{await role.ToggleSummon(role.Instances()>0);}
        finally{RefreshSummon();summonBadge.IsEnabled=true;}
    }
    private void BuildNavigation(DockPanel layout,string initial)
    {
        var top=new DockPanel{Margin=new Thickness(0,0,0,12)};
        DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        var backArea=Ui.BackButton(()=>{if(ConfirmDiscard())back();});
        backArea.Width=116;backArea.Height=72;backArea.Padding=new Thickness(5,4,5,4);
        backArea.VerticalAlignment=VerticalAlignment.Top;
        var caption=Ui.Text("‹  返回",17);caption.FontWeight=FontWeights.SemiBold;
        caption.TextAlignment=modified.TextAlignment=TextAlignment.Center;
        modified.Inlines.Clear();
        modified.Inlines.Add(new System.Windows.Documents.Run("有过修改"){Foreground=Ui.Brush("ApricotInk"),FontWeight=FontWeights.SemiBold});
        modified.Inlines.Add(new System.Windows.Documents.LineBreak());
        modified.Inlines.Add(new System.Windows.Documents.Run("与素材包不同"){Foreground=Ui.Brush("Muted")});
        modified.Margin=new Thickness(0,2,0,0);
        backArea.Content=new StackPanel{Children={caption,modified}};
        DockPanel.SetDock(backArea,Dock.Left);top.Children.Add(backArea);RefreshMarks();
        var area=new StackPanel();
        title.Text=role?.Name??editor.Document["name"]?.ToString()??"素材包";
        title.FontWeight=FontWeights.SemiBold;title.TextTrimming=TextTrimming.CharacterEllipsis;
        title.TextWrapping=TextWrapping.NoWrap;title.Margin=new Thickness(12,0,14,6);
        title.Cursor=System.Windows.Input.Cursors.Hand;title.ToolTip=role==null?"修改素材包名称和默认角色简称":"修改角色名称和简称";
        title.MouseLeftButtonUp+=(_,_)=>{if(role!=null)role.Rename?.Invoke();else PackageInfo();};
        var heading=new DockPanel();
        if(Staged)
        {
            if(role!=null)
            {
                packLink=Ui.Light("",PackageInfo);packLink.MaxWidth=246;packLink.Padding=new Thickness(7,2,7,2);
                packLink.Margin=new Thickness(0,0,0,3);publishPanel.Children.Add(packLink);
            }
            var commands=new StackPanel{Orientation=Orientation.Horizontal};
            var apply=Ui.Button("覆盖当前素材包",()=>Publish(false),true);
            var more=Ui.Button("▾",()=>{},true);
            foreach(var part in new[]{apply,more})
            {
                part.Margin=new Thickness(0);part.BorderThickness=new Thickness(0);
                part.Background=System.Windows.Media.Brushes.Transparent;
            }
            more.Padding=new Thickness(8,0,8,0);more.MinWidth=30;more.ToolTip="素材包操作";
            var menu=new ContextMenu{PlacementTarget=apply,Placement=PlacementMode.Bottom};
            foreach(var copy in new[]{false,true})
            {
                var item=new MenuItem{Header=copy?"另存为新素材包":"覆盖当前素材包"};
                item.Click+=(_,_)=>Publish(copy);menu.Items.Add(item);
            }
            more.Click+=(_,_)=>menu.IsOpen=true;
            commands.Children.Add(apply);
            commands.Children.Add(new Border{Width=1,Background=Ui.Brush("OnPrimary"),Opacity=.35,Margin=new Thickness(0,6,0,6)});
            commands.Children.Add(more);
            commands.HorizontalAlignment=HorizontalAlignment.Center;
            publishPanel.Children.Add(new Border{Child=commands,Background=Ui.Brush("Primary"),CornerRadius=new CornerRadius(14),HorizontalAlignment=HorizontalAlignment.Center});
            usage.Margin=new Thickness(0,4,0,0);usage.TextAlignment=TextAlignment.Center;
            publishPanel.Children.Add(usage);
            publishPanel.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(publishPanel,Dock.Right);top.Children.Add(publishPanel);
            DockPanel.SetDock(skeletonSlot,Dock.Right);top.Children.Add(skeletonSlot);
        }
        if(role!=null)
        {
            summonBadge=Ui.Light("",ToggleSummon);
            summonBadge.Margin=new Thickness(14,0,4,5);
            summonBadge.Padding=new Thickness(6,2,6,2);
            summonBadge.MinWidth=0;summonBadge.MinHeight=0;summonBadge.FontSize=11;
            summonBadge.FontWeight=FontWeights.SemiBold;
            summonBadge.VerticalAlignment=VerticalAlignment.Center;
            summonBadge.Cursor=System.Windows.Input.Cursors.Hand;
            RefreshSummon();
        }
        heading.Children.Add(Ui.TitleWithAccessory(title,summonBadge));area.Children.Add(heading);
        var strip=new WrapPanel();area.Children.Add(strip);top.Children.Add(area);
        void Tab(string label,Action open)
        {
            var button=Ui.Light(label,()=>SelectTab(label));
            button.Margin=new Thickness(0,2,5,0);button.Padding=new Thickness(14,8,14,8);button.FontSize=15;button.MinHeight=38;
            tabs.Add(label,(button,open));strip.Children.Add(button);
        }
        if(role!=null)Tab("设置",ShowSettings);else Tab("基本信息",Info);
        Tab("形象",AppearancePage);Tab("功能",Functions);Tab("动画",Animations);
        Tab("图片",Images);Tab("碎碎念",Thinking);
        if(role!=null)Tab("高级",ShowSettings);
        // Empty text still measures a line in WPF. Reserve space only for a real status.
        var statusStyle=new Style(typeof(TextBlock));
        var empty=new Trigger{Property=TextBlock.TextProperty,Value=string.Empty};
        empty.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));
        statusStyle.Triggers.Add(empty);status.Style=statusStyle;
        status.Margin=new Thickness(0,3,0,0);DockPanel.SetDock(status,Dock.Bottom);
        layout.Children.Add(status);layout.Children.Add(host);
        SelectTab(initial);
    }

    internal void Rename(string name){title.Text=name;if(SettingsPage!=null)ShowSettings();}
    internal void RefreshUsage()
    {
        if(!Staged)return;
        usage.Text=$"当前有 {role?.Usage()??packageUsage!()} 个角色使用此素材包";
        RefreshMarks();
        skeletonSlot.Visibility=activeTab=="形象"?Visibility.Visible:Visibility.Collapsed;
    }

    private void ShowSettings()
    {
        bool advanced=activeTab=="高级";
        if(role!=null)host.Content=role.Settings(editor.Preview(),advanced?9:section,advanced);
    }

    internal void RefreshSettings(int index)
    {
        if(feedSettings!=null&&role!=null){feedSettings.Content=role.Settings(editor.Preview(),index,false);return;}
        if(activeTab!="高级")section=index;
        if(activeTab is "设置" or "高级")ShowSettings();
    }

    private async Task PrepareDraft()
    {
        if(!Staged||draft!=null)return;
        busy=true;IsEnabled=false;status.Text="正在打开素材包…";
        try
        {
            var source=editor.Root;
            var currentEditor=editor;
            draft=await Task.Run(()=>{
                var session=new PackageDraft(source,lazy:true);
                currentEditor.Preview();
                return session;
            });
        }
        finally { busy=false;IsEnabled=true;status.Text=""; }
    }

    private void EnsureFiles()
    {
        if(!Staged||draft is not {InMemory:true})return;
        draft.Materialize();editor.UseDraft(draft);
        if(pending||dirty)editor.Save(WpfImageCache.IsReadable);
    }
    internal string TipTopic=>string.IsNullOrEmpty(activeTab)?"素材包":activeTab;
    private async void SelectTab(string label)
    {
        if(OutfitPending()||busy||label==activeTab||!FinishFunctionEdit()||!CommitChanges())return;
        try
        {
            if(SettingsPage is {} settings)
            {
                if(activeTab!="高级")section=settings.SelectedSection;
            }
            if(label is not ("设置" or "高级"))await PrepareDraft();
            if(label is "图片" or "功能" or "动画" or "碎碎念")EnsureFiles();
            if(Staged)Ui.SetArea(label is "设置" or "高级"?Ui.Area.Settings:Ui.Area.Material);
            if(activeTab=="形象"&&expressionScope.Kind==RangeKind.Whole)expressionScope.Kind=RangeKind.Action;
            activeTab=label;
            foreach(var (key,tab) in tabs)
            {
                tab.Button.Background=Ui.Brush(key==label?"Primary":"Surface");
                tab.Button.Foreground=Ui.Brush(key==label?"OnPrimary":"Ink");
                tab.Button.FontWeight=key==label?FontWeights.SemiBold:FontWeights.Normal;
            }
            RefreshUsage();tabs[label].Open();TeachingBar.Navigate(this,label);
        }
        catch(Exception ex){Notice.Show(ex.Message,"打开编辑器");}
    }

    private async void Publish(bool copy)=>await PublishAsync(copy,false);
    private async Task<bool> PublishAsync(bool copy,bool leaving)
    {
        if(OutfitPending()||busy||(copy&&role==null&&saveCopy==null)||draft==null||!FinishFunctionEdit()||!CommitChanges())return false;
        if(!copy&&!pending){Notice.Toast("与素材包一致");return false;}
        var name=copy?AskName("另存为新素材包","素材包名称",editor.Document["name"]+" 副本"):null;
        if(copy&&string.IsNullOrWhiteSpace(name))return false;
        busy=true;IsEnabled=false;
        try
        {
            status.Text=copy?"正在创建素材包…":"正在更新素材包…";
            string destination=originalRoot;
            if(copy)
            {
                EnsureFiles();
                destination=await (role?.SaveAs??saveCopy!)(draft.Root,name!.Trim());
            }
            else
            {
                if(draft.InMemory)
                {
                    if(editor.IsAuthored)editor.Document["version"]=RolePackage.ContractVersion;
                    var json=editor.Document.ToJsonString(ArchiveIO.Options);
                    await Task.Run(()=>draft.PublishManifest(json));
                }
                else await Task.Run(draft.Overwrite);
                saved();
            }
            CaptureSaved();
            pending=false;RefreshMarks();
            try { PublishLooks(destination,copy); }
            catch(Exception error)
            {
                System.Diagnostics.Trace.TraceError(error.ToString());
                Notice.Show("素材包已保存，但形象草稿未能同步。","形象草稿");
            }
            ResetAppearanceHistory();
            Notice.Toast(copy?"已创建新素材包":"素材包已更新");
            status.Text=copy?"已创建新素材包":"素材包已更新";
            RefreshUsage();
        }
        catch(Exception ex){status.Text="修改尚未应用";Notice.Show(ex.Message,"素材包");return false;}
        finally {busy=false;IsEnabled=true;}
        if(copy&&!leaving){if(role!=null)role.Reopen(activeTab);else back();}
        return true;
    }

    internal async void EditFood(string command,string? id)
    {
        if(busy)return;
        try
        {
            await PrepareDraft();
            if(!editor.IsAuthored){PackageInfo();return;}
            bool related=command=="mouse"||command.StartsWith("link:",StringComparison.Ordinal);
            if(!related)section=4;
            if(command=="props"&&feedSettings!=null){feedSettings.DialogResult=true;return;}
            if(command=="props"){appearanceTab=PropTab;SelectTab("形象");return;}
            if(command is "delete" or "toggle")
            {
                if(id==null||editor.Functions[id]?["scope"]?.ToString()!="food")return;
                if(command=="delete")
                {
                    if(Notice.Show("删除这个食物？","投食",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                    editor.Functions.Remove(id);
                }
                else editor.Functions[id]!["enabled"]=editor.Functions[id]!["enabled"]?.ToString()=="false";
                Changed();if(!CommitChanges())return;
            }
            else
            {
                EnsureFiles();
                var dialog=EditorDialog(related?(command=="mouse"?"鼠标交互":command[5..])+" · 功能":"投食 · 功能",1120,720);
                var child=new PackageEditorPage(editor.Root,()=>{pending=true;MarkPage("功能");},()=>dialog.DialogResult=true,otherPacks,related?"role":"food",command=="mouse"?null:id,command);
                dialog.CanClose=child.ConfirmDiscard;
                dialog.Content=child;dialog.ShowDialog();
                editor=new PackageEditor(editor.Root);
            }
            if(pending)
            {
                MarkPage("功能");
                if(feedSettings!=null){feedSettings.DialogResult=true;BaiSuAppearance();}
                else if(!related)ShowSettings();
            }
            RefreshUsage();
        }
        catch(Exception ex){Notice.Show(ex.Message,command.StartsWith("link:")?command[5..]:command=="mouse"?"鼠标交互":"投食");}
    }
}
