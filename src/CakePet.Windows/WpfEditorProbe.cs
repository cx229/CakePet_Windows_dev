using System.Windows;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;

namespace CakePet.Windows;

internal sealed partial class NativeMenu
{
    // The rendering probe runs in its own process. Exercise the exact callback
    // and Win32 structure layout without entering TrackPopupMenu's modal loop.
    internal static void VerifyMeasurement(float zoom,System.Drawing.Font face)
    {
        if(IsOpen||font!=null||rows.Count!=0)throw new InvalidOperationException("unexpected active menu");
        nint buffer=Marshal.AllocHGlobal(Marshal.SizeOf<Measure>());
        try
        {
            scale=zoom;font=face;activeOwner=1;
            rows.AddRange(new Item[]{new("归位"),new(null),new("黑酥 · #1",Heading:true),new(new string('宽',120))});
            for(int i=0;i<=rows.Count;i++)
            {
                Marshal.StructureToPtr(new Measure{Type=1,Data=(nuint)i},buffer,false);
                if(!Handle(1,0x2c,0,buffer))throw new InvalidOperationException("WM_MEASUREITEM skipped");
                var result=Marshal.PtrToStructure<Measure>(buffer);
                if(failed||result.Width<220*zoom||result.Width>Math.Ceiling(360*zoom)||
                    result.Height!=Math.Ceiling((i==2?9:i==3?48:37)*zoom))
                    throw new InvalidOperationException($"Bad menu dimensions at {zoom:P0}, item {i}, {result.Width} x {result.Height}");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);rows.Clear();activeOwner=0;font=null;scale=1;
        }
    }
}

internal sealed partial class PackageEditorPage
{
    // Run only from the bundled pose-sheet validation on a Windows runner.
    // Work on the editor's in-memory document, without invoking Save.
    internal void ContinueQuitProbe()
    {
        static Button? FindContinue(DependencyObject node)
        {
            if(node is Button b&&Equals(b.Content,"继续编辑"))return b;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                if(FindContinue(VisualTreeHelper.GetChild(node,i)) is {} result)return result;
            return null;
        }
        FindContinue(editorLayers)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    private static void CheckSliderMarkers(Window window)
    {
        double actual=1.8,normal=.8,low=.5,high=3;
        var row=Ui.NumberRow("大小","",actual,low,high,.01,"倍",v=>actual=v,androidLayout:true,
            defaultValue:normal,range:new Ui.RangeEdit(.01,30,1.4,(a,b,d)=>{low=a;high=b;normal=d;},.5,3));
        window.Content=row;window.UpdateLayout();
        static IEnumerable<DependencyObject> Nodes(DependencyObject node){
            yield return node;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var child in Nodes(VisualTreeHelper.GetChild(node,i)))yield return child;
        }
        var controls=Nodes(row).ToArray();
        void Nudge(string label,System.Windows.Input.Key key){
            var mark=controls.OfType<Border>().Single(x=>x.ToolTip is string text&&text.StartsWith(label+"  "));
            var args=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(mark)!,0,key){RoutedEvent=System.Windows.Input.Keyboard.KeyDownEvent};
            mark.RaiseEvent(args);
        }
        Nudge("下界",System.Windows.Input.Key.Right);Nudge("上界",System.Windows.Input.Key.Left);
        Nudge("默认值",System.Windows.Input.Key.Right);
        if(actual!=1.8||normal!=.81||low!=.51||high!=2.99)throw new InvalidOperationException("Slider values are not independent");
        controls.OfType<Button>().Single(b=>Equals(b.Content,"↺")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(actual!=.81)throw new InvalidOperationException("Stale slider reset value");
        Nudge("下界",System.Windows.Input.Key.Left);Nudge("上界",System.Windows.Input.Key.Right);
        if(low!=.5||high!=3)throw new InvalidOperationException("Cannot widen slider bounds");
        Nudge("下界",System.Windows.Input.Key.Left);Nudge("上界",System.Windows.Input.Key.Right);
        if(low!=.49||high!=3.01)throw new InvalidOperationException("Factory span used as hard limits");
        var minMark=controls.OfType<Border>().Single(x=>x.ToolTip is string t&&t.StartsWith("下界  "));
        var maxMark=controls.OfType<Border>().Single(x=>x.ToolTip is string t&&t.StartsWith("上界  "));
        var diamond=controls.OfType<Border>().Single(x=>x.ToolTip is string t&&t.StartsWith("默认值  "));
        var slider=controls.OfType<Slider>().Single();
        var lane=(Canvas)diamond.Parent;
        double height=lane.ActualHeight;
        for(int i=0;i<32;i++)Nudge("默认值",System.Windows.Input.Key.Left);
        window.UpdateLayout();
        if(normal!=low||lane.ActualHeight!=height||Grid.GetColumn(minMark)!=0||Grid.GetColumn(maxMark)!=2||
            Grid.GetColumn(slider)!=1||Grid.GetRow(lane)<=Grid.GetRow(slider)||Canvas.GetLeft(diamond)>2)
            throw new InvalidOperationException("Default must stay below the track at its endpoint");
        ((MenuItem)minMark.ContextMenu!.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if(low!=.5||high!=3||normal!=1.4)throw new InvalidOperationException("Factory span not restored");
        void EnterValue(string field,string input,System.Windows.Input.Key key){
            Nudge(field,System.Windows.Input.Key.Enter);window.UpdateLayout();
            var box=Nodes(row).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)==field);
            if(!box.IsVisible)throw new InvalidOperationException("Inline marker editor closed prematurely");
            box.Text=input;
            box.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(box)!,0,key){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
            window.UpdateLayout();
            if(!slider.IsVisible)throw new InvalidOperationException("Marker editor did not return to slider");
        }
        EnterValue("下界","0.01",System.Windows.Input.Key.Enter);
        EnterValue("上界","30",System.Windows.Input.Key.Enter);
        EnterValue("默认值","30",System.Windows.Input.Key.Enter);
        EnterValue("默认值","0.01",System.Windows.Input.Key.Escape);
        if(low!=.01||normal!=30||high!=30||actual!=.81||lane.ActualHeight!=height)
            throw new InvalidOperationException("Inline commit or cancellation changed the wrong value");
        window.Content=null;
    }
    internal static void ValidateRolePanels(string root)
    {
        using var timeout=new System.Threading.Timer(_=>Environment.Exit(1),null,TimeSpan.FromSeconds(40),System.Threading.Timeout.InfiniteTimeSpan);
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Ui.EnsureTheme();Notice.FailOnUnexpectedDialog=true;
        var window=new Window{Width=980,Height=720,ShowInTaskbar=false,ShowActivated=false,Left=-6000,Top=-6000};
        try{
            window.Show();
            CheckSliderMarkers(window);
            Launcher.CheckCreationPanel(root,window);
            var entry=new CakePet.Core.RoleEntry(Guid.NewGuid(),Guid.NewGuid(),"角色编辑验证",new CakePet.Core.RoleSettings());
            var binding=new RoleWorkspace(entry.Name,()=>1,()=>0,_=>Task.CompletedTask,
                (pack,section,advanced)=>new RoleSettingsPage(()=>entry,pack,patch=>entry=patch(entry),()=>{},
                    initialSection:section,instances:()=>[],debugInstance:_=>{},embedded:true,advanced:advanced),
                (_,_)=>throw new InvalidOperationException("Unexpected material save"),_=>{},()=>entry,()=>root,()=>null,
                (_,look)=>{entry=entry with{Look=look};return Task.CompletedTask;},value=>entry=entry with{Settings=value});
            var page=new PackageEditorPage(root,()=>{},()=>{},role:binding);
            window.Content=Notice.Attach(new Grid{Children={page}});window.UpdateLayout();
            if(page.SettingsPage==null)throw new InvalidOperationException("Missing role settings");
            foreach(var section in new[]{1,3,4,6,0}){page.RefreshSettings(section);window.UpdateLayout();}
            var preview=page.editor.Preview();
            var layers=CakePet.Core.AppearanceLibrary.Builtin("白酥");
            foreach(string key in new[]{"liCrown","silkHat","rangerHat","dragonHorns","crownHorns","earTag","moonHook",
                "jadeBeads","windCharm","knotCharm","bell","liBell","bow","goldRibbon","wrapPaw","goldGuard"})layers[key]=true;
            var pose=preview.CatAt(preview.Modes["静坐"].Frames[0])!;
            var trial=CakePet.Core.AppearanceLayers.Freeze(layers);
            byte[] reusable=new byte[160*160*4];
            Array.Fill(reusable,(byte)255);
            var rendered=CursorRig.CatSurface.Draw(pose,trial,160,1,pack:preview,useTrack:false,destination:reusable);
            if(!ReferenceEquals(reusable,rendered)||!rendered.SequenceEqual(CursorRig.CatSurface.Draw(pose,trial,160,1,pack:preview,useTrack:false)))
                throw new InvalidOperationException("Stale pixels when reusing the preview surface");
            var allowed=preview.Candidates("menu/pool").Distinct().ToArray();
            if(allowed.Length>10){
                var folders=RoleMenus.ActionMenu(preview,[],name=>new NativeMenu.Item(name));
                static IEnumerable<string> Leaves(IEnumerable<NativeMenu.Item> rows)=>
                    rows.SelectMany(it=>it.Children==null?new[]{it.Label??""}:Leaves(it.Children));
                if(folders.Any(it=>it.Children==null)||!Leaves(folders).Order().SequenceEqual(allowed.Order()))
                    throw new InvalidOperationException("Incomplete action folders");
                var recent=RoleMenus.ActionMenu(preview,[allowed[1],allowed[1],"missing",allowed[0]],name=>new NativeMenu.Item(name));
                if(recent[0].Children?.Count!=2)throw new InvalidOperationException("Recent playback");
            }
            page.SettingsPage.OpenMouse();window.UpdateLayout();
            foreach(var label in new[]{"玩法细节","形象","设置"}){
                page.SelectTab(label);window.UpdateLayout();
                if(page.activeTab!=label)throw new InvalidOperationException("Missing role tab "+label);
                if(label=="形象"){
                    static IEnumerable<DependencyObject> Visit(DependencyObject node){
                        yield return node;
                        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                            foreach(var child in Visit(VisualTreeHelper.GetChild(node,i)))yield return child;
                    }
                    if(Category("jadeEars")!="外观"||Category("stars")!="外观"||Category("wrapTail")!="装扮"||Category("earTag")!="装扮")
                        throw new InvalidOperationException("Part categories disagree");
                    var tabs=Visit(page).OfType<TabControl>().FirstOrDefault(t=>t.Items.OfType<TabItem>().Any(x=>Equals(x.Header,"五官")));
                    if(tabs!=null){
                        foreach(var title in new[]{"五官","表情","装扮","比例","外观"}){
                            tabs.SelectedItem=tabs.Items.OfType<TabItem>().Single(x=>Equals(x.Header,title));
                            window.UpdateLayout();
                        }
                        foreach(string group in new[]{"内耳样式","耳尖","尾纹"}){
                            var selector=Visit(tabs).OfType<Button>().FirstOrDefault(b=>Equals(b.Content,group));
                            selector?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
                        }
                        var tail=Visit(tabs).OfType<Button>().FirstOrDefault(b=>Equals(b.Content,"尾型"));
                        if(tail!=null){
                            if(!Visit(tabs).OfType<Button>().Any(b=>Equals(b.ToolTip,"蓬松狼尾"))){
                                tail.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
                            }
                            if(!Visit(tabs).OfType<Button>().Any(b=>Equals(b.ToolTip,"蓬松狼尾")&&Visit(b).OfType<Image>().Any(i=>i.Source!=null)))
                                throw new InvalidOperationException("Missing tail thumbnail");
                        }
                    }
                }
                if(label=="玩法细节"&&page.editor.Preview().Profiles.Modules.Any(m=>m.Id=="company")){
                    page.selectedPlay="module:company";page.RoleFunctions();window.UpdateLayout();
                    static IEnumerable<Button> Buttons(DependencyObject parent){
                        if(parent is Button button)yield return button;
                        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
                            foreach(var b in Buttons(VisualTreeHelper.GetChild(parent,i)))yield return b;
                    }
                    var demos=Buttons(page).Where(b=>b.Tag is Sample).ToList();
                    if(demos.Count<2)throw new InvalidOperationException("Missing social previews");
                    foreach(var demo in demos)demo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    window.UpdateLayout();
                }
            }
        }finally{window.Close();app.Shutdown();}
    }

    internal static void ValidateEyePanel(string root)
    {
        // Fail a stalled modal probe instead of leaving a hidden CI window waiting for input.
        string phase="bundle";
        using var timeout=new System.Threading.Timer(_=>{
            Console.Error.WriteLine("WPF probe timeout: "+phase);
            Environment.Exit(1);
        },null,TimeSpan.FromSeconds(95),System.Threading.Timeout.InfiniteTimeSpan);
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Ui.EnsureTheme();
        var data=Directory.CreateTempSubdirectory("CakePet-catalog-check-");
        try
        {
            var bundled=Path.GetFullPath(Path.Combine(root,"..","default"));
            var storage=new CatalogStorage(bundled,dataRoot:data.FullName);
            var first=storage.Catalog.Packs.Single();
            if(first.Builtin!="白酥")throw new InvalidDataException("Missing shared starter");
            storage.Catalog.AddRole(first.Id,"共享验证","共享");
            storage.Save();
            if(Directory.GetDirectories(Path.Combine(data.FullName,"packs")).Length!=1)
                throw new InvalidDataException("Shared role duplicated files");
            var white=CakePet.Core.AppearanceLibrary.Builtin("白酥");
            var black=CakePet.Core.AppearanceLibrary.Builtin("黑酥");
            if(black["furColor"]?.ToString()!="000000"||white["furColor"]?.ToString()!="FFFFFF")
                throw new InvalidDataException("Invalid monochrome presets");
            if(black["preset"]?.ToString()!="黑酥"||black["still"]?.ToString()!="黑酥"||
               black["irisColor"]?.ToString()!="F6BD43"||black["eyeLineColor"]?.ToString()!="F6BD43"||
               black["pupilColor"]?.ToString()!="050506"||white["eyeLineColor"]?.ToString()=="F6BD43")
                throw new InvalidDataException("Black preset needs independent gold irises and eye lines");
            // Exercise the same minimal source as the Lite install, with no other loose portraits.
            foreach(var (key,display,food) in new[]{("黑酥","黑酥","白酥"),("萤绒绒","萤绒绒","萤绒绒"),("月咪","饮月咪","糯米团"),("腾咪","腾荒咪","糯米团"),("薄荷猫","薄荷猫","薄荷猫"),("谐乐小喵","谐乐小喵","谐乐小喵"),("不死途","不死喵","不死途")})
            {
                var dest=Path.Combine(data.FullName,"builtin",key);
                CakePet.Core.CatTemplates.CopyPreset(storage.Resolve(first),dest,key,display,WpfImageCache.IsReadable);
                var loaded=CakePet.Core.RolePackage.Load(dest,WpfImageCache.IsReadable);
                if(key=="黑酥")
                {
                    var sourcePack=CakePet.Core.RolePackage.Load(storage.Resolve(first),WpfImageCache.IsReadable);
                    var home=new CakePet.Core.PreviewPlayer(loaded,"summoned",false);
                    if(home.Cursor?.Mode.Id!="外出")throw new InvalidDataException("Black summoned selection failed");
                    var images=new WpfImageCache(loaded);
                    try
                    {
                        var summonedSample=new CakePet.Core.CatTransition().Sample(loaded,home.Cursor,0);
                        var card=images.Get(home.Cursor.Current,summonedSample);
                        var bytes=new byte[card.PixelWidth*card.PixelHeight*4];
                        card.CopyPixels(bytes,card.PixelWidth*4,0);
                        int fur=0,board=0;
                        for(int n=0;n<bytes.Length;n+=4)
                        {
                            if(bytes[n+3]<230)continue;
                            if(bytes[n]+bytes[n+1]+bytes[n+2]==0)fur++;
                            if(bytes[n+2]==218&&bytes[n+1]==174&&bytes[n]==129)board++;
                        }
                        if(fur<50||board<50)throw new InvalidDataException($"Black summoned pixels missing: fur {fur}, box {board}");
                        var sitting=images.Get(loaded.Modes["静坐"].Frames[0]);
                        var pixels=new byte[sitting.PixelWidth*sitting.PixelHeight*4];
                        sitting.CopyPixels(pixels,sitting.PixelWidth*4,0);
                        int goldPixels=0;
                        for(int n=0;n<pixels.Length;n+=4)
                            if(pixels[n+3]>230&&pixels[n+2]>210&&pixels[n+1] is >145 and <217&&pixels[n]<110)goldPixels++;
                        if(goldPixels<8)throw new InvalidDataException("Black preset gold eyes missing from sitting pose");
                        foreach(var (mode,original) in sourcePack.Modes)
                        {
                            if(!loaded.Modes.TryGetValue(mode,out var copy)||copy.Frames.Count!=original.Frames.Count)
                                throw new InvalidDataException("Black mode missing: "+mode);
                            foreach(var frame in copy.Frames)
                            {
                                var rendered=images.Get(frame);
                                if(rendered.PixelHeight<1)throw new InvalidDataException("Black frame failed: "+mode);
                            }
                        }
                    }
                    finally{images.Clear();}
                    // Missing legacy stock artwork must not suppress the shared skeletal pose.
                    var legacy=new CakePet.Core.PackageEditor(dest);
                    var away=legacy.Mode("外出");
                    away.Remove("keyframes");away.Remove("rig");away["type"]="frames";
                    away["frames"]=System.Text.Json.Nodes.JsonNode.Parse("""[{"res":"外出/黑酥.png","delay":120}]""");
                    var repaired=CakePet.Core.RolePackage.FromDraft(dest,legacy.Document.ToJsonString(),WpfImageCache.IsReadable);
                    var restored=new CakePet.Core.PreviewPlayer(repaired,"summoned",false);
                    if(restored.Cursor?.Mode.Id!="外出"||repaired.CatAt(restored.Cursor.Current)?.Has("outing")!=true)
                        throw new InvalidDataException("Black legacy preview did not recover");
                }
                if(loaded.Name!=display||loaded.ShortName!=CakePet.Core.CatProfiles.Short(key)||
                    !loaded.HasSkeletalAppearance||CakePet.Core.CatTemplates.Food(loaded.Appearance)!=food||
                    loaded.Modes["外出"].Type!="skeletal"||Directory.GetFiles(dest,"*.png",SearchOption.AllDirectories).Length!=0)
                    throw new InvalidDataException("Incomplete or duplicated built-in resources: "+display);
            }
            // Import a known picture into an isolated package, then render the same
            // food on a different character without copying it to the eater.
            var sampleRoot=storage.Resolve(first);
            var sample=new CakePet.Core.PackageEditor(sampleRoot);
            const string custom="custom-probe";
            using(var source=typeof(CakePet.Core.CatTemplates).Assembly.GetManifestResourceStream("CakePet.Food.Sesame")!)
            using(var dest=File.Create(sample.ResourcePath("food.png")))source.CopyTo(dest);
            sample.Document["foodImages"]=System.Text.Json.Nodes.JsonNode.Parse("""[{"id":"custom-probe","name":"试吃","res":"food.png","scale":0.8,"angle":45}]""");
            sample.Document["appearance"]!["foodChoices"]=new System.Text.Json.Nodes.JsonArray(custom,"milk");
            var uploaded=sample.Save(WpfImageCache.IsReadable);
            var picture=uploaded.Picture(custom);
            Check(picture is {Angle:45}&&uploaded.FoodLabel(custom)=="试吃"&&sample.ImageReferenced("food.png"),"custom food metadata");
            var other=CakePet.Core.RolePackage.Load(Path.Combine(data.FullName,"builtin","腾咪"));
            foreach(var mode in new[]{"食物","投食","投食-探头"})
            {
                bool different=other.Modes[mode].Frames.Any(f=>{
                    var pose=other.CatAt(f)!;
                    byte[] Pixels(CakePet.Core.FoodPicture? p)=>CursorRig.CatSurface.Draw(pose.WithMeal(custom,p),other.Appearance,112,1,pack:other);
                    return !Pixels(picture).SequenceEqual(Pixels(null));
                });
                Check(different,"missing custom meal in "+mode);
            }
            storage.Reset(bundled);
            var stock=storage.Catalog.Packs.Single();
            if(stock.Builtin!="白酥"||storage.Catalog.Roles.Single().PackId!=stock.Id||
                !CakePet.Core.RolePackage.Load(storage.Resolve(stock)).HasSkeletalAppearance)
                throw new InvalidDataException("Reset lost the skeletal starter");
        }
        finally{data.Delete(true);}
        phase="editor";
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
        var window=new Window{Content=new Grid{Children={new ContentControl{Content=page}}},Width=1100,Height=740,ShowInTaskbar=false,ShowActivated=false,Left=-6000,Top=-6000};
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
            Check(page.draft?.InMemory==true&&page.usage.Text.Contains("3 个角色"),"material draft or usage missing");
            var player=Find<CatPlayer>(page.host).Single();
            player.Seek(0);
            Check(Find<Button>(player).Any(b=>Equals(b.Content,"漫画特效")),"missing comic editor");
            CursorRig.CatSurface.ValidateContacts(player.Pack);
            var comicDraft=page.editor.Mode("很生气").DeepClone().AsObject();
            int updates=0;
            var controls=ComicControls(comicDraft,()=>updates++);
            var panel=(StackPanel)controls.Content;
            var choices=panel.Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<ComboBox>()).ToArray();
            var content=choices.Single(c=>c.Items.Contains("乱麻"));
            var count=choices.Single(c=>c.Items.Contains("6"));
            content.SelectedItem="省略号";count.SelectedItem="4";
            Check(count.IsEnabled&&updates==2&&comicDraft["comic"]?["dots"]?.ToString()=="4","comic choice not applied");
            var customPack=page.AnimationPreviewPack("很生气",comicDraft);
            var customPose=customPack.CatAt(customPack.Modes["很生气"].Frames[0])!;
            Check(customPose.Comic is {Bubble:"dots",Dots:4,Anger:true,Tail:"tap"},"independent comic tracks");
            content.SelectedItem="文字";
            var messageBox=panel.Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<TextBox>()).Single(t=>t.MaxLength==12);
            messageBox.Text="不许再摸了！";
            var messagePack=page.AnimationPreviewPack("很生气",comicDraft);
            var cueKey=messagePack.CatAt(messagePack.Modes["很生气"].Frames[0])!;
            var textSample=new CakePet.Core.CatTransition().Sample(cueKey,"很生气",3200,1200,1200,modeAge:1200)!;
            Check(textSample.Comic?.Text=="不许再摸了！","missing custom comic text");
            var mirrored=CursorRig.CatSurface.Draw(textSample,messagePack.Appearance,192,-1,pack:messagePack);
            Check(!mirrored.SequenceEqual(CursorRig.CatSurface.Draw(textSample.WithComic(null),messagePack.Appearance,192,-1,pack:messagePack)),"missing comic overlay");
            var buttons=panel.Children.OfType<WrapPanel>().SelectMany(row=>row.Children.OfType<Button>()).ToArray();
            buttons.Single(b=>Equals(b.Content,"清除特效")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(comicDraft["comic"]?["bubble"]==null&&comicDraft["comic"]?["tail"]?.ToString()=="tap"&&
                page.editor.Mode("很生气")["comic"]?["bubble"]?.ToString()=="scribble","clearing effects damaged motion or original");
            // Exercise the rendered eye bases on real gesture samples, including
            // the closed-eye preset. Projection may move the eyes but cannot shear them.
            var reaction=player.Pack.Modes["吸引落空"];
            var startKey=reaction.Frames.Select(player.Pack.CatAt).First(p=>p?.Has("wait")==true)!;
            var motion=new CakePet.Core.CatTransition();
            var turns=new[]{150,365,810}.Select(ms=>motion.Sample(startKey,"吸引落空",120,60,ms,modeAge:ms)!).ToArray();
            Check(turns.Max(p=>p.Yaw)-turns.Min(p=>p.Yaw)>.5f,"lost head turn");
            foreach(var template in CakePet.Core.CatTemplates.Names)
            {
                var look=CakePet.Core.AppearanceLayers.Freeze(CakePet.Core.AppearanceLibrary.Builtin(template));
                foreach(var turning in turns)
                {
                    var axes=new Dictionary<int,float[]>();
                    CursorRig.CatSurface.Draw(turning,look,180,1,pack:player.Pack,useTrack:false,
                        geometry:(id,m,_,_)=>{if(id is -2 or -1)axes[id]=m;});
                    var a=axes[-2];var b=axes[-1];
                    Check(Math.Abs(a[0]-b[0])+Math.Abs(a[1]-b[1])<.001f&&
                        Math.Abs(a[0]*a[2]+a[1]*a[3])<.0001f&&Math.Abs(a[0]*(b[5]-a[5])-a[1]*(b[4]-a[4]))<.01f,
                        "skewed eyes "+template);
                }
            }
            var striped=CakePet.Core.AppearanceLibrary.Builtin("白酥");
            striped["pattern"]="tabby";
            byte[] Stripe(string kind)
            {
                striped["stripeStyle"]=kind;
                return CursorRig.CatSurface.Draw(player.Pose!,CakePet.Core.AppearanceLayers.Freeze(striped),144,1,useTrack:false);
            }
            Check(!Stripe("wide").SequenceEqual(Stripe("fine")),"stripe style depends on character");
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
            void RestoreEyes()
            {
                Check(!Find<Button>(tabs).Any(b=>Equals(b.Content,"恢复默认")),"stray expression reset");
                var scope=Find<Button>(tabs).Single(b=>Equals(b.ToolTip,"编辑范围选项")&&b.IsVisible);
                var menu=scope.ContextMenu!;
                menu.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
                Check(menu.Items.OfType<MenuItem>().All(x=>x.IsEnabled),"disabled recovery entries");
                menu.Items.OfType<MenuItem>().Single(i=>Equals(i.Header,"恢复默认"))
                    .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                window.UpdateLayout();
            }
            void Scope(string name)
            {
                var button=Find<Button>(page.host).Single(x=>Equals(x.Content,name)&&x.IsVisible);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            }
            foreach(float dpiScale in new[]{1f,1.25f,1.5f,2f,3f})
                Check(NativeMenu.MenuWidth(dpiScale,10)>=220*dpiScale&&NativeMenu.MenuWidth(dpiScale,2000)==360*dpiScale,"native menu measurement");
            foreach(float zoom in new[]{1f,1.25f,1.5f,2f,3f})
            {
                int width=NativeMenu.MenuWidth(zoom,10);
                using var image=new System.Drawing.Bitmap(width,(int)Math.Ceiling(37*zoom));
                using var canvas=System.Drawing.Graphics.FromImage(image);
                using var font=new System.Drawing.Font("Microsoft YaHei UI",14*zoom,System.Drawing.GraphicsUnit.Pixel);
                NativeMenu.VerifyMeasurement(zoom,font);
                foreach(var icon in Enum.GetValues<NativeMenu.Symbol>())
                {
                    var item=new NativeMenu.Item("长名称测试 · 角色设置与软件设置",Heading:icon==NativeMenu.Symbol.Pet,Icon:icon);
                    NativeMenu.PaintRow(canvas,new System.Drawing.Rectangle(0,0,width,image.Height),item,true,zoom,false,font);
                    NativeMenu.PaintRow(canvas,new System.Drawing.Rectangle(0,0,width,image.Height),item,false,zoom,true,font);
                }
            }
            Tab("表情");
            var ranges=Find<Button>(tabs).Where(b=>b.IsVisible&&b.Content is "当前动作" or "多个动作" or "指定帧").ToArray();
            Check(ranges.Length==3&&ranges.Min(b=>b.ActualWidth)>48&&ranges.Max(b=>b.ActualWidth)-ranges.Min(b=>b.ActualWidth)<1.5,"scope sizing");
            Check(new[]{"落地","扒鱼","生气"}.All(id=>page.MotionBadge(id)==Badge.None),"preset badges");
            Check(player.Scope.Kind==RangeKind.Action,"expression scope must open on this action");
            Scope("多个动作");
            player.Scope.Motions.Add("翻滚");player.ScopeChanged?.Invoke();
            Click("微笑");
            Check(page.MotionBadge("翻滚")==Badge.Pending,"missing pending badge");
            var beforeSave=page.savedModes;
            page.CaptureSaved();
            Check(page.MotionBadge("翻滚")==Badge.Saved,"missing saved badge");
            page.savedModes=beforeSave;
            Check(page.editor.Mode("翻滚")["eyes"]?["left"]?.ToString()=="smile"&&page.editor.Document["appearance"]?["eyes"]==null,"batch expression isolation");
            Click("重置双眼表情");
            Check(page.MotionBadge("翻滚")==Badge.None&&page.MotionBadge("静坐")==Badge.None,"batch reset leaked eye overrides");
            Click("微笑");RestoreEyes();Scope("指定帧");
            var paper=(SolidColorBrush)Ui.Brush("Canvas");
            var ink=(SolidColorBrush)Ui.Brush("Ink");
            var accent=(SolidColorBrush)Ui.Brush("Primary");
            foreach(int theme in new[]{1,2})
            {
                Ui.ApplyPalette(theme);
                Ui.SetArea(Ui.Area.Home);var home=accent.Color;
                Check(HomePalette.Pool.Any(p=>home==(Color)ColorConverter.ConvertFromString("#"+(theme==2?p.Night:p.Main))),"home color pool");
                Ui.SetArea(Ui.Area.Settings);var green=accent.Color;
                Ui.SetArea(Ui.Area.Material);
                Check(green.G>green.B&&accent.Color.R>accent.Color.G,"area palette");
                Ui.SetArea(Ui.Area.Home);Check(home==accent.Color,"home theme changed on return");
                Ui.SetArea(Ui.Area.Material);
            }
            foreach(int mode in new[]{2,1})
            {
                Ui.ApplyPalette(mode);window.UpdateLayout();
                Check((paper.Color.R<ink.Color.R)==(mode==2),"live palette");
                Check(Find<TabItem>(tabs).Count()==6,"editor tab strip");
                var bar=Find<System.Windows.Controls.Primitives.ScrollBar>(player.Filmstrip).First(x=>x.Orientation==Orientation.Horizontal);
                Check(double.IsNaN(bar.Width)&&bar.Height>0,"horizontal scrollbar has vertical metrics");
                Check(ReferenceEquals(Ui.Brush("Canvas"),paper),"stale colors");
            }
            Scope("当前动作");Click("微笑");
            Check(player.Pose?.Eyes?.Left=="smile","action eye preview");
            Scope("指定帧");Click("疑惑");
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
            RestoreEyes();
            Check(player.Pose?.Eyes?.Left=="smile","frame inheritance");
            var eyeMode=Find<ComboBox>(tabs).Single(x=>Equals(x.ToolTip,"左右眼模式"));
            eyeMode.SelectedIndex=1;window.UpdateLayout();
            var sides=Find<Button>(tabs).Where(x=>x.IsVisible&&x.ToolTip is "左眼 · 疑惑" or "右眼 · 疑惑").ToArray();
            Check(sides.Length==2&&sides.All(b=>b.ActualWidth>45),"missing split eye tiles");
            var previews=sides.Select(b=>Find<Image>(b).Single().Source).ToArray();
            Check(previews[0]!=null&&ReferenceEquals(previews[0],previews[1]),"duplicate eye renders");
            var sliderGrip=Find<GridSplitter>(page.host).Single(b=>b.ResizeDirection==GridResizeDirection.Columns&&b.Width==8);
            var splitLayout=(Grid)sliderGrip.Parent;
            var inspector=splitLayout.ColumnDefinitions[2];
            var priorWidth=inspector.Width;
            inspector.Width=new GridLength(320);window.UpdateLayout();
            var eyeGrid=(System.Windows.Controls.Primitives.UniformGrid)sides[0].Parent;
            Check(eyeGrid.Columns==2,"split eye tiles must fit two per side at 320");
            inspector.Width=new GridLength(inspector.MaxWidth);window.UpdateLayout();
            Check(eyeGrid.Columns>=2&&(! (inspector.ActualWidth>470)||eyeGrid.Columns>=3),"split eye grid did not reflow");
            inspector.Width=priorWidth;window.UpdateLayout();
            Click("左眼 · 疑惑");
            Check(player.Pose?.Eyes?.Left=="round"&&player.Pose.Eyes.Right=="smile","independent eye");
            RestoreEyes();eyeMode.SelectedIndex=0;window.UpdateLayout();
            long length=player.Time.Total;
            void Motion(string id)
            {
                var button=Find<Button>(page.host).Single(b=>b.ToolTip is string t&&t.StartsWith(id+" · ")&&t.EndsWith(" 帧"));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            }
            Motion("落地");
            var link=Find<Button>(player.References).Single();
            Check(Equals(link.Content,"1 个引用")&&player.References.HorizontalAlignment==HorizontalAlignment.Right&&
                player.References.VerticalAlignment==VerticalAlignment.Top,"reference badge");
            Check(Find<Button>(tabs).Any(b=>Equals(b.Content,"指定帧")),"scope must live under the active tab");
            var viewBefore=(player.Id,player.Time.Position,player.Paused,player.View);
            var inspect=window.Dispatcher.InvokeAsync(()=>{
                var child=Find<PackageEditorPage>(page.editorLayers).Single(x=>x!=page);
                try{Check(child.finishFunctionEdit!=null,"reference did not open the function");}
                finally{child.back();}
            },DispatcherPriority.Background);
            var choose=window.Dispatcher.InvokeAsync(()=>{
                window.UpdateLayout();
                var open=Find<Button>(page.editorLayers).Single(b=>Equals(b.Tag,"motion-link"));
                open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            },DispatcherPriority.Loaded);
            link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.Dispatcher.Invoke(()=>window.UpdateLayout(),DispatcherPriority.Background);
            choose.Task.GetAwaiter().GetResult();
            inspect.Task.GetAwaiter().GetResult();
            Check(page.activeTab=="形象"&&viewBefore==(player.Id,player.Time.Position,player.Paused,player.View),"reference lost preview");
            Motion("翻滚");Motion("静坐");
            Check(player.Paused&&player.Time.Total==length&&player.Pose?.Eyes?.Left=="smile","switching lost timeline or edits");
            Tab("五官");Scope("当前动作");
            Check(Find<Slider>(tabs).Any(s=>s.Minimum==.75&&s.Maximum==1.2)&&Find<Slider>(tabs).Any(s=>s.Minimum==.9&&s.Maximum==1.1),"eye controls missing");
            Click("弯弯眼");
            Check(page.editor.Mode("静坐")["look"]?["eyeStyle"]?.ToString()=="yuan","action appearance");
            Scope("指定帧");Click("椭圆眼");
            Check(player.LookAt(0).GetProperty("eyeStyle").GetString()=="coffee"&&
                player.LookAt(1).GetProperty("eyeStyle").GetString()=="yuan","isolated frame appearance");
            Click("重置基础眼型");
            Check(player.LookAt(0).GetProperty("eyeStyle").GetString()=="yuan"&&
                page.editor.Mode("静坐")["keyframes"]![0]?["look"]?["eyeStyle"]==null,"reset wrote an inherited eye style");
            Click("椭圆眼");
            Tab("比例");Scope("全选");
            var scale=Find<Slider>(tabs).First(s=>s.Maximum==1.1);
            scale.Value=1.07;
            Check(page.editor.Mode("静坐")["keyframes"]!.AsArray().All(f=>f?["look"]?["headSize"]!=null),"batch proportions");
            Click("重置头部大小");
            Check(page.editor.Mode("静坐")["keyframes"]!.AsArray().All(f=>f?["look"]?["headSize"]==null)&&
                player.LookAt(0).GetProperty("eyeStyle").GetString()=="coffee","frame reset damaged other properties");
            Find<Slider>(tabs).First(s=>s.Maximum==1.1).Value=1.07;
            player.SetView(1.6,15,-10);
            var beforeProps=(player.Id,player.Time.Position,player.Paused,player.View);
            var selection=player.Scope.Selected.ToArray();
            string clipBeforeProps=page.editor.Mode("静坐").ToJsonString();
            Tab("道具");
            Check(player.Filmstrip.IsVisible&&selection.Length>1&&
                !Find<Button>(page.host).Any(b=>b.IsVisible&&Equals(b.Content,"指定帧")),"prop inspector leaked edit scope");
            Click("快乐茶");Click("普通投食");Click("探头投食");Click("道具展示");
            Check(page.editor.Document["appearance"]?["foodChoice"]?.ToString()=="milk","missing package food choice");
            Check(Find<Image>(tabs).Any(i=>i.Height==136&&i.Source!=null),"empty prop preview");
            Tab("比例");
            Check(beforeProps==(player.Id,player.Time.Position,player.Paused,player.View)&&player.Scope.Selected.SetEquals(selection)&&
                player.FrameEditing&&player.Filmstrip.IsVisible&&clipBeforeProps==page.editor.Mode("静坐").ToJsonString(),"prop preview changed timeline or clip");
            Scope("取消多选");Tab("装扮");
            void Outfit(string caption)
            {
                var button=Find<Button>(page.host).Single(b=>Equals(b.Content,caption)&&b.IsVisible);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            }
            void Add()
            {
                Click("新建头部装扮");
                var source=Find<ComboBox>(page.host).Single(x=>Equals(x.ToolTip,"选择素材包中的图片或动画"));
                source.SelectedItem="动画 · 静坐";window.UpdateLayout();
                Check(page.editingOutfit&&player.LookAt(0).GetProperty("attachments").GetArrayLength()>0,"live local draft");
            }
            string baseline=page.editor.Document.ToJsonString();
            Check(page.QuitBarrier?.Contains("素材包")==true,"dirty editor failed to veto tray exit");
            Add();Check(page.QuitBarrier?.Contains("装扮")==true,"local panel failed to veto tray exit");
            Motion("翻滚");Scope("当前动作");Outfit("取消");
            Check(!page.editingOutfit&&baseline==page.editor.Document.ToJsonString(),"cancelled outfit changed manifest");
            Motion("静坐");Scope("指定帧");Add();Outfit("保存装扮");
            Check(page.editor.Document["wardrobe"]?.AsArray().Count==1&&page.editor.Mode("静坐")["keyframes"]?[0]?["look"]?["wear"]!=null,"outfit was not saved");
            Click("静坐 · 摘下");Click("静坐 · 佩戴");
            Check(page.editor.Document["wardrobe"]?.AsArray().Count==1,"reattaching duplicated the saved item");
            Tab("表情");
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
            Check(page.QuitBarrier!=null,"unpublished material failed to veto tray exit");
            Launcher.ValidateBlockedQuit(root,window,page);
            Check(page.pending&&!published&&before==File.ReadAllText(manifest),"switching tabs published the draft");
            // Exercise both links in a real role workspace, isolated from the live catalog.
            var entry=new CakePet.Core.RoleEntry(Guid.NewGuid(),Guid.NewGuid(),"投食测试",new CakePet.Core.RoleSettings());
            Notice.FailOnUnexpectedDialog=true;
            phase="role food";
            PackageEditorPage linked=null!;
            var role=new RoleWorkspace(entry.Name,()=>2,()=>0,_=>Task.CompletedTask,
                (pack,section,advanced)=>new RoleSettingsPage(()=>entry,pack,f=>entry=f(entry),()=>{},
                    initialSection:section,instances:()=>[],debugInstance:_=>{},editFood:(command,id)=>linked.EditFood(command,id),
                    embedded:true,advanced:advanced,dialogRoot:()=>linked.DialogRoot),
                (_,_)=>throw new InvalidOperationException("unexpected publish"),_=>{},
                ()=>entry,()=>root,()=>null,(_,look)=>{entry=entry with{Look=look};return Task.CompletedTask;},
                value=>entry=entry with{Settings=value});
            linked=new PackageEditorPage(root,()=>published=true,()=>{},role:role,initialSection:4);
            var layers=new Grid{Children={linked}};
            Check(linked.SettingsPage?.SelectedSection==4,"role settings failed during initial navigation");
            window.Content=Notice.Attach(layers);window.UpdateLayout();
            var mouseButton=Find<Button>(linked.SettingsPage!).Single(b=>Find<TextBlock>(b).Any(t=>t.Text=="鼠标交互"));
            mouseButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            Check(Find<TextBlock>(linked.SettingsPage!).Any(t=>t.IsVisible&&t.Text=="跟随鼠标"),"missing mouse follow settings");
            Check(Find<Button>(linked.SettingsPage!).Any(b=>b.IsVisible&&Equals(b.Content,"编辑功能 ›")),"missing mouse shortcut");
            void Press(DependencyObject parent,string name)
            {
                var b=Find<Button>(parent).FirstOrDefault(x=>x.IsVisible&&x.IsEnabled&&(Equals(x.Content,name)||Equals(x.ToolTip,name)))??throw new InvalidOperationException("Missing button "+name);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();
            }
            var frame=new DispatcherFrame();
            var prepared=linked.Dispatcher.InvokeAsync(async ()=>{
                try{await linked.PrepareDraft();}
                finally{frame.Continue=false;}
            }).Task.Unwrap();
            Dispatcher.PushFrame(frame);prepared.GetAwaiter().GetResult();
            var previousSettings=linked.SettingsPage;
            var mouseDialog=window.Dispatcher.InvokeAsync(()=>{
                var dialog=(InlineEditorDialog)((Grid)linked.DialogRoot.Children[1]).Tag;
                try
                {
                    var child=(PackageEditorPage)dialog.Content!;
                    if(child.busy){
                        var wait=new DispatcherFrame();
                        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
                        var deadline=DateTime.UtcNow.AddSeconds(15);
                        timer.Tick+=(_,_)=>{if(!child.busy||DateTime.UtcNow>=deadline){timer.Stop();wait.Continue=false;}};
                        timer.Start();Dispatcher.PushFrame(wait);window.UpdateLayout();
                    }
                    Check(dialog.Title.StartsWith("编辑素材包")&&Find<TextBox>(linked.DialogRoot).Any(x=>x.IsVisible&&x.Text=="鼠标左键按下"),
                        "mouse editor did not open the bound function");
                }
                finally{dialog.DialogResult=false;}
            },DispatcherPriority.Loaded);
            Press(linked,"编辑功能 ›");mouseDialog.Task.GetAwaiter().GetResult();
            Check(linked.SettingsPage==previousSettings&&!published,"mouse shortcut replaced settings or published");
            linked.RefreshSettings(4);window.UpdateLayout();
            Press(linked,"编辑角色食物 ›");
            Check(linked.activeTab=="形象"&&Find<TabControl>(linked.host).First().SelectedIndex==PropTab,"missing feed to props link");
            Press(linked,"快乐茶");
            var nested=window.Dispatcher.InvokeAsync(()=>{
                try
                {
                    Check(linked.editor.Preview().SelectedFoods().Count()==2&&
                        Find<TextBlock>(linked).Any(t=>t.Text=="快乐茶")&&Find<Button>(linked).Count(b=>Equals(b.Content,"已启用"))>=2,
                        "feed settings lost draft food selection");
                }
                finally{if(linked.feedSettings!=null)linked.feedSettings.DialogResult=true;}
            },DispatcherPriority.Background);
            Press(linked,"投食设置 ›");nested.Task.GetAwaiter().GetResult();
            Check(linked.activeTab=="形象","nested settings replaced appearance");
            Check(linked.editor.Preview().SelectedFoods().Contains("milk")&&
                linked.editor.Document["appearance"]?["foodChoice"]?.ToString()=="milk"&&!published&&before==File.ReadAllText(manifest),"role override modified package");
            phase="advanced";
            Check(linked.SaveRoleLook().GetAwaiter().GetResult()&&entry.Look.Length>0&&before==File.ReadAllText(manifest),"private look save");
            linked.SelectTab("高级");window.UpdateLayout();
            var debug=linked.SettingsPage;
            Check(debug?.SelectedSection==9,"advanced page should start on debug");
            for(int pass=0;pass<2;pass++)
            {
                phase="limits dialog "+pass;
                var limits=window.Dispatcher.InvokeAsync(()=>{
                    var dialog=(InlineEditorDialog)((Grid)linked.DialogRoot.Children[1]).Tag;
                    try{Check(dialog.Title=="数值范围"&&Find<TextBox>(linked.DialogRoot).Any(x=>x.IsVisible),"missing editable limits");}
                    finally{dialog.DialogResult=false;}
                },DispatcherPriority.Loaded);
                Press(linked,"数值范围");limits.Task.GetAwaiter().GetResult();
                Check(linked.DialogRoot.Children.Count==1&&linked.SettingsPage==debug&&debug!.SelectedSection==9,"debug was replaced");
            }
            phase="launcher";
            Launcher.ValidateHomeTheme(root,window);
        }
        finally{Notice.FailOnUnexpectedDialog=false;window.Close();page.draft?.Dispose();app.Shutdown();}
    }
}

internal sealed partial class Launcher
{
    internal static void ValidateBlockedQuit(string root,Window host,PackageEditorPage page)
    {
        var empty=System.Text.Json.JsonSerializer.Serialize(new CakePet.Core.RoleCatalog(),CakePet.Core.CoreJson.Default.RoleCatalog);
        using var app=new Launcher(root,new HostReply(true,null,[],0,empty));
        app.window=host;app.launcherLayers=(Grid)host.Content;
        app.navigationHost=(ContentControl)app.launcherLayers.Children[0];
        host.WindowState=WindowState.Minimized;
        host.Dispatcher.BeginInvoke(new Action(page.ContinueQuitProbe),DispatcherPriority.Background);
        bool closed=app.TryQuitAsync().GetAwaiter().GetResult();
        host.Dispatcher.Invoke(()=>host.UpdateLayout(),DispatcherPriority.Background);
        if(closed||host.WindowState==WindowState.Minimized||
            app.navigationHost.Content!=page||!page.HasUnsavedChanges)
            throw new InvalidOperationException($"Tray quit restore failed: closed={closed}, window={host.WindowState}, editor={app.navigationHost.Content==page}, draft={page.HasUnsavedChanges}");

    }

    // Exercise the same layout and color bindings without touching the user's catalog.
    internal static void CheckCreationPanel(string root,Window window)
    {
        var empty=System.Text.Json.JsonSerializer.Serialize(new CakePet.Core.RoleCatalog(),CakePet.Core.CoreJson.Default.RoleCatalog);
        using var launcher=new Launcher(root,new HostReply(true,null,[],0,empty));
        launcher.window=window;launcher.navigationHost=new ContentControl();
        launcher.BuildHomePage();launcher.navigationHost.Content=launcher.homeShell;
        launcher.launcherLayers=new Grid{Children={launcher.navigationHost}};
        window.Content=Notice.Attach(launcher.launcherLayers);window.UpdateLayout();
        var check=window.Dispatcher.InvokeAsync(()=>{
            var dialog=(PackageEditorPage.InlineEditorDialog)((Grid)launcher.launcherLayers.Children[1]).Tag;
            try{
                window.UpdateLayout();
                if(dialog.Title!="创建角色")throw new InvalidOperationException("Unexpected creation panel");
            }finally{dialog.DialogResult=false;}
        },DispatcherPriority.Background);
        launcher.PickSource(false);check.Task.GetAwaiter().GetResult();
    }

    internal static void ValidateHomeTheme(string root,Window window)
    {
        var empty=System.Text.Json.JsonSerializer.Serialize(new CakePet.Core.RoleCatalog(),CakePet.Core.CoreJson.Default.RoleCatalog);
        using var app=new Launcher(root,new HostReply(true,null,[],0,empty));
        app.navigationHost=new ContentControl();
        var preset=new CakePet.Core.PackEntry(Guid.NewGuid(),"共享白酥","a"){Builtin="白酥"};
        var copy=new CakePet.Core.PackEntry(Guid.NewGuid(),"白酥","b");
        var catalog=new CakePet.Core.RoleCatalog();catalog.Packs.AddRange([preset,copy]);
        var order=Sources(catalog,false);
        var templates=CakePet.Core.RolePackage.Load(root);
        foreach(string key in new[]{"黑酥","萤绒绒","月咪","腾咪","薄荷猫","谐乐小喵","不死途"})
        {
            if(!order.Contains(key)||!Sources(catalog,true).Contains(key))
                throw new InvalidDataException("Preset missing from creation dialog: "+key);
            if(TemplateArt.Cat(templates,key)==null)throw new InvalidDataException("Missing preview: "+key);
        }
        if(order.Contains("白酥")||!order.Contains("元咪")||!Sources(catalog,true).Contains("白酥"))
            throw new InvalidOperationException("Shared and independent sources mixed");
        order.Reverse();ApplySourceOrder(catalog,order);
        if(catalog.Packs[0]!=copy||!Sources(catalog,false).SequenceEqual(order))
            throw new InvalidOperationException("Source order lost");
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
        app.launcherLayers=new Grid{Children={app.navigationHost}};
        app.window=window;
        window.Content=Notice.Attach(app.launcherLayers);
        foreach(int width in new[]{800,1080})
        {
            SetRoleActions(role,false);
            window.Width=width;Ui.ApplyPalette(width==800?2:1);window.UpdateLayout();
            window.Dispatcher.Invoke(()=>window.UpdateLayout(),DispatcherPriority.Background);
            if(role.Thumb.ActualWidth<60||material.Thumb.ActualWidth<48||role.Summon!.ActualWidth<60)
                throw new InvalidOperationException($"Home layout clipped at {width} ({role.Thumb.ActualWidth}, {role.Summon?.ActualWidth})");
            SetRoleActions(role,true);window.UpdateLayout();
            if(role.Recall!.ActualWidth<=role.Summon.ActualWidth||role.Summon.ActualWidth<52||
               Grid.GetColumn(role.Recall)>=Grid.GetColumn(role.Summon))
                throw new InvalidOperationException($"Recall should precede and be wider than home at {width}");
        }
        app.OpenPersonalizationPage();window.UpdateLayout();
        app.BuildGlobalPage(new TeachingBar(new DockPanel()));app.EditDefaults();window.UpdateLayout();
        if(app.globalShell?.IsVisible!=true||app.navigationHost.Content is not DockPanel shell)
            throw new InvalidOperationException("missing default global settings");
        var links=shell.Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
        for(int pass=0;pass<2;pass++)
        {
            var check=window.Dispatcher.InvokeAsync(()=>{
                var dialog=(PackageEditorPage.InlineEditorDialog)((Grid)app.launcherLayers.Children[1]).Tag;
                try
                {
                    if(dialog.Title!="用户习惯"||dialog.Content is not RoleSettingsPage {IsVisible:true})
                        throw new InvalidOperationException("missing user habits dialog");
                }
                finally{dialog.DialogResult=false;}
            },DispatcherPriority.Loaded);
            links[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));check.Task.GetAwaiter().GetResult();
            window.UpdateLayout();
            if(app.launcherLayers.Children.Count!=1||app.globalShell.IsVisible!=true||app.navigationHost.Content!=shell)
                throw new InvalidOperationException("habits replaced global settings");
        }
        if(app.AboutContent() is not ScrollViewer)throw new InvalidOperationException("missing credits");
        var surface=new DockPanel();
        var tips=new TeachingBar(surface);
        var recent=new Queue<string>();
        for(int i=0;i<40;i++)
        {
            tips.Next();
            if(string.IsNullOrWhiteSpace(tips.Current)||recent.Contains(tips.Current))throw new InvalidOperationException("repeated teaching tip");
            recent.Enqueue(tips.Current);if(recent.Count>4)recent.Dequeue();
        }
        var demo=Ui.More(("应用",()=>{}),("删除",()=>{}));
        surface.Children.Add(demo);window.Content=surface;window.UpdateLayout();
        var popup=demo.ContextMenu!;popup.PlacementTarget=demo;popup.IsOpen=true;popup.UpdateLayout();
        if(!popup.IsOpen||popup.ActualHeight<60)throw new InvalidOperationException("menu layout");
        popup.IsOpen=false;
    }
}
