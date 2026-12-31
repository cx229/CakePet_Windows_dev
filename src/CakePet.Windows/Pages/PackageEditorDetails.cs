using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using CakePet.Core;
using Frame = CakePet.Core.Frame;
namespace CakePet.Windows;
internal sealed partial class PackageEditorPage
{
    // Single-frame inspector; live playback uses AnimationPreviewPanel.
    private sealed class FramePreview:Grid
    {
        private readonly Canvas canvas=new(){Width=180,Height=180,ClipToBounds=true};
        private readonly TextBlock info=Ui.Text("",11,true);
        private readonly Image image=new(){Stretch=Stretch.Fill};
        private readonly Rectangle outline=new(){Stroke=new SolidColorBrush(Color.FromRgb(121,184,255)),StrokeThickness=1};
        private readonly Line h=new(){Stroke=Brushes.Orange,StrokeThickness=1.5},v=new(){Stroke=Brushes.Orange,StrokeThickness=1.5};
        public FramePreview()
        {
            RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            canvas.Background=Ui.Brush("Canvas");canvas.Children.Add(image);canvas.Children.Add(outline);canvas.Children.Add(h);canvas.Children.Add(v);
            var border=new Border{BorderBrush=Ui.Brush("Muted"),BorderThickness=new Thickness(1),Child=canvas,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,4,0,8)};Children.Add(border);SetRow(info,1);Children.Add(info);
        }
        public void Show(WpfImageCache cache,Frame frame,int side,bool anchor=true)
        {
            try
            {
                var bitmap=cache.Get(frame);var geometry=cache.Geometry(frame);var scale=180.0/side;
                image.Source=bitmap;image.Width=outline.Width=geometry.Width*scale;image.Height=outline.Height=geometry.Height*scale;
                Canvas.SetLeft(image,geometry.Left*scale);Canvas.SetTop(image,geometry.Top*scale);Canvas.SetLeft(outline,geometry.Left*scale);Canvas.SetTop(outline,geometry.Top*scale);
                double x=geometry.AnchorX*scale,y=geometry.AnchorY*scale;h.X1=x-6;h.X2=x+6;h.Y1=h.Y2=y;v.X1=v.X2=x;v.Y1=y-6;v.Y2=y+6;
                h.Visibility=v.Visibility=anchor?Visibility.Visible:Visibility.Collapsed;outline.Visibility=Visibility.Visible;
                info.Text=anchor?"画布 "+side+" × "+side+" · 锚点 ("+geometry.AnchorX+", "+geometry.AnchorY+")":"位移 ("+frame.Dx+", "+frame.Dy+")";
            }
            catch{image.Source=null;outline.Visibility=h.Visibility=v.Visibility=Visibility.Collapsed;info.Text="图片不可用";}
        }
        public void Error(string text){image.Source=null;outline.Visibility=h.Visibility=v.Visibility=Visibility.Collapsed;info.Text=text;}
    }
    private static Frame DraftFrame(JsonObject frame)
    {
        var (lo,hi)=FrameDelay(frame);return new Frame(frame["res"]?.ToString()??"",new Interval(lo,hi),ReadInt(frame["dx"],0),ReadInt(frame["dy"],0),ReadInt(frame["anchorX"],-1),frame["anchorY"]==null?null:ReadInt(frame["anchorY"],0),frame["verticalAlign"]?.ToString()??"bottom",frame["transform"]?.ToString()??"none",frame["pose"]?.ToString()??"idle");
    }
    private static void UpdateCaption(StackPanel panel,string note)
    {
        if(panel.Children.Count==1)panel.Children.Add(Ui.Text(note,12,true));else ((TextBlock)panel.Children[1]).Text=note;
    }
    private bool TrySetFunctionPool(string path,IEnumerable<string> ids)
    {
        var result=ids.Distinct().ToArray();
        editor.SetPool(path,result);Changed();return true;
    }
    private static bool ValidChain(RolePackage pack,string id)
    {
        var visited=new HashSet<string>();string? next=id;while(next!=null&&visited.Add(next)){if(!pack.Modes.TryGetValue(next,out var mode))return false;if(mode.Loop==LoopKind.Infinite)return true;next=mode.Next;}return true;
    }
    private string BoundFunctions(string id)
    {
        if(editor.IsAuthored)
        {
            var uses=editor.AuthoredActions().Where(x=>x.Action["type"]?.ToString()=="animation.set"&&(x.Action["modes"] as JsonArray)?.Any(m=>m?.ToString()==id)==true).ToArray();
            var names=uses.Select(x=>x.Id).Distinct().ToArray();
            if(names.Length==0)return "未绑定";
            return names.Length==1?(editor.Function(names[0])["name"]?.ToString()??names[0])+(uses.Length>1?" · "+uses.Length+" 处引用":""):names.Length+" 个功能 · "+uses.Length+" 处引用";
        }
        var paths=editor.FunctionPaths().Where(path=>editor.Function(path)["modes"]!.AsArray().Any(x=>x?.ToString()==id)).Select(FunctionTitle).ToArray();return paths.Length==0?"未绑定":string.Join(" · ",paths);
    }
    private bool EditAuthoredAnimationBindings(string id)
    {
        var original=editor.Functions.Where(x=>x.Value is JsonObject).ToDictionary(x=>x.Key,x=>x.Value!.ToJsonString());
        var drafts=original.ToDictionary(x=>x.Key,x=>JsonNode.Parse(x.Value)!.AsObject());
        var dialog=EditorDialog("绑定功能",680,620);var panel=new StackPanel();var summary=Ui.Text("",12,true);panel.Children.Add(summary);var list=new StackPanel();panel.Children.Add(list);
        var expandedGroups=new HashSet<string>();var expandedFunctions=new HashSet<string>();
        string[] Groups(JsonObject fn)=>(fn["groups"] as JsonArray)?.Select(x=>x?.ToString()??"").Where(x=>x.Length>0).DefaultIfEmpty("未分组").ToArray()??new[]{"未分组"};
        JsonObject[] Refs(JsonObject fn)=>editor.ActionNodes(fn["actions"] as JsonArray).Where(x=>x["type"]?.ToString()=="animation.set").ToArray();
        bool Has(JsonObject action)=>(action["modes"] as JsonArray)?.Any(x=>x?.ToString()==id)==true;
        int Count(JsonObject fn)=>Refs(fn).Count(Has);
        foreach(var item in drafts.Where(x=>Count(x.Value)>0)){expandedFunctions.Add(item.Key);foreach(var group in Groups(item.Value))expandedGroups.Add("binding:"+group);}
        void Draw()
        {
            list.Children.Clear();var bound=drafts.Values.Count(x=>Count(x)>0);var total=drafts.Values.Sum(Count);summary.Text=total==0?"未绑定功能":"已绑定 "+bound+" 个功能 · "+total+" 处引用";
            void AnimationRow(StackPanel target,JsonArray owner,JsonObject action,string title)
            {
                var modes=(action["modes"] as JsonArray)?.Select(x=>x?.ToString()??"").ToArray()??Array.Empty<string>();
                var check=ResourceCheck(modes.Contains(id));var note=ActionParameterSummary(action);
                void Toggle(bool on)
                {
                    if(on)action["modes"]=StringNodes(modes.Append(id).Distinct());
                    else if(modes.Length==1&&modes.Contains(id))
                    {
                        if(MessageBox.Show("这是该动画行为中的最后一个动画。取消绑定将移除此动画行为，其他行为与组合保持不变。","取消绑定",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){Draw();return;}owner.Remove(action);
                    }
                    else action["modes"]=StringNodes(modes.Where(x=>x!=id));Draw();
                }
                check.Click+=(_,_)=>Toggle(check.IsChecked==true);
                target.Children.Add(Ui.Card(Ui.Pair(ClickableEditorBody(Ui.Caption(title,note),()=>Toggle(!Has(action))),check)));
            }
            void NewAction(StackPanel target,JsonArray array,JsonObject fn)
            {
                if((fn["conditions"]?.ToJsonString()??"").Contains("role.instanceCreated",StringComparison.Ordinal))return;
                target.Children.Add(Ui.Light("＋ 新建动画行为",()=>{var action=EditActionVisual(new JsonObject{["type"]="animation.set",["modes"]=StringNodes(new[]{id})},fn["scope"]?.ToString()??"role");if(action==null)return;var modes=(action["modes"] as JsonArray)?.Select(x=>x?.ToString()??"")??Enumerable.Empty<string>();action["modes"]=StringNodes(modes.Append(id).Distinct());array.Add(action);Draw();}));
            }
            void Tree(StackPanel target,JsonArray array,JsonObject fn,int depth)
            {
                if(depth>48)return;
                foreach(var action in array.OfType<JsonObject>().ToArray())
                {
                    var type=action["type"]?.ToString()??"";
                    if(type=="animation.set")AnimationRow(target,array,action,"设置动画");
                    else if(action["actions"] is JsonArray children){var group=new StackPanel();group.Children.Add(Ui.Caption(ActionPickerName(type),action["conditions"] is JsonObject guard?"执行条件："+DescribeCondition(guard):""));var nested=new StackPanel{Margin=new Thickness(8,0,0,0)};Tree(nested,children,fn,depth+1);group.Children.Add(nested);target.Children.Add(Ui.Card(group));}
                }
                NewAction(target,array,fn);
            }
            var groups=(editor.Document["functionGroups"] as JsonArray)?.Select(x=>x?.ToString()??"")??Enumerable.Empty<string>();
            foreach(var group in groups.Concat(drafts.Values.SelectMany(Groups)).Append("未分组").Distinct())
            {
                var members=drafts.Where(x=>Groups(x.Value).Contains(group)).ToArray();if(members.Length==0)continue;var body=new StackPanel();var folder=ResourceFolder("binding:"+group,group,members.Length+" 项",body,state:expandedGroups);
                LoadOnExpand(folder,()=>{foreach(var pair in members)
                {
                    var fn=pair.Value;var key=pair.Key;var title=fn["name"]?.ToString()??key;var condition=DescribeCondition(fn["conditions"]);var refs=Refs(fn);var count=Count(fn);
                    if(fn["actions"] is not JsonArray array){array=new JsonArray();fn["actions"]=array;}
                    var card=new StackPanel();var simple=refs.Length==1&&!array.OfType<JsonObject>().Any(a=>a["actions"] is JsonArray);
                    if(simple){AnimationRow(card,array,refs[0],title);card.Children.Add(Ui.Text("功能条件："+condition,11,true));}
                    else card.Children.Add(Ui.Caption(title,condition+" · "+(count==0?"未绑定":count+" 处引用")));
                    var nested=new StackPanel{Margin=new Thickness(8,0,0,0)};
                    var details=new Expander{Style=(Style)Application.Current.FindResource("ResourceFolderStyle"),Header=Ui.Text(simple?"其他绑定位置":"绑定位置",13),Content=nested,IsExpanded=expandedFunctions.Contains(key),Margin=new Thickness(0,4,0,4)};
                    details.Expanded+=(_,e)=>{if(e.Source==details)expandedFunctions.Add(key);};details.Collapsed+=(_,e)=>{if(e.Source==details)expandedFunctions.Remove(key);};
                    LoadOnExpand(details,()=>{if(simple)NewAction(nested,array,fn);else Tree(nested,array,fn,0);});card.Children.Add(details);body.Children.Add(Ui.Card(card));
                }});list.Children.Add(folder);
            }
        }
        Draw();DialogBody(dialog,panel,()=>{
            var changes=drafts.Where(x=>x.Value.ToJsonString()!=original[x.Key]).ToArray();
            if(changes.Any(x=>editor.Functions[x.Key]?.ToJsonString()!=original[x.Key])){MessageBox.Show("功能已在其他窗口修改，请重新打开绑定弹窗。");return;}
            foreach(var change in changes)editor.Functions[change.Key]=change.Value.DeepClone();if(changes.Length>0)Changed();dialog.DialogResult=true;
        });return dialog.ShowDialog()==true;
    }
    private bool EditFunctionBindings(string id)
    {
        if(editor.IsAuthored)return EditAuthoredAnimationBindings(id);
        var paths=requiredPaths.Concat(editor.FunctionPaths()).Distinct().ToArray();var picked=paths.Where(path=>editor.Function(path)["modes"]!.AsArray().Any(x=>x?.ToString()==id)).ToHashSet();
        var dialog=EditorDialog("绑定到功能",600,620);var list=new StackPanel();var state=new HashSet<string>();
        foreach(var group in paths.GroupBy(x=>requiredPaths.Contains(x)?x.Split('/')[0]:"未定义"))
        {
            var body=new StackPanel();var folder=ResourceFolder(group.Key,FunctionTitle(group.Key),group.Count()+" 个功能",body,state:state);
            LoadOnExpand(folder,()=>{foreach(var path in group){var check=ResourceCheck(picked.Contains(path));check.IsEnabled=requiredPaths.Contains(path);check.Click+=(_,_)=>{if(check.IsChecked==true)picked.Add(path);else picked.Remove(path);};body.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(FunctionTitle(path)),check)));}});list.Children.Add(folder);
        }
        DialogBody(dialog,list,()=>{
            var updates=paths.Where(requiredPaths.Contains).Select(path=>(Path:path,Old:editor.Function(path)["modes"]!.AsArray().Select(x=>x?.ToString()??"").ToArray())).Where(x=>x.Old.Contains(id)!=picked.Contains(x.Path)).Select(x=>(x.Path,Ids:picked.Contains(x.Path)?x.Old.Append(id).Distinct().ToArray():x.Old.Where(n=>n!=id).ToArray())).ToArray();

            var impact=updates.Where(x=>x.Ids.Length==0).Select(x=>FunctionTitle(x.Path)).ToArray();if(impact.Length>0&&MessageBox.Show("以下功能将失去所有绑定动画："+Environment.NewLine+string.Join(Environment.NewLine,impact),"确认解绑",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            foreach(var update in updates)editor.SetPool(update.Path,update.Ids);if(updates.Length>0)Changed();dialog.DialogResult=true;
        });return dialog.ShowDialog()==true;
    }
    private bool EditThinkingPool(JsonObject node,bool markChanged=true)
    {
        var draft=(node["thinking"]?["pool"] as JsonObject)?.DeepClone().AsObject()??new JsonObject();var dialog=EditorDialog("编辑碎碎念",620,600);var page=new DockPanel();var list=new StackPanel();var top=Ui.Pair(Ui.Caption("候选文本","选择文本并调整每条文本的播放时长。"),Ui.Button("选择文本 ›",()=>{}));var button=(Button)top.Children[1];DockPanel.SetDock(top,Dock.Top);page.Children.Add(top);page.Children.Add(list);
        void Refresh(){list.Children.Clear();foreach(var pair in draft.ToArray()){var id=pair.Key;var lo=ReadInt(pair.Value?["min"],500);var hi=Math.Max(lo,ReadInt(pair.Value?["max"],4000));var label=Ui.Caption(editor.Thinkings[id]?["text"]?.ToString()??"缺失文本 · "+id,lo+"–"+hi+" ms");var actions=new StackPanel{Orientation=Orientation.Horizontal};actions.Children.Add(Ui.Light("时长 ›",()=>{var result=EditInterval("碎碎念播放时长",lo,hi,0);if(result is {} value){draft[id]=new JsonObject{["min"]=value.Min,["max"]=value.Max};UpdateCaption(label,value.Min+"–"+value.Max+" ms");}}));actions.Children.Add(Ui.Light("移除",()=>{draft.Remove(id);Refresh();}));list.Children.Add(Ui.Card(Ui.Pair(label,actions)));}}
        button.Click+=(_,_)=>{var result=PickResources("碎碎念",draft.Select(x=>x.Key),true);if(result==null)return;var next=new JsonObject();foreach(var id in result)next[id]=draft[id]?.DeepClone()??new JsonObject{["min"]=500,["max"]=4000};draft=next;Refresh();};Refresh();
        DialogBody(dialog,page,()=>{if(node["thinking"] is not JsonObject config){config=new JsonObject{["policy"]="cycle"};node["thinking"]=config;}config["pool"]=draft;if(markChanged)Changed();dialog.DialogResult=true;});return dialog.ShowDialog()==true;
    }
}
