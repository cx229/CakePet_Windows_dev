using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static readonly string[] FoodArtIds=["","白酥","芝麻酥","milk","糯米团","雪花酥","狼咪","咖啡喵","萤绒绒","薄荷猫","谐乐小喵","不死途","焦糖糕","冰糕"];
    private static readonly string[] FoodArtLabels=FoodArtIds.Select(CatProfiles.Prop).ToArray();
    private StackPanel CatPalette(StackPanel panel,StackPanel face,JsonObject form,Action<string> update,RolePackage pack,bool facial,Action rebuild,Func<string,string,Button> reset)
    {
        panel.Children.Clear();
        var root=facial?face:panel;
        void Group(string title)=>panel=FoldGroup(root,title);
        void Indent(){var inner=new StackPanel{Margin=new Thickness(18,0,0,0)};panel.Children.Add(inner);panel=inner;}
        string Read(string key,string fallback="")=>form[key]?.ToString()??fallback;
        string Fallback(string key)=>key switch{
            "eyeLineColor"=>Read("outlineColor","040507").TrimStart('#'),
            "eyeAccentColor"=>Read("markColor","C6CCD6").TrimStart('#'),
            "eyeRimColor"=>"8F80A3",
            "highlightColor" when Read("eyeStyle",Read("faceStyle"))=="crimson"=>"FFF2E6",
            "highlightColor" when Read("eyeStyle",Read("faceStyle"))=="wolf"=>"72C7E1",
            _=>CatTemplates.Default(key,key=="mouthColor"?(form["preset"]??form["still"])?.ToString():null)};
        void Set(string key,JsonNode value)
        {
            if(key=="faceStyle"&&form["eyeStyle"]==null)
            {
                form["eyeStyle"]=Read("faceStyle");
                update("eyeStyle");
            }
            form[key]=value;update(key);rebuild();
        }
        void Row(string key,string label,FrameworkElement control)
        {
            panel.Children.Add(Ui.Pair(Ui.Caption(label),Beside(control,reset(key,label))));
        }
        void Options(string key,string label,string[] ids,string[] titles,string initial)
        {
            var list=new ComboBox{ItemsSource=titles,SelectedIndex=Math.Max(0,Array.IndexOf(ids,Read(key,initial))),MinWidth=116,ToolTip=label};
            list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex>=0)Set(key,ids[list.SelectedIndex]);};
            Row(key,label,list);
        }
        void Paint(string key,string label)
        {
            var value=form[key]?.ToString()?.TrimStart('#')??"";
            if(value.Length!=6||!uint.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))
                value=Fallback(key);
            var sample=new Border{Width=28,Height=18,CornerRadius=new CornerRadius(4),BorderBrush=Ui.Brush("Ink"),BorderThickness=new Thickness(.5)};
            var code=Ui.Text("",12);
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
            });
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={sample,code}};
            Row(key,label,button);
        }
        if(!facial)
        {
            Group("脸型与皮套");
            Options("faceStyle","皮套样式",
                ["","yuan","nuomi","snow","wolf","coffee","firefly","yue","teng","mint","robin","ranger","caramel","march","xiao","wanderer","klein","trailblazer"],
                ["基础","元咪","糯米团","雪花酥","游戏糕手","墨镜猫咪","萤绒绒","饮月咪","腾荒咪","薄荷猫","谐乐小喵","不死喵","焦糖糕","冰糕","魈","流浪者、童话猫","克猫猫","开拓者"],"");
            Group("毛色");
            Paint("furColor","毛色");Paint("outlineColor","描边颜色");
            Group("花纹");
            Options("pattern","花纹",["plain","tabby","spots","mask"],["纯色","条纹","斑点","面罩"],"plain");
            string pattern=Read("pattern","plain");
            if(pattern!="plain"||Read("faceStyle") is "yuan" or "coffee" or "firefly" or "mint" or "robin" or "ranger" or "caramel" or "march" or "xiao" or "wanderer" or "trailblazer"||
               Read("jadeStreak")=="true"||Read("glowTail")=="true"||Read("lilacTail")=="true")
            {
                Indent();
                string kind=Read("stripeStyle",Read("faceStyle")=="wolf"?"fine":"wide");
                if(pattern=="tabby")Options("stripeStyle","条纹类型",["wide","fine"],["宽条纹","细条纹"],kind);
                Paint("markColor",Read("faceStyle")=="trailblazer"&&pattern=="plain"?"内耳颜色":"花纹颜色");
                if(pattern=="tabby"&&kind=="fine")Paint("stripeTipColor","尾尖与爪尖颜色");
            }
            if(Read("indigoTail")=="true"&&!(pattern=="tabby"&&Read("stripeStyle",Read("faceStyle")=="wolf"?"fine":"wide")=="fine"))Paint("stripeTipColor","渐变尾尖颜色");
            Group("肉垫");
            var pads=Ui.Switch(Read("pads")=="true");
            pads.Click+=(_,_)=>Set("pads",pads.IsChecked==true);
            Row("pads","露出肉垫",pads);
            if(pads.IsChecked==true){Indent();Paint("padColor","肉垫颜色");}
            if(Read("wrapPaw")=="true"||Read("wrapTail")=="true"){Group("绷带");Paint("wrapColor","绷带颜色");}
            return panel;
        }
        Group("眼睛");
        var eyePanel=panel;
        panel.Children.Add(Ui.Pair(Ui.Caption("基础眼型"),reset("eyeStyle","基础眼型")));
        var eyes=new WrapPanel();panel.Children.Add(eyes);
        var idle=pack.Modes.Values.OrderByDescending(x=>x.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
        var styles=new Dictionary<string,Button>();
        void SelectEyes()
        {
            var style=(form["eyeStyle"]??form["faceStyle"])?.ToString()??"";
            foreach(var (id,b) in styles)Ui.SelectTile(b,id==style);
        }
        if(idle!=null)
        foreach(var (style,title) in new[]{("","圆眼"),("yuan","弯弯眼"),("nuomi","红边眼"),("yue","双红边眼"),("snow","水光眼"),("wolf","平顶眼"),("coffee","椭圆眼"),("firefly","萤光眼"),("bicolor","双色半睁眼"),("song","歌羽眼"),("ranger","暮红眼"),("crimson","绯夜眼"),("marchStar","冰晶星瞳"),("amber","琥珀眼"),("indigo","靛紫斜眼"),("storybook","童话圆眼"),("ring","圆环眼"),("stelle","星·翘睫眼"),("caelus","穹·斜圆眼")})
        {
            var trial=AppearanceLibrary.Snapshot(form);trial["eyeStyle"]=style;
            trial["visor"]=false;trial["shades"]=false;trial["starPatch"]=false;trial.Remove("attachments");
            var image=new Image{Height=42,Source=EyeCloseup(idle.WithEyes(null),System.Text.Json.JsonSerializer.SerializeToElement(trial),pack)};
            var tile=Ui.PreviewTile(image,title,88,()=>Set("eyeStyle",style));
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
            var container=panel;Indent();
            if(effect!="solid")Paint("irisTop","上部颜色");
            Paint("irisColor",effect=="solid"?"虹膜颜色":"下部颜色");
            panel=container;
            Paint("pupilColor",eye=="bicolor"?"上眼睑颜色":"瞳孔颜色");
            if(eye is "nuomi" or "yue" or "amber" or "indigo" or "storybook")Paint("eyeAccentColor",eye is "nuomi" or "yue"?"眼下缘颜色":"眼角颜色");
        }
        if(eye is not ("" or "yuan" or "ring" or "indigo" or "storybook"))Paint("highlightColor","高光颜色");
        Group("嘴巴");Paint("mouthColor","嘴内颜色");
        return eyePanel;
    }

    private readonly Dictionary<string,bool> foldState=new();
    private StackPanel FoldGroup(Panel parent,string title,FrameworkElement? extra=null)
    {
        var body=new StackPanel{Margin=new Thickness(4,5,2,3)};
        var group=new Expander{Header=Ui.Text(title,13,true),Content=body,IsExpanded=foldState.GetValueOrDefault(title,true)};
        group.Expanded+=(_,e)=>{if(e.OriginalSource==group)foldState[title]=true;};
        group.Collapsed+=(_,e)=>{if(e.OriginalSource==group)foldState[title]=false;};
        var grid=new Grid{Children={group}};
        if(extra!=null){extra.Margin=new Thickness(0,1,31,0);extra.VerticalAlignment=VerticalAlignment.Top;extra.HorizontalAlignment=HorizontalAlignment.Right;grid.Children.Add(extra);}
        var card=Ui.Card(grid);card.Background=Ui.Brush("Tile");card.Padding=new Thickness(6);parent.Children.Add(card);
        return body;
    }
}
