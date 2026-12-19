using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private List<Map> available=new List<Map>();
        private string configured="",configuredEffort="";
        private bool checkingModels;
        private bool MissingModel
        {
            get{return configured!=""&&available.Count>0&&!available.Any(x=>x.S("model")==configured||x.S("id")==configured);}
        }
        private async void ModelInfo(Pipe session)
        {
            checkingModels=true;available.Clear();configured="";configuredEffort="";
            try{
                var cfg=await session.Call("config/read",new {includeLayers=true});
                if(session!=pipe||shutting)return;
                configured=cfg.M("config").S("model");
                configuredEffort=cfg.M("config").S("model_reasoning_effort");
                configSummary="已读取 "+cfg.Rows("layers").Count()+" 层本机配置。保持原有沙箱与审批设置。\n配置模型    "+(configured==""?"跟随服务默认值":configured);
            }catch{if(session==pipe)configSummary="配置检测未完成。";}
            try{
                var all=new List<Map>();
                var cursors=new HashSet<string>();
                var request=new Map{{"limit",60},{"includeHidden",false}};
                for(;;){
                    var result=await session.Call("model/list",request);
                    if(session!=pipe||shutting)return;
                    all.AddRange(result.Rows("data").Where(x=>x.S("model")!=""&&!object.Equals(x.Get("hidden"),true)));
                    string cursor=result.S("nextCursor");
                    if(cursor=="")break;
                    if(!cursors.Add(cursor)||cursors.Count>40)throw new InvalidOperationException("Model pagination");
                    request["cursor"]=cursor;
                }
                available=all.GroupBy(m=>m.S("model")).Select(g=>g.First()).ToList();
                configSummary+="\n可见模型    "+available.Count;
                if(MissingModel)configSummary+="\n本机设置的模型不在当前清单内，请在输入区选用可用模型。";
            }catch{if(session==pipe)configSummary+="\n无法读取模型列表，发送时沿用原配置。";}
            finally{if(session==pipe){checkingModels=false;Header();}}
        }
        private void ModelLabel(Chat t)
        {
            bool need=MissingModel&&t.Model=="";
            var btn=B("Models");
            btn.Content=(checkingModels?"正在读取模型…":t.Model!=""?t.Model:need?"请选择模型":
                configured!=""&&available.Count>0?configured:"跟随会话")+"  ⌄";
            btn.IsEnabled=connected&&!t.Busy&&!checkingModels;
            btn.Background=Paint(need?"#FFE8BE":"#EEECFC");btn.Foreground=Paint(need?"#774511":"#5444B7");
            btn.ToolTip=need?"配置的 "+configured+" 不在当前账号清单内。请为这个工位选择模型。":"仅影响本工位后续发送，保持官方配置不变。";
            if(need)Txt("ComposerNote").Text="本机配置的模型不在清单内";
            if(checkingModels&&!t.Live)B("Submit").IsEnabled=false;
        }
        private void ChooseModel(Chat t)
        {
            if(!connected||t.Busy||checkingModels)return;
            var menu=new ContextMenu{PlacementTarget=B("Models"),Placement=PlacementMode.Top};
            var inherited=new MenuItem{Header=configured==""?"跟随会话":"跟随本机    "+configured,IsEnabled=!MissingModel,IsChecked=t.Model==""&&!MissingModel};
            inherited.Click+=delegate{t.Model="";Header();};
            menu.Items.Add(inherited);
            foreach(var entry in available.OrderByDescending(m=>object.Equals(m.Get("isDefault"),true)))
            {
                string model=entry.S("model");
                var pick=new MenuItem{Header=model+(object.Equals(entry.Get("isDefault"),true)?"    ·    服务默认":""),IsChecked=model==t.Model,
                    ToolTip="选定后可用输入框左边的旋钮切换本工位的思考强度。"};
                pick.Click+=delegate{t.Model=model;Header();Message("当前工位使用 "+model+"，未修改官方设置。");};
                menu.Items.Add(pick);
            }
            menu.IsOpen=true;
        }
        private Map TurnInput(Chat t,string text,string image)
        {
            // The server can remember a prior turn override. Explicitly restore
            // a valid local model and its supported effort on returning to it.
            var selected=ActiveModel(t);
            var args=WithMentions(t,text,image,selected!=null?selected.S("model"):t.Model);
            var effort=EffectiveEffort(t,selected);
            if(effort!="")args["effort"]=effort;
            return args;
        }
    }
}
