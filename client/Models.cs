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
            checkingModels=true;modelSummary=()=>"";available.Clear();configured="";configuredEffort="";
            try{
                var cfg=await session.Call("config/read",new {includeLayers=true});
                if(session!=pipe||shutting)return;
                configured=cfg.M("config").S("model");
                configuredEffort=cfg.M("config").S("model_reasoning_effort");
                int layers=cfg.Rows("layers").Count();
                configSummary=()=>L.T("已读取 ","Settings loaded from ")+L.Count(layers," 层本机配置","local layer")+L.T("。保持原有沙箱与审批设置。\n配置模型    ",". Sandbox and approval settings are unchanged.\nConfigured model    ")+(configured==""?L.T("跟随服务默认值","Server default"):configured);
            }catch{if(session==pipe)configSummary=()=>L.T("配置检测未完成。","Couldn’t read all settings.");}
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
                modelSummary=()=>L.T("\n可见模型    ","\nAvailable models    ")+available.Count+
                    (MissingModel?L.T("\n本机设置的模型不在当前清单内，请在输入区选用可用模型。","\nYour configured model isn’t listed. Choose an available model in the message box."):"");
            }catch{if(session==pipe)modelSummary=()=>L.T("\n无法读取模型列表，发送时沿用原配置。","\nCan’t load the model list. Codex will use your current configuration.");}
            finally{if(session==pipe){checkingModels=false;Header();}}
        }
        private void ModelLabel(Chat t)
        {
            bool need=MissingModel&&t.Model=="";
            var btn=B("Models");
            btn.Content=(checkingModels?L.T("正在读取模型…","Loading models…"):t.Model!=""?t.Model:need?L.T("请选择模型","Choose model"):
                configured!=""&&available.Count>0?configured:L.T("跟随会话","Chat default"))+"  ⌄";
            btn.IsEnabled=connected&&!t.Busy&&!checkingModels;
            btn.Background=Paint(need?"#FFE8BE":"#EEECFC");btn.Foreground=Paint(need?"#774511":"#5444B7");
            btn.ToolTip=need?L.T("配置的 ","Your configured model ")+configured+L.T(" 不在当前账号清单内。请为这个工位选择模型。"," isn’t listed for this account. Choose a model for this tab."):L.T("仅影响本工位后续发送，保持官方配置不变。","Only affects future messages in this tab. Your Codex settings won’t change.");
            if(need)Txt("ComposerNote").Text=L.T("本机配置的模型不在清单内","Model unavailable");
            if(checkingModels&&!t.Live)B("Submit").IsEnabled=false;
        }
        private void ChooseModel(Chat t)
        {
            if(!connected||t.Busy||checkingModels)return;
            var menu=new ContextMenu{PlacementTarget=B("Models"),Placement=PlacementMode.Top};
            var inherited=new MenuItem{Header=configured==""?L.T("跟随会话","Chat default"):L.T("跟随本机    ","Local default    ")+configured,IsEnabled=!MissingModel,IsChecked=t.Model==""&&!MissingModel};
            inherited.Click+=delegate{t.Model="";Header();};
            menu.Items.Add(inherited);
            foreach(var entry in available.OrderByDescending(m=>object.Equals(m.Get("isDefault"),true)))
            {
                string model=entry.S("model");
                var pick=new MenuItem{Header=model+(object.Equals(entry.Get("isDefault"),true)?L.T("    ·    服务默认","    ·    Server default"):""),IsChecked=model==t.Model,
                    ToolTip=L.T("选定后可用输入框左边的旋钮切换本工位的思考强度。","Use the dial beside the message box to adjust reasoning effort for this tab.")};
                pick.Click+=delegate{t.Model=model;Header();Message(L.T("当前工位使用 ","This tab now uses ")+model+L.T("，未修改官方设置。",". Your Codex settings are unchanged."));};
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
