using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private bool starting;
        private string savedView="";
        private async Task Connect()
        {
            if(starting||shutting)return;
            // A reconnect without reconciling active turns could duplicate a send.
            if(pipe!=null&&tabs.Count>0){Message("连接中断，请先复制草稿并重启工作台，再核对历史记录。");return;}
            starting=true;B("Refresh").IsEnabled=false;
            LoadFocus(null);
            Ui<StackPanel>("Library").IsEnabled=false;
            Ui<TextBox>("Search").IsEnabled=false;
            try
            {
                if(pipe!=null){
                    var prev=pipe;pipe=null;prev.Dispose();
                    catalog.Clear();recent.Clear();warm.Clear();nextIndex=null;progressIndex.Clear();
                    prefs=new ViewState();settings=null;savedView="";RenderLibrary();
                }
                if(!preview)Directory.CreateDirectory(ViewState.Root);
                string exe=Pipe.FindExecutable();
                if(exe==null){Offline("未发现官方 Codex CLI。请先安装并登录，再点左侧刷新。");return;}
                var session=new Pipe(exe,preview?Environment.CurrentDirectory:ViewState.Root);
                pipe=session;
                session.Incoming+=packet=>Root.Dispatcher.BeginInvoke(new Action(delegate{
                    if(!shutting&&pipe==session)ProcessEvent(packet);
                }));
                session.Disconnected+=()=>Root.Dispatcher.BeginInvoke(new Action(delegate{
                    if(!shutting&&pipe==session)Offline("与 Codex 的连接已断开，请先核对任务状态。");
                }));
                await Api.Begin(session);
                if(shutting)return;
                var auth=await pipe.Call("account/read",new {refreshToken=false});
                var account=auth.M("account");
                loggedIn=account!=null;
                string plan=account.S("planType");
                string identity=account.S("email");
                // Never persist raw account identifiers.
                settings=preview?null:ViewState.PathFor(identity);
                LoadFocus(settings);
                if(settings!=null)
                {
                    try{prefs=ViewState.Load(settings);}
                    catch{settings=null;Message("未能解密阅读进度。原文件已保留。");}
                }
                connected=true;
                accountSummary=account.S("type")=="chatgpt"?"ChatGPT  ·  "+(plan!=""?Char.ToUpperInvariant(plan[0])+plan.Substring(1):"已登录"):
                    loggedIn?"Codex  ·  "+account.S("type"):"尚未登录 Codex";
                Txt("Account").Text=accountSummary;
                accountSummary+="\n当前引擎    "+(exe.EndsWith(@"\app\resources\codex.exe",StringComparison.OrdinalIgnoreCase)?"桌面版内置 Codex":"独立安装的 Codex CLI");
                Ui<System.Windows.Shapes.Ellipse>("LED").Fill=Paint(loggedIn?"#23AC85":"#D98C32");
                Message(loggedIn?"已连接本机 Codex  ·  点击对话读取历史，发送时才接手":"仅浏览本机历史。请在官方 CLI 登录后重新启动。");
                StartQuota(session,account.S("type"));
                ModelInfo(session);SkillsInfo(session);McpInfo(session);
                var restore=prefs.Tabs.ToArray();var last=prefs.Current;
                if(!await RefreshProjects())throw new IOException("No thread index");
                if(shutting||pipe!=session||active!=null)return;
                // Explicitly pinned views can fall off the most recent page.
                await Task.WhenAll(restore.Take(6).Where(k=>!catalog.ContainsKey(k)).Select(k=>RecoverTab(session,k)));
                if(shutting||pipe!=session||active!=null)return;
                foreach(string key in restore.Take(6)){
                    Chat item;
                    if(catalog.TryGetValue(key,out item)&&!tabs.Contains(item))tabs.Add(item);
                }
                if(tabs.Count<restore.Length){
                    settings=null;
                    configSummary+=" 部分旧工位暂不可访问，已暂停保存，保留旧记录。";
                }
                starting=false;
                if(tabs.Count>0)Select(tabs.FirstOrDefault(t=>t.Id==last)??tabs[0]);
                else Repaint();
            }
            catch(Exception e){settings=null;Offline(Json.Error(e));if(pipe!=null)pipe.Dispose();}
            finally{
                starting=false;B("Refresh").IsEnabled=true;
                Ui<StackPanel>("Library").IsEnabled=true;
                Ui<TextBox>("Search").IsEnabled=true;
            }
        }
        private async Task RecoverTab(Pipe session,string id)
        {
            try{
                var r=await session.Call("thread/read",new {threadId=id,includeTurns=false},6500);
                var t=r.M("thread");
                if(!shutting&&session==pipe&&t.S("id")==id&&!catalog.ContainsKey(id))
                    catalog[id]=new Chat(id,Json.Title(t)){Folder=t.S("cwd"),ServerProject=t.S("projectId"),Independent=prefs.Independent.ContainsKey(id)};
            }catch{ /* No title-based fallback for an unavailable thread. */ }
        }
        private void Offline(string reason)
        {
            connected=false;loggedIn=false;foreach(var x in tabs)PauseQueue(x);
            ClearQuota("尚未连接");
            Txt("Account").Text="未连接";accountSummary=reason;Txt("Health").Text="请检查官方 Codex CLI";
            Ui<System.Windows.Shapes.Ellipse>("LED").Fill=Paint("#DA804F");
            Message(reason);Repaint();
        }
        private void Health(){if(connected)Txt("Health").Text=skillsSummary+"   ·   "+mcpSummary;}
        private async void SkillsInfo(Pipe current)
        {
            try{
                var r=await current.Call("skills/list",new {forceReload=false});
                if(pipe==current)skillsSummary=r.Rows("data").SelectMany(row=>row.Rows("skills")).Count()+" 项技能";
            }catch{if(pipe==current)skillsSummary="技能未确认";}
            Health();
        }
        private async void McpInfo(Pipe current)
        {
            try{
                var r=await current.Call("mcpServerStatus/list",new {limit=64,detail="toolsAndAuthOnly"},45000);
                if(pipe==current)mcpSummary=r.Rows("data").Count()+(r.S("nextCursor")!=""?"+":"")+" 个 MCP 服务";
            }catch{if(pipe==current)mcpSummary="MCP 未确认";}
            Health();
        }
        private async Task<bool> LoadIndex(bool append)
        {
            int token=++indexGeneration;
            try{
                var r=await Api.Index(pipe,append?nextIndex:null,Query);
                if(token!=indexGeneration||shutting)return false;
                if(!append)recent.Clear();
                nextIndex=r.S("nextCursor");
                foreach(var item in r.Rows("data"))
                {
                    Chat t=IndexChat(item);
                    if(t!=null&&!recent.Contains(t))recent.Add(t);
                }
                if(Query!=""){
                    string term=Query;
                    foreach(var entry in catalog.Values.Where(x=>prefs.Aliases.ContainsKey(x.Id)))
                        if(Label(entry).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0&&!recent.Contains(entry))recent.Add(entry);
                }
                Repaint();return true;
            }catch(Exception e){if(token==indexGeneration)Message(Json.Error(e));return false;}
        }
        private void Remember(Chat t)
        {
            if(t!=null&&t.Ready&&t.View!=null&&!t.New&&!t.Reading)
                prefs.Anchors[t.Id]=t.View.Anchor();
        }
        private void Persist()
        {
            if(settings==null||preview||starting)return;
            Remember(active);
            prefs.Tabs=tabs.Where(t=>!t.New).Select(t=>t.Id).ToList();
            prefs.Current=active==null||active.New?"":active.Id;
            string summary=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(prefs);
            if(savedView==summary)return;
            try{prefs.Save(settings);savedView=summary;}
            catch{Message("无法保存本地阅读位置。请检查目录权限。");}
        }
        private bool MakeRoom()
        {
            if(tabs.Count<6)return true;
            var candidate=warm.Concat(tabs).FirstOrDefault(t=>tabs.Contains(t)&&t!=active&&!t.New&&!t.Busy&&!t.HasQueue&&!Pasting(t)&&!t.Reading&&t.Draft==""&&t.Image==""&&t.Notice=="");
            if(candidate==null){Message("六个工位都有任务或草稿。请先收起一个空闲工位。");return false;}
            tabs.Remove(candidate);return true;
        }
        private void Touch(Chat t)
        {
            warm.Remove(t);warm.Add(t);
            while(warm.Count>8)
            {
                var victim=warm.FirstOrDefault(x=>!tabs.Contains(x)&&!x.Busy&&!x.Reading);
                if(victim==null)break;
                victim.View=null;victim.Ready=false;victim.More=null;warm.Remove(victim);
            }
        }
        internal void Select(Chat t)
        {
            if(t==null||starting)return;
            var body=Ui<Border>("Body");
            if(!tabs.Contains(t)){if(!MakeRoom())return;tabs.Add(t);}
            CloseProgress();
            if(active!=t)Remember(active);
            CloseMentions();active=t;t.Notice="";FollowProject(t);
            Touch(t);
            editing=true; Draft.Text=t.Draft; Draft.CaretIndex=Draft.Text.Length;editing=false;
            if(t.View==null)t.View=new Transcript();
            body.Child=t.View;
            Repaint();
            if(!t.Ready&&!t.Reading&&!t.New&&connected&&!preview)ReadOnSelect(t);
            else Message(t.New?(t.Folder==""?"直接输入即可。首次发送时按标题建文件夹，也可以点「用已有目录」。":"选择的工作目录只用于这个新对话。首次发送会创建 Codex 会话。"):
                t.Attached?"本机 Codex   ·   草稿仅在本次运行中保留":"已恢复阅读位置   ·   同一对话在多个客户端同时操作可能产生冲突");
        }
        private async void ReadOnSelect(Chat t){await Read(t,false);}
        private async Task Read(Chat t,bool older)
        {
            if(t.Reading||t.New||t.Busy||!connected)return;
            int rev=++t.Revision;
            string anchor;
            if(t.Ready)anchor=t.View.Anchor();else prefs.Anchors.TryGetValue(t.Id,out anchor);
            string goal=Transcript.AnchorKey(anchor);
            t.Reading=true;t.Detail=older?"读取上文…":"读取消息…";
            if(t==active)Message(t.Detail);Header();
            try
            {
                var view=older?t.View:new Transcript();
                bool serverBusy=false;
                if(t.Unknown){
                    var metadata=await pipe.Call("thread/read",new{threadId=t.Id,includeTurns=false});
                    string status=metadata.M("thread").M("status").S("type");
                    serverBusy=status!="idle"&&status!="notLoaded";
                }
                string cursor=older?t.More:null;
                int depth=0;
                do{
                    var r=await Api.History(pipe,t.Id,cursor,5);
                    if(t.Revision!=rev||shutting)return;
                    if(depth==0&&!older)t.External=serverBusy||r.Rows("data").FirstOrDefault().S("status")=="inProgress";
                    var turns=await Task.Run(()=>Json.Turns(r));
                    if(t.Revision!=rev||shutting)return;
                    if(!older&&depth==0)t.ObserveHistory(turns.LastOrDefault());
                    view.PrependTurns(turns);
                    cursor=r.S("nextCursor");depth++;
                }while(!older&&goal!=null&&!view.ContainsKey(goal)&&!String.IsNullOrEmpty(cursor)&&depth<6);
                if(!older)
                {
                    if(t.Ready)anchor=t.View.Anchor();
                    t.View=view;
                    if(t==active)Ui<Border>("Body").Child=view;
                    view.Restore(anchor);
                    if(!t.External){
                        if(t.Unknown)t.Attached=false;
                        t.Unknown=false;
                    }
                }
                t.Ready=true;t.More=cursor;
                t.Detail=!older&&goal!=null&&!view.ContainsKey(goal)?"继续加载上文可查找旧位置":t.External?"上次任务可能未结束":"";
                if(t==active)Message(t.External?"检测到未结束的记录。请核对原任务，发送前将确认并行风险。":
                    older?"已加载上文，阅读位置保留。":"正在浏览本机历史   ·   首次发送前会确认是否接手");
            }
            catch(Exception e){t.Detail="读取失败，可重试";if(t==active)Message(Json.Error(e));}
            finally{t.Reading=false;Repaint();}
        }
        private void NewChat()
        {
            if(!connected||starting)return;
            CreateDraft("","");
        }
        private void CreateDraft(string folder,string projectId)
        {
                if(!MakeRoom())return;
                var t=new Chat("new-"+Guid.NewGuid().ToString("N"),"新对话"){Folder=folder,ParentFolder=DefaultParent,Ready=true,View=new Transcript()};
                if(projectId!=""){
                    prefs.LocalTeams[t.Id]=projectId;
                    var project=projects.Find(projectId);
                    t.DraftProjectId=project==null?"":project.ServerId;
                }
                t.View.Append("intro","system","在这里写下第一个任务，或添加一张参考图。");
                Select(t);Draft.Focus();
        }
        private void SelectImage()
        {
            var t=active;if(t==null)return;
            var dialog=new Microsoft.Win32.OpenFileDialog{Title="附上本机图片",Filter="图片|*.png;*.jpg;*.jpeg;*.webp",Multiselect=false};
            if(dialog.ShowDialog(window)==true){ReplaceAttachment(t,dialog.FileName);Header();}
        }
        private void Customize(Chat t)
        {
            var menu=new ContextMenu();
            var field=new TextBox{Text=Label(t),Width=210,MaxLength=60,Padding=new Thickness(5)};
            menu.Items.Add(field);
            Action apply=delegate{if(!String.IsNullOrWhiteSpace(field.Text))prefs.Aliases[t.Id]=field.Text.Trim();else prefs.Aliases.Remove(t.Id);if(t.New)t.DraftTitle=field.Text.Trim();menu.IsOpen=false;Repaint();Persist();};
            field.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){apply();e.Handled=true;}};
            var save=new MenuItem{Header="保存本地短名"};save.Click+=delegate{apply();};menu.Items.Add(save);
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(9,6,9,6)};
            for(int n=0;n<palette.Length;n++){
                int i=n;
                var chip=ButtonFor(i==ColorOf(t)?"✓":"",delegate{prefs.Colors[t.Id]=i;menu.IsOpen=false;Repaint();Persist();});
                chip.Width=27;chip.Height=25;chip.Background=Paint(palette[i]);chip.Foreground=System.Windows.Media.Brushes.White;
                chip.Margin=new Thickness(3);chip.Padding=new Thickness(3,1,3,1);
                row.Children.Add(chip);
            }
            menu.Items.Add(row);AddRoleMenu(menu,t);
            var end=new MenuItem{Header="回到最新消息"};end.Click+=delegate{if(t.View!=null)t.View.Bottom();};menu.Items.Add(end);
            var hide=new MenuItem{Header="收起工位",IsEnabled=!t.Busy&&!t.HasQueue&&!t.Reading&&!Pasting(t)};
            hide.Click+=delegate{
                if(t.Busy||t.HasQueue||t.Reading||Pasting(t))return;
                if(t.HasDraft&&MessageBox.Show(window,"收起将丢弃这份未发送的草稿。确定吗？","收起工位",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                t.Draft="";t.Mentions.Clear();ClearAttachment(t);tabs.Remove(t);
                if(t==active){Remember(t);active=null;if(tabs.Any())Select(tabs.Last());else Welcome();}
                if(t.New){warm.Remove(t);prefs.Colors.Remove(t.Id);prefs.Roles.Remove(t.Id);prefs.LocalTeams.Remove(t.Id);prefs.Aliases.Remove(t.Id);}
                Repaint();Persist();
            };
            menu.Items.Add(hide);menu.IsOpen=true;
        }
    }
}
