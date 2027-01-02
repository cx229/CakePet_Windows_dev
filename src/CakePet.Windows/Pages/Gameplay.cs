using CakePet.Core;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private string selectedPlay="";
    private sealed record PlayTopic(string Key,string Name,BehaviorProfiles.Module? Owner,
        BehaviorProfiles.Page[] Pages,string[] Members,JsonArray? Previews);

    private void RoleFunctions()
    {
        if(role==null)return;
        var model=editor.Preview();var plan=model.Profiles;
        var layout=new DockPanel{Margin=new Thickness(6)};
        var navigation=new StackPanel();
        var sidebar=new DockPanel{Width=218,Margin=new Thickness(0,4,12,0)};
        var search=Input("");var box=Ui.Search(search,"搜索玩法或参数");
        DockPanel.SetDock(box,Dock.Top);sidebar.Children.Add(box);
        var edit=Ui.Light("编辑素材包功能…",()=>OpenPackage("功能"));
        DockPanel.SetDock(edit,Dock.Bottom);sidebar.Children.Add(edit);
        sidebar.Children.Add(new ScrollViewer{Content=navigation,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        DockPanel.SetDock(sidebar,Dock.Left);layout.Children.Add(sidebar);
        var content=new StackPanel{Margin=new Thickness(8,4,8,8),MaxWidth=820};
        var details=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        layout.Children.Add(details);host.Content=layout;
        if(model.Authored is not {} program){
            content.Children.Add(Ui.Text("经典图片帧素材包可在素材包编辑器升级功能配置。",13,true));return;
        }
        bool Visible(string id)=>program.Functions.TryGetValue(id,out var f)&&FunctionProgram.Scope(f)!="preview"&&FunctionProgram.Text(FunctionProgram.Field(f,"visibility"))!="internal";
        string Label(string id)=>FunctionProgram.Text(FunctionProgram.Field(program.Functions[id],"name")) is {Length:>0} t?t:id;
        var schema=editor.Document["behavior"] as JsonObject;
        var topics=new List<PlayTopic>();
        var sources=(schema?["pages"] as JsonArray)?.OfType<JsonObject>().ToList();
        foreach(var page in plan.Pages.Where(p=>p.Modules.Length==0)){
            var source=sources?.FirstOrDefault(n=>n["name"]?.ToString()==page.Name);sources?.Remove(source!);
            topics.Add(new("page:"+topics.Count,page.Name,null,[page],[],source?["previews"] as JsonArray));
        }
        var owned=new HashSet<string>();
        foreach(var module in plan.Modules){
            var members=module.Functions.Where(Visible).Distinct().ToArray();owned.UnionWith(members);
            var pages=plan.Pages.Where(p=>p.Modules.Contains(module.Id)).ToArray();
            if(members.Length==0&&pages.Length==0)continue;
            var def=(schema?["modules"] as JsonObject)?[module.Id] as JsonObject;
            topics.Add(new("module:"+module.Id,module.Name,module,pages,members,def?["previews"] as JsonArray));
        }
        var others=program.Functions.Keys.Where(id=>!owned.Contains(id)&&Visible(id)).ToArray();
        if(others.Length>0)topics.Add(new("other","其他行为",null,[],others,null));
        var links=new Lazy<IReadOnlyList<PackageEditor.MotionLink>>(()=>editor.MotionLinks(model));
        bool Matches(string name)=>name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase);
        IEnumerable<string> Keys(PlayTopic t)=>t.Pages.SelectMany(p=>p.Keys).Where(plan.Parameters.ContainsKey).Distinct();
        void Apply(RoleSettings next){shownPlan=(next.ProfileId,next.ProfileData);role.Update(next);}
        void Draw(bool expand=false){
            navigation.Children.Clear();content.Children.Clear();
            var state=role.Current().Settings;var disabled=plan.Disabled(state);
            var filtered=topics.Where(t=>Matches(t.Name)||t.Pages.Any(p=>Matches(p.Name))||
                t.Members.Any(id=>Matches(Label(id)))||Keys(t).Any(k=>Matches(plan.Parameters[k].Name))).ToList();
            if(filtered.Count==0){content.Children.Add(Ui.Text("没有匹配的玩法",14,true));return;}
            var item=filtered.FirstOrDefault(t=>t.Key==selectedPlay)??filtered[0];selectedPlay=item.Key;
            foreach(var topic in filtered){
                var btn=Ui.Nav("",()=>{selectedPlay=topic.Key;Draw();details.ScrollToTop();});
                var symbol=Ui.Glyph(topic.Owner!=null?
                    "M3,10 L8,15 L18,4 M3,4 L6,4 M14,15 L18,15":
                    "M2,5 L18,5 M2,15 L18,15 M7,2 L7,8 M13,12 L13,18",14);
                var line=new DockPanel();symbol.Margin=new Thickness(0,0,10,0);line.Children.Add(symbol);
                if(topic.Owner is {} owner&&!plan.ModuleOn(state,owner.Id)){
                    var off=Ui.Text("未启用",11,true);DockPanel.SetDock(off,Dock.Right);line.Children.Add(off);
                }
                line.Children.Add(Ui.Text(topic.Name,14));btn.Content=line;
                btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Background=Ui.Brush(item==topic?"AccentSoft":"Surface");
                btn.Margin=new Thickness(0,4,0,1);navigation.Children.Add(btn);
            }
            var enabled=item.Owner==null||plan.ModuleOn(state,item.Owner.Id);
            var title=Ui.Text(item.Name,21);title.FontWeight=FontWeights.SemiBold;
            var header=new StackPanel{Margin=new Thickness(2,4,2,12)};
            var note=Ui.Text(string.Join("  ·  ",new[]{role.Current().Name,plan.Active(state)?.Name,enabled?"调整即时生效":"当前方案未启用，保留已有选项"}.Where(v=>!string.IsNullOrEmpty(v))),12,true);
            if(item.Owner is {} ownerModule){
                var toggle=Ui.Switch(enabled);
                toggle.Click+=(_,_)=>{Apply(plan.SetModule(role.Current().Settings,ownerModule.Id,toggle.IsChecked==true));Draw();};
                header.Children.Add(Ui.Pair(title,toggle));
            }else header.Children.Add(title);
            header.Children.Add(note);content.Children.Add(header);
            if(item.Key!="other"){
                var demos=Samples(model,item.Previews);
                if(demos.Count==0){
                    var ids=item.Members.Concat(Keys(item).SelectMany(plan.FunctionsFor)).ToHashSet();
                    foreach(var clip in links.Value.Where(x=>ids.Contains(x.Function)).Select(x=>x.Entry).Distinct().Where(model.IsPlayable).Take(6))
                        demos.Add(new(clip,[clip],"",""));
                }
                if(demos.Count>0)content.Children.Add(PlaySample(model,demos));
            }
            var values=plan.Values(state);var defaults=plan.Values(state with{ProfileData=""});
            foreach(var page in item.Pages){
                var keys=page.Keys.Distinct().Where(k=>values.ContainsKey(k)&&plan.Parameters.ContainsKey(k)&&plan.Shows(state,k)).ToArray();
                if(keys.Length==0)continue;
                var group=new SettingCard(page.Name==item.Name?"调整表现":page.Name,page.Note,collapsible:false,androidLayout:true);
                group.IsEnabled=enabled&&plan.ShowsPage(state,page,program);
                foreach(var key in keys){
                    var def=plan.Parameters[key];
                    void Set(object v)=>Apply(plan.Write(role.Current().Settings,key,v));
                    if(values[key] is bool on){
                        var sw=Ui.Switch(on);sw.Click+=(_,_)=>Set(sw.IsChecked==true);group.Add(Ui.Pair(Ui.Caption(def.Name,def.Note),sw));
                    }else if(values[key] is double number){
                        var percent=def.Min==0&&def.Max<=1;double scale=percent?100:1;
                        if(def.Min==def.Max){group.Add(Ui.Caption(def.Name,number.ToString()));continue;}
                        double floor=def.Min*scale,ceiling=def.Max*scale,standard=(double)defaults[key]*scale;
                        double step=Math.Min(ceiling-floor,!percent&&def.Max-def.Min<=1?.01:1);
                        var rangeId="play/"+plan.Active(state)?.Id+"/"+key;
                        double low=floor,high=ceiling,normal=standard;
                        if(state.Limits?.TryGetValue(rangeId,out var limit)==true&&limit!=null&&limit.Min>=def.Min&&limit.Max<=def.Max&&
                            (limit.Max-limit.Min)*scale>=step-1e-8){
                            low=limit.Min*scale;high=limit.Max*scale;
                            normal=Math.Clamp(limit.Default is double d&&double.IsFinite(d)?d*scale:standard,low,high);
                        }
                        var rangeEdit=new Ui.RangeEdit(floor,ceiling,standard,(a,b,d)=>{
                            var latest=role.Current().Settings;
                            var map=new Dictionary<string,SettingLimit>(latest.Limits??new()){[rangeId]=new(a/scale,b/scale,d/scale)};
                            var active=(double)plan.Values(latest)[key];
                            latest=latest with{Limits=map};
                            Apply(active<a/scale||active>b/scale?plan.Write(latest,key,Math.Clamp(active,a/scale,b/scale)):latest);
                        });
                        group.Add(Ui.NumberRow(def.Name,def.Note,number*scale,low,high,step,percent?"%":"",v=>Set(v/scale),
                            androidLayout:true,defaultValue:normal,range:rangeEdit));
                    }else if(def.Options.Length>0){
                        var combo=new ComboBox{ItemsSource=def.Options,SelectedItem=values[key],MinWidth=110};
                        combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is string value)Set(value);};
                        group.Add(Ui.SettingsRow(def.Name,def.Note,combo));
                    }else{
                        var input=new TextBox{Text=values[key].ToString(),MinWidth=140,MaxWidth=250};
                        input.LostKeyboardFocus+=(_,_)=>{if(input.IsLoaded)Set(input.Text??"");};
                        group.Add(Ui.SettingsRow(def.Name,def.Note,input));
                    }
                }
                content.Children.Add(group);
            }
            var mouse=item.Members.Any(program.UsesMouseEvents)||item.Owner?.Sections.Contains("mouse")==true;
            if(mouse||item.Owner?.Sections.Contains("feed")==true){
                var go=Ui.Light("前往设置 ›",()=>{section=mouse?0:4;SelectTab("设置");if(mouse)SettingsPage?.OpenMouse();});
                go.IsEnabled=enabled;
                content.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(mouse?"鼠标交互":"投食与觅食",mouse?
                    (program.DesktopCues(state).Count>0?"支持独立的桌面按键反应。":state.MouseFollow&&state.MouseEvents?"跟随时响应按键和滚轮。":"开启跟随与按键反应后生效。"):
                    "在设置里调整食物外观、刷新和移动方式。"),go)));
            }
            if(item.Members.Length==0)return;
            var list=new StackPanel();int count=0;
            foreach(var id in item.Members){
                var on=program.Enabled(program.Functions[id]);if(on&&!disabled.Contains(id))count++;
                var toggle=Ui.Switch(on&&!disabled.Contains(id));toggle.IsEnabled=on&&enabled;
                toggle.Click+=(_,_)=>{Apply(plan.SetFunction(role.Current().Settings,id,toggle.IsChecked==true));Draw(true);};
                var controls=new StackPanel{Orientation=Orientation.Horizontal,Children={toggle,Ui.Light("编辑定义 ›",()=>OpenPackage("功能",id))}};
                if(list.Children.Count>0)list.Children.Add(new Border{Height=1,Background=Ui.Brush("Line"),Margin=new Thickness(0,7,0,7)});
                list.Children.Add(Ui.SettingsRow(Label(id),!on?"素材包中已停用":!enabled?"当前模块已关闭":plan.Links(id),controls,160,380));
            }
            var fold=new Expander{Header=$"单项行为    {count} / {item.Members.Length} 已启用",Content=list,
                IsExpanded=expand||item.Key=="other"||search.Text.Trim().Length>0||enabled&&count==0};
            content.Children.Add(Ui.Card(fold));
        }
        search.TextChanged+=(_,_)=>{Draw();details.ScrollToTop();};Draw();
    }

    private sealed record Sample(string Title,string[] Clips,string Partner,string Travel);
    private static List<Sample> Samples(RolePackage model,JsonArray? definitions)
    {
        var demos=new List<Sample>();
        if(definitions==null)return demos;
        foreach(var def in definitions.OfType<JsonObject>()){
            if(def["clips"] is not JsonArray seq)continue;
            var clips=seq.Select(v=>v?.ToString()??"").Where(model.IsPlayable).ToArray();if(clips.Length==0)continue;
            var partner=def["partner"]?.ToString()??"";
            demos.Add(new(def["title"]?.ToString()??clips[0],clips,model.IsPlayable(partner)?partner:"",def["travel"]?.ToString()??""));
        }
        return demos;
    }

    // A private animation cursor keeps demonstrations independent of the desktop simulation.
    private static FrameworkElement PlaySample(RolePackage model,List<Sample> demos)
    {
        var stage=new Grid{Height=126,ClipToBounds=true};
        var chips=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        var badge=Ui.Text("动作预览",12,true);badge.HorizontalAlignment=HorizontalAlignment.Left;
        var block=new StackPanel{Children={badge,stage,chips}};
        var card=Ui.Card(block);card.Background=Ui.Brush("AccentSoft");
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
        var stills=new WpfImageCache(model);var rng=new Random(1);
        var demo=demos[0];int index=0;long elapsed=0,settled=-1;
        var watch=new System.Diagnostics.Stopwatch();
        var cursors=new AnimationCursor[3];var finished=new bool[3];
        const int travelTime=2600;
        var actors=Enumerable.Range(0,3).Select(_=>new Image{Stretch=Stretch.Uniform,RenderTransformOrigin=new System.Windows.Point(.5,.5)}).ToArray();
        var tracks=actors.Select(_=>new CatTransition()).ToArray();
        foreach(var image in actors)stage.Children.Add(image);
        void Paint(long dt){
            elapsed+=dt;
            bool queue=demo.Travel=="queue",meet=demo.Travel=="meet";
            int count=demo.Partner==""?1:queue?3:2;
            var stride=Math.Min(98,Math.Max(48,(stage.ActualWidth>0?stage.ActualWidth:400)/(count+1)));
            double progress=Math.Min(1,elapsed/(double)travelTime);
            progress=progress*progress*(3-2*progress);
            bool allDone=true;
            for(int i=0;i<actors.Length;i++){
                var img=actors[i];if(i>=count){img.Source=null;continue;}
                var cursor=cursors[i];
                bool walking=queue||demo.Travel=="walk"||meet&&cursor.StartMode is ("走动短距离" or "走路");
                var frame=cursor.FrameIndex;
                cursor.Advance(dt);
                bool cycle=cursor.FrameIndex<frame||cursor.Mode.Frames.Count==1;
                bool loopEnd=cursor.Mode.Loop==LoopKind.Infinite&&cursor.ModeElapsed>=travelTime&&cycle;
                if(!finished[i]&&(cursor.Ended||loopEnd||walking&&progress>=1&&cycle)){
                    if(walking&&progress<1)cursor=new(model,cursor.StartMode,rng);
                    else if(i==0&&index+1<demo.Clips.Length)cursor=new(model,demo.Clips[++index],rng);
                    else{
                        finished[i]=true;
                        if(model.IsPlayable("静坐"))cursor=new(model,"静坐",rng);
                    }
                }
                allDone&=finished[i];cursors[i]=cursor;
                var pose=tracks[i].Sample(model,cursor,elapsed+110*i);
                img.Source=pose==null?stills.Get(cursor.Current):DrawCat(pose,pose.FrameLook.ValueKind==System.Text.Json.JsonValueKind.Object?pose.FrameLook:model.Appearance,model,160);
                img.Width=img.Height=count==1?124:stride*1.12;
                var x=(i-(count-1)*.5)*stride*.96;
                if(meet&&count==2){
                    bool approach=demo.Clips[0] is "走动短距离" or "走路";
                    if((i==0)==approach)x+=(approach?-1:1)*(1-progress)*stride*.85;
                }
                if(queue||demo.Travel=="walk")x+=(progress-.5)*stride*.85;
                img.RenderTransform=new TransformGroup{Children={new ScaleTransform(i>0&&!queue?-1:1,1),new TranslateTransform(x,0)}};
            }
            if(allDone){
                if(settled<0)settled=elapsed;
                if(elapsed-settled>=550)timer.Stop();
            }
        }
        void Start(Sample next,bool animate){
            timer.Stop();tracks=actors.Select(_=>new CatTransition()).ToArray();demo=next;index=0;elapsed=0;settled=-1;
            Array.Clear(finished);
            cursors[0]=new(model,demo.Clips[0],rng);
            if(demo.Partner!="")for(int i=1;i<3;i++)cursors[i]=new(model,demo.Partner,rng);
            badge.Text="动作预览  ·  "+demo.Title+(demo.Partner==""?"":"  ·  用当前形象模拟伙伴");
            foreach(Button b in chips.Children)b.Background=Ui.Brush(Equals(b.Tag,demo)?"Surface":"AccentSoft");
            Paint(0);if(animate){watch.Restart();timer.Start();}
        }
        foreach(var sample in demos){
            var b=Ui.Light("▶  "+sample.Title,()=>Start(sample,true));b.Tag=sample;b.Margin=new Thickness(3);chips.Children.Add(b);
        }
        timer.Tick+=(_,_)=>{Paint(Math.Clamp(watch.ElapsedMilliseconds,1,100));watch.Restart();};
        card.Unloaded+=(_,_)=>{timer.Stop();stills.Clear();};Start(demo,false);
        return card;
    }
}
