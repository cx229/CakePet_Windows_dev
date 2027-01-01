using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class Launcher
{
    private void OpenAboutPage()
    {
        Ui.SetArea(Ui.Area.Home);
        var body=new StackPanel{MaxWidth=808,Margin=new Thickness(12,0,12,16)};
        var brand=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        brand.Children.Add(CakeArt.Mark());
        var words=new StackPanel{Margin=new Thickness(16,0,0,0)};
        var name=Ui.Text("CakePet",30);name.FontWeight=FontWeights.Bold;
        words.Children.Add(name);words.Children.Add(Ui.Text("让小伙伴住进你的桌面",13));
        brand.Children.Add(words);
        body.Children.Add(new Border{Background=CakeArt.Wash("Apricot","Sky"),CornerRadius=new CornerRadius(22),
            Padding=new Thickness(12,20,12,20),Child=new Grid{Children={CakeArt.Sparkles(),brand}}});
        void Title(string title)
        {
            var label=Ui.Text(title,16);label.FontWeight=FontWeights.SemiBold;label.Margin=new Thickness(4,17,0,8);
            body.Children.Add(label);
        }
        Button Link(string text,string url)=>Ui.Light(text+"  ↗",()=>Safe(()=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true})));
        const string project="https://github.com/cx229/CakePet_Windows";
        var author=Ui.Pair(Ui.Caption("软件开发 · 初心丶CX","Windows  /  Android"),Link("项目主页",project));
        author.Margin=new Thickness(8,12,0,0);body.Children.Add(author);
        Title("内置角色与创作者");
        var strip=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};
        foreach(string skin in CatTemplates.Names)
        {
            var card=new StackPanel();
            var image=new Image{Height=65,Stretch=Stretch.Uniform,Margin=new Thickness(2)};
            using var stream=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.Still."+skin);
            if(stream!=null)
            {
                var source=new BitmapImage();source.BeginInit();source.CacheOption=BitmapCacheOption.OnLoad;
                source.DecodePixelWidth=144;source.StreamSource=stream;source.EndInit();source.Freeze();image.Source=source;
            }
            card.Children.Add(image);
            string creator=skin switch{"白酥" or "芝麻酥" or "雪花酥"=>"兰源","元咪" or "糯米团" or "狼咪" or "咖啡喵" or "萤绒绒" or "月咪" or "腾咪" or "薄荷猫" or "谐乐小喵" or "不死途" or "焦糖糕" or "冰糕"=>"初心丶CX",_=>""};
            var title=Ui.CompactText(CatProfiles.Display(skin),14);title.TextAlignment=TextAlignment.Center;card.Children.Add(title);
            var by=Ui.CompactText(creator,12,true);by.TextAlignment=TextAlignment.Center;card.Children.Add(by);
            strip.Children.Add(new Border{Background=Ui.Brush("Surface"),CornerRadius=new CornerRadius(16),
                Padding=new Thickness(2,4,2,9),Margin=new Thickness(3),Child=card});
        }
        body.Children.Add(strip);
        Title("特别感谢");
        var credits=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        void Credit(string title,string note,string color,Button? link=null)
        {
            var panel=new StackPanel();
            var label=Ui.Text(title,15);label.FontWeight=FontWeights.SemiBold;
            panel.Children.Add(label);
            var detail=Ui.Text(note,13);detail.Margin=new Thickness(0,6,0,0);panel.Children.Add(detail);
            if(link!=null){link.HorizontalAlignment=HorizontalAlignment.Left;link.Margin=new Thickness(0,7,0,0);panel.Children.Add(link);}
            credits.Children.Add(new Border{Background=Ui.Brush(color),Padding=new Thickness(16,12,16,12),CornerRadius=new CornerRadius(17),Margin=new Thickness(3),Child=panel});
        }
        Credit("芝麻球促销（_半江离）","感谢提供部分原始图片素材及角色体型参考。","Apricot");
        Credit("Shimeji（Kilkakon）","感谢为部分桌宠交互和物理逻辑提供参考。","Sky",
            Link("查看 Shimeji","https://github.com/Kilkakon/Shimeji"));
        body.Children.Add(credits);
        var note=Ui.Text("白酥为基础模板，其他内置形象的角色灵感来自《崩坏：星穹铁道》。相关角色与素材权利归各自权利人所有。",12,true);
        note.Margin=new Thickness(6,8,6,0);body.Children.Add(note);
        Title("版本与反馈");
        string sha=typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(x=>x.Key=="CakePetCommit")?.Value??"";
        string revision=sha.Length>=8?sha[..8]:"本地";
        string material=BundledSource();
        var info=new StackPanel();
        info.Children.Add(Ui.Pair(Ui.Caption("Windows  ·  "+Version,"代码版本 "+revision+"    内置素材版本 "+material),
            Ui.Light("复制版本",()=>Safe(()=>{Clipboard.SetText($"CakePet Windows {Version} · {revision} · 内置素材 {material}");Notice.Toast("已复制版本信息");}))));
        var links=new WrapPanel();
        links.Children.Add(Link("更新记录",project+"/releases"));links.Children.Add(Link("问题反馈",project+"/issues"));
        info.Children.Add(links);body.Children.Add(Ui.Card(info));
        navigationHost.Content=LauncherSubPage("关于",new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},BackHome);
    }
}
