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
    private void CatPalette(StackPanel panel,StackPanel face,JsonObject form,Action<string> update,RolePackage pack,Action<string>? inherit)
    {
        panel.Children.Clear();
        var outer=panel;
        var root=panel;
        void Group(string title)=>panel=FoldGroup(root,title);
        Group("毛色与花纹");

        var baseline=SessionLibrary().Original(AppearanceLibrary.Name(form));
        var patterns=new[]{"plain","tabby","spots","mask"};
        var choice=new ComboBox{ItemsSource=new[]{"纯色","条纹","斑点","面罩"},SelectedIndex=Math.Max(0,Array.IndexOf(patterns,form["pattern"]?.ToString())),Width=120};
        choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex>=0){form["pattern"]=patterns[choice.SelectedIndex];form.Remove("preset");update("pattern");}};
        panel.Children.Add(Ui.Pair(Ui.Caption("花纹"),choice));
        void Paint(string key,string label)
        {
            var value=form[key]?.ToString()?.TrimStart('#')??"";
            if(value.Length!=6||!uint.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))
                value=CatTemplates.Default(key,key=="mouthColor"?(form["preset"]??form["still"])?.ToString():null);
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
                value=baseline[key]?.ToString()?.TrimStart('#')??CatTemplates.Default(key);
                form[key]=value;Display();update(key);
            });
            reset.ToolTip="恢复"+label;reset.Padding=new Thickness(5,2,5,2);
            panel.Children.Add(Ui.Pair(Ui.Caption(label),new StackPanel{Orientation=Orientation.Horizontal,Children={button,reset}}));
        }
        Paint("furColor","毛色");Paint("markColor","花纹颜色");Paint("outlineColor","描边");
        root=face;
        Group("基础眼型");
        var eyes=new WrapPanel();panel.Children.Add(eyes);
        var idle=pack.Modes.Values.OrderByDescending(x=>x.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
        var styles=new Dictionary<string,Button>();
        void SelectEyes()
        {
            var style=(form["eyeStyle"]??form["faceStyle"])?.ToString()??"";
            foreach(var (id,b) in styles)Ui.SelectTile(b,id==style);
        }
        if(idle!=null)
        foreach(var (style,title) in new[]{("","圆眼"),("yuan","弯弯眼"),("nuomi","红边眼"),("yue","双红边眼"),("snow","水光眼"),("wolf","平顶眼"),("coffee","椭圆眼"),("firefly","萤光眼"),("bicolor","双色半睁眼"),("song","歌羽眼"),("ranger","暮红眼"),("crimson","绯夜眼"),("marchStar","冰晶星瞳")})
        {
            var trial=AppearanceLibrary.Snapshot(form);trial["eyeStyle"]=style;
            trial["visor"]=false;trial["shades"]=false;trial["starPatch"]=false;trial.Remove("attachments");
            var image=new Image{Height=42,Source=EyeCloseup(idle.WithEyes(null),System.Text.Json.JsonSerializer.SerializeToElement(trial),pack)};
            var tile=Ui.PreviewTile(image,title,88,()=>{form["eyeStyle"]=style;SelectEyes();update("eyeStyle");});
            styles[style]=tile;eyes.Children.Add(tile);
        }
        SelectEyes();
        Group("眼睛与嘴");
        Paint("irisColor","眼睛");Paint("pupilColor","瞳孔");Paint("mouthColor","嘴内颜色");
        void Toggle(string key,string label)
        {
            var toggle=Ui.Switch(bool.TryParse(form[key]?.ToString(),out var enabled)&&enabled);
            toggle.Checked+=(_,_)=>{form[key]=true;update(key);};
            toggle.Unchecked+=(_,_)=>{form[key]=false;update(key);};
            panel.Children.Add(Ui.Pair(Ui.Caption(label),toggle));
        }
        Toggle("gradientEyes","眼睛渐变");Paint("irisTop","眼睛上色");
        root=outer;
        Group("肉垫");
        Toggle("pads","露出肉垫");Paint("padColor","肉垫颜色");
        if(form["wrapPaw"]?.ToString()=="true"||form["wrapTail"]?.ToString()=="true")
            Paint("wrapColor","绷带颜色");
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
