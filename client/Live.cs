using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void SendNow()
        {
            var t=active;
            if(t==null||t.Sending||t.Steering||preview||shutting)return;
            if(t.Prompts.Count>0){Message(L.T("请先处理本工位的待确认请求。","Respond to the request in this chat first."));return;}
            if(t.Live){Steer(t);return;}
            if(t.HasQueue&&!t.QueuePaused){Message(L.T("队列正在发送。可用「排队」加入下一轮。","The queue is sending. Choose Queue to add another message."));return;}
            Submit(t);
        }
        private void EnqueueActive()
        {
            if(active==null||!B("Enqueue").IsEnabled)return;
            SendOrQueue(active);
        }
        private async void StopOrRespond(Chat t)
        {
            if(t.Prompts.Count>0){Prompt(t);return;}
            if(!t.Live||t.Turn==""||t.Sending||t.Steering||preview)return;
            PauseQueue(t);
            try{await pipe.Call("turn/interrupt",new {threadId=t.Id,turnId=t.Turn});}
            catch(Exception ex){if(t==active)Message(Json.Error(ex));}
        }
        private bool ConfirmConcurrent(Chat t)
        {
            if(t!=active||preview||shutting)return false;
            return MessageBox.Show(window,L.T("这条对话有未结束的记录。两个客户端可以同时打开，但同时写入同一对话或文件可能造成重复操作、丢失修改或额外消耗额度。\n\n","A task may still be running in this chat. Both clients can stay open. Writing to the same chat or files from both could duplicate work, overwrite changes or use extra quota.\n\n")+
                Label(t)+"\n"+t.Folder+L.T("\n\n仅这一次，接受风险并尝试发送？","\n\nSend once anyway?"),L.T("核对并行任务","Check for another running task"),MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        private async void Submit(Chat t,QueuedMessage queued=null)
        {
            if(!connected||preview||t.Sending||t.Steering||t.Live||t.Reading||!t.Ready||t.Unknown||t.Prompts.Count>0||shutting)return;
            if(Pasting(t)){Message(L.T("正在添加附件，请稍后发送。","Wait for the attachments to finish loading."));return;}
            if(!loggedIn)return;
            if(checkingModels){Message(L.T("请稍候，正在检查服务模型。","Checking which models are available…"));return;}
            if(queued==null&&NeedsModelChoice(t)){Message(L.T("请先选择这个工位使用的模型。","Choose a model for this tab."));ChooseModel(t);return;}
            if(queued!=null&&(t.ReviewDestination||queued.Unconfirmed||!SupportsQueuedModel(queued.Input)))return;
            string text=queued==null?t.Draft.Trim():queued.Text;
            var files=queued==null?t.Files.ToArray():queued.Files;
            if(text==""&&files.Length==0){Message(L.T("先输入消息或添加附件。","Type a message or attach a file."));return;}
            if(!FilesReady(t,files))return;
            if(!ConfirmDestinationChange(t))return;
            bool riskAccepted=false;
            if(t.External){
                if(queued!=null||!ConfirmConcurrent(t))return;
                riskAccepted=true;
            }
            string title=t.ProposedTitle(text);
            bool create=t.New&&t.Folder=="";
            var target=t.New?null:queued==null?new ProjectTarget(t,projects):queued.Target;
            if(!t.Attached){
                string prompt=create?L.T("将为这条对话新建文件夹，重名时自动加编号。","DeskRewind will create a folder for this chat. If the name is taken, it will add a number."):
                    t.New?L.T("将在以下目录创建 Codex 对话。请确认你信任这个项目。","Codex will start a chat in the folder below. Continue only if you trust this project."):
                    L.T("将继续这段对话。可以同时打开官方 Codex，请留意两边同时修改相同文件的风险。","Resume this chat here. The Codex app can stay open. Avoid editing the same files in both clients.");
                if(MessageBox.Show(window,prompt+"\n\n"+(t.New?title:Label(t))+"\n"+(create?Path.Combine(t.ParentFolder,FolderName(title)):t.Folder)+
                    L.T("\n项目    ","\nProject    ")+MembershipLabel(t)+
                    L.T("\n\n模型    ","\n\nModel    ")+(ActiveModel(t).S("model")!=""?ActiveModel(t).S("model"):L.T("跟随本机","Local default"))+
                    L.T("\n思考强度    ","\nReasoning effort    ")+EffortName(EffectiveEffort(t,ActiveModel(t)))+L.T("\n沿用本机权限与审批设置，可能执行命令、修改文件并消耗账户额度。部分桌面专属工具可能不可用。是否发送？","\nCodex will use your existing permissions and approval settings. It may run commands, edit files and use quota. Some desktop tools may be unavailable.\n\nSend this message?"),
                    L.T("确认工作目录和对话","Confirm chat and working folder"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            }
            var delivery=PrepareDelivery(t,queued,text);
            t.Sending=true;t.Detail=L.State("正在连接…","Connecting…");Repaint();
            bool submitted=false,accepted=false;
            try
            {
                if(!t.New)await CheckDestination(t,target);
                if(shutting)return;
                if(!t.Attached)
                {
                    Map opened;
                    if(t.New)
                    {
                        string destination=await ConfirmNewProject(t);
                        if(shutting)return;
                        if(create){
                            try{
                                t.Folder=await System.Threading.Tasks.Task.Run(()=>ReserveFolder(t.ParentFolder,title));
                                t.Independent=destination=="";
                            }catch(Exception){
                                t.Detail=L.State("无法新建工作目录","Can’t create folder");
                                if(t==active)Message(L.T("请检查目录权限、路径长度和磁盘连接，或更换上级目录。草稿已保留。","Check folder permissions, path length and drive access, or choose another parent folder. Your draft is safe."));
                                else t.Notice=L.State("需要检查","Check task");
                                return;
                            }
                        }
                        if(shutting)return;
                        opened=await pipe.Call("thread/start",Api.StartParams(t.Folder,destination),60000);
                        if(!ProjectCatalog.MatchesThread(opened,"",destination,t.Folder))throw new ProjectMismatch();
                        var next=opened.M("thread").S("id");
                        if(String.IsNullOrEmpty(next)||catalog.ContainsKey(next))throw new InvalidDataException();
                        string original=t.Id;
                        if(prefs.Aliases.ContainsKey(original)){prefs.Aliases[next]=prefs.Aliases[original];prefs.Aliases.Remove(original);}
                        if(prefs.Colors.ContainsKey(original)){prefs.Colors[next]=prefs.Colors[original];prefs.Colors.Remove(original);}
                        if(prefs.Roles.ContainsKey(original)){prefs.Roles[next]=prefs.Roles[original];prefs.Roles.Remove(original);}
                        prefs.LocalTeams.Remove(original);t.DraftProject=null;t.UnassignedFolder="";
                        if(t.Independent)prefs.Independent[next]=true;
                        if(t.HighlightDraft){prefs.Highlights[next]=true;t.HighlightDraft=false;}
                        if(!String.IsNullOrWhiteSpace(t.DraftTitle))prefs.Aliases[next]=title;
                        t.Id=next;t.Title=title;catalog[t.Id]=t;
                        t.View=new Transcript();if(t==active)Ui<Border>("Body").Child=t.View;
                        MarkLocalRecent(t);
                    }
                    else
                    {
                        var latest=await Api.History(pipe,t.Id,null,1);
                        if(!riskAccepted&&latest.Rows("data").FirstOrDefault().S("status")=="inProgress"&&!ConfirmConcurrent(t))
                        {t.External=true;t.Detail=L.State("原任务可能仍在执行，未发送","Not sent. A previous task may still be running");return;}
                        if(!target.Current(t,projects))throw new ProjectMismatch();
                        opened=await pipe.Call("thread/resume",Api.ResumeParams(t.Id),60000);
                        if(!target.Current(t,projects)||!ProjectCatalog.MatchesThread(opened,t.Id,t.ServerProject,t.Folder))
                            throw new ProjectMismatch();
                    }
                    t.ServerProject=opened.M("thread").S("projectId");
                    UpdateFolder(t,opened.S("cwd")!=""?opened.S("cwd"):opened.M("thread").S("cwd"));
                    if(opened.M("thread").M("status").S("type")=="active")
                    {t.External=true;t.Detail=L.State("检测到任务，未发送","Not sent. Another task is running");return;}
                    RememberPermissions(t,opened);
                    t.Attached=true;
                }
                if(shutting)return;
                if(target!=null&&!target.Current(t,projects))throw new ProjectMismatch();
                if(!FilesReady(t,files))return;
                CheckDelivery(t,delivery);
                t.View.BeginWork();t.Streams.Clear();
                t.Completed=false;t.External=false;t.Detail=L.State("等待响应","Waiting for a response");t.Turn="";t.Live=true;submitted=true;t.View.Bottom();
                var start=await pipe.Call("turn/start",delivery.Request,60000);
                ConfirmDelivery(t,delivery,start);
                accepted=true;
                if(t.Live)t.Turn=start.M("turn").S("id");
                if(queued==null)AcceptDraft(t,delivery);
                else SentFiles(t,files);
                MarkLocalRecent(t);
            }
            catch(DeliveryHold error)
            {
                t.Detail=L.State("未发送，请核对","Not sent. Check settings");
                if(t==active)Message(error.Message);else t.Notice=t.Detail;
            }
            catch(ProjectMismatch error)
            {
                t.Detail=L.State("请核对项目 · 未发送","Not sent. Check the project");
                if(t==active)Message(error.Message);else t.Notice=L.State("核对项目","Check project");
            }
            catch(Exception error)
            {
                t.Live=false;
                if(submitted&&!(error is RpcFault))MarkDeliveryUnknown(t,delivery);
                t.Detail=t.Unknown?L.State("发送状态未知，请重新读取","Delivery unknown. Reload before trying again"):L.State("未发送，已保留草稿","Not sent. Draft kept");
                if(t==active)Message(Json.Error(error));else t.Notice=L.State("需要检查","Check task");
            }
            finally{t.Sending=false;QueueAfterSubmit(t,queued,accepted);Repaint();}
        }

        private static bool Supported(string method)
        {
            return method=="item/commandExecution/requestApproval"||method=="item/fileChange/requestApproval"||
                method=="item/tool/requestUserInput";
        }
        private void Decline(Map packet)
        {
            var id=packet.Get("id");
            switch(packet.S("method"))
            {
                case "item/fileChange/requestApproval":case "item/commandExecution/requestApproval":
                    pipe.Reply(id,new {decision="decline"});break;
                case "item/permissions/requestApproval":pipe.Reply(id,new{permissions=new{},scope="turn"});break;
                case "mcpServer/elicitation/request":pipe.Reply(id,new{action="decline"});break;
                default:pipe.Reject(id,"Unsupported or expired client request");break;
            }
        }
        private void ProcessEvent(Map packet)
        {
            try
            {
                string method=packet.S("method");
                var p=packet.M("params");
                if(method=="account/updated"&&packet.Get("id")==null){OnAccountNotification();return;}
                if(method=="model/list/changed"&&packet.Get("id")==null){RequestModelRefresh();return;}
                if(method=="account/rateLimits/updated"&&packet.Get("id")==null){ScheduleQuotaRefresh();return;}
                Chat t;catalog.TryGetValue(p.S("threadId"),out t);
                if(packet.Get("id")!=null)
                {
                    if(t==null||!t.Attached||!t.Live||!Supported(method)||t.Signals.Retired(p.S("turnId"))||
                        (t.Turn!=""&&p.S("turnId")!=""&&p.S("turnId")!=t.Turn))
                    {
                        Decline(packet);
                        if(t!=null){t.Detail=L.State("未支持的请求已拒绝","Unsupported request declined");Header();}
                        return;
                    }
                    t.Prompts.Add(packet);PauseQueue(t);Repaint();return;
                }
                if(t==null)return;
                if(TaskSignal(t,method,p))return;
                if(method=="thread/project/updated"){
                    if(p.ContainsKey("projectId")&&t.ServerProject!=p.S("projectId")){
                        t.ServerProject=p.S("projectId");
                        DestinationChanged(t);
                        if(!t.Busy)t.Attached=false;
                        Repaint();
                    }
                    return;
                }
                if(method=="thread/settings/updated"){
                    ObservePermissions(t,p.M("threadSettings"));
                    UpdateFolder(t,p.M("threadSettings").S("cwd"));return;
                }
                if(!t.Attached||t.View==null)return;
                if(method=="serverRequest/resolved")
                {
                    t.Prompts.RemoveAll(x=>object.Equals(x.Get("id"),p.Get("requestId")));Repaint();return;
                }
                if(!t.Live)return;
                string turnId=p.S("turnId");if(turnId=="")turnId=p.M("turn").S("id");
                if(t.Turn!=""&&turnId!=""&&turnId!=t.Turn)return;
                if(method=="turn/started")
                {t.BeginProgress();t.Completed=false;t.BrowserHostMissing=false;t.ChromeObserved=false;t.Turn=turnId;t.Detail=L.State("执行中","Running");Repaint();return;}
                if(method=="turn/plan/updated"){t.ObservePlan(p);ProgressChanged();return;}
                if(method=="item/agentMessage/delta")
                {
                    string key=p.S("itemId"),buffer;
                    if(key=="")return;
                    if(!t.Streams.TryGetValue(key,out buffer))buffer="";
                    if(buffer.Length<64000){
                        buffer+=p.S("delta");if(buffer.Length>64000)buffer=buffer.Substring(0,64000);
                        t.Streams[key]=buffer;t.View.Stream(key,buffer);
                    }
                    return;
                }
                if(method=="item/started"||method=="item/completed")
                {
                    var item=p.M("item");string type=item.S("type"),key=item.S("id");
                    if(Json.ActionItem(type))
                    {
                        bool browser=item.S("server")=="cua_repl";
                        string toolName=Json.Short(item.S("tool"),48),status=item.S("status");
                        Func<string> tool=()=>type=="commandExecution"?L.State("命令","Command"):type=="fileChange"?L.State("文件变动","File changes"):type=="webSearch"?L.State("搜索","Search"):
                            browser?L.State("浏览器操作","Browser"):L.T("工具  ","Tool  ")+toolName;
                        if(type=="fileChange")
                            t.Changes[key]=String.Join("\n\n",item.Rows("changes").Select(c=>c.S("path")+"\n"+c.S("diff")));
                        if(method=="item/completed"&&browser&&ChromeAvailable(item)){
                            t.ChromeObserved=true;t.BrowserHostMissing=false;
                        }
                        if(method=="item/completed"&&!t.BrowserHostMissing&&BrowserHostFailed(item)){
                            t.BrowserHostMissing=true;
                            t.View.RecordCaption(key,"system",()=>HostHint);
                        }else if(method=="item/completed")t.View.RecordCaption(key,"tool",()=>tool()+"    ·    "+status);
                        t.Detail=tool();Header();
                        if(progressOpen&&t.LastResult==""&&t.CurrentStep=="")ProgressChanged();
                        return;
                    }
                    t.View.Receive(item,turnId+type,method=="item/completed");
                    if(method=="item/completed"){
                        if(type=="agentMessage"||type=="plan"){
                            t.ObserveLine(Json.Message(item,key));ProgressChanged();
                        }
                        t.Streams.Remove(key);
                    }
                    return;
                }
                if(method=="turn/completed")
                {
                    ScheduleQuotaRefresh();
                    var turn=p.M("turn");
                    t.View.FinishWork(turn);t.EndProgress(turn);
                    t.Live=false;t.Turn="";t.Prompts.Clear();t.Streams.Clear();t.Changes.Clear();
                    t.Completed=turn.S("status")=="completed";FinishAttachment(t);QueueAfterTurn(t,t.Completed);
                    t.Detail=t.Completed?L.State("本轮完成","Done"):turn.S("status")=="interrupted"?L.State("已停止","Stopped"):L.State("本轮失败","Failed");
                    if(t.Unknown)t.Detail=L.State("补充消息送达待核对，请重新读取","Reload to verify delivery of your update");
                    if(turn.S("status")=="failed")t.View.AppendCaption("error-"+turnId,"system",()=>L.T("本轮失败。请检查模型访问、登录、权限和网络。","This task failed. Check model access, sign-in, permissions and your connection."));
                    if(t!=active)t.Notice=t.Detail;else Message(t.Detail);
                    Repaint();
                }
            }catch(Exception){Message(L.T("处理服务事件时遇到问题。请检查任务状态。","Couldn’t process an update from Codex. Check the task status."));}
        }

        // Only explicit clicks on an in-app request open this modal. Never
        // elevate a request to a session-wide grant or persist an answer.
        private void Prompt(Chat t)
        {
            if(t.Prompts.Count==0||!connected)return;
            var packet=t.Prompts[0];var data=packet.M("params");string method=packet.S("method");
            bool questions=method=="item/tool/requestUserInput";
            var modal=new Window{Owner=window,Title=Label(t),WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=570,SizeToContent=SizeToContent.Height,MaxHeight=Math.Min(650,SystemParameters.WorkArea.Height-20),
                Background=Brushes.White,FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=14};
            var panel=new StackPanel{Margin=new Thickness(22)};
            modal.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            Action<string> explain=value=>panel.Children.Add(new TextBlock{Text=value,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,8)});
            var read=new Dictionary<string,Func<string>>();
            bool canAccept=true;
            if(questions)
            {
                foreach(var q in data.Rows("questions")){
                    explain(q.S("question"));
                    string key=q.S("id");
                    if(q.Get("isSecret") is bool&&(bool)q.Get("isSecret")){
                        var password=new PasswordBox{Padding=new Thickness(6)};panel.Children.Add(password);read[key]=()=>password.Password;
                    }else{
                        var box=new ComboBox{IsEditable=true,MinHeight=30};
                        foreach(var option in q.Rows("options")){
                            box.Items.Add(option.S("label"));
                            if(option.S("description")!="")explain(option.S("label")+"  ·  "+option.S("description"));
                        }
                        panel.Children.Add(box);read[key]=()=>box.Text;
                    }
                }
                canAccept=read.Count>0;
            }
            else
            {
                string detail=data.S("command");
                if(method=="item/fileChange/requestApproval")
                {
                    if(!t.Changes.TryGetValue(data.S("itemId"),out detail))detail="";
                    explain(L.T("允许本次文件修改？\n","Allow these file changes once?\n")+data.S("grantRoot"));
                }
                else explain(L.T("允许本次命令？\n","Run this command once?\n")+data.S("cwd"));
                explain(data.S("reason"));
                var choices=data.Get("availableDecisions") as IEnumerable;
                canAccept=!String.IsNullOrWhiteSpace(detail)&&(choices==null||choices.Cast<object>().Any(x=>x as string=="accept"));
                panel.Children.Add(new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Text=detail,MaxHeight=310,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(9)});
                if(!canAccept)explain(L.T("缺少具体操作详情或本次许可选项，不可批准。","Can’t approve this request. Action details or a one-time approval option are missing."));
            }
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,17,0,0)};
            var reject=new Button{Content=questions?L.T("取消请求","Cancel request"):L.T("拒绝","Decline"),Padding=new Thickness(16,6,16,6),Margin=new Thickness(0,0,9,0)};
            var yes=new Button{Content=questions?L.T("提交回答","Submit answer"):L.T("仅允许这一次","Allow once"),Padding=new Thickness(16,6,16,6),IsEnabled=canAccept};
            bool decline=false;
            reject.Click+=delegate{decline=true;modal.DialogResult=false;};
            yes.Click+=delegate{if(!read.Values.Any(get=>String.IsNullOrWhiteSpace(get())))modal.DialogResult=true;};
            actions.Children.Add(reject);actions.Children.Add(yes);panel.Children.Add(actions);
            bool accepted=modal.ShowDialog()==true;
            if((!accepted&&!decline)||!connected||!t.Prompts.Contains(packet))return;
            try
            {
                if(!accepted)Decline(packet);
                else if(questions)
                {
                    var answers=new Map();
                    foreach(var entry in read)answers[entry.Key]=new {answers=new[]{entry.Value()}};
                    pipe.Reply(packet.Get("id"),new {answers});
                }
                else pipe.Reply(packet.Get("id"),new{decision="accept"});
                t.Prompts.Remove(packet);Repaint();
            }catch(Exception){Message(L.T("请求已过期或服务已断开。","The request expired or Codex disconnected."));}
        }
    }
}
