using System.Windows;
using System.Windows.Controls;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private FrameworkElement MotionReferences(CatPlayer player,Action preserve)
    {
        var links=editor.MotionLinks(player.Pack??editor.Preview());
        var bar=Ui.Light("",()=>Safe(Open));
        bar.HorizontalAlignment=HorizontalAlignment.Stretch;
        bar.Background=Ui.Brush("AccentSoft");bar.Margin=new Thickness(0,6,0,0);
        bar.MinHeight=36;
        IEnumerable<string> Selection()=>player.Scope.Kind switch
        {
            RangeKind.Multiple=>player.Scope.Motions,
            RangeKind.Whole when player.Scope.Expressions=>editor.Modes.Select(m=>m.Key),
            _=>new[]{player.Id}
        };
        string Title(string id)=>editor.IsAuthored?editor.Function(id)["name"]?.ToString()??id:FunctionTitle(id);
        IGrouping<string,PackageEditor.MotionLink>[] Groups()
        {
            var ids=Selection().ToHashSet();
            return links.Where(l=>ids.Contains(l.Motion)).GroupBy(l=>l.Function).ToArray();
        }
        string last="";
        void Update()
        {
            last=player.Id;
            var groups=Groups();
            bool multiple=player.Scope.Kind==RangeKind.Multiple;
            var label=multiple?$"已选 {player.Scope.Motions.Count} 个动作 · ":
                player.Scope.Expressions&&player.Scope.Kind==RangeKind.Whole?"全部动作 · ":player.Id+" · ";
            bar.IsEnabled=groups.Length>0;
            bar.Content=label+(groups.Length switch{
                0=>"暂无关联功能",1=>"关联功能  "+Title(groups[0].Key)+"  ›",_=>$"关联 {groups.Length} 个功能  ›"});
            bar.ToolTip="包含功能直接使用的动作和后续动作，按功能去重";
        }
        void Open()
        {
            if(OutfitPending()||!CommitChanges())return;
            preserve();player.SetPaused(true);
            try
            {
                var groups=Groups();
                string? selected=null;
                if(groups.Length==1)selected=groups[0].Key;
                else
                {
                    var chooser=EditorDialog("关联功能 · "+groups.Length,510,520);
                    var list=new StackPanel{Margin=new Thickness(14)};
                    foreach(var group in groups)
                    {
                        var routes=group.Select(l=>l.Motion==l.Entry?l.Motion+"（直接使用）":l.Entry+" → "+l.Motion);
                        list.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(Title(group.Key),string.Join("、",routes)),
                            Ui.Light("打开 ›",()=>{selected=group.Key;chooser.DialogResult=true;}))));
                    }
                    chooser.Content=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                    chooser.ShowDialog();
                }
                if(selected==null)return;
                if(!editor.IsAuthored){SelectTab("功能");return;}
                var dialog=EditorDialog("功能 · "+Title(selected),1120,720);
                bool modified=false;
                var child=new PackageEditorPage(editor.Root,()=>modified=true,()=>dialog.DialogResult=true,otherPacks,
                    editor.Function(selected)["scope"]?.ToString()??"role",selected);
                dialog.Content=child;dialog.CanClose=child.ConfirmDiscard;
                dialog.ShowDialog();
                if(!modified)return;
                editor=new PackageEditor(editor.Root);
                pending=true;MarkPage("功能");ResetAppearanceHistory();
                thumbnailCache.Clear();BaiSuAppearance();
            }
            finally{player.SetPaused(appearancePaused);}
        }
        player.ScopeChanged+=Update;
        player.PositionChanged+=()=>{if(last!=player.Id)Update();};
        Update();return bar;
    }
}
