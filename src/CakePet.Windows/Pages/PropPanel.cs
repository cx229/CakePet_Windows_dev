using System.Text.Json;
using System.IO;
using System.Windows.Media.Imaging;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CakePet.Core;
using CakePet.Windows.CursorRig;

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
        bool enlarged=size>200;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(enlarged?20:40)};
        int side=size*2;
        var pixels=new byte[side*side*4];
        var surface=new WriteableBitmap(side,side,96,96,PixelFormats.Pbgra32,null);
        bool busy=false;
        int generation=0;
        AnimationCursor? cursor=null;
        var track=new CatTransition();
        long last=0;
        string mode=foodMode,current="";
        async void Render(bool restart)
        {
            if(restart)generation++;
            if(busy)return;
            int request=generation;
            busy=true;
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
                void Draw()=>CatSurface.Draw(sample,look,side,1,pack:pack,useTrack:false,destination:pixels);
                if(enlarged&&!HasNestedClip(look))await Task.Run(Draw);
                else Draw();
                if(request!=generation||!body.IsVisible)return;
                surface.WritePixels(new Int32Rect(0,0,side,side),pixels,side*4,0);
                if(image.Source!=surface)image.Source=surface;
                error.Text="";
                if(cursor.Mode.Frames.Count==1&&mode==foodMode)timer.Stop();
                else if(body.IsVisible)timer.Start();
            }
            catch(Exception ex){
                if(request==generation){timer.Stop();image.Source=null;error.Text="当前道具无法预览";}
                System.Diagnostics.Trace.TraceError(ex.ToString());
            }
            finally{
                busy=false;
                if(request!=generation&&body.IsVisible&&body.IsLoaded)Render(true);
            }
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
        void Stop(){generation++;timer.Stop();}
        body.IsVisibleChanged+=(_,_)=>{if(body.IsVisible)Select(mode);else Stop();};
        body.Unloaded+=(_,_)=>Stop();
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
        var caption=Ui.Text("角色食物",12);
        caption.FontWeight=FontWeights.SemiBold;caption.VerticalAlignment=VerticalAlignment.Center;
        caption.ToolTip=role!=null?"可多选。保存形象后仅当前角色使用。":"可多选。为素材包设置默认食物。";
        var tools=new StackPanel{Orientation=Orientation.Horizontal};
        var mode=pack.Candidates("feed/food").Prepend("食物").FirstOrDefault(id=>
            pack.Modes.TryGetValue(id,out var m)&&m.Frames.Count>0&&pack.CatAt(m.Frames[0])?.Has("food")==true);
        header.Children.Add(Ui.Pair(caption,tools));
        if(mode==null){body.Children.Add(Ui.Text("此素材包没有骨骼食物。",13,true));return;}
        var pose=pack.CatAt(pack.Modes[mode].Frames[0])!;
        var selected=pack.SelectedFoods().ToList();
        string value=CatTemplates.Food(AppearanceLayers.Freeze(data));
        if(!CatTemplates.IsFoodArt(value)&&pack.Picture(value)==null)value="白酥";
        if(selected.Count==0)selected.Add(value);
        if(!selected.Contains(value))value=selected[0];
        void SaveList()
        {
            data["foodChoices"]=StringNodes(selected);
            data["foodChoice"]=selected.Contains(value)?value:selected[0];
            record();
        }
        void RestoreFood()
        {
            data.Remove("foodChoices");data.Remove("foodChoice");record();
            body.Children.Clear();header.Children.Clear();PropPanel(body,header,data,record);
        }
        void Import(bool local)
        {
            string? path;
            if(local)
            {
                var file=new Microsoft.Win32.OpenFileDialog{Title="添加角色食物",Filter="图片|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif"};
                if(file.ShowDialog()!=true)return;
                path=file.FileName;
            }
            else
            {
                EnsureFiles();
                var picked=PickResources("图片",Array.Empty<string>(),false);
                if(picked==null||picked.Count==0)return;
                path=editor.ResourcePath(picked[0]);
            }
            var item=ImportFood(path,local);
            if(item==null)return;
            (editor.Document["foodImages"]??=new JsonArray()).AsArray().Add(item);
            value=item["id"]!.ToString();selected.Add(value);SaveList();
            body.Children.Clear();header.Children.Clear();PropPanel(body,header,data,record);
        }
        var add=Ui.Light("＋",()=>{});
        add.ToolTip="添加食物";add.ContextMenu=new ContextMenu{PlacementTarget=add};
        foreach(var (title,local) in new[]{("从电脑上传",true),("从素材包选择",false)})
        {
            var item=new MenuItem{Header=title};
            item.Click+=(_,_)=>Safe(()=>Import(local));add.ContextMenu.Items.Add(item);
        }
        var borrow=new MenuItem{Header="从其他素材包借用…"};
        borrow.Click+=(_,_)=>Safe(()=>PickPart("food",(source,part)=>{
            EnsureFiles();
            var entry=new JsonObject{["foodChoice"]=part.Id};
            PackageAssets.CopyFoodChoices(entry,source,editor);
            PackageAssets.Credit(data,source.Document,part.Kind,part.Id);
            value=entry["foodChoice"]!.ToString();
            if(!selected.Contains(value))selected.Add(value);
            SaveList();body.Children.Clear();header.Children.Clear();PropPanel(body,header,data,record);
        }));
        add.ContextMenu.Items.Add(borrow);
        var restore=new MenuItem{Header="恢复角色食物"};
        restore.Click+=(_,_)=>RestoreFood();
        add.ContextMenu.Items.Add(restore);
        add.ContextMenu.Opened+=(_,_)=>restore.Visibility=data["foodChoices"]!=null||data["foodChoice"]!=null
            ?Visibility.Visible:Visibility.Collapsed;
        add.Click+=(_,_)=>add.ContextMenu.IsOpen=true;
        var old=BeforeEdit(data) as JsonObject;
        string[] foodFields=["foodChoice","foodChoices"];
        tools.Children.Add(ItemReset("角色食物",()=>foodFields.Any(k=>DifferentField(data,old,k)),()=>{
            foreach(string k in foodFields)PutBack(data,old,k);
            record();body.Children.Clear();header.Children.Clear();PropPanel(body,header,data,record);
        }));
        tools.Children.Add(add);if(role!=null)tools.Children.Add(Ui.Light("投食设置 ›",OpenFeedSettings));
        var small=PropStage(pack,mode,()=>value,110,out var redraw);
        body.Children.Add(small);
        var count=Ui.Text("",12,true);count.ToolTip=caption.ToolTip;
        body.Children.Add(Ui.Pair(count,Ui.Light("放大预览",()=>{
            var d=EditorDialog("互动预览 · "+pack.FoodLabel(value),460,460);d.Compact=true;
            var content=PropStage(pack,mode,()=>value,300,out _);content.Margin=new Thickness(14);
            d.Content=content;
            small.Visibility=Visibility.Hidden;
            try{d.ShowDialog();}finally{small.Visibility=Visibility.Visible;}
        })));
        var grid=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};body.Children.Add(grid);
        var tiles=new Dictionary<string,Button>();
        void Sync()
        {
            count.Text=$"已选 {selected.Count} 种";
            foreach(var (id,b) in tiles)Ui.SelectTile(b,selected.Contains(id));
        }
        foreach(string art in FoodArtIds.Skip(1).Concat(pack.FoodPictures.Select(p=>p.Id)))
        {
            var image=new Image{Height=38,Source=PropImage(pack,pose,art)};
            var tile=Ui.PreviewTile(image,pack.FoodLabel(art),78,()=>{
                value=art;redraw();
                if(selected.Contains(art)&&selected.Count==1){Notice.Toast("至少保留一种食物");return;}
                if(!selected.Remove(art))selected.Add(art);
                Sync();SaveList();
            });
            tile.MinWidth=0;tile.Margin=new Thickness(2);tile.Padding=new Thickness(2);
            tiles[art]=tile;grid.Children.Add(tile);
        }
        Sync();
    }

    private JsonObject? ImportFood(string path,bool local)
    {
        using var file=File.OpenRead(path);
        var meta=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand).Frames[0];
        if(meta.PixelWidth<=0||meta.PixelHeight<=0||(long)meta.PixelWidth*meta.PixelHeight>36000000)
            throw new InvalidDataException("图片尺寸无效或过大");
        using var pixels=File.OpenRead(path);
        var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
        bitmap.StreamSource=pixels;
        if(Math.Max(meta.PixelWidth,meta.PixelHeight)>512)
        {
            if(meta.PixelWidth>=meta.PixelHeight)bitmap.DecodePixelWidth=512;else bitmap.DecodePixelHeight=512;
        }
        bitmap.EndInit();bitmap.Freeze();
        var dialog=EditorDialog("添加角色食物",394,490);
        var panel=new StackPanel{Margin=new Thickness(16)};
        var name=new TextBox{Text=Path.GetFileNameWithoutExtension(path),MaxLength=32};
        panel.Children.Add(Ui.Pair(Ui.Text("名称",13),name,215));
        var angle=new RotateTransform();
        var scale=new ScaleTransform();
        var preview=new Image{Width=106,Height=106,Source=bitmap,RenderTransformOrigin=new System.Windows.Point(.5,.5),
            RenderTransform=new TransformGroup{Children={scale,angle}}};
        panel.Children.Add(new Grid{Height=212,ClipToBounds=true,Children={preview}});
        Slider Control(string title,double min,double max,double initial)
        {
            var slider=new Slider{Minimum=min,Maximum=max,Value=initial,TickFrequency=1,IsSnapToTickEnabled=true};
            var label=Ui.Text(title+" "+initial,12);
            slider.ValueChanged+=(_,_)=>label.Text=title+" "+slider.Value;
            panel.Children.Add(Ui.Pair(label,slider,206));return slider;
        }
        var size=Control("大小 %",40,150,100);var rotation=Control("旋转 °",-180,180,0);
        size.ValueChanged+=(_,_)=>scale.ScaleX=scale.ScaleY=size.Value/100;
        rotation.ValueChanged+=(_,_)=>angle.Angle=rotation.Value;
        DialogBody(dialog,panel,()=>{if(string.IsNullOrWhiteSpace(name.Text)){name.Focus();return;}dialog.DialogResult=true;});
        if(dialog.ShowDialog()!=true)return null;
        EnsureFiles();
        string res;
        if(!local&&Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase)&&Math.Max(meta.PixelWidth,meta.PixelHeight)<=512)
            res=Path.GetRelativePath(editor.Root,path).Replace((char)92,'/');
        else
        {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream=new MemoryStream();encoder.Save(stream);
            var bytes=stream.ToArray();var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
            var temp=Directory.CreateTempSubdirectory("CakePet-Food-");
            try
            {
                var source=Path.Combine(temp.FullName,key+".png");
                File.WriteAllBytes(source,bytes);res=editor.CopyImageFile(source,"角色食物");
            }
            finally{temp.Delete(true);}
        }
        return new JsonObject{["id"]="custom-"+Guid.NewGuid().ToString("N"),["name"]=name.Text.Trim(),
            ["res"]=res,["scale"]=size.Value/100,["angle"]=rotation.Value};
    }
}
