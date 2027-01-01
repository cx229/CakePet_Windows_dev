using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private const int PropTab=5;
    private static int ArtIndex(string? art)=>Math.Max(0,Array.IndexOf(FoodArtIds,art));
    internal static string ArtName(string? art)=>FoodArtLabels[ArtIndex(art)];
    internal static string DefaultArt(RolePackage pack,CatPose pose)=>
        CatTemplates.Food(pose.FrameLook.ValueKind==JsonValueKind.Object?pose.FrameLook:pack.Appearance);
    internal static ImageSource PropImage(RolePackage pack,CatPose pose,string art)=>
        DrawCat(pose.WithMeal(art),pack.Appearance,pack,144);

    private static WrapPanel PropChoices(RolePackage pack,CatPose pose,string? initial,string defaultLabel,
        string defaultArt,Action<string> changed)
    {
        var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        var buttons=new List<Button>();
        for(int i=0;i<FoodArtIds.Length;i++)
        {
            int index=i;
            var image=new Image{Height=48,Source=PropImage(pack,pose,i==0?defaultArt:FoodArtIds[i])};
            var b=Ui.PreviewTile(image,i==0?defaultLabel:FoodArtLabels[i],92,()=>{
                foreach(var button in buttons)Ui.SelectTile(button,button==buttons[index]);
                changed(FoodArtIds[index]);
            });
            Ui.SelectTile(b,i==ArtIndex(initial));buttons.Add(b);row.Children.Add(b);
        }
        return row;
    }

    // A local cursor owns all preview state. It never selects a clip in the main timeline.
    private static FrameworkElement PropStage(RolePackage pack,string foodMode,Func<string> art,int size,out Action refresh)
    {
        var body=new StackPanel();
        var image=new Image{Height=size,Stretch=Stretch.Uniform};
        var error=Ui.Text("",12,true);
        var choices=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        var stage=new Border{Background=CakeArt.Wash("StageStart","StageEnd"),CornerRadius=new CornerRadius(16),
            Child=new Grid{Children={image,error}},Margin=new Thickness(0,4,0,5)};
        body.Children.Add(stage);body.Children.Add(choices);
        var buttons=new Dictionary<string,Button>();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        AnimationCursor? cursor=null;
        var track=new CatTransition();
        long last=0;
        string mode=foodMode,current="";
        void Render(bool restart)
        {
            try
            {
                long now=Environment.TickCount64;
                var value=art();
                if(!restart&&cursor!=null)cursor.Advance(Math.Clamp(now-last,0,100));
                if(restart||cursor==null||cursor.Ended||cursor.Mode.Id!=mode||current!=value)
                {
                    current=value;
                    cursor=new AnimationCursor(pack,mode,new Random(1)){Meal=new ConsumedFood(Guid.Empty,value)};
                    track=new();
                }
                last=now;
                var sample=track.Sample(pack,cursor,now);
                if(sample==null)throw new InvalidOperationException();
                if(sample.Has("food"))sample=sample.WithMeal(current);
                var look=sample.FrameLook.ValueKind==JsonValueKind.Object?sample.FrameLook:pack.Appearance;
                image.Source=DrawCat(sample,look,pack,size*2);
                error.Text="";
                if(cursor.Mode.Frames.Count==1&&mode==foodMode)timer.Stop();
                else if(body.IsVisible)timer.Start();
            }
            catch(Exception ex){timer.Stop();image.Source=null;error.Text="当前道具无法预览";System.Diagnostics.Trace.TraceError(ex.ToString());}
        }
        void Select(string id)
        {
            mode=id;
            foreach(var (key,b) in buttons)Ui.SelectTile(b,key==id);
            Render(true);
        }
        foreach(var (id,label) in new[]{(foodMode,"道具展示"),("投食","普通投食"),("投食-探头","探头投食")})
        {
            if(!pack.Modes.TryGetValue(id,out var clip)||clip.Frames.Count==0||pack.CatAt(clip.Frames[0])==null)continue;
            var b=Ui.Light(label,()=>Select(id));b.Padding=new Thickness(9,4,9,4);b.Margin=new Thickness(2);b.FontSize=12;
            choices.Children.Add(b);buttons[id]=b;
        }
        refresh=()=>Render(true);
        timer.Tick+=(_,_)=>Render(false);
        body.IsVisibleChanged+=(_,_)=>{if(body.IsVisible)Select(mode);else timer.Stop();};
        body.Unloaded+=(_,_)=>timer.Stop();
        return body;
    }

    private InlineEditorDialog? feedSettings;
    private void OpenFeedSettings()
    {
        if(role==null||feedSettings!=null||!CommitChanges())return;
        var d=EditorDialog("设置 · 投食",1080,710);
        feedSettings=d;
        try
        {
            Ui.SetArea(Ui.Area.Settings);
            d.Content=role.Settings(editor.Preview(),4,false);
            d.ShowDialog();
        }
        finally{feedSettings=null;Ui.SetArea(Ui.Area.Material);}
    }

    private void PropPanel(StackPanel body,StackPanel header,JsonObject data,Action record)
    {
        var pack=editor.Preview();
        var caption=Ui.Text("食物默认外观",15);
        caption.FontWeight=FontWeights.SemiBold;
        if(role!=null)
            header.Children.Add(Ui.Pair(caption,Ui.Light("投食设置 ›",OpenFeedSettings)));
        else header.Children.Add(caption);
        header.Children.Add(Ui.Text("共用此素材包的角色默认使用这里的外观。可在投食设置中单独更换。",12,true));
        var mode=pack.Candidates("feed/food").Prepend("食物").FirstOrDefault(id=>
            pack.Modes.TryGetValue(id,out var m)&&m.Frames.Count>0&&pack.CatAt(m.Frames[0])?.Has("food")==true);
        if(mode==null){body.Children.Add(Ui.Text("此素材包没有可换外观的食物。",13,true));return;}
        var pose=pack.CatAt(pack.Modes[mode].Frames[0])!;
        var basis=data.DeepClone().AsObject();basis.Remove("foodChoice");
        string fallback=CatTemplates.Food(AppearanceLayers.Freeze(basis));
        string Current()=>CatTemplates.Food(AppearanceLayers.Freeze(data));
        string value=Current();
        var selected=Ui.Text(ArtName(value),13);
        var stage=PropStage(pack,mode,()=>value,136,out var redraw);
        void Refresh()
        {
            selected.Text=ArtName(value);
            redraw();
        }
        body.Children.Add(stage);
        var preview=Ui.Light("放大预览",()=>{
            var d=EditorDialog("互动预览 · "+ArtName(value),460,460);d.Compact=true;
            var content=PropStage(pack,mode,()=>value,300,out _);content.Margin=new Thickness(14);
            d.Content=content;d.ShowDialog();
        });
        body.Children.Add(Ui.Pair(selected,preview));
        body.Children.Add(PropChoices(pack,pose,data["foodChoice"]?.ToString(),"使用形象默认",fallback,choice=>{
            if(choice=="")data.Remove("foodChoice");else data["foodChoice"]=choice;
            value=Current();Refresh();record();
        }));
    }

    internal static void ChooseRoleArt(RolePackage pack,CatPose pose,string? initial,Action<string> apply)
    {
        var d=Notice.Dialog("更换食物外观",450);
        var panel=new StackPanel{Margin=new Thickness(16)};
        string choice=FoodArtIds[ArtIndex(initial)];
        string fallback=DefaultArt(pack,pose);
        panel.Children.Add(Ui.Text("仅对这个角色新生成的食物生效。素材包默认外观为「"+ArtName(fallback)+"」。",13,true));
        panel.Children.Add(PropChoices(pack,pose,choice,"素材包默认",fallback,art=>choice=art));
        DialogBody(d,panel,()=>{apply(choice);d.DialogResult=true;});
        d.ShowDialog();
    }
}
