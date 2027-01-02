using CakePet.Core;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Nested dialogs edit detached copies. Closing either level discards its own changes.
    private bool EditBehavior()
    {
        if(!editor.IsAuthored){Notice.Show("请先升级经典素材包的功能格式。");return false;}
        var dialog=EditorDialog("玩法方案与设置页",890,640);
        var shell=new DockPanel();
        var sidebar=new StackPanel{Width=168,Margin=new Thickness(0,0,16,0)};
        DockPanel.SetDock(sidebar,Dock.Left);shell.Children.Add(sidebar);
        string activeGroup="玩法方案";
        var list=new StackPanel();shell.Children.Add(list);
        var draft=editor.Document["behavior"]?.DeepClone() as JsonObject??new();
        JsonObject Table(string key)=>(draft[key]??=new JsonObject()).AsObject();
        var modules=Table("modules");
        var profiles=Table("profiles");
        var parameters=Table("parameters");
        var pages=(draft["pages"]??=new JsonArray()).AsArray();
        var sections=new Dictionary<string,string>{
            ["motion"]="移动",["feed"]="投食",["forage"]="觅食",["thinking"]="碎碎念",
            ["snap"]="吸附边缘",["random"]="随机活动",["mouse"]="鼠标交互"
        };
        static string Name(JsonObject table,string id)=>table[id]?["name"]?.ToString()??id;
        static bool Number(string text,out double value)=>double.TryParse(text,System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out value)&&double.IsFinite(value);
        void Edit(string title,JsonObject? table,string? id,JsonObject? original)
        {
            var item=original?.DeepClone() as JsonObject??new();
            var d=EditorDialog((original==null?"新建":"编辑")+title,570,580);
            var fields=new StackPanel();
            var name=Input(item["name"]?.ToString());FieldRow(fields,"名称",name);
            var note=Input(item["note"]?.ToString());FieldRow(fields,"说明",note);
            var platform=LabeledChoice(new[]{"all","windows","android"},x=>x switch{
                "all"=>"双平台","windows"=>"Windows","android"=>"Android",_=>x},item["platform"]?.ToString()??"all");
            FieldRow(fields,"适用平台",platform);
            var apply=new List<Func<bool>>();
            void Choose(string key,string caption,IEnumerable<string> options,Func<string,string> label)
            {
                fields.Children.Add(Ui.Caption(caption));
                var selected=(item[key] as JsonArray??new()).Select(n=>n?.ToString()??"").ToList();
                foreach(var option in options.Distinct()){
                    var c=new CheckBox{Content=label(option),IsChecked=selected.Contains(option),Margin=new Thickness(4)};
                    c.Click+=(_,_)=>{if(c.IsChecked==true)selected.Add(option);else selected.RemoveAll(k=>k==option);};
                    fields.Children.Add(c);
                }
                apply.Add(()=>{item[key]=StringNodes(selected.Distinct());return true;});
            }
            var isDefault=new CheckBox{Content="创建角色时默认选用",IsChecked=id!=null&&id==draft["default"]?.ToString()||profiles.Count==0};
            if(table==modules){
                Choose("sections","关联的设置分区",sections.Keys,key=>sections[key]);
                Choose("functions","包含的功能",editor.FunctionPaths(),key=>Name(editor.Functions,key));
            }
            if(table==null){
                Choose("keys","显示的参数",parameters.Select(p=>p.Key),key=>Name(parameters,key));
                Choose("modules","任一模块可用时显示（不选则始终显示）",modules.Select(p=>p.Key),key=>Name(modules,key));
            }
            if(table==parameters){
                var type=LabeledChoice(new[]{"number","boolean","string"},k=>k switch{"number"=>"数值","boolean"=>"开关","string"=>"文字或选项",_=>k},item["type"]?.ToString()??"number");
                FieldRow(fields,"类型",type);
                var initial=Input(item["default"]?.ToString()??"0");
                var low=Input(item["min"]?.ToString()??"0");var high=Input(item["max"]?.ToString()??"100");
                var choices=Input(string.Join("，",(item["options"] as JsonArray??new()).Select(x=>x?.ToString())));
                var toggle=new CheckBox{Content="默认开启",IsChecked=bool.TryParse(initial.Text,out var b)&&b};
                var extra=new StackPanel();fields.Children.Add(extra);
                void Redraw(){
                    extra.Children.Clear();
                    if(ChoiceValue(type)=="boolean"){extra.Children.Add(toggle);return;}
                    FieldRow(extra,"默认值",initial);
                    if(ChoiceValue(type)=="number"){FieldRow(extra,"最小值",low);FieldRow(extra,"最大值",high);}
                    else FieldRow(extra,"可选值（逗号分隔，留空可自由输入）",choices);
                }
                type.SelectionChanged+=(_,_)=>Redraw();Redraw();
                apply.Add(()=>{
                    var kind=ChoiceValue(type);item["type"]=kind;
                    if(kind=="number"){
                        if(!Number(low.Text,out var min)||!Number(high.Text,out var max)||!Number(initial.Text,out var value)||value<min||value>max){
                            Notice.Show("请输入有效的数值范围和范围内的默认值。");return false;
                        }
                        item["min"]=min;item["max"]=max;item["default"]=value;
                    }else if(kind=="boolean")item["default"]=toggle.IsChecked==true;
                    else if(kind=="string"){
                        var options=choices.Text.Split(new[]{',','，'},StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
                        if(options.Length>0&&!options.Contains(initial.Text)){Notice.Show("默认值应当在可选值内。");return false;}
                        item["options"]=StringNodes(options.Distinct());item["default"]=initial.Text;
                    }
                    return true;
                });
            }
            if(table==profiles){
                fields.Children.Add(isDefault);
                Choose("modules","启用的功能模块",modules.Select(p=>p.Key),key=>Name(modules,key));
                Choose("hide","隐藏的设置（保留已填数值）",sections.Keys.Concat(parameters.Select(p=>p.Key)),
                    key=>sections.GetValueOrDefault(key)??Name(parameters,key));
                var values=(item["values"]??=new JsonObject()).AsObject();
                fields.Children.Add(Ui.Caption("参数预设","留空沿用参数默认值。"));
                foreach(var (key,definition) in parameters){
                    if(definition is not JsonObject spec)continue;
                    if(spec["type"]?.ToString()=="boolean"){
                        var toggle=LabeledChoice(new[]{"","true","false"},k=>k=="true"?"开启":k=="false"?"关闭":"沿用默认",values[key]?.ToString().ToLowerInvariant()??"");
                        FieldRow(fields,Name(parameters,key),toggle);
                        apply.Add(()=>{var selected=ChoiceValue(toggle);if(selected=="")values.Remove(key);else values[key]=selected=="true";return true;});
                        continue;
                    }
                    if(spec["type"]?.ToString()=="string"&&spec["options"] is JsonArray {Count:>0} options){
                        var pick=LabeledChoice(new[]{""}.Concat(options.Select(v=>v?.ToString()??"")),s=>s==""?"沿用默认":s,values[key]?.ToString()??"");
                        FieldRow(fields,Name(parameters,key),pick);
                        apply.Add(()=>{var selected=ChoiceValue(pick);if(selected=="")values.Remove(key);else values[key]=selected;return true;});
                        continue;
                    }
                    var input=Input(values[key]?.ToString());FieldRow(fields,Name(parameters,key),input);
                    apply.Add(()=>{
                        if(input.Text.Length==0){values.Remove(key);return true;}
                        switch(spec["type"]?.ToString()){
                            case "number":
                                if(!Number(input.Text,out var n)||n<(spec["min"]?.GetValue<double>()??0)||n>(spec["max"]?.GetValue<double>()??100)){
                                    Notice.Show(Name(parameters,key)+" 的预设值超出范围。");return false;
                                }
                                values[key]=n;break;
                            case "string":values[key]=input.Text;break;
                        }
                        return true;
                    });
                }
                var config=(item["settings"]??=new JsonObject()).AsObject();
                var native=new StackPanel();
                fields.Children.Add(new Expander{Header="基础设置预设",Content=native});
                var flightPolicy=LabeledChoice(new[]{""}.Concat(RoleSettingsPage.FlightPolicies).ToArray(),RoleSettingsPage.FlightPolicyName,config["forageStrategy"]?.ToString()??"");
                FieldRow(native,"飞跃觅食策略",flightPolicy);
                apply.Add(()=>{var key=ChoiceValue(flightPolicy);if(key=="")config.Remove("forageStrategy");else config["forageStrategy"]=key;return true;});
                foreach(var entry in RoleSettingCapabilities.Entries.Values.Where(x=>x.Type=="boolean")){
                    var value=config[entry.Key]?.ToString().ToLowerInvariant()??"";
                    var pick=LabeledChoice(new[]{"","true","false"},k=>k=="true"?"开":k=="false"?"关":"沿用",value);
                    FieldRow(native,entry.Name,pick);
                    apply.Add(()=>{var k=ChoiceValue(pick);if(k=="")config.Remove(entry.Key);else config[entry.Key]=k=="true";return true;});
                }
            }
            DialogBody(d,fields,()=>{
                if(string.IsNullOrWhiteSpace(name.Text)){Notice.Show("请填写名称。");return;}
                if(!apply.All(fn=>fn()))return;
                item["name"]=name.Text.Trim();item["note"]=note.Text.Trim();
                if(ChoiceValue(platform)=="all")item.Remove("platform");else item["platform"]=ChoiceValue(platform);
                if(table!=null){
                    var key=id??Guid.NewGuid().ToString("N");table[key]=item;
                    if(table==profiles&&isDefault.IsChecked==true)draft["default"]=key;
                }else if(original==null)pages.Add(item);else pages[pages.IndexOf(original)]=item;
                d.DialogResult=true;
            });
            if(d.ShowDialog()==true)Refresh();
        }
        void Refresh()
        {
            list.Children.Clear();sidebar.Children.Clear();
            foreach(var category in new[]{"玩法方案","功能模块","方案参数","设置页"}){
                var tab=Ui.Light(category,()=>{activeGroup=category;Refresh();});
                tab.Background=Ui.Brush(activeGroup==category?"AccentSoft":"Surface");tab.Margin=new Thickness(0,2,0,4);sidebar.Children.Add(tab);
            }
            sidebar.Children.Add(new Separator{Margin=new Thickness(0,10,0,10)});
            sidebar.Children.Add(Ui.Light("预览玩家设置",()=>Safe(()=>PreviewPlan(draft))));
            sidebar.Children.Add(Ui.Light("检查关联",()=>Safe(()=>CheckSchema(draft))));
            void Group(string title,string hint,JsonObject? table)
            {
                if(activeGroup!=title)return;
                list.Children.Add(Ui.Pair(Ui.Caption(title,hint),Ui.Light("＋ 新建",()=>Edit(title,table,null,null))));
                void Row(string? id,JsonObject obj){
                    var text=obj["name"]?.ToString()??id??title;
                    if(table==profiles&&draft["default"]?.ToString()==id)text+=" · 默认";
                    var actions=new StackPanel{Orientation=Orientation.Horizontal};
                    if(table==profiles){
                        actions.Children.Add(Ui.Light("预览",()=>Safe(()=>PreviewPlan(draft,id))));
                        actions.Children.Add(Ui.Light("复制",()=>{
                            var clone=obj.DeepClone().AsObject();clone["name"]=(obj["name"]?.ToString()??title)+" 副本";
                            Edit(title,profiles,null,clone);
                        }));
                    }
                    actions.Children.Add(Ui.Light("编辑",()=>Edit(title,table,id,obj)));
                    actions.Children.Add(Ui.Light("删除",()=>{
                        if(table!=null&&id!=null){
                            bool Uses(IEnumerable<JsonNode?> items,string key)=>items.OfType<JsonObject>().Any(x=>(x[key] as JsonArray)?.Any(k=>k?.ToString()==id)==true);
                            if(table==modules&&(Uses(profiles.Select(x=>x.Value),"modules")||Uses(pages,"modules"))||
                               table==parameters&&(Uses(pages,"keys")||editor.Document.ToJsonString().Contains("[self.params."+id+"]")||editor.Document["variables"]?.ToJsonString().Contains("\""+id+"\"")==true)){
                                Notice.Show("此项仍被引用，请先解除关联。");return;
                            }
                        }
                        if(Notice.Show("删除「"+text+"」？","删除",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                        if(table==null)pages.Remove(obj);
                        else{
                            table.Remove(id!);
                            if(table==profiles&&draft["default"]?.ToString()==id)draft["default"]=profiles.FirstOrDefault().Key;
                            if(table==parameters)foreach(var p in profiles.Select(x=>x.Value).OfType<JsonObject>()){
                                (p["values"] as JsonObject)?.Remove(id!);
                                if(p["hide"] is JsonArray hide)foreach(var entry in hide.Where(n=>n?.ToString()==id).ToArray())hide.Remove(entry);
                            }
                        }
                        Refresh();
                    }));
                    var note=obj["note"]?.ToString()??"";
                    if(table==parameters&&id!=null){
                        var names=editor.Preview().Profiles.FunctionsFor(id).Select(k=>Name(editor.Functions,k));
                        var labels=string.Join("、",names);
                        if(labels.Length>0)note+=(note.Length>0?" · ":"")+"用于 "+labels;
                    }
                    list.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(text,note),actions)));
                }
                if(table==null){foreach(var page in pages.OfType<JsonObject>())Row(null,page);}
                else foreach(var (id,n) in table)if(n is JsonObject obj)Row(id,obj);
            }
            Group("玩法方案","按角色切换，形象保持不变。",profiles);
            Group("功能模块","未加入模块的功能由原有条件控制。",modules);
            Group("方案参数","可在功能条件中引用。",parameters);
            Group("设置页","选择玩家可以调整的参数。",null);
        }
        Refresh();
        DialogBody(dialog,shell,()=>{editor.Document["behavior"]=draft;Changed();dialog.DialogResult=true;});
        return dialog.ShowDialog()==true;
    }
}
