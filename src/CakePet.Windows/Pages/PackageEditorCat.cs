using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static readonly string[] FoodArtIds=AppearanceCatalog.Foods;
    private static readonly string[] FoodArtLabels=FoodArtIds.Select(CatProfiles.Prop).ToArray();
    private readonly Dictionary<string,string> partTabs=new();
    private static Button ColorChip(string label,string hex,Action choose)
    {
        var chip=Ui.Light("",choose);
        var swatch=new Border{Width=49,Height=29,CornerRadius=new CornerRadius(7),
            Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex)),
            BorderBrush=Ui.Brush("Muted"),BorderThickness=new Thickness(.7)};
        var text=Ui.CompactText(label,11);text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0,4,0,0);
        chip.Content=new StackPanel{Width=72,Children={swatch,text}};
        chip.MinWidth=0;chip.Padding=new Thickness(1);chip.Background=Brushes.Transparent;
        chip.BorderThickness=new Thickness(0);chip.Margin=new Thickness(1,2,1,2);
        chip.ToolTip=label+"  #"+hex;
        System.Windows.Automation.AutomationProperties.SetName(chip,label);
        return chip;
    }
    private static Border PaletteFrame(UIElement content)=>new(){
        Child=content,BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),
        CornerRadius=new CornerRadius(8),Padding=new Thickness(2),Margin=new Thickness(0,2,0,2)
    };
    private static Grid WithRestore(Button tile,Button undo)
    {
        undo.HorizontalAlignment=HorizontalAlignment.Right;undo.VerticalAlignment=VerticalAlignment.Top;
        undo.Margin=new Thickness(0);
        var grid=new Grid{Children={tile,undo}};
        Panel.SetZIndex(undo,1);
        return grid;
    }
    private StackPanel CatPalette(CatPlayer player,StackPanel panel,StackPanel face,JsonObject form,Action<string[]> update,Action<PackageEditor,AppearanceCatalog.Part> borrow,RolePackage pack,bool facial,Action rebuild,Func<string,string,Button> reset)
    {
        panel.Children.Clear();
        var root=facial?face:panel;
        Presets(player,root,facial?"face":"coat",form,pack,borrow,rebuild);
        var idle=pack.Modes.Values.OrderByDescending(x=>x.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
        if(Read("pattern","plain")!="tabby"&&partTabs.GetValueOrDefault("毛色与花纹")=="stripeStyle")partTabs.Remove("毛色与花纹");
        if(Read("whiteTip")!="true"&&partTabs.GetValueOrDefault("尾巴")=="tipStyle")partTabs.Remove("尾巴");
        var walk=pack.Modes.Values.Where(m=>m.Id=="走路").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
        WrapPanel? colors=null,choices=null,flags=null;
        string section="";
        StackPanel sectionBody=panel;
        void Group(string title){
            section=title;sectionBody=panel=FoldGroup(root,title);colors=choices=flags=null;
        }
        // Keep the selector, its expanded samples and their swatches together.
        // Only paint groups have a border. Unrelated flags stay outside it.
        void PaintGroup(bool framed=true){
            panel=sectionBody;
            if(framed){
                panel=new StackPanel();
                sectionBody.Children.Add(PaletteFrame(panel));
            }
            colors=choices=flags=null;
        }
        string Read(string key,string fallback="")=>form[key]?.ToString()??fallback;
        string faceId=Read("faceStyle");
        string Feature(string key)=>Read(key,CatTemplates.FeatureDefault(key,faceId));
        string PawStyle()=>Read("pawStyle",Read("pattern")=="tabby"&&Read("stripeStyle",faceId=="wolf"?"fine":"wide")=="fine"
            ?"striped":CatTemplates.FeatureDefault("pawStyle",faceId));
        string Fallback(string key)=>key switch{
            "pawColor"=>PawStyle() switch{
                "tint" or "softTint"=>Read("markColor","C6CCD6").TrimStart('#'),
                "striped"=>Read("stripeTipColor","F2EAF9").TrimStart('#'),_=>"F2EAF9"},
            "chestColor"=>faceId=="mint"?"FAFBF3":"FFFFFF",
            "chinColor"=>Feature("chinStyle") switch{
                "oval"=>"F2EAF9","wide" or "point"=>Read("markColor","C6CCD6").TrimStart('#'),
                "arc" when faceId=="mint"=>"FAFBF3",_=>"FFFFFF"},
            "eyeLineColor"=>Read("outlineColor","040507").TrimStart('#'),
            "eyeAccentColor"=>Read("markColor","C6CCD6").TrimStart('#'),
            "eyeRimColor"=>"8F80A3",
            "highlightColor" when Read("eyeStyle",Read("faceStyle"))=="crimson"=>"FFF2E6",
            "highlightColor" when Read("eyeStyle",Read("faceStyle"))=="wolf"=>"72C7E1",
            _=>CatTemplates.Default(key,key=="mouthColor"?(form["preset"]??form["still"])?.ToString():null)};
        string[] Fields(string key)=>key switch{
            "earTipChoice"=>AppearanceCatalog.EarTips,"tailPatternChoice"=>AppearanceCatalog.TailPatterns,_=>[key]};
        void Patch(JsonObject look,string key,JsonNode value){
            if(key is "earTipChoice" or "tailPatternChoice"){
                foreach(string field in Fields(key))look[field]=field==value.ToString();
            }else look[key]=value;
        }
        void PatternChoice(string key,string label){
            var fields=Fields(key);
            var ids=fields.Prepend("none").ToArray();
            var titles=fields.Select(k=>AppearanceCatalog.Details.First(d=>d.Key==k).Name).Prepend("无").ToArray();
            string selected=fields.FirstOrDefault(k=>Read(k,(k=="lightEars"&&faceId=="nuomi"||k=="glowTail"&&faceId=="firefly")?"true":"false")=="true")??"none";
            Options(key,label,ids,titles,selected);
        }
        void Set(string key,JsonNode value)
        {
            Patch(form,key,value);update(Fields(key));rebuild();
        }
        Image Part(string key,JsonNode value)
        {
            var image=new Image{Height=55};
            bool tail=key is "brushTail" or "tipStyle" or "stripeStyle" or "tailPatternChoice" or "stars";
            var pose=tail?walk??idle:idle;
            if(pose==null)return image;
            var trial=form.DeepClone().AsObject();trial.Remove("attachments");
            Patch(trial,key,value);
            if(tail)trial["wrapTail"]=false;
            trial["visor"]=false;trial["shades"]=false;trial["starPatch"]=false;
            var source=DrawCat(pose.Timed(tail&&walk!=null?"走路":"静坐",0),AppearanceLayers.Freeze(trial),pack,240);
            if(key is "pattern" or "jadeScales" or "detailStyle"){image.Source=Tight(source);return image;}
            var rect=key switch{
                "earShape" or "earTipChoice"=>new Int32Rect(56,56,150,83),
                "outerEyeCorner"=>new Int32Rect(86,126,89,48),
                "innerEar"=>new Int32Rect(68,62,61,76),
                "forehead" or "jadeCurl"=>new Int32Rect(83,73,96,72),
                "chinStyle" or "whiskers"=>new Int32Rect(57,139,149,61),
                "noseLines" or "mole" or "blush" or "blushStyle" or "cheekGems"=>new Int32Rect(73,120,117,65),
                "chestStyle" or "pawStyle" or "pads"=>new Int32Rect(63,158,128,80),
                _ when tail&&walk!=null=>new Int32Rect(0,98,119,118),
                _=>new Int32Rect(46,65,170,170)
            };
            var crop=new System.Windows.Media.Imaging.CroppedBitmap(source,rect);
            crop.Freeze();image.Source=crop;return image;
        }
        void Flag(string key,string label,bool fallback)
        {
            if(flags==null){flags=new WrapPanel();panel.Children.Add(flags);}
            bool on=Read(key,fallback?"true":"false")=="true";
            var tile=Ui.PreviewTile(Part(key,true),label,76,()=>Set(key,!on));
            tile.Margin=new Thickness(2);tile.MinWidth=0;tile.Padding=new Thickness(2);
            tile.ToolTip=label+(on?" · 点击移除":" · 点击添加");
            ChoiceMark(tile,true);player.Preview(tile,label,look=>look[key]=!on);
            Ui.SelectTile(tile,on);flags.Children.Add(WithRestore(tile,reset(key,label)));
        }
        void Options(string key,string label,string[] ids,string[] titles,string initial)
        {
            int selected=Math.Max(0,Array.IndexOf(ids,Read(key,initial)));
            if(facial){
                var list=new ComboBox{ItemsSource=titles,SelectedIndex=selected,ToolTip=label,MinWidth=112,MinHeight=30,FontSize=13,Padding=new Thickness(7,3,7,3)};
                list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex>=0)Set(key,ids[list.SelectedIndex]);};
                panel.Children.Add(Ui.Pair(Ui.Text(label,13),Beside(list,reset(key,label))));
                colors=null;return;
            }
            if(choices==null){
                choices=new WrapPanel();
                panel.Children.Insert(0,choices);
                if(!partTabs.ContainsKey(section))partTabs[section]=key;
            }
            var group=section;
            bool active=partTabs[group]==key;
            var chip=Ui.Light(label,()=>{partTabs[group]=active?"":key;rebuild();});
            chip.ToolTip=label+" · "+titles[selected];chip.Padding=new Thickness(8,3,8,3);chip.Margin=new Thickness(2);
            chip.MinWidth=0;chip.MinHeight=27;chip.FontSize=12;Ui.SelectTile(chip,active);
            choices.Children.Add(chip);
            if(!active)return;
            var tray=new WrapPanel{Margin=new Thickness(0,3,0,4)};
            panel.Children.Insert(1,tray);
            for(int i=0;i<ids.Length;i++){
                string id=ids[i];
                JsonNode Value()=>key=="brushTail"?JsonValue.Create(id=="true")!:JsonValue.Create(id)!;
                var tile=Ui.PreviewTile(Part(key,Value()),titles[i],80,()=>Set(key,Value()));
                tile.MinWidth=0;tile.Margin=new Thickness(2);tile.Padding=new Thickness(2);
                ChoiceMark(tile);player.Preview(tile,titles[i],look=>Patch(look,key,Value()));
                Ui.SelectTile(tile,i==selected);
                if(i==selected)tray.Children.Add(WithRestore(tile,reset(key,label)));
                else tray.Children.Add(tile);
            }
        }
        void Paint(string key,string label,string? fallback=null)
        {
            var value=form[key]?.ToString()?.TrimStart('#')??"";
            if(value.Length!=6||!uint.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))
                value=fallback??Fallback(key);
            if(colors==null){colors=new WrapPanel{Margin=new Thickness(0,1,0,0)};panel.Children.Add(colors);}
            var buttonOwner=panel;
            var button=ColorChip(label,value,()=>{
                var suggestions=form.Where(x=>x.Key.EndsWith("Color")||x.Key=="irisTop")
                    .Select(x=>uint.TryParse(x.Value?.ToString()?.TrimStart('#'),NumberStyles.HexNumber,null,out var n)?n:0u);
                if(!NativeColorDialog.TryChoose(Window.GetWindow(buttonOwner),0xff000000u|Convert.ToUInt32(value,16),out var argb,suggestions))return;
                Set(key,(argb&0xffffff).ToString("X6"));
            });
            colors.Children.Add(WithRestore(button,reset(key,label)));
        }
        if(!facial)
        {
            Group("毛色与花纹");
            PaintGroup();
            Paint("furColor","毛色");Paint("outlineColor","描边");
            Options("pattern","花纹",["plain","tabby","spots","mask"],["纯色","条纹","斑点","面罩"],"plain");
            string pattern=Read("pattern","plain");
            string kind=Read("stripeStyle",faceId=="wolf"?"fine":"wide");
            if(pattern=="tabby")Options("stripeStyle","条纹类型",["wide","fine"],["宽条纹","细条纹"],kind);
            if(pattern!="plain")Paint("markColor",pattern switch{"tabby"=>"条纹色","mask"=>"面罩色","spots"=>"斑点色",_=>"花纹色"});
            Options("detailStyle","细节线条",["auto","gray"],["自动","浅灰"],Feature("detailStyle"));
            if(pattern=="tabby"&&kind=="fine"||Read("indigoTail")=="true")Paint("stripeTipColor","尾尖色");
            PaintGroup(false);
            Flag("jadeScales","龙鳞",false);
            Group("脸型与细节");
            Options("faceContour","脸型",["normal","round"],["标准","圆脸"],Feature("faceContour"));
            Options("cheekFur","脸颊毛",["smooth","single","wolf","trailblazer","robin","ranger","mint"],
                ["平滑","单簇毛","银狼","开拓者","谐乐小喵","不死喵","薄荷猫"],Feature("cheekFur"));
            Options("whiskers","胡须",["none","wolf","coffee","caramel","xiao","wanderer"],["无","外弯","上挑","短须","双线","三线"],Feature("whiskers"));
            Options("forehead","额纹",["none","gem","zigzag","brows","tuft"],["无","菱形印记","折线","双眉斑","双翘毛"],Feature("forehead"));
            if(Feature("chinStyle")!="none")PaintGroup();
            Options("chinStyle","下巴花纹",["none","oval","arc","wide","point","wave","bib"],
                ["无","椭圆","圆弧","宽弧","尖角","波浪","小圆斑"],Feature("chinStyle"));
            if(Feature("chinStyle")!="none")Paint("chinColor","下巴颜色");
            PaintGroup(false);
            panel.Children.Add(Ui.Text("面部点缀",12,true));
            Flag("cheekGems","颊侧宝石",faceId=="robin");
            Flag("noseLines","鼻梁短纹",faceId=="caramel");
            Flag("jadeCurl","额前翘毛",faceId=="xiao");
            Flag("mole","眼下痣",faceId=="yuan");
            bool blush=Read("blush",faceId=="yuan"?"true":"false")=="true";
            if(blush&&pattern=="plain")PaintGroup();
            Flag("blush","腮红",faceId=="yuan");
            if(blush){
                Options("blushStyle","腮红样式",["round","slash"],["圆形","斜线"],"round");
                if(pattern=="plain")Paint("markColor","腮红色");
            }
            Group("耳朵");
            PaintGroup(partTabs.GetValueOrDefault("耳朵")=="innerEar");
            Options("earShape","耳型",["cat","softPoint","wolf"],["猫耳","柔尖猫耳","狼耳"],Feature("earShape"));
            Options("innerEar","内耳样式",
                ["plain","wolf","coffee","firefly","mint","robin","ranger","pink","xiao","wanderer","trailblazer"],
                ["基础","蓝紫双色","深色渐变","青绿渐变","薄荷渐变","粉白渐变","灰红双色","粉色双线","尖角","尖角折线","描边"],Feature("innerEar"));
            PatternChoice("earTipChoice","耳尖");
            var inner=Feature("innerEar");
            var palette=CursorRig.CatLook.EarPalette(inner,Read("markColor",Fallback("markColor")).TrimStart('#'),
                Read("furColor",Fallback("furColor")).TrimStart('#'),Read("outlineColor",Fallback("outlineColor")).TrimStart('#'));
            bool pair=inner is "ranger" or "wolf",gradient=inner is "coffee" or "mint" or "firefly" or "robin";
            if(partTabs.GetValueOrDefault("耳朵")=="innerEar"){
                Paint("innerEarColor",pair?"左耳":gradient?"上部":"内耳",palette.Main);
                if(inner is not ("plain" or "xiao"))Paint("innerEarAccentColor",pair?"右耳":gradient?"下部":"线条",palette.Second);
            }
            Group("尾巴");
            Options("brushTail","尾型",["false","true"],["猫尾","蓬松狼尾"],"false");
            PatternChoice("tailPatternChoice","尾纹");
            Flag("stars","尾巴星座",faceId=="nuomi");
            if(Read("whiteTip")=="true")Options("tipStyle","尾尖",["pale","angular","short"],["浅色斜纹","花纹色斜纹","花纹色短尾尖"],Feature("tipStyle"));
            Group("胸前与四肢");
            bool chestTint=Feature("chestStyle")=="oval";
            if(chestTint)PaintGroup();
            Options("chestStyle","胸前花纹",["none","oval"],["无","椭圆"],Feature("chestStyle"));
            if(chestTint)Paint("chestColor","胸前颜色");
            if(chestTint||PawStyle()!="none")PaintGroup(PawStyle()!="none");
            Options("pawStyle","爪部花纹",["none","tint","softTint","sock","striped"],["无","爪尖","柔边爪尖","短袜","条纹短袜"],PawStyle());
            if(PawStyle()!="none")Paint("pawColor","爪部颜色");
            PaintGroup(Read("pads")=="true");
            Flag("pads","露出肉垫",false);
            if(Read("pads")=="true")
            {
                Options("padStyle","肉垫样式",["three","four"],["三趾","四趾"],"three");
                Paint("padColor","肉垫颜色");
            }
            return panel;
        }
        Group("眼睛");
        var eyePanel=panel;
        PaintGroup();
        panel.Children.Add(Beside(Ui.Text("基础眼型",12),reset("eyeStyle","基础眼型")));
        var eyes=new WrapPanel();
        Presets(player,panel,"eyes",form,pack,borrow,rebuild,eyes);
        var styles=new Dictionary<string,Button>();
        void SelectEyes()
        {
            var style=(form["eyeStyle"]??form["faceStyle"])?.ToString()??"";
            foreach(var (id,b) in styles)Ui.SelectTile(b,id==style);
        }
        if(idle!=null&&!customTabs.Contains("eyes"))
        foreach(var (style,title) in AppearanceCatalog.Eyes)
        {
            var trial=AppearanceLibrary.Snapshot(form);trial["eyeStyle"]=style;
            trial["visor"]=false;trial["shades"]=false;trial["starPatch"]=false;trial.Remove("attachments");
            var image=new Image{Height=42,Source=EyeCloseup(idle.WithEyes(null),System.Text.Json.JsonSerializer.SerializeToElement(trial),pack)};
            var tile=Ui.PreviewTile(image,title,72,()=>Set("eyeStyle",style));
            tile.MinWidth=0;tile.Margin=new Thickness(1);tile.Padding=new Thickness(2);
            ChoiceMark(tile);player.Preview(tile,title,trialLook=>trialLook["eyeStyle"]=style);
            styles[style]=tile;eyes.Children.Add(tile);
        }
        SelectEyes();
        string eye=Read("eyeStyle",Read("faceStyle"));

        if(eye=="ring")Paint("irisColor","眼底颜色");
        else if(eye=="wolf")
        {
            Paint("eyeRimColor","眼框颜色");Paint("pupilColor","主体颜色");Paint("irisColor","下部颜色");
        }
        else if(eye!="yuan")
        {
            bool split=eye is "" or "nuomi" or "yue" or "snow";
            string effect=Read("eyeFill",Read("gradientEyes")=="true"?Read("still")=="芝麻酥"?"split":"gradient":"solid");
            if((effect=="split"&&!split)||(effect=="doubleRing"&&eye!=""))effect="solid";
            Options("eyeFill","虹膜填充",
                eye==""?["solid","gradient","split","doubleRing"]:split?["solid","gradient","split"]:["solid","gradient"],
                eye==""?["纯色","渐变","下部分色","双色环"]:split?["纯色","渐变","下部分色"]:["纯色","渐变"],effect);
            if(effect=="doubleRing")
            {
                Paint("irisColor","外环颜色");Paint("eyeRimColor","内环颜色");Paint("highlightColor","高光颜色");
            }
            else
            {
                if(effect!="solid")Paint("irisTop","上部颜色");
                Paint("irisColor",effect=="solid"?"虹膜颜色":"下部颜色");
            }
            Paint("pupilColor",eye=="bicolor"?"上眼睑颜色":"瞳孔颜色");
            if(eye is "nuomi" or "yue" or "amber" or "indigo" or "storybook")Paint("eyeAccentColor",eye is "nuomi" or "yue"?"眼下缘颜色":"眼角颜色");
        }
        if(eye is "" or "snow" or "nuomi" or "yue")Flag("outerEyeCorner","外眼角凸起",false);
        Paint("eyeLineColor","眼线颜色");
        if(eye is not ("" or "yuan" or "ring" or "indigo" or "storybook"))Paint("highlightColor","高光颜色");
        Group("嘴巴");
        PaintGroup();
        Options("mouthStyle","日常嘴型",["auto","hidden","smile"],["随动作","隐藏","微笑"],Feature("mouthStyle"));
        Options("outingMouth","外出嘴型",["auto","smile","angle","triangle"],["随动作","微笑","折线","三角"],Feature("outingMouth"));
        Paint("mouthColor","嘴内颜色");
        return eyePanel;
    }

    private static Panel InspectorCells(Panel parent,int minimum=150)
    {
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=1};
        grid.SizeChanged+=(_,e)=>{
            int columns=Math.Clamp((int)(e.NewSize.Width/minimum),1,3);
            if(grid.Columns!=columns)grid.Columns=columns;
        };
        parent.Children.Add(grid);
        return grid;
    }

    private readonly Dictionary<string,bool> foldState=new();
    private StackPanel FoldGroup(Panel parent,string title,FrameworkElement? extra=null)
    {
        var body=new StackPanel{Margin=new Thickness(0,8,0,2)};
        var heading=Ui.Text(title,15);heading.FontWeight=FontWeights.SemiBold;
        var accent=new Border{Width=4,Height=17,CornerRadius=new CornerRadius(2),Background=Ui.Brush("Accent"),Margin=new Thickness(0,1,9,1)};
        var caption=new StackPanel{Orientation=Orientation.Horizontal,Children={accent,heading}};
        var group=new Expander{Header=caption,HorizontalContentAlignment=HorizontalAlignment.Stretch,FontSize=12,Padding=new Thickness(0),Content=body,IsExpanded=foldState.GetValueOrDefault(title,true)};
        group.Expanded+=(_,e)=>{if(e.OriginalSource==group)foldState[title]=true;};
        group.Collapsed+=(_,e)=>{if(e.OriginalSource==group)foldState[title]=false;};
        var grid=new Grid{Children={group}};
        if(extra!=null){extra.Margin=new Thickness(0,1,31,0);extra.VerticalAlignment=VerticalAlignment.Top;extra.HorizontalAlignment=HorizontalAlignment.Right;grid.Children.Add(extra);}
        var card=Ui.Card(grid);card.BorderBrush=Ui.Brush("Line");card.BorderThickness=new Thickness(1);
        card.Padding=new Thickness(10,10,10,8);card.Margin=new Thickness(1,2,1,12);parent.Children.Add(card);
        return body;
    }
}
