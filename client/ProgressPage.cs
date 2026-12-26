using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private bool progressOpen,progressQueued;
        private int progressFilter;
        private Chat progressDetail;
        private bool revealProgressDetail;
        private readonly HashSet<string> progressExpanded=new HashSet<string>();
        private readonly HashSet<string> progressCollapsed=new HashSet<string>();
        private static string[] ProgressLabels(){return new[]{L.T("全部","All"),L.T("进行中","Running"),L.T("待处理","Needs input"),L.T("草稿","Draft"),L.T("★ 星标对话","★ Starred")};}
        private readonly Dictionary<Chat,Button> progressRows=new Dictionary<Chat,Button>();
        private string ProgressQuery{get{return Ui<TextBox>("ProgressSearch").Text.Trim();}}

        private void SetupProgress()
        {
            SetupFocus();
            B("ProgressButton").Click+=delegate{ToggleProgress();};
            B("ProgressBack").Click+=delegate{CloseProgress();};
            B("ProgressRefresh").Click+=delegate{LoadProgressIndex(false);};
            B("ProgressMore").Click+=delegate{LoadProgressIndex(true);};
            B("ProgressClear").Click+=delegate{Ui<TextBox>("ProgressSearch").Clear();};
            Ui<TextBox>("ProgressSearch").TextChanged+=delegate{
                Display(Txt("ProgressHint"),ProgressQuery=="");ResetProgressFilter();
            };
            var progressLabels=ProgressLabels();
            for(int i=0;i<progressLabels.Length;i++){
                int index=i;
                var btn=ButtonFor("",delegate{progressFilter=index;ResetProgressFilter();});
                btn.FontSize=12;btn.Padding=new Thickness(8,6,8,6);btn.Margin=new Thickness(0,0,3,0);
                Ui<WrapPanel>("ProgressFilters").Children.Add(btn);
            }
        }
        private void ResetProgressFilter()
        {
            if(!progressOpen)return;
            progressCollapsed.Clear();progressExpanded.Clear();progressDetail=null;revealProgressDetail=false;
            Ui<ScrollViewer>("ProgressScroll").ScrollToTop();DrawProgress();
        }
        private void ToggleProgress()
        {
            if(progressOpen){CloseProgress();return;}
            if(starting){Message(L.T("正在连接，稍后可查看重点项目。","Connecting. Your projects will appear shortly."));return;}
            CloseMentions();
            progressOpen=true;
            Ui<DockPanel>("ConversationPane").Visibility=Visibility.Hidden;
            Display(Ui<DockPanel>("ProgressPage"),true);
            B("ProgressButton").Background=Paint("#173F86");B("ProgressButton").Foreground=Brushes.White;
            Txt("ProgressKey").Foreground=Paint("#DAEBFF");
            progressMessage="";
            UpdatePlayback();ShowFocus(false);B("ProgressBack").Focus();
        }
        private void CloseProgress()
        {
            if(!progressOpen)return;
            progressOpen=showActivity=pickingFocus=showWall=false;progressGeneration++;indexingProgress=false;progressDetail=null;
            Ui<StackPanel>("FocusList").Children.Clear();
            revealProgressDetail=false;
            Display(Ui<DockPanel>("ProgressPage"),false);
            Display(Ui<DockPanel>("ConversationPane"),true);
            B("ProgressButton").Background=Paint("#DDEBFF");B("ProgressButton").Foreground=Paint("#142F74");
            Txt("ProgressKey").Foreground=Paint("#465F83");
            Ui<StackPanel>("ProgressList").Children.Clear();progressRows.Clear();
            UpdatePlayback();B("ProgressButton").Focus();
        }
        private void ProgressChanged()
        {
            if(!progressOpen||!showActivity||progressQueued||shutting)return;
            progressQueued=true;
            Root.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                progressQueued=false;
                if(progressOpen&&!shutting)DrawProgress();
            }));
        }
        private bool NeedsUser(Chat t)
        {
            return t.Prompts.Count!=0||t.Unknown||t.HasQueue&&t.QueuePaused||t.Notice==L.T("等你回复","Needs reply")||
                t.Busy&&!connected||t.LastTurnStatus=="failed"||t.IndexState=="systemError";
        }
        private bool IsWorking(Chat t)
        {
            return connected&&(t.Live||t.Sending||t.Steering)&&t.Prompts.Count==0&&!t.Unknown;
        }
        private bool ProgressMatch(Chat t,int filter)
        {
            switch(filter){
                case 1:return IsWorking(t);
                case 2:return NeedsUser(t);
                case 3:return t.HasDraft||Pasting(t);
                case 4:return Highlighted(t);
                default:return true;
            }
        }
        private int ProgressOrder(Chat t)
        {
            return NeedsUser(t)?0:IsWorking(t)?1:Highlighted(t)?2:t.HasQueue?3:t.HasDraft?4:tabs.Contains(t)?5:6;
        }
        private string WorkStatus(Chat t)
        {
            if(t.Busy&&!connected)return L.T("已断线","Offline");
            if(t.Prompts.Count>0||t.Notice==L.T("等你回复","Needs reply"))return L.T("等你处理","Needs input");
            if(t.Unknown)return L.T("状态待核对","Check status");
            if(t.Signals.Current(t)&&t.Signals.Reviewing)return L.T("自动审批中","Auto-review");
            if(t.Signals.Current(t)&&t.Signals.Waiting)return L.T("等待中","Waiting");
            if(t.Steering||t.Sending)return L.T("发送中","Sending");
            if(t.Live)return L.T("进行中","Running");
            if(t.LastTurnStatus=="failed")return L.T("本轮失败","Failed");
            if(t.HasQueue)return t.QueuePaused?L.T("队列暂停","Paused"):L.T("排队中","Queued");
            if(t.External||t.LastTurnStatus=="inProgress"||t.IndexState=="active")return L.T("待核实","Check task");
            if(t.IndexState=="systemError")return L.T("连接异常","Connection issue");
            if(t.LastTurnStatus=="interrupted")return L.T("已中断","Interrupted");
            if(t.HasDraft||Pasting(t))return L.T("草稿","Draft");
            if(t.LastTurnStatus=="completed"||t.Completed&&t.IndexState=="")return L.T("本轮完成","Done");
            if(t.New)return L.T("未发送","Not sent");
            return tabs.Contains(t)?L.T("已打开","Open"):L.T("历史对话","History");
        }
        private string ProgressSummary(Chat t)
        {
            if(t.CheckingResult)return L.T("正在读取最近一轮…","Loading latest turn…");
            if(t.ReadIssue!="")return t.ReadIssue;
            if(t.Prompts.Count!=0||t.Notice==L.T("等你回复","Needs reply"))return L.T("有请求等待你处理","A request needs your attention");
            string signal=SignalText(t);
            if(signal!="")return signal;
            if(t.Live&&t.CurrentStep!="")return t.CurrentStep;
            if(t.LastResult!="")return t.LastResult;
            if(t.Live)return t.Detail==""?L.T("正在执行，尚无进度说明","Working… No progress update yet."):t.Detail;
            if(t.HasQueue)return L.T("队列中有 ","Queued · ")+t.Outbox.Count+L.T(" 条消息","");
            if(t.HasDraft||Pasting(t))return L.T("有未发送的内容","Unsent changes");
            if(t.New)return L.T("尚未发送第一条消息","No messages yet");
            if(t.LastTurnStatus!="")return L.T("本轮没有文字回复","No text reply for this turn");
            return L.T("查看最近一轮  ›","View latest turn  ›");
        }
        // Only a deliberate expansion may scroll the list. A background update must
        // never pull the reader back to a previously opened task.
        private void RevealProgress(Chat t,Border row,Border detail)
        {
            Root.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                if(shutting||!progressOpen||progressDetail!=t||row.Parent==null)return;
                var scroll=Ui<ScrollViewer>("ProgressScroll");
                var list=Ui<StackPanel>("ProgressList");
                double top=row.TranslatePoint(new Point(),list).Y;
                double bottom=detail.TranslatePoint(new Point(0,detail.ActualHeight),list).Y;
                if(top<scroll.VerticalOffset)scroll.ScrollToVerticalOffset(top);
                else if(bottom>scroll.VerticalOffset+scroll.ViewportHeight)
                    scroll.ScrollToVerticalOffset(Math.Min(top,bottom-scroll.ViewportHeight+3));
            }));
        }
        private void DrawProgress()
        {
            if(!progressOpen||!showActivity||shutting)return;
            var list=Ui<StackPanel>("ProgressList");
            list.Children.Clear();progressRows.Clear();
            string query=ProgressQuery;
            var source=tabs.Concat(recent).Concat(projectExtras).Concat(progressIndex)
                .Concat(catalog.Values.Where(Highlighted)).Distinct()
                .Where(t=>activityKey==""||TeamKey(t)==activityKey)
                .Where(t=>query==""||Label(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||
                    TeamLabel(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            var filters=Ui<WrapPanel>("ProgressFilters");
            var progressLabels=ProgressLabels();
            for(int i=0;i<progressLabels.Length;i++){
                var btn=(Button)filters.Children[i];bool selected=i==progressFilter;
                btn.Content=progressLabels[i]+" "+source.Count(t=>ProgressMatch(t,i));
                btn.Foreground=Paint(selected?"#FFFFFF":"#263A55");
                btn.Background=Paint(selected?"#193F81":"#F6F6F2");
            }
            var chats=source.Where(t=>ProgressMatch(t,progressFilter)).OrderBy(ProgressOrder)
                .ThenByDescending(t=>t.Updated).ToList();
            var groups=chats.GroupBy(t=>{string key=TeamKey(t);return IsSingle(key)?"independent":key;})
                .ToDictionary(g=>g.Key,g=>g.ToList());
            var keys=chats.Select(t=>{string k=TeamKey(t);return IsSingle(k)?"independent":k;}).Distinct().ToList();
            if(progressFilter==0){
                foreach(var project in projects.Items){
                    string k="p:"+project.Id;
                    if(activityKey!=""&&k!=activityKey)continue;
                    if(!groups.ContainsKey(k)&&(query==""||project.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)){
                        groups[k]=new List<Chat>();keys.Add(k);
                    }
                }
            }
            int count=0;
            foreach(string key in keys){
                var group=groups[key];
                var project=key.StartsWith("p:",StringComparison.Ordinal)?projects.Find(key.Substring(2)):null;
                string label=key=="independent"?L.T("独立对话","Other chats"):project!=null?project.Name:TeamLabel(group[0]);
                bool collapsed=progressCollapsed.Contains(key);
                bool all=progressExpanded.Contains(key);
                var heading=FlatButton(delegate{
                    if(!progressCollapsed.Remove(key))progressCollapsed.Add(key);
                    DrawProgress();
                });
                var band=new DockPanel();
                var number=Text(group.Count==0?L.T("尚未载入","Not loaded"):L.T("已载入 ","Loaded · ")+group.Count+L.T(" 条",""),12,"#485A70");
                DockPanel.SetDock(number,Dock.Right);band.Children.Add(number);
                var name=Text((collapsed?"▸   ":"▾   ")+label,13,"#173865");
                name.FontWeight=FontWeights.Bold;band.Children.Add(name);
                heading.Content=band;heading.Background=Paint("#E9F0F9");heading.ToolTip=label;
                heading.Padding=new Thickness(10,5,15,5);list.Children.Add(heading);
                if(collapsed)continue;
                int limit=all||progressFilter!=0||query!=""?group.Count:Math.Max(ProjectPreviewCount,
                    group.Count(t=>NeedsUser(t)||IsWorking(t)||Highlighted(t)));
                foreach(var t in group.Take(limit)){
                    var row=ProgressRow(t);
                    list.Children.Add(row);count++;
                    if(t==progressDetail){
                        var detail=ProgressDetails(t);list.Children.Add(detail);
                        if(revealProgressDetail)RevealProgress(t,row,detail);
                    }
                }
                var controls=new WrapPanel();
                if(group.Count>ProjectPreviewCount&&progressFilter==0&&query==""&&(all||limit<group.Count)){
                    controls.Children.Add(ProgressLink(all?L.T("收起更多","Show less"):L.T("展开全部（还有 ","Show all (+")+(group.Count-limit)+L.T(" 条）",")"),delegate{
                        if(!progressExpanded.Remove(key))progressExpanded.Add(key);DrawProgress();
                    }));
                }
                if(project!=null&&progressFilter==0&&query==""&&connected&&!preview&&!loadedGroups.Contains(project.Id))
                    controls.Children.Add(ProgressLink(L.T("读取项目对话","Load project chats"),delegate{LoadGroup(project);DrawProgress();}));
                if(controls.Children.Count>0)list.Children.Add(controls);
                else if(group.Count==0){var empty=Text(L.T("暂无已载入的对话","No chats loaded"),12,"#667185");empty.Margin=new Thickness(30,6,8,6);list.Children.Add(empty);}
            }
            revealProgressDetail=false;
            if(keys.Count==0){
                string hint=query!=""?L.T("没有符合搜索条件的对话。","No chats match your search."):progressFilter==4?L.T("点对话左侧的 ☆，把对话放到这里。","Star a chat to see it here."):
                    progressFilter!=0?L.T("当前没有符合条件的任务。","No tasks match these filters."):!connected?L.T("连接 Codex 后可查看本机对话。","Connect to Codex to view local chats."):L.T("尚未载入对话。","No chats loaded yet.");
                var empty=Text(hint,14,"#52637B");empty.Margin=new Thickness(18,30,10,18);list.Children.Add(empty);
            }
            B("ProgressRefresh").IsEnabled=connected&&!indexingProgress;
            Display(B("ProgressMore"),progressCursor!="");
            B("ProgressMore").IsEnabled=connected&&!indexingProgress;
            Txt("ProgressFooter").Text=indexingProgress?L.T("正在刷新本机索引…","Refreshing the local index…"):progressMessage!=""?progressMessage:
                L.T("已显示 ","Showing ")+count+" / "+chats.Count+L.T(" 条对话    ·    星标与本轮状态不会改变重点项目的记录。"," chats    ·    Stars and task activity don’t change your project notes.");
        }
    }
}
