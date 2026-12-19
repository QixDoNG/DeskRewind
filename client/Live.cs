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
            if(t.Prompts.Count>0){Message("请先处理本工位的待确认请求。");return;}
            if(t.Live){Steer(t);return;}
            if(t.HasQueue&&!t.QueuePaused){Message("队列正在发送。可用「排队」加入下一轮。");return;}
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
            return MessageBox.Show(window,"这条对话有未结束的记录。两个客户端可以同时打开，但同时写入同一对话或文件可能造成重复操作、丢失修改或额外消耗额度。\n\n"+
                Label(t)+"\n"+t.Folder+"\n\n仅这一次，接受风险并尝试发送？","核对并行任务",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        private async void Submit(Chat t,QueuedMessage queued=null)
        {
            if(!connected||preview||t.Sending||t.Steering||t.Live||t.Reading||!t.Ready||t.Unknown||t.Prompts.Count>0||shutting)return;
            if(Pasting(t)){Message("正在处理图片，请稍后再发送。");return;}
            if(!loggedIn)return;
            if(checkingModels){Message("请稍候，正在检查服务模型。");return;}
            if(queued==null&&MissingModel&&t.Model==""){Message("请先选择这个工位使用的模型。");ChooseModel(t);return;}
            string text=queued==null?t.Draft.Trim():queued.Text,image=queued==null?t.Image:queued.Image;
            if(text==""&&image==""){Message("先输入消息或附上一张图片。");return;}
            if(image!=""&&!File.Exists(image)){if(t==active)Message("图片已移动，请重新选择。");return;}
            bool riskAccepted=false;
            if(t.External){
                if(queued!=null||!ConfirmConcurrent(t))return;
                riskAccepted=true;
            }
            string title=t.ProposedTitle(text);
            bool create=t.New&&t.Folder=="";
            var target=t.New?null:queued==null?new ProjectTarget(t,projects):queued.Target;
            if(!t.Attached){
                string prompt=create?"将为这条对话新建文件夹，重名时自动加编号。":
                    t.New?"将在以下目录创建 Codex 对话。请确认你信任这个项目。":
                    "将继续这段对话。可以同时打开官方 Codex，请留意两边同时修改相同文件的风险。";
                if(MessageBox.Show(window,prompt+"\n\n"+(t.New?title:Label(t))+"\n"+(create?Path.Combine(t.ParentFolder,FolderName(title)):t.Folder)+
                    "\n项目    "+MembershipLabel(t)+
                    "\n\n模型    "+(ActiveModel(t).S("model")!=""?ActiveModel(t).S("model"):"跟随本机")+
                    "\n思考强度    "+EffortName(EffectiveEffort(t,ActiveModel(t)))+"\n沿用本机权限与审批设置，可能执行命令、修改文件并消耗账户额度。部分桌面专属工具可能不可用。是否发送？",
                    "确认工作目录和对话",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            }
            t.Sending=true;t.Detail="正在连接…";Repaint();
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
                                t.Independent=true;
                            }catch(Exception){
                                t.Detail="无法新建工作目录";
                                if(t==active)Message("请检查目录权限、路径长度和磁盘连接，或更换上级目录。草稿已保留。");
                                else t.Notice="需要检查";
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
                        prefs.LocalTeams.Remove(original);t.DraftProjectId="";
                        if(t.Independent)prefs.Independent[next]=true;
                        if(t.HighlightDraft){prefs.Highlights[next]=true;t.HighlightDraft=false;}
                        if(!String.IsNullOrWhiteSpace(t.DraftTitle))prefs.Aliases[next]=title;
                        t.Id=next;t.Title=title;catalog[t.Id]=t;
                        t.View=new Transcript();if(t==active)Ui<Border>("Body").Child=t.View;
                        if(Query=="")recent.Insert(0,t);
                    }
                    else
                    {
                        var latest=await Api.History(pipe,t.Id,null,1);
                        if(!riskAccepted&&latest.Rows("data").FirstOrDefault().S("status")=="inProgress"&&!ConfirmConcurrent(t))
                        {t.External=true;t.Detail="原任务可能仍在执行，未发送";return;}
                        if(!target.Current(t,projects))throw new ProjectMismatch();
                        opened=await pipe.Call("thread/resume",Api.ResumeParams(t.Id),60000);
                        if(!target.Current(t,projects)||!ProjectCatalog.MatchesThread(opened,t.Id,t.ServerProject,t.Folder))
                            throw new ProjectMismatch();
                    }
                    t.ServerProject=opened.M("thread").S("projectId");
                    UpdateFolder(t,opened.S("cwd")!=""?opened.S("cwd"):opened.M("thread").S("cwd"));
                    if(opened.M("thread").M("status").S("type")=="active")
                    {t.External=true;t.Detail="检测到任务，未发送";return;}
                    t.Attached=true;
                }
                if(shutting)return;
                if(target!=null&&!target.Current(t,projects))throw new ProjectMismatch();
                t.View.BeginWork();t.Streams.Clear();
                t.Completed=false;t.External=false;t.Detail="等待响应";t.Turn="";t.Live=true;submitted=true;t.View.Bottom();
                var start=await pipe.Call("turn/start",queued==null?TurnInput(t,text,image):queued.Input,60000);
                accepted=true;
                if(t.Live)t.Turn=start.M("turn").S("id");
                if(queued==null){
                    t.Draft="";t.Mentions.Clear();SentAttachment(t);
                    if(t==active){editing=true;Draft.Clear();editing=false;}
                }else SentQueuedPaste(t,image);
                if(Query==""&&recent.Remove(t))recent.Insert(0,t);
            }
            catch(ProjectMismatch error)
            {
                t.Detail="请核对项目 · 未发送";
                if(t==active)Message(error.Message);else t.Notice="核对项目";
            }
            catch(Exception error)
            {
                t.Live=false;
                t.Unknown=submitted&&!(error is RpcFault);
                t.Detail=t.Unknown?"发送状态未知，请重新读取":"未发送，已保留草稿";
                if(t==active)Message(Json.Error(error));else t.Notice="需要检查";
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
                if(method=="account/rateLimits/updated"&&packet.Get("id")==null){ScheduleQuotaRefresh();return;}
                Chat t;catalog.TryGetValue(p.S("threadId"),out t);
                if(packet.Get("id")!=null)
                {
                    if(t==null||!t.Attached||!t.Live||!Supported(method)||
                        (t.Turn!=""&&p.S("turnId")!=""&&p.S("turnId")!=t.Turn))
                    {
                        Decline(packet);
                        if(t!=null){t.Detail="未支持的请求已拒绝";Header();}
                        return;
                    }
                    t.Prompts.Add(packet);PauseQueue(t);Repaint();return;
                }
                if(t==null)return;
                if(method=="thread/project/updated"){
                    if(p.ContainsKey("projectId")&&t.ServerProject!=p.S("projectId")){
                        t.ServerProject=p.S("projectId");
                        if(t.HasQueue)PauseQueue(t);
                        if(!t.Busy)t.Attached=false;
                        Repaint();
                    }
                    return;
                }
                if(method=="thread/settings/updated"){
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
                {t.BeginProgress();t.Completed=false;t.BrowserHostMissing=false;t.Turn=turnId;t.Detail="执行中";Repaint();return;}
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
                        var tool=type=="commandExecution"?"命令":type=="fileChange"?"文件变动":type=="webSearch"?"搜索":
                            item.S("server")=="cua_repl"?"浏览器操作":"工具  "+Json.Short(item.S("tool"),48);
                        if(type=="fileChange")
                            t.Changes[key]=String.Join("\n\n",item.Rows("changes").Select(c=>c.S("path")+"\n"+c.S("diff")));
                        if(method=="item/completed"&&!t.BrowserHostMissing&&BrowserHostFailed(item)){
                            t.BrowserHostMissing=true;
                            t.View.Record(key,"system",HostHint);
                        }else if(method=="item/completed")t.View.Record(key,"tool",tool+"    ·    "+item.S("status"));
                        t.Detail=tool;Header();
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
                    t.Detail=t.Completed?"本轮完成":turn.S("status")=="interrupted"?"已停止":"本轮失败";
                    if(turn.S("status")=="failed")t.View.Append("error-"+turnId,"system","本轮失败。请检查模型访问、登录、权限和网络。");
                    if(t!=active)t.Notice=t.Detail;else Message(t.Detail);
                    Repaint();
                }
            }catch(Exception){Message("处理服务事件时遇到问题。请检查任务状态。");}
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
                    explain("允许本次文件修改？\n"+data.S("grantRoot"));
                }
                else explain("允许本次命令？\n"+data.S("cwd"));
                explain(data.S("reason"));
                var choices=data.Get("availableDecisions") as IEnumerable;
                canAccept=!String.IsNullOrWhiteSpace(detail)&&(choices==null||choices.Cast<object>().Any(x=>x as string=="accept"));
                panel.Children.Add(new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Text=detail,MaxHeight=310,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(9)});
                if(!canAccept)explain("缺少具体操作详情或本次许可选项，不可批准。");
            }
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,17,0,0)};
            var reject=new Button{Content=questions?"取消请求":"拒绝",Padding=new Thickness(16,6,16,6),Margin=new Thickness(0,0,9,0)};
            var yes=new Button{Content=questions?"提交回答":"仅允许这一次",Padding=new Thickness(16,6,16,6),IsEnabled=canAccept};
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
            }catch(Exception){Message("请求已过期或服务已断开。");}
        }
    }
}
