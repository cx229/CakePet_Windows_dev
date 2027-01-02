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
    private StackPanel CatPalette(StackPanel panel,StackPanel face,JsonObject form,Action<string> update,Action<PackageEditor,AppearanceCatalog.Part> borrow,RolePackage pack,bool facial,Action rebuild,Func<string,string,Button> reset)
    {
        panel.Children.Clear();
        var root=facial?face:panel;
        Presets(root,facial?"face":"coat",form,pack,borrow,rebuild);
        Panel? cells=null;
        void Group(string title){panel=FoldGroup(root,title);cells=null;}
        string Read(string key,string fallback="")=>form[key]?.ToString()??fallback;
        string faceId=Read("faceStyle");
        string Feature(string key)=>Read(key,CatTemplates.FeatureDefault(key,faceId));
        string PawStyle()=>Read("pawStyle",Read("pattern")=="tabby"&&Read("stripeStyle",faceId=="wolf"?"fine":"wide")=="fine"
            ?"striped":CatTemplates.FeatureDefault("pawStyle",faceId));
        string Fallback(string key)=>key switch{
            "pawColor"=>PawStyle() switch{
                "tint"=>Read("markColor","C6CCD6").TrimStart('#'),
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
        void Set(string key,JsonNode value)
        {
            form[key]=value;update(key);rebuild();
        }
        void Row(string key,string label,FrameworkElement control)
        {
            cells??=InspectorCells(panel);
            var title=Ui.Text(label,13,true);
            title.VerticalAlignment=VerticalAlignment.Center;
            var header=Beside(title,reset(key,label));
            if(control is Control item)
            {
                item.FontSize=13;item.MinWidth=0;item.MinHeight=31;
                item.Margin=new Thickness(0);
                if(item is not CheckBox)
                {
                    item.HorizontalAlignment=HorizontalAlignment.Stretch;
                    item.Padding=new Thickness(4,2,4,2);
                }
            }
            header.Margin=new Thickness(0,0,0,4);
            var cell=new StackPanel{Margin=new Thickness(6,4,6,8)};
            cell.Children.Add(header);cell.Children.Add(control);
            cells.Children.Add(cell);
        }
        void Flag(string key,string label,bool fallback)
        {
            var toggle=Ui.Switch(Read(key,fallback?"true":"false")=="true");
            toggle.HorizontalAlignment=HorizontalAlignment.Left;
            toggle.Click+=(_,_)=>Set(key,toggle.IsChecked==true);
            Row(key,label,toggle);
        }
        void Options(string key,string label,string[] ids,string[] titles,string initial)
        {
            var list=new ComboBox{ItemsSource=titles,SelectedIndex=Math.Max(0,Array.IndexOf(ids,Read(key,initial))),ToolTip=label};
            list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex>=0)Set(key,ids[list.SelectedIndex]);};
            Row(key,label,list);
        }
        void Paint(string key,string label)
        {
            var value=form[key]?.ToString()?.TrimStart('#')??"";
            if(value.Length!=6||!uint.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))
                value=Fallback(key);
            var sample=new Border{Width=30,Height=21,CornerRadius=new CornerRadius(6),BorderBrush=Ui.Brush("Muted"),BorderThickness=new Thickness(.5)};
            var code=Ui.Text("",12);code.VerticalAlignment=VerticalAlignment.Center;
            code.Margin=new Thickness(8,0,0,0);
            void Display()
            {
                sample.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+value));
                code.Text="#"+value;
            }
            Display();
            var buttonOwner=panel;
            var button=Ui.Light("",()=>{
                var colors=form.Where(x=>x.Key.EndsWith("Color")||x.Key=="irisTop")
                    .Select(x=>uint.TryParse(x.Value?.ToString()?.TrimStart('#'),NumberStyles.HexNumber,null,out var n)?n:0u);
                if(!NativeColorDialog.TryChoose(Window.GetWindow(buttonOwner),0xff000000u|Convert.ToUInt32(value,16),out var argb,colors))return;
                form[key]=value=(argb&0xffffff).ToString("X6");
                Display();update(key);
                if(key is "markColor" or "stripeTipColor")rebuild();
            });
            button.Background=Ui.Brush("Tile");button.BorderBrush=Ui.Brush("Line");
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={sample,code}};
            Row(key,label,button);
        }
        if(!facial)
        {
            Group("脸型与细节");
            Options("faceContour","脸型",["normal","round"],["标准","圆脸"],Feature("faceContour"));
            Options("cheekFur","脸颊毛",["smooth","wolf","trailblazer","robin","ranger","mint"],
                ["平滑","银狼","开拓者","谐乐小喵","不死喵","薄荷猫"],Feature("cheekFur"));
            Options("whiskers","胡须",["none","wolf","coffee","caramel","xiao","wanderer"],["无","外弯","上挑","短须","双线","三线"],Feature("whiskers"));
            Options("chinStyle","下巴花纹",["none","oval","arc","wide","point","wave"],
                ["无","椭圆","圆弧","宽弧","尖角","波浪"],Feature("chinStyle"));
            if(Feature("chinStyle")!="none")Paint("chinColor","下巴颜色");
            Options("forehead","额纹",["none","gem","zigzag","brows"],["无","菱形印记","折线","双眉斑"],Feature("forehead"));
            Flag("cheekGems","颊侧宝石",faceId=="robin");
            Flag("noseLines","鼻梁短纹",faceId=="caramel");
            Flag("jadeCurl","额前翘毛",faceId=="xiao");
            Flag("blush","腮红",faceId=="yuan");
            Flag("mole","眼下痣",faceId=="yuan");
            Group("耳朵与尾巴");
            Options("earShape","耳型",["cat","wolf"],["猫耳","狼耳"],Feature("earShape"));
            Options("innerEar","内耳样式",
                ["plain","wolf","coffee","firefly","mint","robin","ranger","pink","xiao","wanderer","trailblazer"],
                ["基础","蓝紫双色","深色渐变","青绿渐变","薄荷渐变","粉白渐变","灰红双色","粉色双线","尖角","尖角折线","描边"],Feature("innerEar"));
            var tail=new ComboBox{ItemsSource=new[]{"猫尾","蓬松狼尾"},SelectedIndex=Read("brushTail")=="true"?1:0};
            tail.SelectionChanged+=(_,_)=>{if(tail.SelectedIndex>=0)Set("brushTail",tail.SelectedIndex==1);};
            Row("brushTail","尾型",tail);
            if(Read("whiteTip")=="true")Options("tipStyle","浅色尾尖样式",["pale","angular","short"],["浅色斜纹","花纹色斜纹","花纹色短尾尖"],Feature("tipStyle"));
            Group("毛色与花纹");
            Paint("furColor","毛色");Paint("outlineColor","描边颜色");
            Options("pattern","花纹",["plain","tabby","spots","mask"],["纯色","条纹","斑点","面罩"],"plain");
            string pattern=Read("pattern","plain");
            string kind=Read("stripeStyle",faceId=="wolf"?"fine":"wide");
            if(pattern=="tabby")Options("stripeStyle","条纹类型",["wide","fine"],["宽条纹","细条纹"],kind);
            Paint("markColor","花纹颜色");
            Options("detailStyle","细节线条",["auto","gray"],["自动","浅灰"],Feature("detailStyle"));
            if(pattern=="tabby"&&kind=="fine")Paint("stripeTipColor","尾尖颜色");
            else if(Read("indigoTail")=="true")Paint("stripeTipColor","渐变尾尖颜色");
            Group("胸前与四肢");
            Options("chestStyle","胸前花纹",["none","oval"],["无","椭圆"],Feature("chestStyle"));
            if(Feature("chestStyle")=="oval")Paint("chestColor","胸前颜色");
            Options("pawStyle","爪部花纹",["none","tint","sock","striped"],["无","爪尖","短袜","条纹短袜"],PawStyle());
            if(PawStyle()!="none")Paint("pawColor","爪部颜色");
            var pads=Ui.Switch(Read("pads")=="true");
            pads.Click+=(_,_)=>Set("pads",pads.IsChecked==true);
            Row("pads","露出肉垫",pads);
            if(pads.IsChecked==true){Paint("padColor","肉垫颜色");}
            if(Read("wrapPaw")=="true"||Read("wrapTail")=="true"){Group("绷带");Paint("wrapColor","绷带颜色");}
            return panel;
        }
        Group("眼睛");
        var eyePanel=panel;
        panel.Children.Add(Beside(Ui.Text("基础眼型",12),reset("eyeStyle","基础眼型")));
        var eyes=new WrapPanel();
        Presets(panel,"eyes",form,pack,borrow,rebuild,eyes);
        var idle=pack.Modes.Values.OrderByDescending(x=>x.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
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
            var image=new Image{Height=32,Source=EyeCloseup(idle.WithEyes(null),System.Text.Json.JsonSerializer.SerializeToElement(trial),pack)};
            var tile=Ui.PreviewTile(image,title,72,()=>Set("eyeStyle",style));
            tile.MinWidth=0;tile.Margin=new Thickness(1);tile.Padding=new Thickness(2);
            styles[style]=tile;eyes.Children.Add(tile);
        }
        SelectEyes();
        string eye=Read("eyeStyle",Read("faceStyle"));
        Paint("eyeLineColor","眼线颜色");
        if(eye=="ring")Paint("irisColor","眼底颜色");
        else if(eye=="wolf")
        {
            Paint("eyeRimColor","眼框颜色");Paint("pupilColor","主体颜色");Paint("irisColor","下部颜色");
        }
        else if(eye!="yuan")
        {
            bool split=eye is "" or "nuomi" or "yue" or "snow";
            string effect=Read("eyeFill",Read("gradientEyes")=="true"?Read("still")=="芝麻酥"?"split":"gradient":"solid");
            if(effect=="split"&&!split)effect="solid";
            Options("eyeFill","虹膜填充",split?["solid","gradient","split"]:["solid","gradient"],
                split?["纯色","渐变","下部分色"]:["纯色","渐变"],effect);
            if(effect!="solid")Paint("irisTop","上部颜色");
            Paint("irisColor",effect=="solid"?"虹膜颜色":"下部颜色");
            Paint("pupilColor",eye=="bicolor"?"上眼睑颜色":"瞳孔颜色");
            if(eye is "nuomi" or "yue" or "amber" or "indigo" or "storybook")Paint("eyeAccentColor",eye is "nuomi" or "yue"?"眼下缘颜色":"眼角颜色");
        }
        if(eye is not ("" or "yuan" or "ring" or "indigo" or "storybook"))Paint("highlightColor","高光颜色");
        Group("嘴巴");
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
