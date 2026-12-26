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
            get{return configured!=""&&(catalogKnown||available.Count>0)&&!available.Any(x=>x.S("model")==configured||x.S("id")==configured);}
        }
        // Keep the last complete catalog while a provider is changing. Never
        // combine pages from separate refreshes or silently rewrite a queue.
        private bool refreshModelsAgain,catalogKnown,modelReadFailed;
        private Map ModelNamed(string name)
        {
            return available.FirstOrDefault(x=>x.S("model")==name||x.S("id")==name);
        }
        private bool NeedsModelChoice(Chat t)
        {
            string wanted=t.Model==""?configured:t.Model;
            if(wanted=="")return false;
            var choice=ModelNamed(wanted);
            if(choice==null)return catalogKnown||available.Count>0;
            string manual;
            return t.Efforts.TryGetValue(choice.S("model"),out manual)&&manual!=""&&!Levels(choice).Contains(manual);
        }
        private bool SupportsQueuedModel(Map input)
        {
            if(checkingModels||input==null)return false;
            string model=input.S("model"),effort=input.S("effort");
            if(model=="")return effort=="";
            var known=ModelNamed(model);
            if(known==null)return !catalogKnown&&available.Count==0&&!modelReadFailed;
            var levels=Levels(known);
            return effort==""||levels.Contains(effort)||(levels.Length==0&&known.S("defaultReasoningEffort")==effort);
        }
        private void RequestModelRefresh()
        {
            if(shutting||!connected||pipe==null||preview)return;
            if(checkingModels){refreshModelsAgain=true;return;}
            ModelInfo(pipe);
        }
        private void InstallModels(List<Map> models,string local,string effort,int layers)
        {
            available=models.GroupBy(m=>m.S("model")).Select(g=>g.First()).ToList();
            catalogKnown=true;modelReadFailed=false;
            configured=local;configuredEffort=effort;
            configSummary=layers<0?(Func<string>)(()=>L.T("配置检测未完成。","Couldn’t read all settings.")):
                ()=>L.T("已读取 ","Settings loaded from ")+L.Count(layers," 层本机配置","local layer")+L.T("。保持原有沙箱与审批设置。\n配置模型    ",". Sandbox and approval settings are unchanged.\nConfigured model    ")+(configured==""?L.T("跟随服务默认值","Server default"):configured);
            modelSummary=()=>L.T("\n可见模型    ","\nAvailable models    ")+available.Count+
                (MissingModel?L.T("\n本机设置的模型不在当前清单内，请在输入区选用可用模型。","\nYour configured model isn’t listed. Choose an available model in the message box."):"");
        }
        private async void ModelInfo(Pipe session)
        {
            checkingModels=true;refreshModelsAgain=false;
            string local=configured,effort=configuredEffort;
            int layers=-1;
            try{
                var cfg=await session.Call("config/read",new {includeLayers=true});
                if(session!=pipe||shutting)return;
                local=cfg.M("config").S("model");effort=cfg.M("config").S("model_reasoning_effort");
                layers=cfg.Rows("layers").Count();
            }catch{if(shutting||session!=pipe)return;}
            try{
                var all=new List<Map>();
                var cursors=new HashSet<string>();
                var request=new Map{{"limit",60},{"includeHidden",false}};
                for(;;){
                    var result=await session.Call("model/list",request);
                    if(session!=pipe||shutting)return;
                    if(!(result.Get("data") is System.Collections.IList))throw new InvalidOperationException("Model list");
                    all.AddRange(result.Rows("data").Where(x=>x.S("model")!=""&&!object.Equals(x.Get("hidden"),true)));
                    string cursor=result.S("nextCursor");
                    if(cursor=="")break;
                    if(!cursors.Add(cursor)||cursors.Count>40)throw new InvalidOperationException("Model pagination");
                    request["cursor"]=cursor;
                }
                if(!refreshModelsAgain)InstallModels(all,local,effort,layers);
            }catch{
                if(session==pipe){
                    modelReadFailed=true;
                    modelSummary=()=>L.T("\n模型列表未能刷新，请使用模型菜单重试。","\nModel refresh failed. Retry from the model menu.");
                }
            }
            finally{
                if(session==pipe&&!shutting){
                    checkingModels=false;
                    if(refreshModelsAgain&&connected)RequestModelRefresh();
                    else{RefreshQueues();Header();}
                }
            }
        }
        private void ModelLabel(Chat t)
        {
            bool need=NeedsModelChoice(t);
            var btn=B("Models");
            btn.Content=(checkingModels?L.T("正在读取模型…","Loading models…"):need?L.T("请选择模型","Choose model"):t.Model!=""?t.Model:
                configured!=""&&available.Count>0?configured:L.T("跟随会话","Chat default"))+"  ⌄";
            btn.IsEnabled=connected&&!t.Busy&&!checkingModels;
            btn.Background=Paint(need?"#FFE8BE":"#EEECFC");btn.Foreground=Paint(need?"#774511":"#5444B7");
            btn.ToolTip=need?L.T("原模型或档位不可用，请重新选择。","The selected model or effort is unavailable. Choose again."):L.T("仅影响本工位后续发送，保持官方配置不变。","Only affects future messages in this tab. Your Codex settings won’t change.");
            if(need)Txt("ComposerNote").Text=L.T("模型或档位已变更","Check model and effort");
            else if(modelReadFailed)Txt("ComposerNote").Text=L.T("模型刷新失败","Refresh failed");
            if(checkingModels&&!t.Live)B("Submit").IsEnabled=false;
        }
        private void ChooseModel(Chat t)
        {
            if(!connected||t.Busy||checkingModels)return;
            var menu=new ContextMenu{PlacementTarget=B("Models"),Placement=PlacementMode.Top};
            var inherited=new MenuItem{Header=configured==""?L.T("跟随会话","Chat default"):L.T("跟随本机    ","Local default    ")+configured,IsEnabled=!MissingModel,IsChecked=t.Model==""&&!MissingModel};
            inherited.Click+=delegate{if(active!=t||t.Busy)return;t.Model="";if(NeedsModelChoice(t))t.Efforts.Remove(ModelNamed(configured).S("model"));Header();};
            menu.Items.Add(inherited);
            foreach(var entry in available.OrderByDescending(m=>object.Equals(m.Get("isDefault"),true)))
            {
                string model=entry.S("model");
                var pick=new MenuItem{Header=model+(object.Equals(entry.Get("isDefault"),true)?L.T("    ·    服务默认","    ·    Server default"):""),IsChecked=model==t.Model,
                    ToolTip=L.T("选定后可用输入框左边的旋钮切换本工位的思考强度。","Use the dial beside the message box to adjust reasoning effort for this tab.")};
                pick.Click+=delegate{if(active!=t||t.Busy||!available.Contains(entry))return;t.Model=model;if(NeedsModelChoice(t))t.Efforts.Remove(model);Header();Message(L.T("当前工位使用 ","This tab now uses ")+model+L.T("，未修改官方设置。",". Your Codex settings are unchanged."));};
                menu.Items.Add(pick);
            }
            menu.Items.Add(new Separator());
            var reload=new MenuItem{Header=L.T("刷新模型和思考档位","Refresh models and effort levels"),IsEnabled=!preview&&connected};
            reload.Click+=delegate{RequestModelRefresh();Header();};menu.Items.Add(reload);
            menu.IsOpen=true;
        }
        private Map TurnInput(Chat t,string text)
        {
            // The server can remember a prior turn override. Explicitly restore
            // a valid local model and its supported effort on returning to it.
            var selected=ActiveModel(t);
            var args=WithMentions(t,text,selected!=null?selected.S("model"):t.Model);
            var effort=EffectiveEffort(t,selected);
            if(effort!="")args["effort"]=effort;
            return args;
        }
    }
}
