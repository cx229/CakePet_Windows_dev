using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static readonly string[] FoodArtIds=["","白酥","芝麻酥","milk","糯米团","雪花酥","狼咪","咖啡喵","萤绒绒"];
    private static readonly string[] FoodArtLabels=FoodArtIds.Select(CatProfiles.Prop).ToArray();
    private StackPanel CatPalette(StackPanel panel,StackPanel face,JsonObject form,Action<string> update,RolePackage pack,Action<string>? inherit,bool facial,Action rebuild,Func<string,Button> actions)
    {
        panel.Children.Clear();
        var root=facial?face:panel;
        void Group(string title)=>panel=FoldGroup(root,title);
        void Indent(){var inner=new StackPanel{Margin=new Thickness(18,0,0,0)};panel.Children.Add(inner);panel=inner;}
        var baseline=SessionLibrary().Original(AppearanceLibrary.Name(form));
        string Read(string key,string fallback="")=>form[key]?.ToString()??fallback;
        string Fallback(string key)=>key switch{
            "eyeRimColor"=>"8F80A3",
            "highlightColor" when Read("eyeStyle",Read("faceStyle"))=="wolf"=>"72C7E1",
            _=>CatTemplates.Default(key,key=="mouthColor"?(form["preset"]??form["still"])?.ToString():null)};
        void Set(string key,JsonNode value)
        {
            form[key]=value;form.Remove("preset");update(key);rebuild();
        }
        void Row(string key,string label,FrameworkElement control)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,Children={control,actions(key)}};
            panel.Children.Add(Ui.Pair(Ui.Caption(label),row));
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
                form.Remove("preset");
                Display();update(key);
            });
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={sample,code}};
            var reset=Ui.Light("↺",()=>{
                if(inherit!=null){inherit(key);return;}
                value=baseline[key]?.ToString()?.TrimStart('#')??Fallback(key);
                form[key]=value;Display();update(key);
            });
            reset.ToolTip="恢复"+label;reset.Padding=new Thickness(5,2,5,2);
            Row(key,label,new StackPanel{Orientation=Orientation.Horizontal,Children={button,reset}});
        }
        if(!facial)
        {
            Group("毛色");
            Paint("furColor","毛色");Paint("outlineColor","描边颜色");
            Group("花纹");
            Options("pattern","花纹",["plain","tabby","spots","mask"],["纯色","条纹","斑点","面罩"],"plain");
            string pattern=Read("pattern","plain");
            if(pattern!="plain")
            {
                Indent();
                string kind=Read("stripeStyle",Read("faceStyle")=="wolf"?"fine":"wide");
                if(pattern=="tabby")Options("stripeStyle","条纹类型",["wide","fine"],["宽条纹","细条纹"],kind);
                Paint("markColor","花纹颜色");
                if(pattern=="tabby"&&kind=="fine")Paint("stripeTipColor","尾尖与爪尖颜色");
            }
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
        Row("eyeStyle","基础眼型",new Border());
        var eyes=new WrapPanel();panel.Children.Add(eyes);
        var idle=pack.Modes.Values.OrderByDescending(x=>x.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
        var styles=new Dictionary<string,Button>();
        void SelectEyes()
        {
            var style=(form["eyeStyle"]??form["faceStyle"])?.ToString()??"";
            foreach(var (id,b) in styles)Ui.SelectTile(b,id==style);
        }
        if(idle!=null)
        foreach(var (style,title) in new[]{("","圆眼"),("yuan","弯弯眼"),("nuomi","红边眼"),("yue","双红边眼"),("snow","水光眼"),("wolf","平顶眼"),("coffee","椭圆眼"),("firefly","萤光眼")})
        {
            var trial=AppearanceLibrary.Snapshot(form);trial["eyeStyle"]=style;
            trial["visor"]=false;trial["shades"]=false;trial.Remove("attachments");
            var image=new Image{Height=42,Source=EyeCloseup(idle.WithEyes(null),System.Text.Json.JsonSerializer.SerializeToElement(trial),pack)};
            var tile=Ui.PreviewTile(image,title,88,()=>Set("eyeStyle",style));
            styles[style]=tile;eyes.Children.Add(tile);
        }
        SelectEyes();
        string eye=Read("eyeStyle",Read("faceStyle"));
        if(eye=="wolf")
        {
            Paint("eyeRimColor","眼框颜色");Paint("pupilColor","主体颜色");Paint("irisColor","下部颜色");
        }
        else if(eye=="yuan")Paint("pupilColor","眼线颜色");
        else
        {
            bool split=eye is not ("coffee" or "firefly");
            string effect=Read("eyeFill",Read("gradientEyes")=="true"?Read("still")=="芝麻酥"?"split":"gradient":"solid");
            if(effect=="split"&&!split)effect="solid";
            Options("eyeFill","虹膜填充",split?["solid","gradient","split"]:["solid","gradient"],
                split?["纯色","渐变","下部分色"]:["纯色","渐变"],effect);
            var container=panel;Indent();
            if(effect!="solid")Paint("irisTop","上部颜色");
            Paint("irisColor",effect=="solid"?"虹膜颜色":"下部颜色");
            panel=container;
            Paint("pupilColor","瞳孔颜色");
        }
        if(eye is "nuomi" or "yue" or "coffee" or "firefly" or "snow" or "wolf")Paint("highlightColor","高光颜色");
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
