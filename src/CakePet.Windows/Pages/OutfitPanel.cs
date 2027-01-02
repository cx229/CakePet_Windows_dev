using CakePet.Core;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.IO;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private bool editingOutfit;
    private bool OutfitPending()
    {
        if(editingOutfit)Notice.Toast("请先保存或取消右侧的装扮编辑");
        return editingOutfit;
    }
    private static readonly (string Name,string[] Mounts)[] bodySlots=[
        ("头部",["头顶","头"]),("耳部",["左耳","右耳"]),("颈部",["脖子"]),("嘴部",["嘴巴"]),
        ("前爪",["左前爪","右前爪"]),("身体",["重心"]),("背部",["背部"]),("尾巴",["尾尖"]),("特效",["场景"])];
    private static string Slot(JsonObject item)=>bodySlots.FirstOrDefault(x=>x.Mounts.Contains(item["mount"]?.ToString())).Name??"头部";
    private static string TitleOf(JsonObject item)=>item["name"]?.ToString()??item["clip"]?.ToString()??
        Path.GetFileNameWithoutExtension(item["res"]?.ToString())??"铃铛";
    private static JsonObject? ById(JsonNode? items,string id)=>(items as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x=>x["uid"]?.ToString()==id);
    private static JsonArray Items(JsonObject obj,string field)=>(obj[field]??=new JsonArray()).AsArray();
    private void CatExtras(StackPanel panel,StackPanel pinned,Grid right,JsonObject form,Action record,CatPlayer player,Action<bool> editing)
    {
        var outfits=AppearanceCatalog.Outfits;
        // Only mutually exclusive variants replace each other. Tail rings and earrings are separate layers.
        static string Variant(string key)=>key switch
        {
            "liCrown" or "rangerHat" or "silkHat"=>"hat",
            "trailScarf" or "scarf"=>"scarf",
            "visor" or "shades" or "starPatch"=>"glasses",
            "dragonHorns" or "crownHorns"=>"horns",
            _=>key
        };
        // Keep existing layered outfits intact. These pendants share the chin anchor.
        static bool Pendant(string key)=>key is "liBell" or "jadeBeads" or "knotCharm" or "windCharm";
        var search=new TextBox();
        pinned.Children.Add(Ui.Pair(Ui.Search(search,"搜索装扮或来源"),Ui.Light("借用…",()=>Safe(()=>PickPart("wear",(source,part)=>{
            if((form["attachments"] as JsonArray)?.Count>=24){Notice.Toast("最多同时佩戴 24 件装扮");return;}
            EnsureFiles();
            var item=part.Data.DeepClone().AsObject();
            item.Remove("hidden");
            var temp=new JsonObject{["attachments"]=new JsonArray(item)};
            CopyExtras(temp,source,editor);
            var items=Items(editor.Document,"wardrobe");
            var match=items.OfType<JsonObject>().FirstOrDefault(v=>{
                var clone=v.DeepClone().AsObject();clone.Remove("uid");
                var other=item.DeepClone().AsObject();other.Remove("uid");return JsonNode.DeepEquals(clone,other);
            });
            if(match==null){
                item["uid"]=Guid.NewGuid().ToString("N");
                match=item.DeepClone().AsObject();items.Add(match);
            }
            PackageAssets.Credit(form,source.Document,part.Kind,part.Id);
            search.Clear();Switch(match,true);
        })))));
        JsonArray? LibraryItems()=>editor.Document["wardrobe"] as JsonArray;
        JsonObject Current()=>player.ScopedForm(form,LibraryItems(),player.Index);
        void Update(){record();player.RefreshForm();Redraw();}
        void Switch(JsonObject item,bool wear)
        {
            if(player.FrameEditing)player.SetPaused(true);
            var uid=item["uid"]?.ToString();
            if(uid==null)
            {
                uid=Guid.NewGuid().ToString("N");item["uid"]=uid;
                Items(editor.Document,"wardrobe").Add(item.DeepClone());
            }
            if(player.Scope.Kind==RangeKind.Whole)
            {
                var items=Items(form,"attachments");
                if(ById(items,uid) is {} old)items.Remove(old);
                if(wear)items.Add(item.DeepClone());
            }
            else foreach(var owner in player.Targets())
                AppearanceLayers.Ensure(AppearanceLayers.Ensure(player.Patch(owner),"wear"),uid)["hidden"]=!wear;
            Update();
        }
        void Delete(JsonObject item)
        {
            string? id=item["uid"]?.ToString();
            if(id==null)return;
            if(ById(form["attachments"],id)!=null||editor.Modes.Select(x=>x.Value).OfType<JsonObject>().Any(m=>
                m["look"]?["wear"]?[id]!=null||(m["keyframes"] as JsonArray??m["frames"] as JsonArray)?.Any(f=>f is JsonObject&&f["look"]?["wear"]?[id]!=null)==true))
            {Notice.Toast("这件装扮仍在使用，请先摘下并清除相关动作或帧的设置");return;}
            if(Notice.Show("从素材包移除「"+TitleOf(item)+"」？原始资源将保留。","删除装扮",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            LibraryItems()?.Remove(item);Update();
        }
        void Open(string group,JsonObject? item)=>Safe(()=>EditOutfit(right,form,player,group,item,editing,()=>{
            lookChanges[AppearanceLibrary.Name(form)]=form.DeepClone();
            record();search.Clear();
        }));
        int last=-1;string lastClip="";
        void Redraw()
        {
            if(!panel.IsVisible||editingOutfit||player.Id=="")return;
            last=player.Index;lastClip=player.Id;
            var current=Current();
            bool Worn(string key)=>current[key] is {} val?val.ToString()=="true":
                key=="wolfLock"&&current["faceStyle"]?.ToString()=="wolf"||
                key=="bell"&&current["faceStyle"]?.ToString()=="yuan"||(key=="stars"||key=="lightEars")&&current["faceStyle"]?.ToString()=="nuomi"||
                key=="glowTail"&&current["faceStyle"]?.ToString()=="firefly";
            var equipped=current["attachments"] as JsonArray??new JsonArray();
            var catalog=(LibraryItems()??new JsonArray()).OfType<JsonObject>().ToList();
            foreach(var item in (form["attachments"] as JsonArray??new JsonArray()).OfType<JsonObject>())
                if(item["uid"]==null||ById(LibraryItems(),item["uid"]!.ToString())==null)catalog.Add(item);
            var pack=player.Pack;
            var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
            panel.Children.Clear();
            var wearing=new WrapPanel();
            void Quick(Button source,string name,Action<JsonObject> action){
                if(source.Content is not StackPanel content||content.Children[0] is not Image preview)return;
                var tile=Ui.PreviewTile(new Image{Height=33,Source=preview.Source},name+" ×",78,
                    ()=>source.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
                player.Preview(tile,"摘下 · "+name,action);
                tile.ToolTip="摘下"+name;tile.Margin=new Thickness(1);tile.MinWidth=0;tile.Padding=new Thickness(1);
                tile.Background=Ui.Brush("AccentSoft");wearing.Children.Add(tile);
            }
            string query=search.Text.Trim();
            bool Match(string text)=>text.Contains(query,StringComparison.OrdinalIgnoreCase);
            foreach(var (group,_) in bodySlots)
            {
                var builtins=outfits.Where(x=>x.Group==group&&Match(group+x.Name+x.Origin)).ToArray();
                var custom=catalog.Where(x=>Slot(x)==group&&Match(group+TitleOf(x)+"自定义")).ToArray();
                if(query!=""&&builtins.Length+custom.Length==0)continue;
                var add=Ui.Light("＋",()=>Open(group,null));add.ToolTip="新建"+group+"装扮";
                add.Background=Ui.Brush("AccentSoft");add.Margin=new Thickness(0);add.Padding=new Thickness(7,3,7,3);
                var slotKeys=outfits.Where(x=>x.Group==group).Select(x=>x.Key).ToArray();
                var body=FoldGroup(panel,group,slotKeys.Length==0?add:
                    Beside(add,LookReset(player,group+"装扮",Update,slotKeys)));
                var cards=new WrapPanel();body.Children.Add(cards);
                Button Tile(JsonObject trial,string title,bool active,Action click)
                {
                    var image=new Image{Height=63};
                    if(pose!=null)image.Source=Tight(DrawCat(pose.Timed("静坐",0),AppearanceLayers.Freeze(trial),pack,192));
                    var button=Ui.PreviewTile(image,title,79,click);button.Margin=new Thickness(2);button.Padding=new Thickness(2);button.MinWidth=0;Ui.SelectTile(button,active);return button;
                }
                foreach(var item in builtins)
                {
                    var trial=current.DeepClone().AsObject();trial.Remove("attachments");
                    var siblings=outfits.Where(x=>Variant(x.Key)==Variant(item.Key)||
                        item.Group=="颈部"&&x.Group=="颈部"&&(Pendant(item.Key)||Pendant(x.Key))).ToArray();
                    foreach(var x in siblings)trial[x.Key]=x.Key==item.Key;
                    var card=Tile(trial,item.Name,Worn(item.Key),()=>{
                        if(player.FrameEditing)player.SetPaused(true);
                        bool enable=!Worn(item.Key);
                        foreach(var owner in player.Targets())
                        {
                            var patch=player.Patch(owner);
                            if(enable)foreach(var x in siblings)patch[x.Key]=false;
                            patch[item.Key]=enable;
                        }
                        Update();
                    });
                    card.ToolTip=item.Name+" · "+item.Origin;
                    card.IsEnabled=item.Key is not ("bell" or "liBell")||Worn(item.Key)||!equipped.Any(i=>i?["kind"]?.ToString()=="bell");
                    bool remove=Worn(item.Key);
                    void TryOn(JsonObject look){
                        if(!remove)foreach(var x in siblings)look[x.Key]=false;
                        look[item.Key]=!remove;
                    }
                    player.Preview(card,(remove?"摘下 · ":"")+item.Name,TryOn);
                    if(remove)Quick(card,item.Name,TryOn);
                    cards.Children.Add(card);
                }
                foreach(var item in custom)
                {
                    string? id=item["uid"]?.ToString();
                    var worn=id==null?item:ById(equipped,id);
                    var trial=current.DeepClone().AsObject();
                    var sample=(worn??item).DeepClone().AsObject();
                    sample.Remove("mode");sample.Remove("duration");sample.Remove("start");
                    trial["attachments"]=new JsonArray(sample);
                    var card=Tile(trial,TitleOf(item),worn!=null,()=>{
                        if(worn==null&&equipped.Count>=24){Notice.Toast("最多同时佩戴 24 件装扮");return;}
                        Switch(item,worn==null);
                    });
                    void TryCustom(JsonObject look){
                        var list=Items(look,"attachments");
                        var found=id==null?list.OfType<JsonObject>().FirstOrDefault(x=>JsonNode.DeepEquals(x,item)):ById(list,id);
                        if(worn!=null){if(found!=null)list.Remove(found);}
                        else if(found!=null)found.Remove("hidden");
                        else list.Add(item.DeepClone());
                    }
                    player.Preview(card,(worn!=null?"摘下 · ":"")+TitleOf(item),TryCustom);
                    if(worn!=null)Quick(card,TitleOf(item),TryCustom);
                    card.ToolTip=TitleOf(item)+(worn!=null?" · 摘下":" · 佩戴");
                    var menu=Ui.More(("编辑装扮",()=>Open(group,item)),("删除装扮",()=>Delete(item)));
                    menu.HorizontalAlignment=HorizontalAlignment.Right;menu.VerticalAlignment=VerticalAlignment.Top;
                    menu.Width=24;menu.Height=24;menu.ToolTip="管理"+TitleOf(item);
                    var tile=new Grid{Children={card,menu}};
                    if(id!=null)
                    {
                        bool RestoreWear(bool write)
                        {
                            if(player.Scope.Kind==RangeKind.Whole)
                            {
                                var old=BeforeEdit(form)?["attachments"] as JsonArray;
                                var previous=ById(old,id);var now=ById(form["attachments"],id);
                                if(JsonNode.DeepEquals(previous,now))return false;
                                if(!write)return true;
                                var list=Items(form,"attachments");
                                if(now!=null)list.Remove(now);
                                if(previous!=null)list.Insert(Math.Min(old!.IndexOf(previous),list.Count),previous.DeepClone());
                                if(list.Count==0&&old==null)form.Remove("attachments");
                                return true;
                            }
                            bool changed=false;
                            foreach(var owner in player.Targets())
                            {
                                var prior=BeforeEdit(owner)?["look"] as JsonObject;
                                var old=prior?["wear"] as JsonObject;
                                if(!DifferentField(owner["look"]?["wear"] as JsonObject,old,id))continue;
                                if(!write)return true;
                                var patch=player.Patch(owner);
                                var wear=AppearanceLayers.Ensure(patch,"wear");
                                PutBack(wear,old,id);changed=true;
                                if(wear.Count==0&&old==null)patch.Remove("wear");
                                if(patch.Count==0&&prior==null)owner.Remove("look");
                            }
                            return changed;
                        }
                        var reset=ItemReset(TitleOf(item),()=>RestoreWear(false),()=>{if(RestoreWear(true))Update();});
                        reset.HorizontalAlignment=HorizontalAlignment.Left;reset.VerticalAlignment=VerticalAlignment.Top;
                        tile.Children.Add(reset);
                    }
                    cards.Children.Add(tile);
                }
                if(group=="前爪"&&Worn("wrapPaw")||group=="尾巴"&&Worn("wrapTail"))
                {
                    if(!uint.TryParse(current["wrapColor"]?.ToString()?.TrimStart('#'),System.Globalization.NumberStyles.HexNumber,null,out var color))color=0xffffff;
                    var paint=ColorChip("绷带颜色",(color&0xffffff).ToString("X6"),()=>{
                        if(!NativeColorDialog.TryChoose(Window.GetWindow(panel),color|0xff000000u,out var chosen))return;
                        foreach(var owner in player.Targets())player.Patch(owner)["wrapColor"]=(chosen&0xffffff).ToString("X6");
                        Update();
                    });
                    cards.Children.Add(WithRestore(paint,LookReset(player,"绷带颜色",Update,"wrapColor")));
                }
            }
            if(query==""&&wearing.Children.Count>0){
                panel.Children.Insert(0,new Expander{Header=$"已佩戴 · {wearing.Children.Count}",IsExpanded=true,
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=wearing,Margin=new Thickness(0,5,0,8)});
            }
            if(panel.Children.Count==0)panel.Children.Add(Ui.Caption("没有匹配的装扮"));
        }
        search.TextChanged+=(_,_)=>Redraw();
        panel.IsVisibleChanged+=(_,_)=>Redraw();
        player.ScopeChanged+=Redraw;
        player.PositionChanged+=()=>{if(panel.IsVisible&&(lastClip!=player.Id||player.FrameEditing&&player.Paused&&last!=player.Index))Redraw();};
    }

    // Only this panel sees the temporary wardrobe and replacement patches.
    // Browsing clips never creates a patch or commits a change.
    private void EditOutfit(Grid right,JsonObject form,CatPlayer player,string group,JsonObject? original,Action<bool> editing,Action record)
    {
        if(editingOutfit)return;
        var wardrobe=(editor.Document["wardrobe"]?.DeepClone() as JsonArray)??new JsonArray();
        var basis=form.DeepClone().AsObject();
        var equipped=Items(basis,"attachments");
        string id=original?["uid"]?.ToString()??Guid.NewGuid().ToString("N");
        if(original!=null&&original["uid"]==null&&form["attachments"] is JsonArray legacy&&legacy.IndexOf(original) is int at&&at>=0)
            equipped[at]!["uid"]=id;
        var item=ById(wardrobe,id);
        if(item==null)
        {
            item=original?.DeepClone().AsObject()??new JsonObject{["mount"]=bodySlots.First(x=>x.Name==group).Mounts[0],["width"]=128,["z"]=group=="背部"?-1:group=="颈部"?0:1,["y"]=group=="头部"?-28:0};
            item["uid"]=id;wardrobe.Add(item);
        }
        var entered=item.DeepClone().AsObject();
        var priorWear=ById(equipped,id)?.DeepClone() as JsonObject;
        var drafts=new Dictionary<JsonObject,JsonObject>();
        JsonObject? Patch(JsonObject? owner)=>owner!=null&&drafts.TryGetValue(owner,out var patch)?patch:AppearanceLayers.Layer(owner);
        JsonObject View(int i,bool playback)
        {
            var mode=playback||player.Scope.Kind!=RangeKind.Whole?Patch(player.ModeData):null;
            var key=(playback||player.FrameEditing)&&player.Keys is {} list&&i>=0&&i<list.Count?Patch(list[i] as JsonObject):null;
            return AppearanceLayers.Resolve(basis,wardrobe,mode,key);
        }
        bool Ready()=>item["res"]!=null||item["clip"]!=null||item["kind"]!=null;
        void SyncItem()
        {
            if(ById(equipped,id) is {} worn)equipped[equipped.IndexOf(worn)]=item.DeepClone();
        }
        void Set(string field,JsonNode value)
        {
            if(player.Scope.Kind==RangeKind.Whole)
            {
                item[field]=value.DeepClone();
                if(ById(equipped,id)==null)equipped.Add(item.DeepClone());
                SyncItem();
            }
            else foreach(var owner in player.Targets())
            {
                if(!drafts.TryGetValue(owner,out var patch))
                    drafts[owner]=patch=AppearanceLayers.Layer(owner)?.DeepClone().AsObject()??new JsonObject();
                var delta=AppearanceLayers.Ensure(AppearanceLayers.Ensure(patch,"wear"),id);
                if(field=="hidden"||delta["hidden"]?.ToString()=="true")delta["hidden"]=false;
                delta[field]=value.DeepClone();
            }
        }
        if(original!=null&&ById(View(player.Index,false)["attachments"],id)==null)
            Set("hidden",false);
        var box=new DockPanel{Margin=new Thickness(12)};
        var layer=new Border{CornerRadius=new CornerRadius(16),Background=Ui.Brush("Surface"),Child=box,BorderThickness=new Thickness(1),BorderBrush=Ui.Brush("AccentSoft")};
        var head=new StackPanel();
        DockPanel.SetDock(head,Dock.Top);box.Children.Add(head);
        var title=Ui.Text((original==null?"新建":"编辑")+group+"装扮",16,true);
        var scope=Ui.CompactText("",12);scope.Foreground=Ui.Brush("Accent");scope.MaxWidth=150;
        head.Children.Add(Ui.Pair(title,scope));
        var name=new TextBox{Text=original==null?"":TitleOf(item),MaxLength=40,Width=188,ToolTip="装扮名称"};
        head.Children.Add(Ui.Pair(Ui.Caption("名称"),name));
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        DockPanel.SetDock(actions,Dock.Bottom);box.Children.Add(actions);
        var body=new StackPanel();
        var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        box.Children.Add(scroll);
        var source=new ComboBox{Width=185,MaxDropDownHeight=260,IsTextSearchEnabled=true,ToolTip="选择素材包中的图片或动画"};
        var choices=editor.Images().Select(r=>(Field:"res",Id:r,Text:"图片 · "+Path.GetFileName(r)))
            .Concat(player.Pack.Modes.Where(x=>x.Value.Frames.Count>0).Select(x=>(Field:"clip",Id:x.Key,Text:"动画 · "+x.Key))).ToArray();
        source.ItemsSource=choices.Select(x=>x.Text).ToArray();
        source.SelectedIndex=Array.FindIndex(choices,x=>item[x.Field]?.ToString()==x.Id);
        if(item["kind"]==null)body.Children.Add(Ui.Pair(Ui.Caption("素材"),source));
        var controls=new StackPanel();body.Children.Add(controls);
        var sliders=new Dictionary<string,Slider>();
        var previous=player.FrameForm;
        int index=-1;string clip="";
        void Highlight()
        {
            var shown=View(player.Index,true)["attachments"] as JsonArray;
            player.HighlightItem(ById(shown,id) is {} a?shown!.IndexOf(a):-1);
        }
        void Refresh(){player.RefreshForm();Highlight();refreshResets?.Invoke();}
        void Write(string key,JsonNode value)
        {
            if(player.FrameEditing)player.SetPaused(true);
            Set(key,value);Refresh();
        }
        void Bind()
        {
            index=player.Index;clip=player.Id;
            scope.Text=player.Scope.Kind switch{RangeKind.Whole=>"整体形象",RangeKind.Action=>clip,RangeKind.Multiple=>$"已选 {player.Scope.Motions.Count} 个动作",_=>clip+(player.Scope.Selected.Count>1?" · "+player.Scope.Selected.Count+" 帧":" · 第 "+(index+1)+" 帧")};
            controls.Children.Clear();sliders.Clear();
            var view=View(index,false);
            var active=ById(view["attachments"],id);
            var values=active??item;
            controls.IsEnabled=Ready();
            var wear=Ui.Switch(active!=null);
            wear.Click+=(_,_)=>{
                if(player.Scope.Kind==RangeKind.Whole&&wear.IsChecked!=true)
                {if(ById(equipped,id) is {} a)equipped.Remove(a);}
                else Set("hidden",wear.IsChecked!=true);
                Refresh();Bind();
            };
            Button Restore(string key,string label)
            {
                bool Process(bool write)
                {
                    if(player.Scope.Kind==RangeKind.Whole)
                    {
                        if(key=="hidden")
                        {
                            var current=ById(equipped,id);
                            if((current==null)==(priorWear==null))return false;
                            if(!write)return true;
                            if(current!=null)equipped.Remove(current);else equipped.Add(item.DeepClone());
                        }
                        else
                        {
                            if(!DifferentField(item,entered,key))return false;
                            if(!write)return true;
                            PutBack(item,entered,key);SyncItem();
                        }
                        return true;
                    }
                    bool any=false;
                    foreach(var owner in player.Targets())
                    {
                        if(!drafts.TryGetValue(owner,out var patch))continue;
                        var originalPatch=AppearanceLayers.Layer(owner);
                        var old=originalPatch?["wear"]?[id] as JsonObject;
                        var now=patch["wear"]?[id] as JsonObject;
                        if(!DifferentField(now,old,key))continue;
                        if(!write)return true;
                        var entries=AppearanceLayers.Ensure(patch,"wear");
                        now??=AppearanceLayers.Ensure(entries,id);
                        PutBack(now,old,key);any=true;
                        if(now.Count==0&&old==null)entries.Remove(id);
                        if(entries.Count==0&&originalPatch?["wear"]==null)patch.Remove("wear");
                        if(JsonNode.DeepEquals(patch,originalPatch)||patch.Count==0&&originalPatch==null)drafts.Remove(owner);
                    }
                    return any;
                }
                return ItemReset(label,()=>Process(false),()=>{if(Process(true)){Refresh();Bind();}});
            }
            controls.Children.Add(Ui.Pair(Ui.Caption("佩戴"),Beside(wear,Restore("hidden","佩戴"))));
            var options=new StackPanel{IsEnabled=active!=null};controls.Children.Add(options);
            void Choose(string label,string key,string[] ids,string[] labels,string initial)
            {
                var combo=new ComboBox{Width=150,ItemsSource=labels,SelectedIndex=Math.Max(0,Array.IndexOf(ids,values[key]?.ToString()??initial))};
                combo.SelectionChanged+=(_,_)=>{
                    if(combo.SelectedIndex<0)return;
                    string val=ids[combo.SelectedIndex];
                    if(key=="z")Write(key,int.Parse(val));else Write(key,val);
                };
                options.Children.Add(Ui.Pair(Ui.Caption(label),Beside(combo,Restore(key,label))));
            }
            Choose("挂点","mount",CatLayer.Mounts,CatLayer.Mounts,"头顶");
            Choose("层级","z",["-1","0","1"],["身体后方","身体与头之间","前景"],"1");
            var follow=Ui.Switch(values["follow"]?.ToString()!="false");
            follow.Click+=(_,_)=>Write("follow",follow.IsChecked==true);
            options.Children.Add(Ui.Pair(Ui.Caption("跟随挂点旋转"),Beside(follow,Restore("follow","跟随挂点旋转"))));
            void Slide(string key,string label,int min,int max,int initial)
            {
                int value=Math.Clamp(ReadInt(values[key],initial),min,max);
                var s=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true};
                sliders[key]=s;
                var number=Ui.Text(value.ToString(),12,true);
                options.Children.Add(Ui.Pair(Ui.Caption(label),Beside(number,Restore(key,label))));options.Children.Add(s);
                s.ValueChanged+=(_,_)=>{number.Text=s.Value.ToString();Write(key,(int)s.Value);};
            }
            Slide("width","宽度",10,1000,120);Slide("x","水平偏移",-500,500,0);Slide("y","垂直偏移",-500,500,0);
            Slide("angle","旋转角度",-180,180,0);
            Slide("start","延迟显示（毫秒）",0,5000,0);Slide("duration","显示时长（毫秒，0 为持续）",0,10000,0);
            if(item["clip"]!=null)Slide("speed","播放速度（%）",10,300,100);
            Highlight();
        }
        void Moved(){if(clip!=player.Id||player.FrameEditing&&player.Paused&&index!=player.Index)Bind();}
        source.SelectionChanged+=(_,_)=>{
            if(source.SelectedIndex<0)return;
            var selected=choices[source.SelectedIndex];
            item.Remove("res");item.Remove("clip");item[selected.Field]=selected.Id;
            if(string.IsNullOrWhiteSpace(name.Text))name.Text=selected.Field=="clip"?selected.Id:Path.GetFileNameWithoutExtension(selected.Id);
            Set("hidden",false);SyncItem();Refresh();Bind();
        };
        void Close(bool apply)
        {
            if(apply)
            {
                if(!Ready()){Notice.Toast("请选择图片或动画");source.Focus();return;}
                if(string.IsNullOrWhiteSpace(name.Text)){Notice.Toast("请填写装扮名称");name.Focus();return;}
                if(equipped.Count>24||View(player.Index,true)["attachments"] is JsonArray a&&a.Count>24)
                {Notice.Toast("最多同时佩戴 24 件装扮");return;}
                item["name"]=name.Text.Trim();SyncItem();
                editor.Document["wardrobe"]=wardrobe;
                if(equipped.Count>0||form["attachments"]!=null)form["attachments"]=equipped.DeepClone();
                foreach(var (owner,patch) in drafts)owner["look"]=patch;
                foldState[Slot(item)]=true;
            }
            player.ScopeChanged-=Bind;player.PositionChanged-=Moved;
            player.HighlightItem(-1);player.SelectAccessory=null;player.MoveAccessory=null;player.FrameForm=previous;
            right.Children.Remove(layer);right.PreviewKeyDown-=Keys;
            editingOutfit=false;editing(false);
            if(apply)record();
            player.RefreshForm();player.ScopeChanged?.Invoke();
        }
        void Keys(object sender,KeyEventArgs e)
        {
            if(e.Key==Key.Escape&&!source.IsDropDownOpen){e.Handled=true;Close(false);}
        }
        actions.Children.Add(Ui.Light("取消",()=>Close(false)));
        actions.Children.Add(Ui.Button("保存装扮",()=>Safe(()=>Close(true)),true));
        editingOutfit=true;editing(true);player.FrameForm=i=>View(i,true);
        player.ScopeChanged+=Bind;player.PositionChanged+=Moved;
        player.SelectAccessory=_=>{};
        player.MoveAccessory=(i,k,v)=>{if(sliders.TryGetValue(k,out var s))s.Value=Math.Clamp(v,s.Minimum,s.Maximum);};
        right.Children.Add(layer);right.PreviewKeyDown+=Keys;player.RefreshForm();Bind();
        if(original==null)source.Focus();else name.Focus();
    }
}
