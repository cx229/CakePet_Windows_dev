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
        bar.Background=Ui.Brush("Surface");bar.Margin=new Thickness(3,0,0,0);
        bar.MinHeight=32;bar.Padding=new Thickness(10,5,10,5);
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
            bar.IsEnabled=groups.Length>0;
            bar.Content=$"{groups.Length} 个引用";
            bar.ToolTip="查看直接使用或通过动画链引用所选动作的功能";
        }
        void Open()
        {
            if(OutfitPending()||!CommitChanges())return;
            preserve();player.SetPaused(true);
            try
            {
                var groups=Groups();
                string? selected=null;
                if(groups.Length==0)return;
                var chooser=EditorDialog("关联功能 · "+groups.Length,480,460);
                chooser.Compact=true;
                var list=new StackPanel{Margin=new Thickness(14)};
                foreach(var group in groups)
                {
                    var routes=group.Select(l=>l.Motion==l.Entry?l.Motion+"（直接使用）":l.Entry+" → "+l.Motion+"（动画链）").Distinct();
                    var open=Ui.Light("打开 ›",()=>{selected=group.Key;chooser.DialogResult=true;});
                    open.Tag="motion-link";
                    list.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(Title(group.Key),string.Join("、",routes)),open)));
                }
                chooser.Content=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                chooser.ShowDialog();
                if(selected==null)return;
                if(role!=null){OpenPackage("功能",selected);return;}
                if(!editor.IsAuthored){SelectTab("功能");return;}
                EnsureFiles();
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
