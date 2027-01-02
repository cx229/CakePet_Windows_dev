using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CakePet.Core;

namespace CakePet.Windows;

// Render the palette presets against identical motion data.
internal static class CatSheet
{
    // --cat-preview <package> <mode> <output.png>. Top to bottom:
    // Each preset followed by its bones. Two samples per stride key.
    public static void Preview(RolePackage pack,string mode,string output)
    {
        if(mode=="@honey")
        {
            Directory.CreateDirectory(output);
            var form=AppearanceLayers.Freeze(AppearanceLibrary.Builtin("蜂蜜猫"));
            var v12=AppearanceLibrary.Builtin("蜂蜜猫");
            v12.Remove("eyeSize");
            v12["eyeSpacing"]=1.14;
            var baseline=AppearanceLayers.Freeze(v12);
            double minRatio=1,maxRatio=0;
            int frames=0,eyes=0;
            void Save(CatPose pose,string name,bool overlay=false,int size=600)
            {
                var reference=new Dictionary<int,float[]>();
                var target=new Dictionary<int,float[]>();
                var white=CursorRig.CatSurface.Draw(pose,baseline,size,1,overlay,pack,geometry:(id,m,w,h)=>reference[id]=m,useTrack:false);
                var pixels=CursorRig.CatSurface.Draw(pose,form,size,1,overlay,pack,geometry:(id,m,w,h)=>target[id]=m,useTrack:false);
                if(!overlay)
                {
                    foreach(int id in new[]{-2,-1})
                    {
                        if(!reference.TryGetValue(id,out var a)||!target.TryGetValue(id,out var b)||
                            Math.Abs(MathF.Sqrt(b[0]*b[0]+b[1]*b[1])-.95f*MathF.Sqrt(a[0]*a[0]+a[1]*a[1]))>.001f||
                            Math.Abs(MathF.Sqrt(b[2]*b[2]+b[3]*b[3])-.95f*MathF.Sqrt(a[2]*a[2]+a[3]*a[3]))>.001f)
                            throw new InvalidDataException("Eye geometry differs at "+name);
                        eyes++;
                    }
                    static double SpanOf(Dictionary<int,float[]> data)
                    {
                        var x=data[-2][4]-data[-1][4];
                        var y=data[-2][5]-data[-1][5];
                        return Math.Sqrt(x*x+y*y);
                    }
                    double ratio=SpanOf(target)/SpanOf(reference);
                    minRatio=Math.Min(minRatio,ratio); maxRatio=Math.Max(maxRatio,ratio);
                    frames++;
                }
                if(name=="lift-004")
                {
                    File.WriteAllText(Path.Combine(output,"paws.txt"),string.Join(" ",new[]{13,16,19,22}.Select(j=>j+"="+pose.Joint(j).Z)));
                }
                if(name is "sit-000" or "sit-064" or "walk-004" or "lift-004" or "eat-021" or "eat-023")
                {
                    var original=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,white,size*4);
                    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(original));
                    using var referenceFile=File.Create(Path.Combine(output,"white-"+name+".png"));
                    encoder.Save(referenceFile);
                }
                var bmp=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,pixels,size*4);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using var file=File.Create(Path.Combine(output,name+".png"));
                enc.Save(file);
            }

            foreach(var (name,id) in new[]{("sit","静坐"),("walk","走路"),("lift","轻晃提起"),("eat","投食")})
            {
                var track=new CatTransition();
                int now=0,n=0;
                void Key(string action,int index,int count,bool save=true)
                {
                    var key=pack.CatAt(pack.Modes[action].Frames[index])!;
                    for(int i=0;i<count;i++,now+=40)
                    {
                        var sample=track.Sample(key,action,count*40,i*40,now)!;
                        if(!save)continue;
                        Save(sample,$"{name}-{n:D3}");
                        if(n==0||n==4||n==14||n==21||n==23)Save(sample,$"rig-{name}-{n:D3}",true);
                        n++;
                    }
                }
                if(id=="静坐")
                {
                    Key(id,0,61);Key(id,1,3);Key(id,2,4);Key(id,3,3);Key(id,4,4);
                }
                else if(id=="走路"||id=="轻晃提起")
                {
                    int steps=id=="走路"?3:2;
                    for(int i=0;i<steps*2;i++)Key(id,i%steps,id=="走路"?2:9,false);
                    for(int i=0;i<steps*6;i++)Key(id,i%steps,id=="走路"?2:9);
                }
                else
                {
                    Key("静坐",0,10);
                    Key("吸引",0,9);
                    for(int age=0;age<600;age+=40,now+=40)
                    {
                        var key=pack.CatAt(pack.Modes["投食"].Frames[age/100])!;
                        var sample=track.Sample(key,"投食",100,age%100,now)!;
                        Save(sample,$"eat-{n:D3}");
                        if(n==21||n==23)Save(sample,$"rig-eat-{n:D3}",true);
                        n++;
                    }
                    Key("静坐",0,14);
                }
            }
            foreach(var id in new[]{"静坐","走路","轻晃提起","高兴","探头","翻滚","趴着","外出","炸毛"})
            {
                var shot=pack.CatAt(pack.Modes[id].Frames[0])!.Timed(id,0);
                Save(shot,"detail-"+id,false,1000);
            }
            File.WriteAllText(Path.Combine(output,"checks.txt"),$"{frames} frames, {eyes} eyes with 95% width and height vs V12, center spacing ratio {minRatio:F5} to {maxRatio:F5}");
            return;
        }
        if(mode.StartsWith("@presets=",StringComparison.Ordinal))
        {
            PresetFrames(pack,mode[9..].Split(',',StringSplitOptions.TrimEntries),output);
            return;
        }
        if(mode=="@prone-frames"){ProneFrames(pack,output);return;}
        if(mode=="@rest-frames"){RestFrames(pack,output);return;}
        var canvas=mode is "@emotions" or "@rest"?EmotionSheet(pack,mode=="@rest"):PreviewImage(pack,mode);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(canvas));
        using var file=new FileStream(output,FileMode.CreateNew);
        encoder.Save(file);
    }

    // --cat-preview assets/baishu-rig "@presets=魈,流浪者,克猫猫" output
    private static void PresetFrames(RolePackage pack,string[] names,string directory)
    {
        var shots=new (string Id,int Frame)[]{("静坐",0),("走路",1),("轻晃提起",0),("趴着",0),
            ("高兴",0),("探头",0),("翻滚",2),("外出",0)};
        foreach(var name in names.Distinct())
        {
            var look=AppearanceLayers.Freeze(AppearanceLibrary.Builtin(name));
            var folder=Directory.CreateDirectory(Path.Combine(directory,name));
            foreach(var (id,index) in shots)
            {
                var key=pack.CatAt(pack.Modes[id].Frames[index])!;
                int size=id=="外出"?1000:480;
                var pixels=CursorRig.CatSurface.Draw(key.Timed(id,0),look,size,1,pack:pack);
                var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,pixels,4*size);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file=File.Open(Path.Combine(folder.FullName,id+".png"),FileMode.CreateNew);
                encoder.Save(file);
            }
        }
    }

    private static void ProneFrames(RolePackage pack,string directory)
    {
        const int side=600,fps=30;
        Directory.CreateDirectory(directory);
        var data=new JsonObject();CatTemplates.Apply(data,"萤绒绒");
        var form=AppearanceLayers.Freeze(data);
        void Save(string name,CatPose sample,bool overlay=false)
        {
            var pixels=CursorRig.CatSurface.Draw(sample,form,side,1,overlay,pack,useTrack:false);
            if(sample.Comic?.Gesture=="boxNap")
                for(int y=0;y<side;y++)
                    if(pixels[y*side*4+3]!=0||pixels[(y+1)*side*4-1]!=0)
                        throw new InvalidDataException($"Clipped carton scene in {name}");
            if(sample.LongStretch&&!overlay)
            {
                // At this scale the exposed shoulder is left of the white
                // muzzle. A projected chest marking here looks like a hole.
                for(int y=side*65/100;y<side*90/100;y++)
                for(int x=side*45/100;x<side*60/100;x++)
                {
                    int offset=(y*side+x)*4;
                    if(pixels[offset]==255&&pixels[offset+1]==255&&pixels[offset+2]==255)
                        throw new InvalidDataException($"White shoulder patch in {name}");
                }
            }
            var bmp=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,pixels,side*4);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using var file=File.Create(Path.Combine(directory,name+".png"));png.Save(file);
        }
        if(pack.Modes.ContainsKey("纸箱睡"))
        {
            var scene=new AnimationCursor(pack,"纸箱睡",new Random(17));
            var sequence=new CatTransition();
            for(int i=0;i<fps*6;i++)
            {
                int ms=i*1000/fps;
                scene.Advance(ms-scene.ModeElapsed);
                var pose=sequence.Sample(pack,scene,ms)??throw new InvalidDataException("纸箱睡");
                if(pose.Asleep!=(ms>=1650))throw new InvalidDataException($"Box nap phase at {ms}");
                Save($"box-{i:D4}",pose);
            }
        }
        Save("reference",pack.CatAt(pack.Modes["趴着"].Frames[0])!);
        Save("walk",pack.CatAt(pack.Modes["走路"].Frames[0])!);
        Save("sit",pack.CatAt(pack.Modes["静坐"].Frames[0])!);
        foreach(var (id,file,frames) in new[]{
            ("香箱睡","loaf",fps*6),("盘成一团","coil",fps*6),("盘成一团","deepCoil",fps*6),("瘫了","flop",fps*5),
            ("趴着睡","prone",192),("伸懒腰","stretch",96)})
        {
            var cursor=new AnimationCursor(pack,id,new Random(17));
            var track=new CatTransition();
            // Use the same idle key and comic options for the two curl variants.
            var original=pack.CatAt(cursor.Current)??throw new InvalidDataException(id);
            var variant=file=="deepCoil"&&original.Comic is {} cue
                ?original.WithComic(cue with {Gesture=file}):null;
            var contacts=new Dictionary<int,System.Numerics.Vector2>();
            for(int i=0;i<frames;i++)
            {
                int ms=i*1000/fps;
                cursor.Advance(ms-cursor.ModeElapsed);
                var sample=(variant==null?track.Sample(pack,cursor,ms):
                    track.Sample(variant,id,cursor.FrameDuration,cursor.FrameElapsed,ms,true,cursor.ModeElapsed))
                    ??throw new InvalidDataException(id);
                if(id=="趴着睡"&&(!sample.IsProneNap||!sample.Asleep||sample.Flat<.99f))
                    throw new InvalidDataException($"Missing prone contact at {ms}");
                if(file!="prone"&&(sample.RestStyle!=file||sample.Asleep!=(file is not ("flop" or "stretch"))))
                    throw new InvalidDataException($"Unexpected pose {id} at {ms}");
                // Test the actual sampled chain, including the respiratory
                // offsets. Supporting feet may flex but must not slide.
                int[] feet=[13,16,19,22];
                foreach(var foot in feet)
                {
                    var at=System.Numerics.Vector2.Zero;
                    for(int j=foot;j>=0;j=CatPose.Parent(j))
                    {
                        var bone=sample.Joint(j);
                        at+=new System.Numerics.Vector2(bone.X,bone.Y);
                    }
                    if(!contacts.TryAdd(foot,at)&&(at-contacts[foot]).Length()>.25f)
                        throw new InvalidDataException($"Foot {foot} slid in {id} at {ms}");
                }
                Save($"{file}-{i:D4}",sample);
                if(i%45==0)Save($"{file}-bones-{i:D4}",sample,true);
            }
        }
    }

    // Render real cursor samples for side-by-side motion review. Kept out of Lite assets.
    private static void RestFrames(RolePackage pack,string directory)
    {
        const int side=320,fps=16;
        ProneFrames(pack,Path.Combine(directory,"firefly"));
        Directory.CreateDirectory(directory);
        string[] names=["白酥","芝麻酥","糯米团"];
        var forms=names.Select(name=>{
            var data=new JsonObject();CatTemplates.Apply(data,name);
            return AppearanceLayers.Freeze(data);
        }).ToArray();
        (string Id,int Start) Scene(int col,int ms)=>col switch
        {
            0=>("睡觉",0),
            1 when ms<12000=>("趴着睡",0),
            1 when ms<17000=>("瘫了",12000),
            1 when ms<20200=>("气急败坏",17000),
            1 when ms<23000=>("点头惊醒",20200),
            1=>("打哈欠",23000),
            _ when ms<12000=>("香箱睡",0),
            _ when ms<24000=>("盘成一团",12000),
            _=>("醒来",24000)
        };
        var font=new Typeface("Microsoft YaHei UI");
        var bg=new SolidColorBrush(Color.FromRgb(242,242,248));
        var fg=new SolidColorBrush(Color.FromRgb(58,51,86));
        var cursors=new AnimationCursor?[3];var tracks=new CatTransition[3];
        for(int i=0;i<26*fps;i++)
        {
            int ms=i*1000/fps;
            var scene=new DrawingVisual();
            using(var dc=scene.RenderOpen())
            {
                dc.DrawRectangle(bg,null,new System.Windows.Rect(0,0,side*3,side+62));
                for(int col=0;col<3;col++)
                {
                    var (id,start)=Scene(col,ms);
                    if(cursors[col]?.StartMode!=id)
                    {
                        cursors[col]=new AnimationCursor(pack,id,new Random(17));
                        tracks[col]=new CatTransition();
                    }
                    var cursor=cursors[col]!;
                    cursor.Advance(Math.Max(0,ms-start-cursor.ModeElapsed));
                    var sample=tracks[col].Sample(pack,cursor,ms)??throw new InvalidDataException(id);
                    var data=CursorRig.CatSurface.Draw(sample,forms[col],side,1,pack:pack,useTrack:false);
                    var image=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,data,side*4);
                    dc.DrawImage(image,new System.Windows.Rect(col*side,0,side,side));
                    var text=new FormattedText(names[col]+"  ·  "+id,System.Globalization.CultureInfo.InvariantCulture,
                        System.Windows.FlowDirection.LeftToRight,font,18,fg,1);
                    dc.DrawText(text,new System.Windows.Point(col*side+(side-text.Width)/2,side+14));
                }
            }
            var bmp=new RenderTargetBitmap(side*3,side+62,96,96,PixelFormats.Pbgra32);
            bmp.Render(scene);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using var file=File.Create(Path.Combine(directory,$"rest-{i:D4}.png"));png.Save(file);
        }
    }

    private static BitmapSource EmotionSheet(RolePackage pack,bool rest)
    {
        string[] names=rest?["打瞌睡","点头惊醒","打哈欠","香箱睡","趴着睡","盘成一团","纸箱睡","瘫了","醒来","伸懒腰"]:["侧尾","拍尾","不满","闹脾气","很生气","暴怒","气得发抖","气急败坏","尖叫","赌气","气消了","无语"];
        const int side=200;
        var presets=CatTemplates.Names;
        var canvas=new WriteableBitmap(side*names.Length,side*(presets.Length+3),96,96,PixelFormats.Pbgra32,null);
        void Put(int row,int col,string id,int age,JsonElement form,int facing)
        {
            var cursor=new AnimationCursor(pack,id,new Random(1));
            cursor.Advance(age);
            var sample=new CatTransition().Sample(pack,cursor,age,null,facing)??throw new InvalidDataException(id);
            var pixels=CursorRig.CatSurface.Draw(sample,form,side,facing,false,pack,useTrack:false);
            if(!pixels.Any(b=>b!=0))throw new InvalidDataException(id);
            for(int offset=0;offset<pixels.Length;offset+=4)
            {
                int gap=255-pixels[offset+3];
                pixels[offset]+=(byte)(gap*227/255);
                pixels[offset+1]+=(byte)(gap*218/255);
                pixels[offset+2]+=(byte)(gap*213/255);
                pixels[offset+3]=255;
            }
            canvas.WritePixels(new System.Windows.Int32Rect(col*side,row*side,side,side),pixels,4*side,0);
        }
        for(int i=0;i<presets.Length;i++)
        {
            var data=new JsonObject();CatTemplates.Apply(data,presets[i]);
            using var form=JsonDocument.Parse(data.ToJsonString());
            for(int j=0;j<names.Length;j++)
            {
                var key=pack.CatAt(pack.Modes[names[j]].Frames[0]);
                int ms=rest?CatPose.RestPreview(key?.Comic?.Gesture):j==11?1520:1090;
                if(rest&&j==1)ms=1770;
                if(names[j]=="瘫了")ms=1950;
                Put(i,j,names[j],ms,form.RootElement,i%2==0?1:-1);
            }
        }
        for(int j=0;j<names.Length;j++)
        {
            if(rest)
            {
                int[] ages=[0,1320,4600,6400,7190,11300,21540,22100,24100,25800];
                Put(presets.Length,j,"睡觉",ages[j],pack.Appearance,1);
                Put(presets.Length+1,j,"伸懒腰",j*310,pack.Appearance,1);
                Put(presets.Length+2,j,"气急败坏",750+j*37,pack.Appearance,1);
                continue;
            }
            Put(presets.Length,j,"很生气",j*95,pack.Appearance,1);
            Put(presets.Length+1,j,"拍尾",j*95,pack.Appearance,1);
            Put(presets.Length+2,j,"尖叫",j*210,pack.Appearance,-1);
        }
        // Label the comparison sheet separately from the shipped assets.
        const int gutter=170, header=100;
        int width=canvas.PixelWidth+gutter,height=canvas.PixelHeight+header;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(242,244,250)),null,new System.Windows.Rect(0,0,width,height));
            dc.DrawImage(canvas,new System.Windows.Rect(gutter,header,canvas.PixelWidth,canvas.PixelHeight));
            var font=new Typeface("Microsoft YaHei UI");
            void Label(string label,double x,double y)
            {
                var text=new FormattedText(label,System.Globalization.CultureInfo.InvariantCulture,System.Windows.FlowDirection.LeftToRight,
                    font,24,new SolidColorBrush(Color.FromRgb(43,47,69)),1);
                dc.DrawText(text,new System.Windows.Point(x-text.Width/2,y-text.Height/2));
            }
            Label("CakePet",gutter/2,header/2);
            for(int j=0;j<names.Length;j++)Label(names[j],gutter+side*(j+.5),header/2);
            for(int i=0;i<presets.Length;i++)Label(CatProfiles.Display(presets[i]),gutter/2,header+side*(i+.5));
            string[] rows=rest?["睡觉全过程","伸腰过程","跺爪修正"]:["侧尾过程","拍尾过程","尖叫过程"];
            for(int i=0;i<3;i++)Label(rows[i],gutter/2,header+side*(presets.Length+i+.5));
        }
        var sheet=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        sheet.Render(visual);
        return sheet;
    }

    private static WriteableBitmap PreviewImage(RolePackage pack,string mode)
    {
        var frames=pack.Modes[mode].Frames;
        int samples=mode=="走路"?2:1;
        int columns=frames.Count*samples;
        if(columns is <1 or >48)throw new InvalidDataException(mode);
        const int side=320;
        var presets=CatTemplates.Names;
        var canvas=new WriteableBitmap(columns*side,presets.Length*2*side,96,96,PixelFormats.Pbgra32,null);
        for(int n=0;n<presets.Length;n++)
        {
            var data=pack.Appearance.ValueKind==JsonValueKind.Object?JsonNode.Parse(pack.Appearance.GetRawText())!.AsObject():new JsonObject();
            CatTemplates.Apply(data,presets[n]);
            using var form=JsonDocument.Parse(data.ToJsonString());
            for(int i=0;i<columns;i++)
            {
                var key=pack.CatAt(frames[i/samples])??throw new InvalidDataException(mode);
                var pose=new CatTransition().Sample(key,mode,80,40*(i%samples),0)!;
                for(int layer=0;layer<2;layer++)
                {
                    var pixels=CursorRig.CatSurface.Draw(pose,form.RootElement,side,1,layer==1,pack);
                    canvas.WritePixels(new System.Windows.Int32Rect(i*side,(2*n+layer)*side,side,side),pixels,4*side,0);
                }
            }
        }
        return canvas;
    }

    public static void Write(RolePackage pack,string output)
    {
        // Keep the full-size portraits independent of the diagnostic grid.
        const int side=200,columns=6,mealRow=203;
        string[] meals=["白酥","芝麻酥","milk","糯米团","雪花酥","狼咪","咖啡喵","萤绒绒","薄荷猫","谐乐小喵","不死途","焦糖糕","冰糕"];
        int patRow=mealRow+3*meals.Length,rows=patRow+15;
        // Optional baseline for the diagnostic contact sheet only.
        const int eyeTile=420,moodHeight=165;
        var baseline=Path.Combine("tests","CakePet.Core.Tests","Fixtures","joy-06dfefb.json");
        using var reference=File.Exists(baseline)?JsonDocument.Parse(File.ReadAllText(baseline)):null;
        // Preserve the 1000px fallback PNGs. Only the optional comparison
        // grid changes scale to fit the Windows PNG codec's height limit.
        int presetCount=CatTemplates.Names.Length;
        // Pack the eye samples in two columns and use the full reaction strip.
        const int eyeColumns=2;
        int joyY=side*rows+Math.Max(1000*((presetCount+2)/3),eyeTile*((presetCount+eyeColumns-1)/eyeColumns));
        int moodColumns=Math.Max(9,presetCount)+presetCount;
        int moodRows=(240+2*presetCount+moodColumns-1)/moodColumns;
        // Both PNG height and the WPF 32-bit pixel buffer limit the sheet.
        const int sampleSize=396;
        int sheetWidth=side*moodColumns+sampleSize;
        int maxHeight=Math.Min(65535,int.MaxValue/4/sheetWidth);
        int tile=Math.Min(344,(maxHeight-joyY-moodRows*moodHeight)/(3*presetCount));
        int moodY=joyY+(reference==null?0:3*tile*presetCount);
        // Fit seven sets of poses and the accessory checks below the PNG height limit.
        // Landing and mirrored rolls use one column per cat on the left.
        // Keep feeding samples to the right even after the ninth preset.
        int firstPreset=Math.Max(9,presetCount);
        int sampleX=side*(firstPreset+presetCount);
        var sheet=new WriteableBitmap(sheetWidth,moodY+moodRows*moodHeight,96,96,PixelFormats.Pbgra32,null);
        void Put(int row,int column,CatPose p,JsonElement form,bool overlay=false,int facing=1,bool tailOnly=false)
        {
            var data=CursorRig.CatSurface.Draw(p,form,side,facing,overlay,pack,tailOnly);
            // Neutral backing keeps white fur and fine ink visible in both themes.
            for(int i=0;i<data.Length;i+=4)
            {
                int rest=255-data[i+3];
                data[i]+=(byte)(rest*217/255);
                data[i+1]+=(byte)(rest*210/255);
                data[i+2]+=(byte)(rest*205/255);
                data[i+3]=255;
            }
            sheet.WritePixels(new System.Windows.Int32Rect(column*side,row*side,side,side),data,side*4,0);
        }
        string[] modes=["静坐","走路","跳起","轻晃提起","快速向右提起","炸毛"];
        CatPose Key(string name,int index=0)=>pack.CatAt(pack.Modes[name].Frames[index])!;
        // Exercise every custom eye on all faces in the same renderer used by the host.
        foreach(string preset in CatTemplates.Names)
        {
            var form=new JsonObject();CatTemplates.Apply(form,preset);
            using var face=JsonDocument.Parse(form.ToJsonString());
            foreach(var kind in EyeExpression.Types)
            {
                using var spec=JsonDocument.Parse(new JsonObject{["left"]=kind,["right"]="sad"}.ToJsonString());
                var sample=Key("静坐").WithEyes(EyeExpression.Read(spec.RootElement));
                var test=CursorRig.CatSurface.Draw(sample,face.RootElement,144,-1,false,pack);
                if(!test.Any(x=>x!=0))throw new InvalidDataException(preset+" "+kind);
            }
        }
        var yuan=new JsonObject();
        CatTemplates.Apply(yuan,"元咪");
        using var yuanDoc=JsonDocument.Parse(yuan.ToJsonString());
        // All current Yuan keys, with a mirrored smoke test at desktop size.
        int yuanSlot=0;
        foreach(var mode in pack.Modes.Values)
        foreach(var frame in mode.Frames)
        {
            if(pack.CatAt(frame) is not {} rawKey)continue;
            var key=rawKey.Timed(mode.Id,0);
            var mirrored=CursorRig.CatSurface.Draw(key,yuanDoc.RootElement,128,-1,false,pack);
            if(!mirrored.Any(x=>x!=0))throw new InvalidDataException(frame.Pose);
            if(yuanSlot<180)Put(108+yuanSlot/3,6+yuanSlot%3,key,yuanDoc.RootElement);
            yuanSlot++;
        }
        for(int i=0;i<9;i++)Put(168+i/3,6+i%3,Key("扒鱼",i).Timed("扒鱼",0),yuanDoc.RootElement);
        Put(171,6,Key("食物"),yuanDoc.RootElement);
        Put(171,7,Key("投食",1),yuanDoc.RootElement,false,-1);
        Put(171,8,Key("投食-探头",1),yuanDoc.RootElement,false,-1);
        var shades=new[]{"FFF6E9","FFF8EF","FFFAF5"};
        for(int i=0;i<3;i++)
        {
            yuan["furColor"]=shades[i];
            using var tint=JsonDocument.Parse(yuan.ToJsonString());
            Put(179,i,Key("静坐"),tint.RootElement);
        }
        Put(179,3,Key("跳起"),yuanDoc.RootElement);
        Put(179,4,Key("趴着"),yuanDoc.RootElement);
        Put(179,5,Key("蠕动"),yuanDoc.RootElement);
        var yuanPixels=CursorRig.CatSurface.Draw(Key("静坐"),yuanDoc.RootElement,1000,1,false,pack);
        sheet.WritePixels(new System.Windows.Int32Rect(0,198*side,1000,1000),yuanPixels,4000,0);
        for(int n=0;n<2;n++)
        {
            var data=new JsonObject();
            CatTemplates.Apply(data,n==0?"白酥":"芝麻酥");
            using var form=JsonDocument.Parse(data.ToJsonString());
            var look=form.RootElement;
            // Adjacent proof columns share the same evaluated pose, including spring offsets.
            data["tailWidths"]=new JsonArray(1.04,1.04,1.04,1.04,1.04,1.04,1.04);
            using var fuller=JsonDocument.Parse(data.ToJsonString());
            data["tailWidths"]=new JsonArray(1.0,1.0,1.02,1.05,1.08,1.08,1.08);
            using var tufted=JsonDocument.Parse(data.ToJsonString());
            void Proof(int slot,CatPose sample)
            {
                int rowIndex=n*54+slot;
                Put(rowIndex,columns,sample,fuller.RootElement);
                Put(rowIndex,columns+1,sample,tufted.RootElement);
                Put(rowIndex,columns+2,sample,look,true,tailOnly:true);
            }
            for(int i=0;i<columns;i++)
            {
                Put(n,i,Key(modes[i]),look);
                Put(2+n,i,Key("翻滚",i),look);
                Put(4+n,i,Key("风滚草",i),look);
            }
            string[] lifts=["轻晃提起","轻晃提起","中速向右提起","中速向左提起","快速向右提起","快速向左提起"];
            for(int i=0;i<6;i++)
            {
                Put(19+n,i,Key(lifts[i],i==1?1:0),look);
                Put(21+n,i,Key("走路",i%3),look,i>=3);
            }
            // Guard isolation, sub-key motion and continuity on an interrupt.
            var probe=new CatTransition();
            var strideKey=Key("走路");
            var original=strideKey.Joint(13);
            var start=probe.Sample(strideKey,"走路",80,0,0)!;
            var mid=probe.Sample(strideKey,"走路",80,40,40)!;
            var cut=probe.Sample(Key("轻晃提起"),"轻晃提起",350,0,40)!;
            if(start.Joint(13)==mid.Joint(13)||mid.Joint(13)!=cut.Joint(13)||
                original!=strideKey.Joint(13)||!Key("静坐").Procedural||!Key("轻晃提起").Procedural)
                throw new InvalidDataException("Inconsistent live gait or shared key mutation");
            // 180 samples at 25 Hz per style, rendered by the live controller.
            // Rest > walk > carry > rest > carry > walk > rest, then interrupt.
            var live=new CatTransition();
            int tick=0;
            void Play(string id,int count,int key=0)
            {
                for(int t=0;t<count;t++,tick++)
                {
                    int index=id=="走路"?t/2%3:key;
                    int delay=id=="走路"?80:count*40;
                    int age=t*40%delay;
                    var pose=live.Sample(Key(id,index),id,delay,age,tick*40)!;
                    for(int j=0;j<CatPose.Count;j++)
                        if(!float.IsFinite(pose.Joint(j).LengthSquared()))
                            throw new InvalidDataException($"Invalid {id} joint {j} at {tick}");
                    Put(23+n*30+tick/columns,tick%columns,pose,look);
                    if(n==0&&tick<108)Put(180+tick/columns,tick%columns,pose,yuanDoc.RootElement);
                    if(tick>=36&&tick<42)Proof(24+tick-36,pose);
                    if(tick>=66&&tick<78)Proof(42+tick-66,pose);
                }
            }
            Play("静坐",8);
            Play("静坐",4,1);Play("静坐",4,2);Play("静坐",4,3);Play("静坐",4);
            Play("走路",30);
            for(int k=0;k<6;k++)Play(lifts[k],9,k==1?1:0);
            Play("静坐",14);Play("轻晃提起",14);
            Play("走路",16);Play("静坐",14);
            Play("走路",5);Play("快速向左提起",3);Play("静坐",6);
            if(tick!=180)throw new InvalidDataException("Motion strip length");
            for(int i=0;i<6;i++)Put(83+n*3,i,Key("扒鱼",i),look);
            Put(84+n*3,0,Key("扒鱼",8),look);
            for(int i=0;i<2;i++)Put(84+n*3,i+1,Key("摇头",i),look);
            for(int i=0;i<3;i++)Put(84+n*3,i+3,Key("投食",i),look);
            for(int i=0;i<6;i++)
            {
                var flipped=CatTransition.ResolveFacing(pack,Key(lifts[i],i==1?1:0),lifts[i],-1);
                if(i>=2&&flipped!=Key(lifts[i^1]))throw new InvalidDataException("Drag direction");
                Put(85+n*3,i,flipped!,look,false,-1);
            }
            // Lock the lower body across the complete seated feeding sequence.
            string[] seats=["静坐","吸引","投食","高兴","吸引落空"];
            foreach(string name in seats)
            foreach(var frame in pack.Modes[name].Frames)
            {
                var seated=pack.CatAt(frame)!;
                if(name=="静坐")continue;
                foreach(int j in new[]{1,3,11,12,13,14,15,16,19,22,23,24,25,26,27,28,29})
                    if(!seated.Procedural||seated.Joint(j)!=Key("静坐").Joint(j))
                        throw new InvalidDataException($"Seated drift: {name} joint {j}");
            }
            int foodRow=127+n*2;
            Put(foodRow,0,Key("食物"),look);
            Put(foodRow,1,Key("吸引"),look);
            Put(foodRow,2,Key("投食",0),look);
            Put(foodRow,3,Key("投食",1),look);
            Put(foodRow,4,Key("高兴"),look);
            Put(foodRow,5,Key("扒鱼",4),look);
            Put(foodRow+1,0,Key("吸引-探头"),look);
            Put(foodRow+1,1,Key("投食-探头",0),look);
            Put(foodRow+1,2,Key("投食-探头",1),look);
            Put(foodRow+1,3,Key("投食-探头",0),look,false,-1);
            Put(foodRow+1,4,Key("投食",0),look,false,-1);
            Put(foodRow+1,5,Key("投食",2),look);
            int pawRow=131+n*5;
            // Stress test only: interrupt the third pose directly. Do not
            // use these four samples as the normal head-pat playback.
            static System.Numerics.Vector2 Chin(CatPose p)
            {
                // Default head scale. The frame root and neck are unrotated
                // for the snapped poses supplied with this pack.
                var head=p.Joint(5);
                var angle=head.Z*MathF.PI/180;
                var chin=new System.Numerics.Vector2(-MathF.Sin(angle),MathF.Cos(angle))*148*p.Squash;
                for(int j=5;j>=0;j=CatPose.Parent(j))
                    chin+=new System.Numerics.Vector2(p.Joint(j).X,p.Joint(j).Y);
                return chin;
            }
            var restChin=Chin(Key("探头"));
            void VerifySupport(CatPose sample)
            {
                if((Chin(sample)-restChin).Length()>2f)
                    throw new InvalidDataException("Head pat lost chin contact");
            }
            var edgePlayer=new CatTransition();
            int edgeTick=0;
            void Edge(string name,int index,int count)
            {
                for(int i=0;i<count;i++,edgeTick++)
                {
                    var framePose=edgePlayer.Sample(Key(name,index),name,count*40,i*40,edgeTick*40)!;
                    if(name=="摸摸头-探头")VerifySupport(framePose);
                    Put(pawRow+edgeTick/6,edgeTick%6,framePose,look);
                }
            }
            Edge("探头中",0,2);Edge("探头中",1,2);Edge("探头",0,4);
            Edge("摸摸头-探头",2,4);Edge("吸引-探头",0,4);
            for(int k=0;k<4;k++)Edge("投食-探头",k,2);
            for(int k=0;k<6;k++)
            {
                var bite=Key("投食",k);
                Put(pawRow+4,k,bite,look);
                if(k is 2 or 3 && (bite.Mouth>.2f || bite.Chew*Key("投食-探头",k).Chew<=0))
                    throw new InvalidDataException("Missing chew pose");
            }
            // Keep the edge anchor when switching from the experimental
            // preview to any snapped interaction. Use the runtime rounding.
            foreach(var frame in pack.Modes.Values.SelectMany(m=>m.Frames))
            {
                if(pack.CatAt(frame) is not {Peek: >.99f})continue;
                var geometry=FrameGeometry.Calculate(pack.SourceRes,pack.SourceRes,pack.AnchorRes,frame,pack.SourceRes);
                if(geometry.AnchorX!=64||geometry.AnchorY!=117||frame.AnchorY!=86)
                    throw new InvalidDataException($"Unexpected edge anchor: {frame.Pose}");
            }
            int rail=141+n*7;
            var rub=new CatTransition();
            rub.Sample(Key("探头"),"探头",1000,0,0);
            for(int i=0;i<30;i++)
            {
                int k=i/5;
                string id=k==5?"探头":"摸摸头-探头";
                var current=rub.Sample(Key(id,k%5),id,105,i%5*21,105+i*21)!;
                VerifySupport(current);
                Put(rail+i/6,i%6,current,look);
            }
            for(int i=0;i<6;i++)
            {
                var pat=i==0?Key("探头"):Key("摸摸头-探头",i-1);
                Put(rail+5,i,pat,look);
                Put(rail+6,i,pat,look,false,-1);
            }
            // Full snapped interaction. Use every authored pat key once
            // before interrupting at the cycle boundary with the food lure.
            var cycle=new CatTransition();
            int time=0,slotIndex=0;
            void SampleEdge(string id,int frameIndex,int samples,int ms)
            {
                var target=Key(id,frameIndex);
                for(int s=0;s<samples;s++,slotIndex++)
                {
                    int age=s*ms/samples;
                    var snapshot=cycle.Sample(target,id,ms,age,time+age)!;
                    if(id=="摸摸头-探头")VerifySupport(snapshot);
                    Put(155+12*n+slotIndex/6,slotIndex%6,snapshot,look);
                }
                time+=ms;
            }
            void EdgeCycle(string id,int samples)
            {
                var frames=pack.Modes[id].Frames;
                for(int k=0;k<frames.Count;k++)
                {
                    var delay=frames[k].Delay;
                    SampleEdge(id,k,samples,(delay.Min+delay.Max)/2);
                }
            }
            EdgeCycle("探头中",2);
            SampleEdge("探头",0,4,200);
            EdgeCycle("摸摸头-探头",5);
            SampleEdge("吸引-探头",0,5,240);
            EdgeCycle("投食-探头",3);
            EdgeCycle("高兴-探头",3);
            SampleEdge("探头",0,7,280);
            if(slotIndex!=72)throw new InvalidDataException("Snapped interaction length");
            var feeding=new CatTransition();
            int slot=0;
            void Feed(string name,int frame,int count)
            {
                for(int t=0;t<count;t++,slot++)
                {
                    var sample=feeding.Sample(Key(name,frame),name,count*40,40*t,slot*40)!;
                    Put(89+6*n+slot/6,slot%6,sample,look);
                    if(n==0)Put(172+slot/3,6+slot%3,sample,yuanDoc.RootElement);
                }
            }
            Feed("静坐",0,3);Feed("吸引",0,8);
            for(int k=0;k<6;k++)Feed("投食",k,2);
            for(int k=0;k<3;k++)Feed("高兴",k,3);
            Feed("静坐",0,4);
            if(n==0)
            {
                var edgeMilk=new CatTransition();
                for(int i=0;i<36;i++)
                {
                    string id=i<9?"吸引-探头":i<27?"投食-探头":"高兴-探头";
                    int index=i<9?0:i<27?(i-9)/3:(i-27)/3;
                    Put(184+i/3,6+i%3,edgeMilk.Sample(Key(id,index),id,105,35*(i%3),35*i)!,yuanDoc.RootElement);
                }
            }
            // Capture a complete seated flick, including spring settling after the last key.
            var lap=new CatTransition();
            lap.Sample(Key("静坐"),"静坐",2400,0,0);
            for(int t=0;t<24;t++)
            {
                int index=t<4?1:t<8?2:t<12?3:0;
                int elapsed=t<12?t%4:t-12;
                var frame=lap.Sample(Key("静坐",index),"静坐",index==0?2400:160,elapsed*40,40+t*40)!;
                Put(111+n*4+t/6,t%6,frame,look);
                Proof(t,frame);
                if(n==0)Put(119+t/6,t%6,frame,look,true);
            }
            var crawl=new CatTransition();
            for(int t=0;t<12;t++)
            {
                int index=t==0?0:t<7?1:2;
                int duration=index==0?40:index==1?240:200;
                int age=(t-(index==0?0:index==1?1:7))*40;
                var sample=crawl.Sample(Key("蠕动",index),"蠕动",duration,age,t*40)!;
                Put(107+n*2+t/6,t%6,sample,look);
                Proof(30+t,sample);
            }
            var flight=Key("跳起");
            Put(6+n,0,flight.Flight(1,0),look);
            Put(6+n,1,flight,look,true);
            Put(6+n,2,flight.Flight(0,1),look);
            var prone=Key("趴着");
            var longPose=Key("蠕动",0);
            foreach(var key in new[]{prone,longPose})
            foreach(int toe in new[]{13,16,19,22})
                if(key.Joint(toe).X+key.Joint(toe-1).X>=0)
                    throw new InvalidDataException($"Prone paw {toe} must trail its shoulder or hip");
            if(prone.Joint(1).Y>=longPose.Joint(1).Y)
                throw new InvalidDataException("The compressed torso must rise");
            var touchdown=new CatTransition();
            touchdown.Sample(flight.Flight(0,1),"跳起",400,0,0);
            for(int t=0;t<6;t++)
            {
                Put(123+n*2,t,flight.Flight(Math.Max(0,1-t*.5f),Math.Max(0,(t-3)*.5f)),look);
                Put(124+n*2,t,touchdown.Sample(prone,"趴着",120,t*30,30+t*30)!,look);
            }
            Put(6+n,5,Key("外出"),look);
            data["attachments"]=new JsonArray(new JsonObject{["kind"]="bell",["mount"]="脖子",["width"]=72,["z"]=0});
            using var dressed=JsonDocument.Parse(data.ToJsonString());
            Put(6+n,3,Key("走路",1),dressed.RootElement);
            Put(6+n,4,Key("静坐"),dressed.RootElement);
            foreach(var frame in pack.Modes.Values.SelectMany(m=>m.Frames).Distinct())
            {
                if(pack.CatAt(frame) is not {} key)continue;
                var dataBytes=CursorRig.CatSurface.Draw(key,look,128,-1,false,pack);
                if(!dataBytes.Any(x=>x!=0))throw new InvalidDataException(frame.Pose);
            }
            string[] pickups=["快速向左提起","轻晃提起","快速向右提起"];
            int row=8+5*n;
            for(int gait=0;gait<3;gait++)
            {
                var track=new CatTransition();
                track.Sample(Key("走路",gait),"走路",80,0,0);
                string id=pickups[gait];
                for(int i=0;i<columns;i++)
                    Put(row+gait,i,track.Sample(Key(id),id,300,0,i*27)!,look,false,gait==2?-1:1);
            }
            var interrupted=new CatTransition();
            interrupted.Sample(Key("走路",2),"走路",80,0,0);
            interrupted.Sample(Key("快速向右提起"),"快速向右提起",300,0,0);
            interrupted.Sample(Key("快速向右提起"),"快速向右提起",300,60,60);
            for(int i=0;i<columns;i++)
            {
                Put(row+3,i,interrupted.Sample(Key("静坐"),"静坐",200,0,60+27*i)!,look);
                Put(row+4,i,flight.Flight(Math.Max(0,1-i*.5f),Math.Max(0,(i-3)*.5f)),look,true,i<3?1:-1);
            }
        }
        // Same clock and keys across the profiles, one row per key.
        var homeFrame=new PreviewPlayer(pack,"summoned").Cursor!.Current;
        var homeCache=new WpfImageCache(pack);
        var thumbnail=homeCache.Get(homeFrame);
        if(!thumbnail.IsFrozen||!ReferenceEquals(thumbnail,homeCache.Get(homeFrame,pack.CatAt(homeFrame))))
            throw new InvalidDataException("The summoned portrait must reuse its frozen thumbnail");
        // Exercise both ends of the appearance sliders. The exposed tail
        // and the chest must share the custom fur, even across the lid.
        foreach(double size in new[]{.65,1.35})
        {
            var custom=new JsonObject{["furColor"]="38BF75",["bodyWidth"]=size,["headSize"]=size,
                ["headWidth"]=size,["tailLength"]=size,["tailWidths"]=new JsonArray(size,size,size,size,size,size,size)};
            using var sample=JsonDocument.Parse(custom.ToJsonString());
            const int probeSize=220;
            var pixelsOut=CursorRig.CatSurface.Draw(Key("外出"),sample.RootElement,probeSize,1,pack:pack);
            int CountFur(int left,int top,int right,int bottom)
            {
                int total=0;
                for(int y=top;y<bottom;y++)
                for(int x=left;x<right;x++)
                {
                    int i=(y*probeSize+x)*4;
                    if(pixelsOut[i]==117&&pixelsOut[i+1]==191&&pixelsOut[i+2]==56)total++;
                }
                return total;
            }
            if(CountFur(136,0,191,41)<100||CountFur(100,80,155,125)<200||CountFur(150,44,188,51)>0)
                throw new InvalidDataException("Portrait coat or box occlusion mismatch");
            Put(202,size<1?6:7,Key("外出"),sample.RootElement);
        }
        // A two-second strip for the six reactions, followed by the extreme
        // pitches on every preset. Crop only empty space above the ears.
        void ReactionTile(int slot,CatPose pose,JsonElement form)
        {
            var data=CursorRig.CatSurface.Draw(pose,form,side,1,pack:pack);
            sheet.WritePixels(new System.Windows.Int32Rect(slot%moodColumns*side,moodY+slot/moodColumns*moodHeight,
                side,moodHeight),data,side*4,(side-moodHeight)*side*4);
        }
        string[] reactions=["高兴","摸头低落","吸引落空","高兴-探头","摸头低落-探头","吸引落空-探头"];
        for(int clip=0;clip<reactions.Length;clip++)
        {
            var player=new CatTransition();
            string id=reactions[clip];
            int duration=clip%3==0?100:65;
            for(int ms=0;ms<2000;ms+=10)
            {
                int index=ms/duration%pack.Modes[id].Frames.Count;
                var sample=player.Sample(Key(id,index),id,duration,ms%duration,ms)!;
                if(ms%50==0)ReactionTile(ms/50*6+clip,sample,pack.Appearance);
            }
        }
        // Old packages may specify only the left eye, with no strength.
        using var tearSpec=JsonDocument.Parse("{\"left\":\"tears\"}");
        var tears=EyeExpression.Read(tearSpec.RootElement)!;
        var seatedEyes=Key("静坐");
        byte[] EyesAt(EyeExpression eyes)=>CursorRig.CatSurface.Draw(
            seatedEyes.WithEyes(eyes),pack.Appearance,1000,1,pack:pack);
        var dry=EyesAt(tears with{Tears=0});
        var damp=EyesAt(tears with{Tears=.5f});
        var full=EyesAt(tears);
        if(!dry.SequenceEqual(EyesAt(tears with{Left="round",Right="round"}))||
           dry.SequenceEqual(damp)||damp.SequenceEqual(full))
            throw new InvalidDataException("Tear strength must vary from round to a rippled rim");
        // At native size the seated white cat's eye centres are (468,628)
        // and (622,628). Check the clear centre and both outside corners.
        foreach(int sign in new[]{-1,1})
        {
            int Pixel(int x,int y)=>4*((628+y)*1000+545+sign*(77+x));
            for(int y=-30;y<=30;y++)
            for(int x=-30;x<=30;x++)
                if(x*x+y*y<=900&&full[Pixel(x,y)+2]<245)
                    throw new InvalidDataException("Unexpected ink inside tearful eye");
            if(full[Pixel(36,53)+2]>50||dry[Pixel(36,53)+2]<245)
                throw new InvalidDataException("Missing outer eye bulge");
        }
        var profiles=CatTemplates.Names;
        for(int profile=0;profile<profiles.Length;profile++)
        {
            var preset=new JsonObject();
            CatTemplates.Apply(preset,profiles[profile]);
            using var doc=JsonDocument.Parse(preset.ToJsonString());
            for(int i=0;i<2;i++)
            {
                string id=reactions[1+i];
                int ms=i==0?390:150;
                var sample=new CatTransition().Sample(Key(id,ms/65%6),id,65,ms%65,ms,modeAge:ms)!;
                ReactionTile(240+2*profile+i,sample,doc.RootElement);
            }
            int index=0;
            foreach(var entry in pack.Modes)
            foreach(var frame in entry.Value.Frames)
            {
                if(pack.CatAt(frame) is not {} raw)continue;
                var sample=new CatTransition().Sample(raw,entry.Key,120,0,0)!;
                if(index<rows-1)Put(index,firstPreset+profile,sample,doc.RootElement);
                index++;
            }
            // Sixty matched time samples for comparing all variants.
            int tickRow=141;
            foreach(string id in new[]{"扒鱼","生气","炸毛","摇头","高兴","吸引落空","宕机","摸头低落","翻滚","落地"})
            {
                var track=new CatTransition();
                var sequence=pack.Modes[id].Frames;
                int ticks=id=="扒鱼"?18:id=="翻滚"?10:4;
                for(int step=0;step<ticks;step++)
                {
                    int scaled=step*sequence.Count;
                    int frameIndex=scaled/ticks;
                    int age=scaled%ticks*100/ticks;
                    var motion=track.Sample(Key(id,frameIndex),id,100,age,scaled*100/ticks)!;
                    Put(tickRow++,firstPreset+profile,motion,doc.RootElement);
                }
            }
            for(int meal=0;meal<meals.Length;meal++)
            {
                preset["foodChoice"]=meals[meal];
                using var chosen=JsonDocument.Parse(preset.ToJsonString());
                // Render an incoming meal without touching the receiving appearance.
                // The result must match explicitly choosing this prop in the editor.
                void Incoming(string mode,int row)
                {
                    var cursor=new AnimationCursor(pack,mode,new Random(1)){Meal=new ConsumedFood(Guid.Empty,meals[meal])};
                    cursor.Advance(cursor.FrameDuration);
                    var sample=new CatTransition().Sample(pack,cursor,100)!;
                    var actual=CursorRig.CatSurface.Draw(sample,doc.RootElement,side,1,pack:pack);
                    var expected=CursorRig.CatSurface.Draw(Key(mode,1),chosen.RootElement,side,1,pack:pack);
                    if(!actual.SequenceEqual(expected))throw new InvalidDataException($"Incoming {meals[meal]} on {profiles[profile]} / {mode}");
                    Put(row,firstPreset+profile,sample,doc.RootElement);
                }
                Incoming("投食",mealRow+meal);
                Incoming("投食-探头",mealRow+meals.Length+meal);
                Put(mealRow+2*meals.Length+meal,firstPreset+profile,Key("扒鱼",3).Timed("扒鱼",0),chosen.RootElement);
            }
            var touchdownTrack=new CatTransition();
            for(int i=0;i<15;i++)
            {
                var contact=touchdownTrack.Sample(Key("落地",i/5),"落地",100,20*(i%5),20*i)!;
                if(contact.Landing<0)throw new InvalidDataException("Landing pose");
                Put(203+i,profile,contact,doc.RootElement);
            }
            var patTrack=new CatTransition();
            patTrack.Sample(Key("静坐"),"静坐",200,0,0);
            for(int i=0;i<15;i++)
                Put(patRow+i,firstPreset+profile,patTrack.Sample(Key("摸摸头",i/3),"摸摸头",120,40*(i%3),40+i*40)!,doc.RootElement);
            for(int k=0;k<6;k++)
                Put(218+k,profile,Key("翻滚",k),doc.RootElement,false,-1);
            if(profiles[profile] is "元咪" or "萤绒绒" or "薄荷猫" or "谐乐小喵" or "不死途")
            {
                var tug=Key("扒鱼",3).Timed("扒鱼",0);
                byte[] PullWith(string meal)
                {
                    preset["foodChoice"]=meal;
                    using var selected=JsonDocument.Parse(preset.ToJsonString());
                    return CursorRig.CatSurface.Draw(tug,selected.RootElement,side,1,false,pack);
                }
                var whiteFish=PullWith("白酥");
                if(meals.Skip(1).Any(meal=>!whiteFish.SequenceEqual(PullWith(meal))))
                    throw new InvalidDataException(profiles[profile]+" tug prop must be independent of meals");
            }
            if(reference!=null)
            {
                // Both tracks start on the same beat. Let the springs reach a
                // periodic orbit and export a full cycle, including the seam.
                var frames=pack.Modes["高兴"].Frames;
                var oldKeys=frames.Select(f=>CatPose.Read(reference.RootElement.GetProperty(f.Pose!))).ToArray();
                var tracks=new[]{new CatTransition(),new CatTransition()};
                for(int tick=0;tick<75;tick++)
                for(int version=0;version<2;version++)
                {
                    int k=tick/5%3;
                    var target=version==0?oldKeys[k]:Key("高兴",k);
                    var sample=tracks[version].Sample(target,"高兴",100,tick%5*20,tick*20)!;
                    if(tick<60)continue;
                    var portraitBytes=CursorRig.CatSurface.Draw(sample,doc.RootElement,tile,1,pack:pack);
                    int pos=(tick-60)*2+version;
                    sheet.WritePixels(new System.Windows.Int32Rect(pos%10*tile,joyY+(3*profile+pos/10)*tile,
                        tile,tile),portraitBytes,tile*4,0);
                }
            }
            var home=Key("外出");
            Put(202,firstPreset+profile,home,doc.RootElement);
            // Use the blank strip beside the three columns of portraits.
            var tearPreview=CursorRig.CatSurface.Draw(seatedEyes.WithEyes(tears),doc.RootElement,eyeTile,1,pack:pack);
            sheet.WritePixels(new System.Windows.Int32Rect(3000+profile%eyeColumns*eyeTile,rows*side+profile/eyeColumns*eyeTile,
                eyeTile,eyeTile),tearPreview,eyeTile*4,0);
            // Native-size transparent tiles double as the portable PNG fallbacks.
            var portrait=CursorRig.CatSurface.Draw(home,doc.RootElement,1000,1,pack:pack);
            sheet.WritePixels(new System.Windows.Int32Rect(profile%3*1000,rows*side+profile/3*1000,1000,1000),portrait,4000,0);
        }
        // Full alpha samples for spotting contact and clipping problems at desktop scale.
        var shots=new (string Mode,int Frame)[]{
            ("静坐",0),("走路",1),("轻晃提起",0),("探头",0),("趴着",0),("翻滚",2),
            ("食物",0),("投食",1),("投食-探头",1),("高兴",0),("扒鱼",3),("落地",1),
            ("外出",0),("摸摸头",1),("生气",0),("跳起",0),("蠕动",0),("走路",2)};
        int sampleRow=0;
        foreach(var name in new[]{"萤绒绒","月咪","腾咪","薄荷猫","谐乐小喵","不死途","焦糖糕"})
        {
            var appearance=AppearanceLayers.Freeze(AppearanceLibrary.Builtin(name));
            foreach(var (mode,frame) in shots)
            {
                var pose=Key(mode,frame).Timed(mode,0);
                var sample=CursorRig.CatSurface.Draw(pose,appearance,sampleSize,1,pack:pack);
                sheet.WritePixels(new System.Windows.Int32Rect(sampleX,sampleRow++*sampleSize,sampleSize,sampleSize),sample,sampleSize*4,0);
            }
        }
        // Follow the same wrist through a whole roll in both orientations.
        var teng=AppearanceLibrary.Builtin("腾咪");
        var withGuard=AppearanceLayers.Freeze(teng);
        teng["goldGuard"]=false;
        var withoutGuard=AppearanceLayers.Freeze(teng);
        foreach(int facing in new[]{1,-1})
        for(int k=0;k<6;k++)
        {
            var key=Key("翻滚",k);
            var guarded=CursorRig.CatSurface.Draw(key,withGuard,sampleSize,facing,pack:pack);
            var plain=CursorRig.CatSurface.Draw(key,withoutGuard,sampleSize,facing,pack:pack);
            if(guarded.SequenceEqual(plain))throw new InvalidDataException($"Missing paw guard in roll {facing}/{k}");
            sheet.WritePixels(new System.Windows.Int32Rect(sampleX,sampleRow++*sampleSize,sampleSize,sampleSize),guarded,sampleSize*4,0);
        }
        var mint=AppearanceLibrary.Builtin("薄荷猫");
        var withPatch=AppearanceLayers.Freeze(mint);
        mint["starPatch"]=false;
        var withoutPatch=AppearanceLayers.Freeze(mint);
        foreach(int facing in new[]{1,-1})
        {
            var seat=Key("静坐");
            var covered=CursorRig.CatSurface.Draw(seat,withPatch,sampleSize,facing,pack:pack);
            var uncovered=CursorRig.CatSurface.Draw(seat,withoutPatch,sampleSize,facing,pack:pack);
            if(covered.SequenceEqual(uncovered))throw new InvalidDataException($"Missing eye patch {facing}");
            foreach(var frame in new[]{covered,uncovered})
                sheet.WritePixels(new System.Windows.Int32Rect(sampleX,sampleRow++*sampleSize,sampleSize,sampleSize),frame,sampleSize*4,0);
        }
        foreach(string mode in new[]{"投食","投食-探头"})
        for(int k=0;k<6;k++)
        {
            var key=Key(mode,k).Timed(mode,0);
            var sip=CursorRig.CatSurface.Draw(key,withPatch,sampleSize,1,pack:pack);
            sheet.WritePixels(new System.Windows.Int32Rect(sampleX,sampleRow++*sampleSize,sampleSize,sampleSize),sip,sampleSize*4,0);
        }
        const int biteSize=sampleSize/2;
        var robin=AppearanceLibrary.Builtin("谐乐小喵");
        var clothed=AppearanceLayers.Freeze(robin);
        robin["featherWings"]=false;
        var wingless=AppearanceLayers.Freeze(robin);
        robin["featherWings"]=true;
        // Compare the final composited pixels. A wing drawn completely under
        // the torso or the box must fail even when its bone moves correctly.
        foreach(var mode in pack.Modes.Values)
        foreach(var frame in mode.Frames)
        {
            if(pack.CatAt(frame) is not {HasBody:true} body)continue;
            var key=body.Timed(mode.Id,0);
            foreach(int direction in new[]{1,-1})
            {
                var on=CursorRig.CatSurface.Draw(key,clothed,side,direction,pack:pack);
                var off=CursorRig.CatSurface.Draw(key,wingless,side,direction,pack:pack);
                int changed=0;
                for(int i=0;i<on.Length;i+=4)
                    if(Math.Abs(on[i+2]-off[i+2])>16||Math.Abs(on[i+3]-off[i+3])>32)changed++;
                if(changed<80)throw new InvalidDataException($"Wings occluded in {mode.Id}/{frame.Pose}/{direction}: {changed}");
            }
        }
        foreach(int facing in new[]{1,-1})
        {
            var seat=Key("静坐");
            var dressedRobin=CursorRig.CatSurface.Draw(seat,clothed,sampleSize,facing,pack:pack);
            // A leaked belly clip can leave a visible body but cut away the entire forehead.
            // Check the skull centre in both orientations independently of palette colours.
            int foreheadX=(facing==1?545:455)*sampleSize/1000;
            int foreheadY=525*sampleSize/1000;
            if(dressedRobin[(foreheadY*sampleSize+foreheadX)*4+3]<240)
                throw new InvalidDataException($"Missing forehead in seated pose {facing}");
            foreach(string item in new[]{"songHalo","featherWings","starCape","lilacTail"})
            {
                robin[item]=false;
                var removed=CursorRig.CatSurface.Draw(seat,AppearanceLayers.Freeze(robin),sampleSize,facing,pack:pack);
                if(dressedRobin.SequenceEqual(removed))throw new InvalidDataException($"Missing {item} {facing}");
                robin[item]=true;
            }
            int cakeRow=0;
            int cakeX=sampleX+(facing==1?0:biteSize);
            foreach(string mode in new[]{"投食","投食-探头"})
            for(int k=0;k<4;k++)
            {
                var key=Key(mode,k).Timed(mode,0);
                var bite=CursorRig.CatSurface.Draw(key,clothed,biteSize,facing,pack:pack);
                sheet.WritePixels(new System.Windows.Int32Rect(cakeX,sampleRow*sampleSize+cakeRow++*biteSize,biteSize,biteSize),bite,biteSize*4,0);
            }
        }
        var caramel=AppearanceLibrary.Builtin("焦糖糕");
        foreach(int facing in new[]{1,-1})
        {
            var seat=Key("静坐");
            var dressed=CursorRig.CatSurface.Draw(seat,AppearanceLayers.Freeze(caramel),side,facing,pack:pack);
            foreach(string item in new[]{"nightFlower","moonHook","petalCollar"})
            {
                caramel[item]=false;
                var bare=CursorRig.CatSurface.Draw(seat,AppearanceLayers.Freeze(caramel),side,facing,pack:pack);
                if(bare.SequenceEqual(dressed))throw new InvalidDataException($"Missing {item} {facing}");
                caramel[item]=true;
            }
        }
        // Compare silhouettes on the same motion sample, with the same pale
        // marking on both. Use the unused area to the right of the portraits.
        const int proofSide=300;
        var trial=AppearanceLibrary.Builtin("不死途");
        foreach(int facing in new[]{1,-1})
        {
            var dressed=CursorRig.CatSurface.Draw(seatedEyes,AppearanceLayers.Freeze(trial),side,facing,pack:pack);
            foreach(var key in new[]{"rangerHat","crescentCollar","whiteTip"})
            {
                trial[key]=false;
                var removed=CursorRig.CatSurface.Draw(seatedEyes,AppearanceLayers.Freeze(trial),side,facing,pack:pack);
                if(removed.SequenceEqual(dressed))throw new InvalidDataException($"Missing {key} {facing}");
                trial[key]=true;
            }
        }
        var round=AppearanceLayers.Freeze(trial);
        trial["brushTail"]=true;
        var brush=AppearanceLayers.Freeze(trial);
        int pairIndex=0;
        void TailPair(CatPose pose,int facing=1)
        {
            var before=CursorRig.CatSurface.Draw(pose,round,proofSide,facing,pack:pack,useTrack:false);
            var after=CursorRig.CatSurface.Draw(pose,brush,proofSide,facing,pack:pack,useTrack:false);
            if(pairIndex<2&&before.SequenceEqual(after))throw new InvalidDataException("Tail profile switch had no effect");
            int x=3000+eyeColumns*eyeTile+pairIndex%3*proofSide*2,y=rows*side+pairIndex/3*proofSide;
            foreach(var data in new[]{before,after})
            {
                sheet.WritePixels(new System.Windows.Int32Rect(x,y,proofSide,proofSide),data,proofSide*4,0);
                x+=proofSide;
            }
            pairIndex++;
        }
        foreach(string id in new[]{"静坐","走路","轻晃提起","趴着","跳起","蠕动","外出","落地"})
            TailPair(Key(id).Timed(id,0));
        TailPair(Key("静坐").Timed("静坐",0),-1);
        TailPair(Key("走路").Timed("走路",0),-1);
        foreach(var (id,keys,ms,substeps) in new[]{("走路",3,80,4),("翻滚",6,65,3),("轻晃提起",2,350,4)})
        {
            var motion=new CatTransition();
            int period=keys*ms;
            for(int n=0;n<keys*substeps*3;n++)
            {
                int now=n*ms/substeps;
                var pose=motion.Sample(Key(id,now/ms%keys),id,ms,now%ms,now,modeAge:now)!;
                if(now>=2*period)TailPair(pose);
            }
        }
        var preview=PreviewImage(pack,"吸引");
        var pixels=new byte[320*1280*4];
        preview.CopyPixels(new System.Windows.Int32Rect(0,0,320,1280),pixels,320*4,0);
        sheet.WritePixels(new System.Windows.Int32Rect(0,101*side,320,1280),pixels,320*4,0);
        var roll=new CatTransition();
        roll.Sample(Key("翻滚",5),"翻滚",32,0,0);
        for(int i=0;i<columns;i++)
            Put(18,i,roll.Sample(Key("翻滚"),"翻滚",32,i*7,i*7)!,pack.Appearance);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(sheet));
        using var file=File.Create(output);
        encoder.Save(file);
    }
}
