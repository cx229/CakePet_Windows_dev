using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CakePet.Core;
using RigStyle = CakePet.Windows.CursorRig.Style;
using CakePet.Windows.CursorRig;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private string? ChooseAnimationKind()
    {
        var window = EditorDialog("选择动画类型",410,275);
        var panel = new StackPanel { Margin = new Thickness(18) };
        string? result = null;
        void Option(string key,string label)
        {
            var b = Ui.Light(label,()=>{result=key;window.DialogResult=true;});
            b.HorizontalAlignment=HorizontalAlignment.Stretch;
            b.Margin=new Thickness(0,4,0,4);
            b.MinHeight=48;
            panel.Children.Add(b);
        }
        if(IsBaiSu)Option("rig","猫形骨骼 · 选择关键姿态");
        else Option("motion","骨骼动作 · 使用素材包形象");
        Option("frames","图片帧 / GIF");
        if(!IsBaiSu)Option("rig","自定义骨骼 · 导入模型与关键姿态");
        window.Content=panel;
        window.ShowDialog();
        return result;
    }

    private bool EditMotion(string name, string? group)
    {
        var window = EditorDialog("骨骼动作 · " + name,600,615);
        var body = new StackPanel();
        var original = editor.Modes[name] as JsonObject;
        var draft = original?.DeepClone().AsObject() ?? SkeletalMotion.All[0].Mode();
        if (original==null && group != null) draft["groups"]=StringNodes(new[]{group});
        var clip = SkeletalMotion.Find(draft["motion"]?.ToString()) ?? SkeletalMotion.All[0];
        var preview = AnimationLivePreview(name,()=>draft,_=>{});
        body.Children.Add(preview);
        var choices = new ComboBox { ItemsSource=SkeletalMotion.All.Select(x=>x.Label).ToArray(),
            SelectedIndex=Array.IndexOf(SkeletalMotion.All,clip) };
        var dx = new TextBox {Text=draft["dx"]?.ToString()??clip.Dx.ToString()};
        var dy = new TextBox {Text=draft["dy"]?.ToString()??"0"};
        var note=Ui.Text("",12,true);
        choices.SelectionChanged+=(_,_)=>{
            if (choices.SelectedIndex<0) return;
            clip=SkeletalMotion.All[choices.SelectedIndex];
            draft["motion"]=clip.Id;
            dx.Text=clip.Dx.ToString();dy.Text="0";
            if(original==null) draft["loopMode"]=clip.Loop?"infinite":"off";
            preview.Reload();
        };
        body.Children.Add(Ui.Pair(Ui.Caption("动作"),choices,190));
        body.Children.Add(Ui.Pair(Ui.Caption("每帧横向位移"),dx,110));
        body.Children.Add(Ui.Pair(Ui.Caption("每帧纵向位移"),dy,110));
        var motionStyle=LabeledChoice(new[]{"smooth","instant"},MovementLabel,draft["movement"]?.ToString()??"smooth");
        motionStyle.SelectionChanged+=(_,_)=>{WriteMovement(draft,ChoiceValue(motionStyle));preview.Reload();};
        FieldRow(body,"位移方式",motionStyle);
        body.Children.Add(note);
        DialogBody(window,body,()=>{
            if(!int.TryParse(dx.Text,out int x)||!int.TryParse(dy.Text,out int y))
            {note.Text="请输入整数位移。";return;}
            draft["dx"]=x;draft["dy"]=y;
            editor.Document["appearance"] ??= new JsonObject();
            editor.Modes[name]=draft;
            Changed();
            window.DialogResult=true;
        });
        return window.ShowDialog()==true;
    }

    private static RigStyle ReadStyle(JsonObject data)
    {
        using var doc = JsonDocument.Parse(data.ToJsonString());
        return RigStyle.Read(doc.RootElement);
    }

    private Image MotionThumbnail(PackageEditor source,SkeletalMotion clip,int size)
    {
        var image = new Image {Width=size,Height=size,Margin=new Thickness(0,0,8,0)};
        var form = source.Document["appearance"] as JsonObject ?? new JsonObject();
        var key = "motion|" + clip.Id + "|" + form.ToJsonString();
        if (!thumbnailCache.TryGetValue(key,out var bitmap))
        {
            var anim = new Animator {heading=-.83f};
            MotionPlayer.Start(anim,clip);
            anim.seek(clip.Id=="sleep"?1.8f:Math.Min(.65f,clip.DurationMs/3000f));
            var bytes=MotionPlayer.Draw(anim,ReadStyle(form),112);
            bitmap=BitmapSource.Create(112,112,96,96,PixelFormats.Pbgra32,null,bytes,448);
            bitmap.Freeze();
            if(thumbnailCache.Count>=512) thumbnailCache.Clear();
            thumbnailCache[key]=bitmap;
        }
        image.Source=bitmap;
        return image;
    }

    private bool IsBaiSu => PackageAssets.CatModel(editor.Document["appearance"] as JsonObject);

    private bool pickerFolded;
    private GridLength previewHeight=new(.94,GridUnitType.Star),pickerHeight=new(1,GridUnitType.Star);
    private const string InspectorKey=@"HKEY_CURRENT_USER\Software\CakePet";
    private static double? inspectorRatio=ReadInspectorRatio();
    private static double? ReadInspectorRatio()
    {
        try{return Microsoft.Win32.Registry.GetValue(InspectorKey,"InspectorRatio",0) is int value&&value is >0 and <=5500?value/10000d:null;}
        catch{return null;}
    }
    private static GridSplitter InspectorDivider(Grid layout)
    {
        var divider=new GridSplitter{Width=8,HorizontalAlignment=HorizontalAlignment.Stretch,
            ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,
            ToolTip="拖动调整编辑栏宽度，双击恢复默认",Background=Brushes.Transparent,
            Template=(ControlTemplate)Application.Current.FindResource("InspectorDivider")};
        var column=layout.ColumnDefinitions[2];
        void Fit()
        {
            double available=layout.ActualWidth-divider.Width;
            if(available<=0)return;
            double min=Math.Min(320,Math.Max(0,available-190));
            double max=Math.Max(min,available*.55);
            column.MinWidth=min;column.MaxWidth=max;
            column.Width=new GridLength(Math.Clamp(inspectorRatio is double ratio?available*ratio:360,min,max));
        }
        void Persist(bool reset)
        {
            double available=layout.ActualWidth-divider.Width;
            if(available<=0)return;
            inspectorRatio=reset?null:Math.Min(.55,column.Width.Value/available);
            try{Microsoft.Win32.Registry.SetValue(InspectorKey,"InspectorRatio",(int)Math.Round(10000*(inspectorRatio??0)));}
            catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
            Fit();
        }
        layout.SizeChanged+=(_,e)=>{if(e.WidthChanged)Fit();};
        divider.DragCompleted+=(_,e)=>{if(!e.Canceled)Persist(false);};
        divider.KeyUp+=(_,e)=>{if(e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right)Persist(false);};
        divider.MouseDoubleClick+=(_,e)=>{e.Handled=true;Persist(true);};
        Grid.SetColumn(divider,1);return divider;
    }
    private void BaiSuAppearance()=>BaiSuAppearance(editor.Preview());
    private void BaiSuAppearance(RolePackage pack)
    {
        var data=editor.Document["appearance"]!.AsObject();
        if(pack.Appearance.TryGetProperty("pattern",out var pattern)&&pattern.ValueEquals("mask")&&data["pattern"]?.ToString()=="tabby")
            CatTemplates.Apply(data,"芝麻酥");
        BeginAppearanceHistory();
        var clips=pack.Modes.Values.Where(m=>m.Frames.Any(f=>pack.CatAt(f)!=null)).ToDictionary(m=>m.Id);
        var layout=new Grid{MaxWidth=1380};
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(360)});
        layout.Children.Add(InspectorDivider(layout));
        var left=new Grid{Margin=new Thickness(0,0,5,0)};
        left.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        left.RowDefinitions.Add(new RowDefinition{Height=previewHeight,MinHeight=155});
        left.RowDefinitions.Add(new RowDefinition{Height=new GridLength(6)});
        left.RowDefinitions.Add(new RowDefinition{Height=pickerHeight,MinHeight=153});
        var right=new Grid();
        layout.Children.Add(left);
        Grid.SetColumn(right,2);layout.Children.Add(right);
        string key=appearanceClip!=null&&clips.ContainsKey(appearanceClip)?appearanceClip:clips.ContainsKey("静坐")?"静坐":clips.Keys.FirstOrDefault()??"";
        var name=Ui.CompactText(key,15);name.FontWeight=FontWeights.SemiBold;
        var commands=new StackPanel{Orientation=Orientation.Horizontal};
        var player=new CatPlayer(()=>data,appearancePaused,appearanceMirror,appearanceBones,previewLengths){Scope=appearanceScope};
        appearanceScope.Motions.RemoveWhere(id=>!clips.ContainsKey(id));
        expressionScope.Motions.RemoveWhere(id=>!clips.ContainsKey(id));
        player.ResolveMode=id=>editor.Mode(id);
        player.FrameBadge=i=>MotionBadge(player.Id,i);
        player.FrameForm=i=>player.ScopedForm(data,editor.Document["wardrobe"] as JsonArray,i,true);
        HistoryControls(commands,layout,player);
        if(!Staged)commands.Children.Add(SkeletonSwitch(true));
        if(!Staged){var save=Ui.Button("保存",Save,true);save.Margin=new Thickness(12,0,0,0);commands.Children.Add(save);}
        left.Children.Add(Ui.Pair(name,commands));
        player.SetView(viewScale,viewX,viewY);
        if(key!="")player.LoadClip(pack,key,editor.Mode(key),appearancePosition);
        var range=new StackPanel();
        Timeline(player,true,range);
        var overrideNote=Ui.Text("",12);
        overrideNote.Foreground=Ui.Brush("Berry");
        overrideNote.Margin=new Thickness(5,0,5,6);
        var compare=Ui.Light("查看基础形象",()=>{
            if(player.Pose is not {} pose)return;
            var d=EditorDialog("基础形象 · "+player.Id,400,430);d.Compact=true;
            var form=AppearanceLayers.Freeze(data);
            var basicEyes=form.TryGetProperty("eyes",out var e)?EyeExpression.Read(e):null;
            var image=new Image{Height=306,Source=DrawCat(pose.WithEyes(basicEyes).Timed(player.Id,player.Time.Position),form,pack,460)};
            d.Content=new Border{Background=CakeArt.Wash("StageStart","StageEnd"),CornerRadius=new CornerRadius(16),
                Margin=new Thickness(14),Child=image};
            d.ShowDialog();
        });
        compare.FontSize=12;compare.Padding=new Thickness(7,3,7,3);
        var overrideRow=Ui.Pair(overrideNote,compare);overrideRow.MinHeight=28;
        range.Children.Add(overrideRow);
        var tabs=new TabControl{Background=Ui.Brush("Surface")};
        void Preserve()
        {
            appearanceClip=key;appearancePosition=player.Time.Position;appearancePaused=player.Paused;
            appearanceMirror=player.Mirror;appearanceBones=player.Bones;appearanceTab=tabs.SelectedIndex;
            (viewScale,viewX,viewY)=player.View;
        }
        layout.Unloaded+=(_,_)=>{if(activeTab!="形象")Preserve();};
        var change=Ui.Light("",()=>Safe(()=>{Preserve();Looks(data);}));
        var current=Ui.CompactText(CatProfiles.Display(AppearanceLibrary.Name(data)),13);current.MaxWidth=105;
        var link=Ui.Text("更换形象",12);link.Foreground=Ui.Brush("Accent");link.Margin=new Thickness(10,0,5,0);
        change.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={current,link,Ui.Glyph("M7,4 L13,10 L7,16",10)}};
        change.Margin=new Thickness(0);change.Background=Ui.Brush("Surface");change.Padding=new Thickness(9,6,9,6);
        player.Corner.Children.Add(change);
        var saveLook=Ui.More(("保存为新形象",()=>Safe(()=>SaveLook(data))),
            ("从其他素材包借用…",()=>Safe(()=>{Preserve();ImportAppearance(data,false);})),
            ("从 ZIP 导入形象…",()=>Safe(()=>{Preserve();ImportAppearance(data,true);})),
            ("导出当前形象…",()=>Safe(()=>ExportAppearance(data))));
        saveLook.Background=Ui.Brush("Surface");player.Corner.Children.Add(saveLook);
        var refreshTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
        var picker=MotionPicker(player,pack,clips.Keys,next=>{
            name.Text=key=next;name.ToolTip=key;
            if(tabs.SelectedIndex==2||player.FrameEditing)player.SetPaused(true);
            player.LoadClip(editor.Preview(),key,editor.Mode(key));
        },key,refreshTimer);
        layout.Unloaded+=(_,_)=>refreshTimer.Stop();
        void Record()
        {
            Preserve();RememberEdit();thumbnailCache.Clear();
            refreshTimer.Stop();refreshTimer.Start();
        }
        var comicButton=Ui.Light("漫画特效",()=>Safe(()=>EditComics(player,Record)));
        comicButton.Padding=new Thickness(9,5,9,5);comicButton.Margin=new Thickness(2);
        comicButton.Background=Ui.Brush("Surface");
        player.ActionTools.Children.Add(comicButton);
        var split=new GridSplitter{Height=6,HorizontalAlignment=HorizontalAlignment.Stretch,Background=Ui.Brush("Line"),
            ResizeDirection=GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
        Grid.SetRow(player,1);left.Children.Add(player);
        Grid.SetRow(split,2);left.Children.Add(split);
        var fold=Ui.Light("收起动作",()=>{});
        fold.Padding=new Thickness(6,3,6,3);fold.Margin=new Thickness(0,0,8,0);commands.Children.Insert(0,fold);
        split.DragCompleted+=(_,_)=>{
            previewHeight=left.RowDefinitions[1].Height;pickerHeight=left.RowDefinitions[3].Height;
        };
        void ResizePicker()=>left.RowDefinitions[3].MinHeight=picker.Visibility==Visibility.Collapsed?0:Math.Clamp((left.ActualHeight-45)*.43,115,220);
        void Fold(bool hide)
        {
            pickerFolded=hide;left.RowDefinitions[2].Height=new GridLength(hide?0:6);
            picker.Visibility=split.Visibility=hide?Visibility.Collapsed:Visibility.Visible;
            left.RowDefinitions[3].Height=hide?new GridLength(0):pickerHeight;
            fold.Content=hide?"展开动作":"收起动作";ResizePicker();
        }
        fold.Click+=(_,_)=>Fold(!pickerFolded);
        Fold(pickerFolded);
        void FitPreview()
        {
            ResizePicker();
            double space=Math.Max(155,left.ActualHeight-50-left.RowDefinitions[3].MinHeight);
            left.RowDefinitions[1].MinHeight=player.Rail.IsVisible?Math.Min(space,302):Math.Min(space,192);
        }
        left.SizeChanged+=(_,_)=>FitPreview();
        player.Rail.IsVisibleChanged+=(_,_)=>FitPreview();
        Grid.SetRow(picker,3);left.Children.Add(picker);
        player.References.Content=MotionReferences(player,Preserve);
        player.SizeChanged+=(_,_)=>{
            current.MaxWidth=Math.Clamp(player.ActualWidth-262,42,105);
            link.Visibility=player.ActualWidth<305?Visibility.Collapsed:Visibility.Visible;
        };
        change.ToolTip="更换形象";
        DockPanel.SetDock(range,Dock.Top);
        var tabHost=new Grid{Children={tabs}};
        right.Children.Add(tabHost);
        StackPanel Section(string title,out StackPanel pinned)
        {
            var pane=new DockPanel{Margin=new Thickness(5,0,5,0)};
            pinned=new StackPanel();DockPanel.SetDock(pinned,Dock.Top);pane.Children.Add(pinned);
            var panel=new StackPanel();
            pane.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            tabs.Items.Add(new TabItem{Header=title,Content=pane});
            return panel;
        }
        void ChangedLook()
        {
            if(player.Scope.Kind==RangeKind.Whole)TrackAppearance(data);
            Record();
        }
        var palette=Section("外观",out var colors);
        var face=Section("五官",out var eyes);
        var eyeSlot=new ContentControl();
        tabs.Items.Add(new TabItem{Header="表情",Content=eyeSlot});
        var extras=Section("装扮",out var add);
        var sizes=Section("比例",out var reset);
        var props=Section("道具",out var propHeader);
        foreach(var tab in tabs.Items.Cast<TabItem>()){tab.FontSize=12;tab.Padding=new Thickness(5,3,5,3);}
        // Keep a single scope controller and pin it inside the selected inspector.
        foreach(var tab in tabs.Items.Cast<TabItem>().Take(PropTab))
        {
            var content=(UIElement)tab.Content;tab.Content=null;
            tab.Content=new DockPanel{Children={content}};
        }
        string[] icons=[
            "M12 2 A10 10 0 1 0 12 22 C17 22 10 15 17 15 C25 15 22 2 12 2 Z M6 11 h.7 M10 6 h.7 M15 7 h.7",
            "M2 12 Q12 -2 22 12 Q12 26 2 12 Z M15.5 12 A3.5 3.5 0 1 0 8.5 12 A3.5 3.5 0 1 0 15.5 12",
            "M2 8 V2 H8 M16 2 H22 V8 M22 16 V22 H16 M8 22 H2 V16 M8 8 H16 V16 H8 Z",
            "M2 4 Q7 4 11 10 H13 Q18 4 22 4 V20 Q17 20 13 14 H11 Q7 20 2 20 Z M10 10 V14 H14 V10 Z",
            "M2 11 C3 2 9 3 10 9 M14 9 C15 3 21 2 22 11 M6 15 Q12 23 18 15",
            "M3 9 L7 5 L12 10 L17 5 L21 9 M3 9 H21 V14 H3 Z M5 14 V21 H19 V14 M12 10 V21"
        ];
        for(int i=0;i<icons.Length;i++)((TabItem)tabs.Items[i]).Tag=Geometry.Parse(icons[new[]{0,1,4,3,2,5}[i]]);
        void OverrideHint()
        {
            if(player.Id==""||tabs.SelectedIndex==PropTab)return;
            if(player.Scope.Expressions){overrideRow.Visibility=Visibility.Collapsed;range.ToolTip=null;return;}
            var group=(tabs.SelectedItem as TabItem)?.Header as string;
            bool Has(JsonObject? owner)=>owner!=null&&(group=="表情"
                ?owner["eyes"]!=null||owner["eyeCues"]!=null
                :AppearanceLayers.Layer(owner)?.Any(x=>Category(x.Key)==group)==true);
            string message="";
            if(!player.FrameEditing&&player.Keys is {} frames&&player.Index<frames.Count&&Has(frames[player.Index] as JsonObject))
                message=$"预览中的第 {player.Index+1} 帧单独设置了{group}";
            else if(appearanceScope.Kind==RangeKind.Whole&&Has(player.ModeData))
                message=$"「{player.Id}」单独设置了{group}";
            if(overrideNote.Text!=message)overrideNote.Text=message;
            // While playing use the range tooltip so frame overrides don't push controls around.
            var inline=player.Paused||player.FrameEditing;
            range.ToolTip=!inline&&message!=""?message:null;
            compare.Visibility=appearanceScope.Kind==RangeKind.Whole&&player.Pose!=null?Visibility.Visible:Visibility.Collapsed;
            overrideRow.Visibility=inline&&message!=""?Visibility.Visible:Visibility.Collapsed;
        }
        player.FillMenu=menu=>{
            string section=(tabs.SelectedItem as TabItem)?.Header?.ToString()??"";
            AddClearOptions(menu,player,clips.Keys,section,data,()=>{ChangedLook();BaiSuAppearance();});
        };
        void Inspector()
        {
            bool isProp=tabs.SelectedIndex==PropTab;
            var desired=tabs.SelectedIndex==2?expressionScope:appearanceScope;
            if(player.Scope!=desired)
            {
                if(expressionScope.Kind==RangeKind.Whole)expressionScope.Kind=RangeKind.Action;
                player.Scope=desired;player.ScopeChanged?.Invoke();
            }
            if(tabs.SelectedIndex==2)eyeSlot.Content??=EyePanel(player,ChangedLook);
            if(range.Parent is Panel oldPane)oldPane.Children.Remove(range);
            if(!isProp&&tabs.SelectedItem is TabItem {Content:DockPanel pane})
                pane.Children.Insert(0,range);
            // Leave the filmstrip, zoom and playhead exactly where the player put them.
            if(!isProp&&props.Children.Count>0)
            {
                props.Children.Clear();propHeader.Children.Clear();
                player.RefreshForm();
            }
            if(isProp)
            {
                props.Children.Clear();propHeader.Children.Clear();
                PropPanel(props,propHeader,data,()=>{
                    TrackAppearance(data);
                    Record();
                });
            }
            else OverrideHint();
        }
        tabs.SelectedIndex=Math.Clamp(appearanceTab,0,PropTab);
        Inspector();
        tabs.SelectionChanged+=(_,e)=>{
            if(e.OriginalSource!=tabs)return;
            Inspector();if(tabs.SelectedIndex is 0 or 1 or 4)BindProperties();TeachingBar.Navigate(tabs,"形象");
        };
        string lastClip="";int lastIndex=-1;
        void BindProperties()
        {
            if(tabs.SelectedIndex is not (0 or 1 or 4))return;
            lastClip=player.Id;lastIndex=player.Index;
            foreach(var pane in new[]{palette,face,sizes,reset,colors,eyes})pane.Children.Clear();
            var view=player.ScopedForm(data,editor.Document["wardrobe"] as JsonArray,player.Index);
            bool whole=appearanceScope.Kind==RangeKind.Whole;
            void RefreshForm(params string[] fields)
            {
                if(player.FrameEditing)player.SetPaused(true);
                foreach(var owner in player.Targets())
                {
                    var patch=player.Patch(owner);
                    foreach(var field in fields)
                    {
                        if(whole&&view[field]==null)patch.Remove(field);
                        else patch[field]=view[field]?.DeepClone();
                    }
                }
                ChangedLook();player.RefreshForm();
            }
            Button ResetField(string field,string label)=>LookReset(player,label,()=>{
                ChangedLook();player.RefreshForm();BindProperties();
            },field switch{
                "earTipChoice"=>AppearanceCatalog.EarTips,
                "tailPatternChoice"=>AppearanceCatalog.TailPatterns,
                _=>new[]{field}});
            StackPanel? eyePanel=null;
            if(tabs.SelectedIndex!=4)
            {
                eyePanel=CatPalette(player,palette,face,view,fields=>RefreshForm(fields),(source,part)=>{
                    if(source!=editor)PackageAssets.Credit(data,source.Document,part.Kind,part.Id);
                    var fields=PresetFields(part.Kind);
                    foreach(var field in fields){
                        if(part.Data[field] is {} value)view[field]=value.DeepClone();else view.Remove(field);
                    }
                    RefreshForm(fields);BindProperties();
                },pack,tabs.SelectedIndex==1,BindProperties,ResetField);
                if(tabs.SelectedIndex!=1)return;
            }
            var defaults=SessionLibrary().Original(AppearanceLibrary.Name(data));
            Panel group=sizes;
            void Group(string label)=>group=InspectorCells(FoldGroup(sizes,label),275);
            void Control(string field,string label,double min,double max)
            {
                var value=double.TryParse(view[field]?.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)?n:1;
                var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=.01,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
                double initial=double.TryParse(defaults[field]?.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var orig)?Math.Clamp(orig,min,max):1;
                var row=new DockPanel{Margin=new Thickness(4,4,4,4),MinHeight=34};
                slider.SmallChange=.01;slider.LargeChange=.05;
                slider.VerticalAlignment=VerticalAlignment.Center;
                slider.ToolTip="方向键微调 1% · 双击恢复原值";
                System.Windows.Automation.AutomationProperties.SetName(slider,label);
                var text=Ui.Text(label,12);text.Width=53;text.VerticalAlignment=VerticalAlignment.Center;
                row.Children.Add(text);
                var amount=new TextBox{Width=45,Padding=new Thickness(2),FontSize=12,TextAlignment=TextAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,
                    ToolTip=$"{min:P0} ～ {max:P0}"};
                void ShowNumber()
                {
                    amount.Text=Math.Round(slider.Value*100)+"%";
                    bool modified=whole?Math.Abs(slider.Value-initial)>.001:player.Targets().Any(o=>AppearanceLayers.Layer(o)?[field]!=null);
                    amount.Foreground=Ui.Brush(modified?"Accent":"Ink");
                }
                void ReadNumber()
                {
                    if(double.TryParse(amount.Text.Trim().TrimEnd('%','％'),out double percent)&&double.IsFinite(percent))
                        slider.Value=Math.Clamp(Math.Round(percent)*.01,min,max);
                    ShowNumber();
                }
                amount.LostKeyboardFocus+=(_,_)=>ReadNumber();
                amount.KeyDown+=(_,e)=>{
                    if(e.Key==System.Windows.Input.Key.Enter){ReadNumber();slider.Focus();e.Handled=true;}
                    if(e.Key==System.Windows.Input.Key.Escape){ShowNumber();slider.Focus();e.Handled=true;}
                };
                var restore=ResetField(field,label);
                slider.PreviewMouseDoubleClick+=(_,e)=>{
                    e.Handled=true;
                    if(restore.IsEnabled)restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                };
                amount.GotKeyboardFocus+=(_,_)=>amount.SelectAll();
                DockPanel.SetDock(restore,Dock.Right);row.Children.Add(restore);
                DockPanel.SetDock(amount,Dock.Right);row.Children.Add(amount);
                var lane=new Grid{Children={slider}};
                var mark=new Border{Width=2,Height=6,Background=Ui.Brush("Muted"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};
                lane.SizeChanged+=(_,_)=>mark.Margin=new Thickness(10+Math.Max(0,lane.ActualWidth-20)*(initial-min)/(max-min),0,0,0);
                lane.Children.Add(mark);row.Children.Add(lane);group.Children.Add(row);
                ShowNumber();
                slider.ValueChanged+=(_,_)=>{
                    if(slider.IsMouseCaptureWithin&&Math.Abs(slider.Value-initial) is >.001 and <.009){slider.Value=initial;return;}
                    ShowNumber();view[field]=Math.Round(slider.Value,2);
                    RefreshForm(field);ShowNumber();
                };
            }
            if(tabs.SelectedIndex==1)
            {
                group=InspectorCells(eyePanel!,275);
                Control("eyeSize","眼睛大小",.75,1.2);Control("eyeSpacing","眼距",.9,1.1);
                return;
            }
            Group("头部");
            Control("headSize","头部大小",.9,1.1);Control("headWidth","脸宽",.9,1.1);Control("earSize","耳朵大小",.75,1.25);
            Group("身体与四肢");
            Control("bodyWidth","身体宽度",.9,1.08);Control("pawSize","爪子大小",.8,1.2);Control("tailLength","尾巴长度",.85,1.1);
            Group("线条");Control("lineWidth","描边粗细",.7,1.4);
        }
        BindProperties();
        void Editing(bool open)
        {
            change.IsEnabled=saveLook.IsEnabled=tabs.IsEnabled=!open;
            foreach(UIElement b in commands.Children)if(b!=fold)b.IsEnabled=!open;
            if(!open)updateHistoryTools?.Invoke();
        }
        CatExtras(extras,add,tabHost,data,ChangedLook,player,Editing);
        player.ScopeChanged+=()=>{
            if(player.Scope.Kind==RangeKind.Multiple&&pickerFolded)Fold(false);
            OverrideHint();if(!editingOutfit&&!player.Scope.Expressions)BindProperties();
        };
        player.PositionChanged+=()=>{
            OverrideHint();
            if(!editingOutfit&&!player.Scope.Expressions&&(lastClip!=player.Id||player.FrameEditing&&player.Paused&&lastIndex!=player.Index))BindProperties();
        };
        host.Content=layout;
    }

    private void AppearancePage()
    {
        var pack=editor.Preview();
        if(Staged)skeletonSlot.Content=pack.HasSkeletalAppearance?SkeletonSwitch(pack.SkeletonEnabled):null;
        if(!pack.HasSkeletalAppearance||!pack.SkeletonEnabled){AppearanceStart(pack);return;}
        if(IsBaiSu){Safe(()=>BaiSuAppearance(pack));return;}
        var data = editor.Document["appearance"]?.DeepClone() as JsonObject ?? new JsonObject();
        var style = ReadStyle(data);
        var root = new Grid {MaxWidth=1120};
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(355)});
        var left = new StackPanel { Margin=new Thickness(0,0,16,0) };
        root.Children.Add(new ScrollViewer{Content=left,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var side = new StackPanel();
        var settings = new ScrollViewer { Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        Grid.SetColumn(settings,1);root.Children.Add(settings);
        var anim = new Animator { heading=-1.05f };
        var preview = new WriteableBitmap(384,384,96,96,PixelFormats.Pbgra32,null);
        var stage = new Image{Source=preview,Stretch=Stretch.Uniform,MaxHeight=330,
            Cursor=System.Windows.Input.Cursors.SizeWE,ToolTip="左右拖动旋转角色"};
        var bones = Ui.Switch(false);
        var playing = Ui.Text("站立",16);
        var stagePanel = new StackPanel();
        stagePanel.Children.Add(Ui.Pair(playing,Ui.Pair(Ui.Text("显示骨骼",12,true),bones)));
        stagePanel.Children.Add(stage);
        stagePanel.Children.Add(Ui.Text("左右拖动旋转角色",11,true));
        left.Children.Add(Ui.Card(stagePanel));
        double lastX=0;
        stage.MouseLeftButtonDown+=(_,e)=>{lastX=e.GetPosition(stage).X;stage.CaptureMouse();};
        stage.MouseLeftButtonUp+=(_,_)=>stage.ReleaseMouseCapture();
        stage.MouseMove+=(_,e)=>{
            if(!stage.IsMouseCaptured)return;
            var x=e.GetPosition(stage).X;
            anim.heading=M.wrapAngle(anim.heading+(float)(x-lastX)*.014f);lastX=x;
        };
        var actions = new WrapPanel();
        var buttons = new Dictionary<string,Button>();
        void Play(SkeletalMotion clip)
        {
            MotionPlayer.Start(anim,clip);
            playing.Text=clip.Label;
            foreach(var item in buttons)item.Value.Background=Ui.Brush(item.Key==clip.Id?"AccentSoft":"Surface");
        }
        foreach(var clip in SkeletalMotion.All)
        {
            var button=Ui.Light(clip.Label,()=>Play(clip));
            button.Margin=new Thickness(2);button.MinWidth=56;
            buttons.Add(clip.Id,button);actions.Children.Add(button);
        }
        left.Children.Add(actions);

        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(25)};
        long last=0;
        timer.Tick+=(_,_)=>{
            if(!stage.IsVisible || Window.GetWindow(stage)?.WindowState==WindowState.Minimized)return;
            try
            {
                var now=Environment.TickCount64;
                anim.step(Math.Clamp((now-last)/1000f,.001f,.05f));last=now;
                if(anim.finished)Play(SkeletalMotion.All[0]);
                var pixels=MotionPlayer.Draw(anim,style,384,bones.IsChecked==true);
                preview.WritePixels(new Int32Rect(0,0,384,384),pixels,1536,0);
            }
            catch(Exception ex){timer.Stop();playing.Text="预览失败 · "+ex.Message;}
        };
        stage.Loaded+=(_,_)=>{last=Environment.TickCount64;timer.Start();};
        stage.Unloaded+=(_,_)=>timer.Stop();
        Play(SkeletalMotion.All[0]);

        void Change(string key, JsonNode? value)
        {
            data[key]=value;
            if(!ReferenceEquals(editor.Document["appearance"],data))editor.Document["appearance"]=data;
            style=ReadStyle(data);
            Changed();
        }
        side.Children.Add(AppearanceTools("素材包形象"));
        var categories=new WrapPanel { Margin=new Thickness(0,10,0,8) };
        side.Children.Add(categories);
        var controls = new StackPanel();
        side.Children.Add(Ui.Card(controls));
        var labels=new[]{"毛色","面部","体型","饰品","外观"};
        void Choice(string label,string key,string value,string[] keys,string[] names,int tab)
        {
            controls.Children.Add(Ui.Text(label,13,true));
            var tiles=new WrapPanel { Margin=new Thickness(0,4,0,12) };
            for(int i=0;i<keys.Length;i++)
            {
                var option=keys[i];
                var tile=Ui.Light(names[i],()=>{
                    Change(key,option);
                    if(key=="animal" && option is "fox" && style.fluff<1.5f)Change("fluff",2.4f);
                    ShowTab(tab);
                });
                tile.Margin=new Thickness(2);
                if(option==value)tile.Background=Ui.Brush("AccentSoft");
                tiles.Children.Add(tile);
            }
            controls.Children.Add(tiles);
        }
        void RangeControl(string label,string key,float value,double low,double high)
        {
            var number=Ui.Text(value.ToString("0.00"),12,true);
            var slider=new Slider {Minimum=low,Maximum=high,Value=value,TickFrequency=.01,IsSnapToTickEnabled=true,
                Margin=new Thickness(0,0,0,14),IsMoveToPointEnabled=true};
            slider.ValueChanged+=(_,_)=>{number.Text=slider.Value.ToString("0.00");Change(key,Math.Round(slider.Value,2));};
            controls.Children.Add(Ui.Pair(Ui.Text(label,13),number));
            controls.Children.Add(Ui.ResetSlider(slider,key=="pupilSize"?.65:1));
        }
        void Tint(string label,string key,string value)
        {
            var sample=new Border {Width=38,Height=22,CornerRadius=new CornerRadius(6),
                BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1)};
            var text=Ui.Text("",12);
            var strip=new StackPanel{Orientation=Orientation.Horizontal};
            strip.Children.Add(sample);text.Margin=new Thickness(7,2,0,0);strip.Children.Add(text);
            void Display(string hex)
            {
                value=hex;text.Text="#"+hex;
                sample.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
            }
            Display(value);
            var picker=Ui.Light("",()=>{
                if(NativeColorDialog.TryChoose(Window.GetWindow(root),0xff000000u|Convert.ToUInt32(value,16),out var argb))
                {
                    Display((argb&0xffffff).ToString("X6"));Change(key,value);
                }
            });
            picker.Content=strip;
            controls.Children.Add(Ui.Pair(Ui.Text(label,13),picker));
            var swatches=new WrapPanel{Margin=new Thickness(0,4,0,12)};
            foreach(var hex in new[]{"09090E","656982","FAF6E9","D18B5B","FFB92E","EE859D","A78BFA","6CB4DC","62C8AC"})
            {
                var dot=new Button {MinWidth=0,MinHeight=0,Width=23,Height=23,Padding=new Thickness(0),
                    Margin=new Thickness(2),ToolTip="#"+hex,Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex))};
                dot.Click+=(_,_)=>{Display(hex);Change(key,hex);};
                swatches.Children.Add(dot);
            }
            controls.Children.Add(swatches);
        }
        void ShowTab(int tab)
        {
            controls.Children.Clear();
            for (int i=0;i<categories.Children.Count;i++)
                ((Button)categories.Children[i]).Background=Ui.Brush(i==tab?"AccentSoft":"Surface");
            if(tab==0)
            {
                Choice("种类","animal",style.animal.ToString(),new[]{"cat","fox","bunny","bear","dog"},new[]{"猫","狐狸","兔子","熊","狗"},tab);
                Choice("花纹","pattern",style.pattern.ToString(),new[]{"solid","tabby","tuxedo","patches","points","spots","socks"},new[]{"纯色","虎斑","燕尾服","拼色","重点色","斑点","白袜"},tab);
                Tint("毛色","fur",style.fur);
                if(style.pattern!=Pattern.solid) Tint("副色","fur2",style.fur2);
                Tint("耳朵内侧","inner",style.inner);
            }
            if(tab==1)
            {
                RangeControl("眼睛大小","eyeSize",style.eyeSize,0.6,1.4);
                RangeControl("瞳孔大小","pupilSize",style.pupilSize,0.3,0.95);
                Tint("眼睛","eye",style.eye);
                Tint("瞳孔","pupil",style.pupil);
                var nose=Ui.Switch(style.nose);
                nose.Click+=(_,_)=>Change("nose",nose.IsChecked==true);
                controls.Children.Add(Ui.Pair(Ui.Text("显示鼻子",13),nose));
            }
            if(tab==2)
            {
                RangeControl("身体胖瘦","chub",style.chub,0.8,1.35);
                RangeControl("头部大小","head",style.head,0.8,1.25);
                RangeControl("耳朵大小","ears",style.ears,0.5,1.5);
                RangeControl("尾巴长度","tail",style.tail,0.4,1.3);
                if(style.animal is not (Animal.bunny or Animal.bear)) RangeControl("尾巴蓬松度","fluff",style.fluff,0.8,3);
            }
            if(tab==3)
            {
                Choice("饰品","accessory",style.accessory.ToString(),new[]{"none","collar","bow","santa"},new[]{"无","项圈","蝴蝶结","圣诞帽"},tab);
                if(style.accessory!=Accessory.none) Tint("饰品颜色","accessoryColor",style.accessoryColor);
            }
            if(tab==4)
            {
                RangeControl("描边宽度","outlineWidth",style.outlineWidth,0,2);
                Tint("描边颜色","outline",style.outline);
                Tint("爱心与星星","accent",style.accent);
                var word=new TextBox { Text=style.word,MaxLength=16 };
                word.TextChanged+=(_,_)=>Change("word",word.Text);
                controls.Children.Add(Ui.Pair(Ui.Text("叫声文字",13),word,150));
            }
        }
        for(int i=0;i<labels.Length;i++)
        {
            int index=i;
            var button=Ui.Light(labels[i],()=>ShowTab(index));
            button.MinWidth=50;button.Padding=new Thickness(10,5,10,5);button.Margin=new Thickness(2);
            categories.Children.Add(button);
        }
        var gallery = new WrapPanel();
        void Preset(string name, string json)
        {
            var preset = JsonNode.Parse(json)!.AsObject();
            var look = ReadStyle(preset);
            var pose = new Animator {heading=-1.22f};
            pose.play(Act.sit);pose.seek(.7f);
            var pixels = MotionPlayer.Draw(pose,look,120);
            var thumbnail = BitmapSource.Create(120,120,96,96,PixelFormats.Pbgra32,null,pixels,480);
            thumbnail.Freeze();
            var button=Ui.PreviewTile(new Image{Source=thumbnail,Height=61},name,78,()=>{
                data=preset.DeepClone().AsObject();
                editor.Document["appearance"]=data;
                style=ReadStyle(data);
                Changed();ShowTab(0);
            });
            gallery.Children.Add(button);
        }
        Preset("奶糖", """{"pattern":"patches","fur":"FFEAC9","fur2":"C06A46","pupil":"35261E","eye":"538B86","inner":"E99992","outline":"854832","nose":true}""");
        Preset("云灰", """{"pattern":"tabby","fur":"768193","fur2":"3D455D","eye":"A8F5FF","accessory":"collar","accessoryColor":"BDD9EF"}""");
        Preset("赤狐", """{"animal":"fox","pattern":"tuxedo","fur":"D76031","inner":"572C32","eye":"FCF8D4","fluff":2.5,"word":"嗷！"}""");
        Preset("雪兔", """{"animal":"bunny","pattern":"solid","fur":"F9F5EA","outline":"CC9999","inner":"EAA1A4","eye":"784452","nose":true,"word":"啾！"}""");
        Preset("棕熊", """{"animal":"bear","pattern":"solid","fur":"8E563E","fur2":"FFDAA5","eye":"F7C384","inner":"56342C","word":"嗷呜"}""");
        Preset("小狗", """{"animal":"dog","pattern":"spots","fur":"E6C59B","fur2":"845336","eye":"F4F4E7","inner":"946454","accessory":"bow","word":"汪！"}""");
        left.Children.Add(Ui.Caption("形象预设","选择后替换本素材包的形象参数。"));
        left.Children.Add(gallery);
        ShowTab(0);
        host.Content=root;
    }
}
