using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static ScrollViewer ComicControls(JsonObject mode,Action refresh)
    {
        var panel=new StackPanel{Margin=new Thickness(9)};
        var page=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
        timer.Tick+=(_,_)=>{timer.Stop();refresh();};
        page.Unloaded+=(_,_)=>timer.Stop();
        void Build()
        {
            panel.Children.Clear();
            var cue=mode["comic"] as JsonObject??new JsonObject();
            void Set(string field,JsonNode? value,bool typing=false)
            {
                if(value==null||value.ToString()=="")cue.Remove(field);
                else cue[field]=value;
                if(cue.Parent==null)mode["comic"]=cue;
                timer.Stop();
                if(typing)timer.Start();else refresh();
            }
            ComboBox Choice(string title,string field,string[] labels,string[] values,int fallback=0,bool numeric=false)
            {
                // Keep legacy user-authored cues visible in their own mode.
                if(field=="gesture"&&cue[field]?.ToString() is string saved&&saved is ("sideNap" or "cover" or "deepCoil" or "boxNap"))
                {
                    labels=[..labels,saved=="boxNap"?"纸箱睡":saved=="deepCoil"?"盘成一团·埋脸":saved=="sideNap"?"侧躺睡":"遮脸睡"];
                    values=[..values,saved];
                }
                int index=Array.IndexOf(values,cue[field]?.ToString()??"");
                var box=new ComboBox{ItemsSource=labels,SelectedIndex=index<0?fallback:index,Width=157};
                panel.Children.Add(Ui.Pair(Ui.Text(title,13),box));
                box.SelectionChanged+=(_,_)=>{
                    if(box.SelectedIndex<0)return;
                    var value=values[box.SelectedIndex];
                    Set(field,numeric?JsonValue.Create(int.Parse(value)):JsonValue.Create(value));
                };
                return box;
            }
            panel.Children.Add(Ui.Caption("动作","只修改当前动画，可和已有的表情、装扮叠加。"));
            var body=Choice("身体","gesture",["沿用原动作","扭头","生气","发抖","仰头尖叫","无语","暴怒","跺爪","放松","打瞌睡","点头惊醒","打哈欠","香箱睡","趴着睡","盘成一团","摊平睡","瘫了","伸懒腰","醒来","睡觉全过程"],
                ["","sulk","angry","tremble","scream","blank","rage","stomp","cool","doze","startle","yawn","loaf","prone","coil","sprawl","flop","stretch","wake","sleepCycle"]);
            var tail=Choice("坐姿尾巴","tail",["沿用原动作","侧卷","拍地","甩尾","抖动"],["","curl","tap","lash","shake"]);
            var side=Choice("尾巴位置","side",["左侧","右侧"],["-1","1"],0,true);
            panel.Children.Add(Ui.Caption("漫画气泡","气泡与下方的特效可以同时播放。"));
            var bubble=Choice("内容","bubble",["关闭","省略号","乱麻","文字","问号","感叹号","爱心","空白"],
                ["","dots","scribble","text","question","alert","heart","empty"]);
            var frame=Choice("外框","frame",["对话框","云朵","锯齿","无边框"],["","cloud","burst","none"]);
            var placement=Choice("出现位置","position",["自动","左侧","右侧"],["0","-1","1"],0,true);
            var dots=Choice("点数","dots",["1","2","3","4","5","6"],["1","2","3","4","5","6"],2,true);
            var text=new TextBox{Text=cue["text"]?.ToString()??"",MaxLength=12,Width=157,ToolTip="最多 12 个字"};
            panel.Children.Add(Ui.Pair(Ui.Text("文字",13),text));
            text.TextChanged+=(_,_)=>Set("text",JsonValue.Create(text.Text),true);
            void Sync()
            {
                tail.IsEnabled=body.SelectedIndex<9;
                side.IsEnabled=tail.IsEnabled&&tail.SelectedIndex>0;
                placement.IsEnabled=frame.IsEnabled=bubble.SelectedIndex>0;
                dots.IsEnabled=bubble.SelectedIndex==1;
                text.IsEnabled=bubble.SelectedIndex==3;
            }
            body.SelectionChanged+=(_,_)=>Sync();tail.SelectionChanged+=(_,_)=>Sync();bubble.SelectionChanged+=(_,_)=>Sync();Sync();
            panel.Children.Add(Ui.Caption("叠加特效"));
            var row=new WrapPanel();panel.Children.Add(row);
            foreach(var (field,title) in new[]{("waves","声波"),("anger","怒筋"),("sweat","汗滴"),("smoke","冒烟"),("zzz","Zzz"),("puff","鼻涕泡"),("sigh","叹气")})
            {
                var box=new CheckBox{Content=title,IsChecked=cue[field]?.ToString()=="true",Margin=new Thickness(6,7,9,9)};
                box.Click+=(_,_)=>Set(field,box.IsChecked==true?JsonValue.Create(true):null);
                row.Children.Add(box);
            }
            var delay=new TextBox{Width=80,Text=cue["delay"]?.ToString()??"0",MaxLength=4,ToolTip="0～5000 毫秒"};
            delay.TextChanged+=(_,_)=>{
                if(int.TryParse(delay.Text,out var n))Set("delay",JsonValue.Create(Math.Clamp(n,0,5000)),true);
            };
            delay.LostFocus+=(_,_)=>delay.Text=cue["delay"]?.ToString()??"0";
            panel.Children.Add(Ui.Pair(Ui.Text("特效延迟（毫秒）",13),delay));
            var clear=new WrapPanel();
            clear.Children.Add(Ui.Light("清除特效",()=>{
                foreach(string key in new[]{"bubble","frame","text","dots","position","waves","anger","sweat","smoke","delay","zzz","puff","sigh"})cue.Remove(key);
                timer.Stop();Build();refresh();
            }));
            clear.Children.Add(Ui.Light("还原动作和特效",()=>{
                if(mode["defaultComic"] is {} original)mode["comic"]=original.DeepClone();else mode.Remove("comic");
                timer.Stop();Build();refresh();
            }));
            panel.Children.Add(clear);
        }
        Build();return page;
    }

    private void EditComics(CatPlayer owner,Action record)
    {
        var id=owner.Id;
        if(id==""||!owner.Pack.Modes[id].Frames.Any(f=>owner.Pack.CatAt(f) is {HasBody:true} p&&!p.Has("outing")))
        {Notice.Toast("请选择带角色身体的骨骼动作");return;}
        var draft=owner.ModeData.DeepClone().AsObject();
        var window=EditorDialog("动作与漫画特效 · "+id,875,644);
        var grid=new Grid{Margin=new Thickness(14)};
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(340)});
        var player=new CatPlayer(()=>editor.Document["appearance"] as JsonObject??new JsonObject()){Margin=new Thickness(0,0,12,0)};
        grid.Children.Add(player);
        void Preview()=>player.LoadClip(AnimationPreviewPack(id,draft),id,draft);
        Preview();
        var right=new DockPanel();Grid.SetColumn(right,1);grid.Children.Add(right);
        var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        footer.Children.Add(Ui.Light("取消",()=>window.DialogResult=false));
        footer.Children.Add(Ui.Button("应用到当前动作",()=>window.DialogResult=true,true));
        DockPanel.SetDock(footer,Dock.Bottom);right.Children.Add(footer);
        right.Children.Add(ComicControls(draft,Preview));
        window.Content=grid;
        if(window.ShowDialog()!=true||JsonNode.DeepEquals(owner.ModeData["comic"],draft["comic"]))return;
        if(draft["comic"] is {} value)owner.ModeData["comic"]=value.DeepClone();else owner.ModeData.Remove("comic");
        owner.RefreshEyes(AnimationPreviewPack(id,owner.ModeData));record();
    }
}
