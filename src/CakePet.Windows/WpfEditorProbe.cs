using System.Windows;
using System.Windows.Threading;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Run only from the bundled pose-sheet validation on a Windows runner.
    // Work on the editor's in-memory document, without invoking Save.
    internal static void ValidateEyePanel(string root)
    {
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Ui.EnsureTheme();
        var manifest=Path.Combine(root,"modes.jsonc");
        var before=File.ReadAllText(manifest);
        bool published=false;
        var page=new PackageEditorPage(root,()=>published=true,()=>{},initialTab:"",packageUsage:()=>3);
        // Run the material editor preparation on the WPF dispatcher as in production.
        var loop=new DispatcherFrame();
        var ready=page.Dispatcher.InvokeAsync(async ()=>{
            try{await page.PrepareDraft();}
            finally{loop.Continue=false;}
        }).Task.Unwrap();
        Dispatcher.PushFrame(loop);
        ready.GetAwaiter().GetResult();
        page.SelectTab("形象");
        var window=new Window{Content=page,Width=1100,Height=740,ShowInTaskbar=false,ShowActivated=false,Left=-6000,Top=-6000};
        static IEnumerable<T> Find<T>(DependencyObject parent) where T:DependencyObject
        {
            if(parent is T match)yield return match;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
                foreach(var item in Find<T>(VisualTreeHelper.GetChild(parent,i)))yield return item;
        }
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }
        try
        {
            window.Show();window.UpdateLayout();
            Check(page.editor.Root!=root&&page.usage.Text.Contains("3 个角色"),"material draft or usage missing");
            var player=Find<CatPlayer>(page.host).Single();
            player.Seek(0);
            var tabs=Find<TabControl>(page.host).First();
            void Tab(string name)
            {
                tabs.SelectedItem=tabs.Items.OfType<TabItem>().Single(x=>Equals(x.Header,name));
                window.UpdateLayout();
            }
            void Click(string name)
            {
                var button=Find<Button>(tabs).Single(x=>Equals(x.ToolTip,name)||Equals(x.Content,name));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            }
            void Scope(string name)
            {
                var button=Find<Button>(player.Filmstrip).Single(x=>Equals(x.Content,name));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            }
            Tab("表情");Scope("帧编辑");
            var paper=(SolidColorBrush)Ui.Brush("Canvas");
            var ink=(SolidColorBrush)Ui.Brush("Ink");
            foreach(int mode in new[]{2,1})
            {
                Ui.ApplyPalette(mode);window.UpdateLayout();
                Check((paper.Color.R<ink.Color.R)==(mode==2),"live palette");
                Check(Find<TabItem>(tabs).Count()==5,"editor tab strip");
                var bar=Find<System.Windows.Controls.Primitives.ScrollBar>(player.Filmstrip).First(x=>x.Orientation==Orientation.Horizontal);
                Check(double.IsNaN(bar.Width)&&bar.Height>0,"horizontal scrollbar has vertical metrics");
                Check(ReferenceEquals(Ui.Brush("Canvas"),paper),"stale colors");
            }
            Scope("当前动作");Click("微笑");
            Check(player.Pose?.Eyes?.Left=="smile","action eye preview");
            Scope("帧编辑");Click("疑惑");
            Check(player.Pose?.Eyes?.Left=="round","frame eye preview");
            var points=Find<Expander>(tabs).First(x=>x.Header?.ToString()?.StartsWith("帧内表情点")==true);
            points.IsExpanded=true;window.UpdateLayout();
            Click("添加表情点");Click("含泪");
            Check(player.Pose?.HasEyeCues==true&&player.Time.Age>0,"expression cue");
            var position=player.Time.Position;
            Tab("装扮");Tab("比例");Tab("表情");
            Check(player.Paused&&player.Time.Position==position,"playhead reset after tab change");
            Click("移除表情点");
            Check(player.Pose?.HasEyeCues==false,"cue removal");
            Click("跟随动作");
            Check(player.Pose?.Eyes?.Left=="smile","frame inheritance");
            Click("右眼");Click("疑惑");
            Check(player.Pose?.Eyes?.Left=="round"&&player.Pose.Eyes.Right=="smile","independent eye");
            Click("跟随动作");Click("右眼");
            long length=player.Time.Total;
            void Motion(string id)
            {
                var button=Find<Button>(page.host).Single(b=>b.ToolTip is string t&&t.StartsWith(id+" · ")&&t.EndsWith(" 帧"));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            }
            Motion("翻滚");Motion("静坐");
            Check(player.Paused&&player.Time.Total==length&&player.Pose?.Eyes?.Left=="smile","switching lost timeline or edits");
            player.SetView(2,0,0);
            Check(player.View.Item1==2,"zoom");
            Scope("全选");Click("疑惑");
            Check(page.editor.Mode("静坐")["keyframes"]!.AsArray().All(f=>f?["eyes"]?["left"]?.ToString()=="round"),"batch eyes");
            page.NavigateEdit(false);window.UpdateLayout();
            Check(page.editor.Mode("静坐")["keyframes"]!.AsArray().All(f=>f?["eyes"]==null),"batch undo");
            page.NavigateEdit(true);window.UpdateLayout();
            Check(page.editor.Mode("静坐")["keyframes"]!.AsArray().All(f=>f?["eyes"]?["left"]?.ToString()=="round"),"batch redo");
            Check(Find<CatPlayer>(page.host).Single().View.Item1==2,"undo lost viewport");
            page.SelectTab("基本信息");window.UpdateLayout();
            Check(page.pending&&!published&&before==File.ReadAllText(manifest),"switching tabs published the draft");
            Launcher.ValidateHomeTheme(root,window);
        }
        finally{window.Close();page.draft?.Dispose();app.Shutdown();}
    }
}

internal sealed partial class Launcher
{
    // Exercise the same layout and color bindings without touching the user's catalog.
    internal static void ValidateHomeTheme(string root,Window window)
    {
        var empty=System.Text.Json.JsonSerializer.Serialize(new CakePet.Core.RoleCatalog(),CakePet.Core.CoreJson.Default.RoleCatalog);
        using var app=new Launcher(root,new HostReply(true,null,[],0,empty));
        app.navigationHost=new ContentControl();
        app.BuildHomePage();
        var role=app.MakeHomeCard(Guid.Empty);
        var material=app.MakeMaterialCard(Guid.NewGuid());
        var pack=CakePet.Core.RolePackage.Load(root);
        var cache=new WpfImageCache(pack);
        try{role.Thumb.Source=material.Thumb.Source=cache.Get(pack.Modes["静坐"].Frames[0]);}
        finally{cache.Clear();}
        role.Name.Text="元咪";role.Note.Text="CakePet";
        material.Name.Text=pack.Name;
        app.roleCards.Children.Add(role.Card);
        app.roleCards.Children.Add(material.Card);
        app.navigationHost.Content=app.homeShell;
        window.Content=app.navigationHost;
        foreach(int width in new[]{800,1080})
        {
            window.Width=width;Ui.ApplyPalette(width==800?2:1);window.UpdateLayout();
            window.Dispatcher.Invoke(()=>window.UpdateLayout(),DispatcherPriority.Background);
            if(role.Thumb.ActualWidth<60||material.Thumb.ActualWidth<48||role.Summon!.ActualWidth<60)
                throw new InvalidOperationException($"Home layout clipped at {width} ({role.Thumb.ActualWidth}, {role.Summon?.ActualWidth})");
        }
        app.OpenPersonalizationPage();window.UpdateLayout();
    }
}
