using CakePet.Core;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private void PreviewPlan(JsonObject schema,string? selected=null)
    {
        var document=editor.Document.DeepClone().AsObject();document["behavior"]=schema.DeepClone();
        var model=RolePackage.FromDraft(editor.Root,document.ToJsonString(),System.IO.File.Exists);
        var plans=model.Profiles;
        var dialog=EditorDialog("玩家设置预览 · 仅本次有效",1060,700);
        var frame=new DockPanel{Margin=new Thickness(12)};
        var pick=new ComboBox{ItemsSource=plans.Choices,SelectedItem=plans.Find(selected)??plans.Find(plans.DefaultId),MinWidth=160};
        var banner=Ui.Pair(Ui.Caption("预览玩法","这里的修改不会写入任何角色。"),pick);
        DockPanel.SetDock(banner,Dock.Top);frame.Children.Add(banner);
        var hostView=new ContentControl();frame.Children.Add(hostView);
        void Render(){
            var settings=plans.Switch(new RoleSettings(),(pick.SelectedItem as BehaviorProfiles.Choice)?.Id??"");
            var test=new RoleEntry(Guid.NewGuid(),Guid.Empty,model.Name,settings);
            hostView.Content=new RoleSettingsPage(()=>test,model,patch=>test=patch(test),()=>{},embedded:true,initialSection:0);
        }
        pick.SelectionChanged+=(_,_)=>Render();Render();dialog.Content=frame;dialog.ShowDialog();
    }
    private void CheckSchema(JsonObject schema)
    {
        var problems=new List<string>();
        JsonObject Table(string key)=>schema[key] as JsonObject??new JsonObject();
        var modules=Table("modules");var profiles=Table("profiles");var parameters=Table("parameters");
        var shown=new HashSet<string>();
        void Check(JsonNode? source,string field,JsonObject targets,string owner){
            foreach(var value in (source?[field] as JsonArray??new JsonArray()).OfType<JsonValue>()){
                if(!targets.ContainsKey(value.ToString()))problems.Add(owner+" · 找不到引用 "+value);
                if(field=="keys")shown.Add(value.ToString());
            }
        }
        foreach(var (key,profile) in profiles)Check(profile,"modules",modules,profile?["name"]?.ToString()??key);
        foreach(var (key,module) in modules)Check(module,"functions",editor.Functions,module?["name"]?.ToString()??key);
        foreach(var page in (schema["pages"] as JsonArray??new JsonArray()).OfType<JsonObject>()){
            var title=page["name"]?.ToString()??"设置页";Check(page,"keys",parameters,title);Check(page,"modules",modules,title);
        }
        var document=editor.Document.DeepClone().AsObject();document["behavior"]=schema.DeepClone();
        var model=RolePackage.FromDraft(editor.Root,document.ToJsonString(),System.IO.File.Exists);
        problems.AddRange(model.Capabilities.Issues);
        foreach(var (key,param) in parameters){
            var name=param?["name"]?.ToString()??key;
            if(!shown.Contains(key))problems.Add(name+" · 未放入设置页");
            if(model.Profiles.FunctionsFor(key).Count==0)problems.Add(name+" · Windows 上未找到使用它的功能");
        }
        foreach(var (id,action) in editor.AuthoredActions())
            if(action["type"]?.ToString()=="animation.set"&&action["modes"] is JsonArray ids)
                foreach(var mode in ids.OfType<JsonValue>())if(!editor.Modes.ContainsKey(mode.ToString()))
                    problems.Add((editor.Function(id)["name"]?.ToString()??id)+" · 缺少动画 "+mode);
        var dialog=EditorDialog("检查玩法关联",560,520);
        var body=new StackPanel();
        body.Children.Add(Ui.Caption(problems.Count==0?"未发现缺失关联":"有 "+problems.Count+" 项需要检查",
            profiles.Count+" 个方案 · "+modules.Count+" 个模块 · "+parameters.Count+" 个参数"));
        if(model.Capabilities.Summary.Length>0)body.Children.Add(Ui.Text(model.Capabilities.Summary,13,true));
        foreach(var issue in problems.Distinct())body.Children.Add(Ui.Text(issue,13,true));
        DialogBody(dialog,body,()=>dialog.DialogResult=true);dialog.ShowDialog();
    }
    private void ExposeChance(JsonObject function,Action refresh)
    {
        var d=EditorDialog("允许玩家调整触发概率",500,370);
        var form=new StackPanel();
        var name=Input((function["name"]?.ToString()??"功能")+"概率");
        var note=Input("满足条件时触发此功能的概率。");
        var draft=editor.Document["behavior"]?.DeepClone() as JsonObject??new();
        var pages=(draft["pages"]??=new JsonArray()).AsArray();
        var pageNames=pages.OfType<JsonObject>().Select(p=>p["name"]?.ToString()??"").Where(x=>x.Length>0).ToList();
        var page=new ComboBox{ItemsSource=pageNames,IsEditable=true,Text=pageNames.FirstOrDefault()??"自定义玩法",MinWidth=160};
        FieldRow(form,"参数名称",name);FieldRow(form,"说明",note);FieldRow(form,"设置页（可输入新名称）",page);
        var current=function["probability"]?.ToString()??"1";
        var initial=Input(current.StartsWith("[")?"1":current);FieldRow(form,"默认概率（0 到 1）",initial);
        DialogBody(d,form,()=>{
            if(name.Text.Trim().Length==0||page.Text.Trim().Length==0||!double.TryParse(initial.Text,System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||n<0||n>1){
                Notice.Show("请填写名称、设置页和有效概率。");return;
            }
            var parameters=(draft["parameters"]??=new JsonObject()).AsObject();
            var id=Guid.NewGuid().ToString("N");
            parameters[id]=new JsonObject{["name"]=name.Text.Trim(),["note"]=note.Text.Trim(),["type"]="number",["min"]=0,["max"]=1,["default"]=n};
            var target=pages.OfType<JsonObject>().FirstOrDefault(p=>p["name"]?.ToString()==page.Text.Trim());
            if(target==null){target=new JsonObject{["name"]=page.Text.Trim()};pages.Add(target);}
            (target["keys"]??=new JsonArray()).AsArray().Add(id);
            function["probability"]="[self.params."+id+"]";editor.Document["behavior"]=draft;
            Changed();d.DialogResult=true;
        });
        if(d.ShowDialog()==true)refresh();
    }
}
