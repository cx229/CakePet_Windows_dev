using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace CakePet.Windows;

internal sealed partial class RoleSettingsPage
{
    private void SetupDebugPage(StackPanel page,Func<IReadOnlyList<LivePet>> instances,Action<Guid> debugInstance)
    {
        var picker=new ComboBox{DisplayMemberPath="Value",SelectedValuePath="Key",MinWidth=180};
        page.Children.Add(Ui.Card(Ui.SettingsRow("运行实例","选择要查看的角色实例",picker)));
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
        var toggle=Ui.Button("打开调试窗口",()=>{if(picker.SelectedValue is Guid id)debugInstance(id);});
        PetDebugSnapshot? latest=null;
        var copy=Ui.Button("复制调试信息",()=>{
            if(latest==null)return;
            try{Clipboard.SetText(latest.ToText());}
            catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show("剪贴板正被占用，请稍后重试。","复制调试信息");}
        });
        toggle.IsEnabled=copy.IsEnabled=false;actions.Children.Add(toggle);actions.Children.Add(copy);page.Children.Add(actions);
        var status=Ui.Text("角色尚未召唤",12,true);status.Margin=new Thickness(0,0,0,8);page.Children.Add(status);
        var contents=new StackPanel();page.Children.Add(contents);
        var values=new Dictionary<string,TextBlock>();Guid[] previous=Array.Empty<Guid>();bool initialized=false,updatingChoices=false,sampling=false;int generation=0;
        CancellationTokenSource? lifetime=null,pending=null;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        void Clear(string message){latest=null;copy.IsEnabled=false;values.Clear();contents.Children.Clear();status.Text=message;}
        void UpdateInstances()
        {
            var live=instances().OrderBy(pet=>pet.InstanceNumber).ToArray();var ids=live.Select(pet=>pet.InstanceId).ToArray();
            if(initialized&&previous.SequenceEqual(ids))return;initialized=true;previous=ids;
            var selected=picker.SelectedValue is Guid id&&ids.Contains(id)?id:ids.FirstOrDefault();
            updatingChoices=true;
            try{picker.ItemsSource=live.Select(pet=>new KeyValuePair<Guid,string>(pet.InstanceId,"实例 "+pet.InstanceNumber)).ToArray();picker.SelectedValue=selected==Guid.Empty?null:selected;}
            finally{updatingChoices=false;}
            picker.IsEnabled=toggle.IsEnabled=live.Length>0;generation++;
            Clear(live.Length==0?"角色尚未召唤，召唤后可在这里查看实时信息。":"正在读取实时调试信息…");
        }
        void Show(PetDebugSnapshot snapshot)
        {
            var titles=snapshot.Sections.Select(section=>section.Title).ToArray();
            if(!values.Keys.SequenceEqual(titles))
            {
                values.Clear();contents.Children.Clear();
                foreach(var section in snapshot.Sections)
                {
                    var body=new StackPanel();var heading=Ui.Text(section.Title,15);heading.FontWeight=FontWeights.SemiBold;heading.Margin=new Thickness(0,0,0,6);body.Children.Add(heading);
                    var text=Ui.Text("",12);body.Children.Add(text);values.Add(section.Title,text);contents.Children.Add(Ui.Card(body));
                }
            }
            foreach(var section in snapshot.Sections){var text=string.Join("\n",section.Lines);if(values[section.Title].Text!=text)values[section.Title].Text=text;}
            latest=snapshot;copy.IsEnabled=toggle.IsEnabled=true;toggle.Content=snapshot.WindowOpen?"关闭调试窗口":"打开调试窗口";
            status.Text="实例 "+snapshot.InstanceNumber+" · 更新于 "+DateTime.Now.ToString("HH:mm:ss");
        }
        async Task RefreshAsync()
        {
            if(sampling||!page.IsVisible||!page.IsLoaded||lifetime==null||Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;
            UpdateInstances();if(picker.SelectedValue is not Guid id)return;
            sampling=true;int currentGeneration=generation;
            using var cancellation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);pending=cancellation;
            try
            {
                var reply=await HostConnection.CallAsync(new("debug-snapshot",RoleId:RoleId,InstanceId:id),cancellation:cancellation.Token);
                if(cancellation.IsCancellationRequested||generation!=currentGeneration||!page.IsVisible||!page.IsLoaded)return;
                if(reply.DebugSnapshot is {} snapshot&&snapshot.InstanceId==id)Show(snapshot);
                else{Clear("该实例已召回，等待实例列表更新。");toggle.IsEnabled=false;}
            }
            catch(OperationCanceledException) when(cancellation.IsCancellationRequested){}
            catch(HostRejectedException e){if(generation==currentGeneration&&page.IsVisible)status.Text=e.Message;}
            catch(Exception e){if(generation==currentGeneration&&page.IsVisible)status.Text="读取调试信息失败："+e.Message;}
            finally{if(ReferenceEquals(pending,cancellation))pending=null;sampling=false;}
        }
        void Start(){if(timer.IsEnabled)return;lifetime=new CancellationTokenSource();timer.Start();_ = RefreshAsync();}
        void Stop(){timer.Stop();generation++;pending?.Cancel();lifetime?.Cancel();lifetime?.Dispose();lifetime=null;}
        picker.SelectionChanged+=(_,_)=>{if(updatingChoices)return;generation++;pending?.Cancel();Clear("正在读取实时调试信息…");_ = RefreshAsync();};
        timer.Tick+=(_,_)=>_ = RefreshAsync();
        page.Loaded+=(_,_)=>{if(page.IsVisible)Start();};page.Unloaded+=(_,_)=>Stop();
        page.IsVisibleChanged+=(_,_)=>{if(page.IsVisible&&page.IsLoaded)Start();else Stop();};
    }
}
