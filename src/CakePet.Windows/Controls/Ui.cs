using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Globalization;
namespace CakePet.Windows;
internal static class Ui
{
    private static bool themeLoaded;
    private const string ThemeKey=@"HKEY_CURRENT_USER\Software\CakePet";
    public static int ThemePreference(){try{return Microsoft.Win32.Registry.GetValue(ThemeKey,"ThemeMode",0) is int mode&&mode>=0&&mode<=2?mode:0;}catch{return 0;}}
    private static ResourceDictionary? palette;
    // C# controls retain references to these brushes. Template resources are
    // resolved dynamically, so both kinds of control update without a restart.
    private static readonly Dictionary<string,SolidColorBrush> liveColors=new();
    private static ResourceDictionary ThemeFile(string name)=>new()
    {
        Source=new Uri("/CakePet;component/Themes/"+name+".xaml",UriKind.Relative)
    };
    private static readonly int homeTheme=int.TryParse(Environment.GetEnvironmentVariable(HomePalette.Variable),out var index)
        &&index>=0&&index<HomePalette.Pool.Length?index:Random.Shared.Next(HomePalette.Pool.Length);
    internal enum Area { Home,Material,Settings }
    private static Area area;
    private static int appliedMode;
    public static void SetArea(Area next)
    {
        if(area==next)return;
        area=next;
        if(palette!=null)ApplyPalette(appliedMode);
    }
    private static readonly Dictionary<Guid,int> portraits=new();
    private static int lastTint=-1;
    internal static Brush HomePortrait(Guid id)
    {
        if(!portraits.TryGetValue(id,out var index))
        {
            int count=HomePalette.Pool.Length;
            index=Random.Shared.Next(count);
            if(index==lastTint&&count>1)index=(index+Random.Shared.Next(1,count))%count;
            portraits[id]=lastTint=index;
        }
        return Brush("Portrait"+index);
    }
    private static void Tint(ResourceDictionary resources,bool dark)
    {
        void ColorFor(string key,string light,string night)
        {
            var color=(Color)ColorConverter.ConvertFromString("#"+(dark?night:light));
            resources[key]=new SolidColorBrush(color);
        }
        for(int i=0;i<HomePalette.Pool.Length;i++)
        {
            var scheme=HomePalette.Pool[i];
            var tint=(Color)ColorConverter.ConvertFromString("#"+(dark?scheme.Night:scheme.From));
            byte BlendTint(byte c)=>(byte)Math.Round(dark?30+(c-30)*.32:255+(c-255)*.84);
            resources["Portrait"+i]=new SolidColorBrush(Color.FromRgb(BlendTint(tint.R),BlendTint(tint.G),BlendTint(tint.B)));
        }
        if(area==Area.Material)
        {
            ColorFor("Canvas","FAF6FC","241F31");ColorFor("StageStart","FFE0AF","66402E");
            ColorFor("StageEnd","E1D2FF","49386A");ColorFor("Cloud","FFFAF4","A18BB2");
            ColorFor("Panel","F4EDFE","393051");
            return;
        }
        if(area==Area.Home)
        {
            var colors=HomePalette.Pool[homeTheme];
            foreach(var key in new[]{"Accent","Primary","CheckFill"})ColorFor(key,colors.Main,colors.Night);
            ColorFor("OnPrimary","FFFFFF","1C1925");
            static Color Parse(string hex)=>(Color)ColorConverter.ConvertFromString("#"+hex);
            var baseColor=Parse(dark?"191820":"FFFFFF");
            var first=Parse(dark?colors.Night:colors.From);var second=Parse(colors.To);
            void Mix(string key,Color tint,double light,double night)
            {
                double ratio=dark?night:light;
                byte Blend(byte a,byte b)=>(byte)Math.Round(a+(b-a)*ratio);
                resources[key]=new SolidColorBrush(Color.FromRgb(Blend(baseColor.R,tint.R),Blend(baseColor.G,tint.G),Blend(baseColor.B,tint.B)));
            }
            Mix("Canvas",first,.24,.055);Mix("Surface",second,.105,.105);
            Mix("Panel",first,.53,.16);Mix("Sidebar",second,.6,.17);
            Mix("Tile",second,.37,.15);Mix("Input",first,.15,.075);
            Mix("Control",second,.65,.21);Mix("AccentSoft",first,.78,.19);
            Mix("Line",Parse(colors.Main),.18,.5);Mix("Rail",first,.94,.33);
            Mix("Grip",Parse(dark?colors.Night:colors.Main),.57,.72);
            Mix("StageStart",first,1,.31);Mix("StageEnd",second,1,.21);
            ColorFor("Ink","383442","FBF8FF");ColorFor("Muted","635E6C","D8D2DF");
            ColorFor("Cloud","FFFFFB","F6ECFF");
        }
        else
        {
            foreach(string key in new[]{"Accent","Primary","CheckFill"})ColorFor(key,"246E5D","8AD8C0");
            ColorFor("Ink","393643","F7F5FA");ColorFor("Muted","686571","C8C4CF");
            ColorFor("Surface","FFFFFF","302F36");ColorFor("Canvas","F8F8F6","212127");
            ColorFor("Sidebar","F1F0F3","282830");ColorFor("Panel","F3F2F5","35353C");
            ColorFor("Tile","F8F7F9","37363E");ColorFor("Input","FCFCFB","25252A");
            ColorFor("Control","EFEEF3","45434D");ColorFor("AccentSoft","DDF3EA","304E48");
            ColorFor("Line","E7E5EC","504E5A");ColorFor("Rail","DAD8DF","66636F");
            ColorFor("Grip","A6A2AF","A7A2B2");ColorFor("StageStart","F9F7F5","37343D");
            ColorFor("StageEnd","E6F5EF","2F4843");ColorFor("Cloud","FFFEFA","46424F");
        }
        resources[SystemColors.WindowBrushKey]=resources["Surface"];
        resources[SystemColors.ControlBrushKey]=resources["Control"];
        resources[SystemColors.HighlightBrushKey]=resources["AccentSoft"];
    }
    internal static void ApplyPalette(int mode)
    {
        bool dark=mode==2;
        if(mode==0)
        {
            try{dark=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is int value&&value==0;}
            catch{dark=false;}
        }
        var next=ThemeFile(dark?"ModernDark":"Modern");
        appliedMode=mode;Tint(next,dark);
        var dictionaries=Application.Current.Resources.MergedDictionaries;
        if(palette==null)dictionaries.Add(next);
        else dictionaries[dictionaries.IndexOf(palette)]=next;
        palette=next;
        foreach(var (key,brush) in liveColors)
            brush.Color=((SolidColorBrush)next[key]).Color;
    }
    public static void SetThemePreference(int mode)
    {
        ApplyPalette(mode);
        Microsoft.Win32.Registry.SetValue(ThemeKey,"ThemeMode",mode);
    }
    public static void EnsureTheme()
    {
        if(themeLoaded)return;
        ApplyPalette(ThemePreference());
        Application.Current.Resources.MergedDictionaries.Add(ThemeFile("ModernControls"));
        themeLoaded=true;
    }
    public static Brush Brush(string key)
    {
        EnsureTheme();
        if(!liveColors.TryGetValue(key,out var value))
            liveColors[key]=value=((SolidColorBrush)palette![key]).Clone();
        return value;
    }
    public static TextBlock Text(string text,double size=14,bool muted=false)=>new(){Text=text,FontSize=size,Foreground=Brush(muted?"Muted":"Ink"),TextWrapping=TextWrapping.Wrap};
    public static TextBlock CompactText(string text,double size=12,bool muted=false)=>Ellipsis(text,size,muted);
    public static void SelectTile(Button button,bool selected)
    {
        button.BorderThickness=new Thickness(2);
        button.Background=Brush(selected?"AccentSoft":"Tile");
        button.BorderBrush=selected?Brush("Accent"):Brushes.Transparent;
        button.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
    }
    public static Button PreviewTile(Image preview,string title,double width,Action select,string? detail=null)
    {
        var button=Light("",select);
        button.Width=width;button.Padding=new Thickness(3);button.Margin=new Thickness(3);
        button.ToolTip=title;SelectTile(button,false);
        var stack=new StackPanel{Width=width-8};
        preview.Stretch=Stretch.Uniform;preview.HorizontalAlignment=HorizontalAlignment.Center;
        stack.Children.Add(preview);
        void Label(string text,bool muted)
        {
            var label=CompactText(text,muted?11:12,muted);
            label.TextAlignment=TextAlignment.Center;label.Margin=new Thickness(0,2,0,2);
            stack.Children.Add(label);
        }
        Label(title,false);
        if(detail!=null)Label(detail,true);
        button.Content=stack;
        return button;
    }
    public static Button BackButton(Action action){var button=Light("< 返回",action);button.MinHeight=34;button.Padding=new Thickness(8,4,8,4);return button;}
    public static TextBlock Ellipsis(string value,double size=12,bool muted=true)
    {var text=Text(value,size,muted);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.ToolTip=value;return text;}
    public static Button Help(string title,string help)
    {var button=Light("?",()=>Notice.Show(string.IsNullOrWhiteSpace(help)?title:help,title));button.Content=Glyph("M5,6 C5,0 15,0 15,6 C15,9 10,9 10,13 M10,17 L10,18",10);button.Width=28;button.Height=28;button.ToolTip=help;button.MinWidth=0;button.Padding=new Thickness(4);button.Margin=new Thickness(3,0,0,0);return button;}
    public static Button CloseButton(Action close)
    {var button=Light("×",close);button.FontSize=26;button.Width=44;button.Height=40;button.Padding=new Thickness(0);button.Margin=new Thickness(0);button.ToolTip="关闭";return button;}
    public static StackPanel Caption(string title,string note="",bool main=false)
    {
        var p=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var t=Text(title,main?16:14);if(main)t.FontWeight=FontWeights.SemiBold;p.Children.Add(t);
        if(note.Length>0){var n=Text(note,12,true);n.Margin=new Thickness(0,2,0,0);p.Children.Add(n);}return p;
    }
    public static FrameworkElement TitleWithAccessory(TextBlock title,FrameworkElement? accessory)
    {
        if(accessory==null)return title;
        var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        row.Children.Add(title);Grid.SetColumn(accessory,1);row.Children.Add(accessory);
        void Fit(){title.MaxWidth=Math.Max(0,row.ActualWidth-accessory.DesiredSize.Width);}
        row.SizeChanged+=(_,_)=>Fit();row.Loaded+=(_,_)=>Fit();return row;
    }
    public static FrameworkElement Search(TextBox input,string hint)
    {
        var box=new Grid{Margin=input.Margin,Width=input.Width,MinHeight=32};
        input.Margin=new Thickness(0);input.Width=double.NaN;
        input.VerticalContentAlignment=VerticalAlignment.Center;input.Padding=new Thickness(27,3,26,3);
        input.ToolTip=hint;System.Windows.Automation.AutomationProperties.SetName(input,hint);
        var icon=Glyph("M11,11 L16,16 M12,7 A5,5 0 1 1 2,7 A5,5 0 1 1 12,7",14);
        icon.HorizontalAlignment=HorizontalAlignment.Left;icon.Margin=new Thickness(8,0,0,0);icon.IsHitTestVisible=false;
        var label=CompactText(hint,12,true);label.Margin=new Thickness(30,0,7,0);
        label.VerticalAlignment=VerticalAlignment.Center;label.IsHitTestVisible=false;
        var clear=IconButton("M4,4 L14,14 M14,4 L4,14","清空搜索",()=>{input.Clear();input.Focus();});
        clear.HorizontalAlignment=HorizontalAlignment.Right;clear.Margin=new Thickness(0,0,2,0);
        clear.MinWidth=0;clear.Width=24;clear.MinHeight=0;clear.Height=24;
        box.Children.Add(input);box.Children.Add(icon);box.Children.Add(label);box.Children.Add(clear);
        void Sync(){label.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            clear.Visibility=input.Text.Length==0?Visibility.Collapsed:Visibility.Visible;}
        input.TextChanged+=(_,_)=>Sync();Sync();return box;
    }
    public static Border DisabledBadge(Action enable)
    {
        var label=Text("禁用",10);label.Foreground=Brushes.White;label.TextWrapping=TextWrapping.NoWrap;
        var badge=new Border{Child=label,Background=Brush("BerrySolid"),CornerRadius=new CornerRadius(9),Padding=new Thickness(7,2,7,2),Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand,Focusable=true,ToolTip="点击启用"};
        System.Windows.Automation.AutomationProperties.SetName(badge,"禁用，点击启用");
        badge.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;badge.Focus();};
        badge.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;enable();};
        badge.KeyDown+=(_,e)=>{if(e.Key is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space){e.Handled=true;enable();}};
        return badge;
    }
    public static Border ContentPane(FrameworkElement child)=>new(){Child=child,Background=Brush("Panel"),CornerRadius=new CornerRadius(18),Padding=new Thickness(12),Margin=new Thickness(8,0,0,0)};
    public static Border Card(UIElement child)=>new(){Background=Brush("Surface"),CornerRadius=new CornerRadius(18),Padding=new Thickness(16,12,16,12),Margin=new Thickness(0,0,0,10),Child=child};
    public static Border EditableCard(UIElement content,Action edit)
    {
        var card=Card(content);card.Cursor=System.Windows.Input.Cursors.Hand;
        card.MouseLeftButtonUp+=(_,e)=>{
            for(DependencyObject? source=e.OriginalSource as DependencyObject;source!=null&&source!=card;source=source is Visual||source is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(source):LogicalTreeHelper.GetParent(source))
                if(source is ButtonBase or TextBoxBase or ComboBox)return;
            e.Handled=true;edit();
        };return card;
    }
    public static FrameworkElement Glyph(string data,double size=16)=>new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=Brush("Ink"),StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
    public static Button IconButton(string data,string tip,Action action){var b=Light("",action);b.Content=Glyph(data);b.ToolTip=tip;b.MinWidth=28;b.Padding=new Thickness(6);return b;}
    public static Button FoldHeader(string title,bool open,Action action){var b=Light("",action);b.HorizontalAlignment=HorizontalAlignment.Stretch;b.HorizontalContentAlignment=HorizontalAlignment.Left;var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(Glyph(open?"M4,7 L10,13 L16,7":"M7,4 L13,10 L7,16",11));var label=Text(title,14);label.Margin=new Thickness(8,0,0,0);label.FontWeight=FontWeights.SemiBold;row.Children.Add(label);b.Content=row;return b;}
    public static Button More(params (string Label,Action Run)[] actions){var b=IconButton("M10,3 L10,4 M10,9 L10,10 M10,15 L10,16","更多操作",()=>{});b.Background=Brushes.Transparent;b.Width=32;b.MinWidth=0;b.Padding=new Thickness(3);b.Margin=new Thickness(4,0,0,0);b.ToolTip="更多操作";var menu=new ContextMenu();foreach(var (label,run) in actions){var item=new MenuItem{Header=label};item.Click+=(_,_)=>run();menu.Items.Add(item);}b.ContextMenu=menu;b.Click+=(_,_)=>{menu.PlacementTarget=b;menu.IsOpen=true;};return b;}
    public static Button Fold(Action action){var b=IconButton("M7,4 L13,10 L7,16","展开或收起",action);b.Content=Glyph("M7,4 L13,10 L7,16",11);b.Width=20;b.MinWidth=0;b.Padding=new Thickness(0);b.Margin=new Thickness(0,0,4,0);b.Background=Brushes.Transparent;b.BorderThickness=new Thickness(0);b.FontSize=15;return b;}
    public static Button Button(string text,Action action,bool primary=false)
    {var b=new Button{Content=text,Margin=new Thickness(0,0,8,0),HorizontalAlignment=HorizontalAlignment.Left,HorizontalContentAlignment=HorizontalAlignment.Center};if(primary)b.Style=(Style)Application.Current.FindResource("PrimaryButton");b.Click+=(_,_)=>action();return b;}
    public static Button Nav(string text,Action action){var b=Button(text,action);b.Style=(Style)Application.Current.FindResource("NavButton");b.HorizontalAlignment=HorizontalAlignment.Stretch;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,2,0,2);return b;}
    public static Button Light(string text,Action action){var b=Button(text,action);b.Style=(Style)Application.Current.FindResource("LightButton");if(text=="＋"||text=="+"||text=="?"){b.Content=Glyph(text=="?"?"M5,6 C5,0 15,0 15,6 C15,9 10,9 10,13 M10,17 L10,18":"M10,3 L10,17 M3,10 L17,10");b.ToolTip=text=="?"?"帮助":"添加";}return b;}
    // Pair is a generic two-column layout. SettingsRow owns the responsive parameter layout.
    public static Grid Pair(FrameworkElement left,FrameworkElement right,double width=0)
    {
        var g=new Grid{MinHeight=36};g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=width>0?new GridLength(width):GridLength.Auto});
        left.Margin=new Thickness(0,0,12,0);left.VerticalAlignment=VerticalAlignment.Center;g.Children.Add(left);right.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(right,1);g.Children.Add(right);
        if(right is RangeSlider)Adapt(g,left,right,330,300);
        return g;
    }
    private static void Adapt(Grid row,FrameworkElement left,FrameworkElement right,double preferred,double breakpoint)
    {
        row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        void Layout(){if(row.ActualWidth<=0)return;bool narrow=row.ActualWidth<breakpoint;row.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(Math.Min(preferred,Math.Max(100,row.ActualWidth*.56)));Grid.SetColumn(right,narrow?0:1);Grid.SetRow(right,narrow?1:0);right.Margin=narrow?new Thickness(0,5,0,3):new Thickness(0);left.Margin=narrow?new Thickness(0):new Thickness(0,12,0,0);}
        row.SizeChanged+=(_,_)=>Layout();row.Loaded+=(_,_)=>Layout();
    }
    public static Grid SettingsRow(string title,string note,FrameworkElement control,double preferred=330,double breakpoint=300)
    {
        var label=Caption(title,note);var row=Pair(label,control,preferred);if(control is not RangeSlider)Adapt(row,label,control,preferred,breakpoint);return row;
    }
    public static TextBox NumericBox(double value,double width=68)=>new(){Text=value.ToString("0.###",CultureInfo.InvariantCulture),Width=width,Padding=new Thickness(5,4,5,4),MinHeight=26,HorizontalContentAlignment=HorizontalAlignment.Right,VerticalContentAlignment=VerticalAlignment.Center};
    public static CheckBox Switch(bool value,bool enabled=true)=>new(){IsChecked=value,IsEnabled=enabled,Width=44,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
    internal static FrameworkElement ResetSlider(Slider slider,double value)
    {
        var initial=Math.Clamp(value,slider.Minimum,slider.Maximum);
        var dock=new DockPanel();
        var reset=Light("↺",()=>slider.Value=initial);
        reset.ToolTip="恢复默认值 "+initial.ToString("0.###",CultureInfo.InvariantCulture);
        reset.Margin=new Thickness(3,0,0,0);reset.Padding=new Thickness(5,2,5,2);reset.MinWidth=26;
        DockPanel.SetDock(reset,Dock.Right);dock.Children.Add(reset);
        var marker=new Border{Width=3,Height=7,CornerRadius=new CornerRadius(1.5),Background=Brush("Accent"),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};
        void Place()
        {
            double ratio=(initial-slider.Minimum)/Math.Max(1e-9,slider.Maximum-slider.Minimum);
            marker.Margin=new Thickness(slider.Margin.Left+8+ratio*Math.Max(0,slider.ActualWidth-19),0,0,0);
        }
        slider.SizeChanged+=(_,_)=>Place();
        dock.Children.Add(new Grid{Children={slider,marker}});
        return dock;
    }
    public static FrameworkElement NumberRow(string title,string note,double value,double min,double max,double step,string unit,Action<double> changed,Func<double>? liveValue=null,Action<Action>? registerRefresh=null,bool androidLayout=false,Action<double>? showGuide=null,Action? hideGuide=null,double? defaultValue=null)
    {
        var right=new Grid();right.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});right.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(68)});right.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var box=NumericBox(value,68);box.HorizontalAlignment=HorizontalAlignment.Stretch;
        var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=step,SmallChange=step,LargeChange=step*5,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(0,0,12,0),Value=Math.Clamp(value,min,max)};
        right.Children.Add(slider);Grid.SetColumn(box,1);right.Children.Add(box);if(unit.Length>0){var u=Text(unit,11,true);u.Margin=new Thickness(6,0,0,0);u.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(u,2);right.Children.Add(u);}
        bool syncing=false;double last=slider.Value;
        void Publish(){if(last==slider.Value)return;last=slider.Value;changed(last);}
        slider.ValueChanged+=(_,_)=>{if(syncing)return;syncing=true;box.Text=slider.Value.ToString("0.###",CultureInfo.InvariantCulture);syncing=false;Publish();};
        void Commit(){if(syncing)return;syncing=true;if(double.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v))slider.Value=Math.Clamp(v,min,max);box.Text=slider.Value.ToString("0.###",CultureInfo.InvariantCulture);syncing=false;Publish();}
        box.LostKeyboardFocus+=(_,_)=>Commit();box.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Commit();e.Handled=true;}};
        FrameworkElement row;
        if(androidLayout)
        {
            right.Children.Remove(slider);right.ColumnDefinitions.Clear();right.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});right.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            Grid.SetColumn(box,0);if(right.Children.Count>1)Grid.SetColumn(right.Children[1],1);box.Width=72;box.FontSize=16;box.HorizontalContentAlignment=HorizontalAlignment.Center;slider.Margin=new Thickness(0,2,0,0);slider.Height=24;
            var vertical=new StackPanel();vertical.Children.Add(Pair(Caption(title,note),right));vertical.Children.Add(ResetSlider(slider,defaultValue??value));row=vertical;
        }
        else {right.Children.Remove(slider);right.Children.Add(ResetSlider(slider,defaultValue??value));row=SettingsRow(title,note,right,360,300);}
        if(liveValue!=null&&registerRefresh!=null)registerRefresh(()=>{
            if(box.IsKeyboardFocusWithin||slider.IsMouseCaptureWithin||slider.IsKeyboardFocusWithin)return;
            double actual=liveValue();if(!double.IsFinite(actual))return;
            syncing=true;slider.Value=Math.Clamp(actual,min,max);last=slider.Value;box.Text=actual.ToString("0.###",CultureInfo.InvariantCulture);syncing=false;
        });
        if(showGuide!=null&&hideGuide!=null)
        {
            bool dragging=false,editing=false,keying=false;
            void End(){if(!dragging&&!editing&&!keying)return;dragging=editing=keying=false;hideGuide();}
            slider.PreviewMouseLeftButtonDown+=(_,_)=>{editing=keying=false;dragging=true;showGuide(slider.Value);};
            slider.ValueChanged+=(_,_)=>{if(dragging||keying)showGuide(slider.Value);};
            slider.PreviewMouseLeftButtonUp+=(_,_)=>End();
            slider.LostMouseCapture+=(_,_)=>{if(dragging)End();};
            slider.PreviewKeyDown+=(_,e)=>{if(e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right or System.Windows.Input.Key.Up or System.Windows.Input.Key.Down or System.Windows.Input.Key.Home or System.Windows.Input.Key.End or System.Windows.Input.Key.PageUp or System.Windows.Input.Key.PageDown){keying=true;showGuide(slider.Value);}};
            slider.PreviewKeyUp+=(_,_)=>{if(keying)End();};slider.LostKeyboardFocus+=(_,_)=>{if(keying)End();};
            box.GotKeyboardFocus+=(_,_)=>{dragging=keying=false;editing=true;showGuide(slider.Value);};
            box.TextChanged+=(_,_)=>{if(box.IsKeyboardFocusWithin&&!syncing&&double.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)){editing=true;showGuide(Math.Clamp(v,min,max));}};
            box.LostKeyboardFocus+=(_,_)=>{if(editing)End();};
            box.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter||e.Key==System.Windows.Input.Key.Escape)End();};
            row.Unloaded+=(_,_)=>End();row.IsVisibleChanged+=(_,_)=>{if(!row.IsVisible)End();};
        }
        return row;
    }
}
internal sealed class SettingCard:Border
{
    private readonly StackPanel body=new();private readonly StackPanel content=new();private readonly TextBlock remark;private readonly TextBlock heading;private readonly Button? arrow;private readonly CheckBox? master;private bool expanded;private bool requestedExpanded;private bool permitted=true;private bool forcedOn;private readonly bool collapsible;private string? warning;
    private readonly bool androidLayout,headerless;private readonly Grid header;private TextBlock? restrictionNote;private Grid? headerFrame;private bool? drawnExpanded;private readonly List<FrameworkElement> following=new();private int depth;
    public SettingCard(string title,string note,bool? enabled=null,Action<bool>? toggle=null,bool available=true,bool collapsible=true,bool initiallyExpanded=true,bool androidLayout=false,bool headerless=false)
    {
        this.androidLayout=androidLayout;this.headerless=headerless;this.collapsible=collapsible&&!headerless;Background=Ui.Brush("Surface");CornerRadius=new CornerRadius(17);Padding=new Thickness(16,12,16,12);Margin=new Thickness(0,0,0,10);
        var label=Ui.Caption(title,note,true);heading=(TextBlock)label.Children[0];if(label.Children.Count==1)label.Children.Add(Ui.Text("",12,true));remark=(TextBlock)label.Children[1];
        var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        if(enabled.HasValue){master=Ui.Switch(enabled.Value,available);master.Click+=(_,_)=>{toggle?.Invoke(master.IsChecked==true);if(!androidLayout&&!KeepDisabledRows)requestedExpanded=master.IsChecked==true;UpdateFold();};controls.Children.Add(master);}
        if(this.collapsible){arrow=Ui.Fold(()=>SetExpanded(!expanded));}
        if(androidLayout)
        {
            Padding=new Thickness(0,8,0,8);Margin=new Thickness(0,0,0,8);
            heading.FontSize=14;heading.FontWeight=FontWeights.SemiBold;remark.FontSize=12;
            header=Ui.Pair(label,controls);header.Margin=new Thickness(20,0,20,0);header.MinHeight=44;
            restrictionNote=Ui.Text("",11,true);restrictionNote.Foreground=Ui.Brush("Berry");restrictionNote.Visibility=Visibility.Collapsed;label.Children.Add(restrictionNote);
            headerFrame=new Grid{Background=Brushes.Transparent,MinHeight=44};headerFrame.Children.Add(header);
            if(arrow!=null){arrow.Width=18;arrow.Margin=new Thickness(2,0,0,0);arrow.HorizontalAlignment=HorizontalAlignment.Left;arrow.VerticalAlignment=VerticalAlignment.Center;Panel.SetZIndex(arrow,1);headerFrame.Children.Add(arrow);}
            if(headerless)headerFrame.Visibility=Visibility.Collapsed;
            headerFrame.Cursor=this.collapsible?System.Windows.Input.Cursors.Hand:System.Windows.Input.Cursors.Arrow;
            headerFrame.MouseLeftButtonUp+=(_,e)=>{if(e.Handled)return;if(warning!=null&&(!permitted||forcedOn)){Notice.Show(warning,"功能提示");e.Handled=true;}else if(this.collapsible){SetExpanded(!expanded);e.Handled=true;}};
        }
        else
        {
            var left=new DockPanel{LastChildFill=true};if(arrow!=null){DockPanel.SetDock(arrow,Dock.Left);left.Children.Add(arrow);}left.Children.Add(label);header=Ui.Pair(left,controls);label.Cursor=System.Windows.Input.Cursors.Hand;
            label.MouseLeftButtonUp+=(_,e)=>{if(warning!=null&&(!permitted||forcedOn)){Notice.Show(warning,"功能提示");}else if(this.collapsible&&CanExpand)SetExpanded(!expanded);e.Handled=true;};
        }
        content.Children.Add(headerFrame??header);content.Children.Add(body);Child=content;requestedExpanded=initiallyExpanded;SetAvailable(available);
    }
    public bool IsExpanded=>expanded;
    public void Add(FrameworkElement row)
    {
        if(!androidLayout){var inset=new Border{Margin=new Thickness(16,0,0,0),Child=row};inset.Padding=new Thickness(0,7,0,0);body.Children.Add(inset);return;}
        var insetRow=new Border{Padding=new Thickness(20+(headerless||!collapsible?0:10)+depth*10,8,20,8),Child=row,Tag="setting-row"};
        insetRow.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=row,Mode=System.Windows.Data.BindingMode.OneWay});if(body.Children.Count>0||!headerless)AddSeparator(insetRow);body.Children.Add(insetRow);
    }
    private void AddSeparator(FrameworkElement? next=null){var separator=new Border{Height=1,Background=Ui.Brush("Line"),Margin=new Thickness(16,0,16,0)};if(next!=null)separator.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=next,Mode=System.Windows.Data.BindingMode.OneWay});body.Children.Add(separator);}
    private void SetDepth(int value)
    {
        depth=value;if(!androidLayout)return;header.Margin=new Thickness(20+depth*10,0,20,0);if(arrow!=null)arrow.Margin=new Thickness(2+depth*10,0,0,0);
        foreach(var item in body.Children){if(item is SettingCard nested)nested.SetDepth(depth+1);else if(item is Border row&&Equals(row.Tag,"setting-row"))row.Padding=new Thickness(20+(headerless||!collapsible?0:10)+depth*10,8,20,8);}
    }
    public void AddChild(SettingCard card,bool indent=true)
    {
        if(androidLayout&&card.androidLayout){card.SetDepth(depth+(indent?1:0));card.Background=Brushes.Transparent;card.BorderThickness=new Thickness(0);card.CornerRadius=new CornerRadius(0);card.Margin=new Thickness(0);card.Padding=new Thickness(0,4,0,0);AddSeparator(card);body.Children.Add(card);return;}
        card.Padding=new Thickness(10,6,10,6);card.Background=Ui.Brush("Sidebar");card.BorderThickness=new Thickness(0);card.Margin=new Thickness(16,7,0,0);body.Children.Add(card);
    }
    public void AddGroup(FrameworkElement label){label.Margin=androidLayout?new Thickness(20+(depth+1)*10,12,0,6):new Thickness(16,8,0,4);body.Children.Add(label);}
    // Android master rows fold later modules, not their outer card boundaries.
    public void AttachFollowing(FrameworkElement group){following.Add(group);UpdateFold();}
    private bool keepDisabledRows;
    public bool KeepDisabledRows {get=>keepDisabledRows;set{keepDisabledRows=value;UpdateFold();}}
    public bool CanExpand=>permitted&&(master==null||forcedOn||master.IsChecked==true);
    public void SetExpanded(bool value){if(value&&!(androidLayout?permitted:CanExpand||KeepDisabledRows))return;requestedExpanded=value;UpdateFold();}
    private void UpdateFold()
    {
        expanded=(androidLayout?permitted:CanExpand||KeepDisabledRows)&&requestedExpanded;body.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
        body.IsEnabled=androidLayout||CanExpand;body.Opacity=androidLayout&&!CanExpand ? 0.48 : 1;
        foreach(var group in following){group.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;group.Opacity=CanExpand?1:.48;}
        if(arrow!=null){if(androidLayout){if(drawnExpanded!=expanded){drawnExpanded=expanded;arrow.Content=Ui.Glyph(expanded?"M4,7 L10,13 L16,7":"M7,4 L13,10 L7,16",11);arrow.ToolTip=expanded?"收起详细设置":"展开详细设置";}arrow.IsEnabled=permitted;}else{if(drawnExpanded!=expanded){drawnExpanded=expanded;arrow.Content=Ui.Glyph(expanded?"M4,7 L10,13 L16,7":"M7,4 L13,10 L7,16",11);}arrow.IsEnabled=CanExpand||KeepDisabledRows;}}
    }
    public void ForceOn(string message){forcedOn=true;SetWarning(message);if(master!=null){master.IsChecked=true;master.IsEnabled=false;}UpdateFold();}
    public void SetWarning(string message){warning=message;heading.Foreground=Ui.Brush("Berry");if(restrictionNote!=null){restrictionNote.Text=message;restrictionNote.Visibility=Visibility.Visible;}else{remark.Foreground=Ui.Brush("Berry");remark.Text=message;}}
    public void SetMasterState(bool value,bool available,string note,string? restriction=null)
    {
        forcedOn=false;warning=restriction;heading.Foreground=restriction==null?Ui.Brush("Ink"):Ui.Brush("Berry");
        if(restrictionNote!=null){remark.Foreground=Ui.Brush("Muted");remark.Text=note;restrictionNote.Text=restriction??"";restrictionNote.Visibility=restriction==null?Visibility.Collapsed:Visibility.Visible;}else{remark.Foreground=restriction==null?Ui.Brush("Muted"):Ui.Brush("Berry");remark.Text=restriction??note;}
        if(master!=null)master.IsChecked=value;SetAvailable(available);
    }
    public void SetAvailable(bool value){permitted=value;if(master!=null)master.IsEnabled=value&&!forcedOn;Opacity=1;UpdateFold();}
}
