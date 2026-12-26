using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed class QueuedMessage
    {
        internal string Text;
        internal AttachedFile[] Files=new AttachedFile[0];
        internal Map Input;
        internal ProjectTarget Target;
        internal bool Unconfirmed;
        internal Dictionary<string,MentionChoice> Mentions;
        internal string Summary{
            get{return (Files.Length>0?"["+L.Count(Files.Length," 个附件","attachment")+"]  ":"")+Json.Short(Text,72);}
        }
    }

    internal sealed partial class Chat
    {
        internal readonly List<QueuedMessage> Outbox=new List<QueuedMessage>();
        internal bool HasQueue{get{return Outbox.Count!=0;}}
        internal bool QueuePaused,QueueReady,QueuePosted,QueueConfirming;
        internal QueuedMessage QueueSending,QueueSelection;
    }

    internal sealed partial class Studio
    {
        private Action<Chat,QueuedMessage> queueTestSender=null;

        private void SendOrQueue(Chat t)
        {
            if(t==null||t!=active||shutting||t.Sending||t.Steering)return;
            if(Pasting(t)){Message(L.T("正在添加附件，请稍后排队。","Wait for the attachments to finish loading."));return;}
            if(!t.Live&&!t.HasQueue){Submit(t);return;}
            if(!connected||!loggedIn||!t.Ready||t.Reading||t.External||t.Unknown){
                Message(L.T("当前会话不可发送，草稿已保留。","Can’t send in this chat right now. Your draft is safe."));return;
            }
            if(t.ReviewDestination){
                Message(L.T("项目、目录或权限已变化，请先核对再发送。","Review destination and permission changes before sending."));return;
            }
            if(checkingModels||NeedsModelChoice(t)){
                Message(L.T("请先确认可用模型。","Choose an available model first."));return;
            }
            string text=t.Draft.Trim();
            if(text==""&&t.Files.Count==0){Message(L.T("请输入排队消息或添加附件。","Type a message or attach a file to queue."));return;}
            if(!FilesReady(t,t.Files))return;
            var item=new QueuedMessage{Text=text,Files=t.Files.ToArray(),Input=TurnInput(t,text),Target=new ProjectTarget(t,projects),
                Mentions=new Dictionary<string,MentionChoice>(t.Mentions)};
            if(!t.HasQueue){t.QueuePaused=false;t.QueueReady=false;}
            if(t.Prompts.Count!=0)t.QueuePaused=true;
            t.Outbox.Add(item);
            t.Files.Clear();t.Draft="";t.Mentions.Clear();
            editing=true;
            try{Draft.Clear();}finally{editing=false;}
            Repaint();
            Message(L.T("已加入本工位队列，共 ","Queued · ")+t.Outbox.Count+L.T(" 条。"," pending. ")+
                (t.QueuePaused?L.T("队列已暂停。","The queue is paused."):L.T("前一轮成功后按顺序发送。","Messages go out in order after each successful turn.")));
        }

        // "Ready" is a one-shot permission from a successful turn/completed.
        // It can arrive before either turn/start or turn/steer has returned.
        // Keep the submitted head in the list until the server accepts it.
        private void QueueAfterTurn(Chat t,bool success)
        {
            if(!t.HasQueue)return;
            if(!success||t.Prompts.Count!=0){PauseQueue(t);return;}
            if(t.QueuePaused)return;
            t.QueueReady=true;
            ScheduleQueue(t);
        }
        private void QueueAfterSubmit(Chat t,QueuedMessage queued,bool accepted)
        {
            if(queued!=null){
                if(t.QueueSending!=queued)return;
                t.QueueSending=null;
                if(accepted){
                    t.Outbox.Remove(queued);
                    if(t.QueueSelection==queued)t.QueueSelection=null;
                }
            }
            if(!t.HasQueue){ResetQueue(t);return;}
            if(!accepted){PauseQueue(t);return;}
            ScheduleQueue(t);
        }
        private static void ResetQueue(Chat t)
        {
            t.QueueSelection=null;t.QueueReady=false;t.QueuePaused=false;
        }
        private void ResumeAfterSteer(Chat t){ScheduleQueue(t);}
        private void PauseQueue(Chat t)
        {
            t.QueueReady=false;t.QueuePaused=t.HasQueue;
            if(!shutting&&active==t)DrawQueue(t);
        }
        private bool QueueAvailable(Chat t)
        {
            Chat owner;
            return !shutting&&connected&&loggedIn&&t.Attached&&t.Ready&&!t.Unknown&&!t.External&&!t.ReviewDestination&&
                !t.Reading&&t.Prompts.Count==0&&!checkingModels&&!Pasting(t)&&tabs.Contains(t)&&
                catalog.TryGetValue(t.Id,out owner)&&owner==t;
        }
        private void ResumeQueue(Chat t)
        {
            if(!t.HasQueue||!t.QueuePaused||t.Sending||t.Steering||t.QueueSending!=null)return;
            if(t.Outbox[0].Unconfirmed){
                Message(L.T("这条消息可能已送达。请重新读取记录，核对后再移除或编辑。","Delivery is uncertain. Reload the chat and check before removing or editing this message."));return;
            }
            if(!QueueAvailable(t)){
                Message(L.T("请先检查连接、任务状态和待处理请求，再继续队列。","Check the connection, task status and pending requests before resuming."));return;
            }
            t.QueuePaused=false;t.QueueReady=!t.Live;
            ScheduleQueue(t);Repaint();
        }
        private static bool Dispatchable(Chat t)
        {
            return t.HasQueue&&t.QueueReady&&!t.QueuePaused&&!t.QueueConfirming&&
                !t.Sending&&!t.Steering&&!t.Live&&t.QueueSending==null;
        }
        private void HoldForModel(Chat t,QueuedMessage item)
        {
            t.QueueSelection=item;
            PauseQueue(t);
            t.Detail=L.State("请核对排队模型和强度","Check queued model and effort");
            if(t==active)Message(L.T("排队时选用的模型或强度已不可用。请点「编辑」，重新选择后发送。",
                "The queued model or effort is unavailable. Choose Edit and check the settings before sending."));
            else t.Notice=t.Detail;
        }
        private void RefreshQueues()
        {
            if(shutting||checkingModels)return;
            foreach(var t in tabs.Where(c=>c.HasQueue)){
                var missing=t.Outbox.FirstOrDefault(item=>item!=t.QueueSending&&!SupportsQueuedModel(item.Input));
                if(missing!=null)HoldForModel(t,missing);
                else ScheduleQueue(t);
            }
        }
        private void ScheduleQueue(Chat t)
        {
            if(shutting||t.QueuePosted||!Dispatchable(t))return;
            t.QueuePosted=true;
            Root.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                t.QueuePosted=false;
                if(shutting||!Dispatchable(t)||Pasting(t))return;
                var item=t.Outbox[0];
                if(checkingModels)return;
                if(item.Unconfirmed||t.ReviewDestination){PauseQueue(t);Repaint();return;}
                if(!SupportsQueuedModel(item.Input)){HoldForModel(t,item);Repaint();return;}
                if(item.Target==null||!item.Target.Current(t,projects)){
                    PauseQueue(t);
                    if(active==t)Message(L.T("项目或目录已变化，队列已暂停。请撤回并核对消息。","Project or folder changed. Queue paused. Remove the message and review it before trying again."));
                    else t.Notice=L.State("核对项目","Check project");
                    Repaint();return;
                }
                if(!FilesReady(t,item.Files)){
                    PauseQueue(t);
                    if(active!=t)t.Notice=L.State("请检查附件","Check attachments");
                    Repaint();return;
                }
                if(!QueueAvailable(t)||item.Input.S("threadId")!=t.Id){
                    PauseQueue(t);
                    if(active==t)Message(L.T("队列已暂停，请检查会话和连接。","Queue paused. Check the chat and connection."));
                    else t.Notice=L.State("队列已暂停","Queue paused");
                    Repaint();return;
                }
                t.QueueReady=false;t.QueueSending=item;
                if(preview){
                    if(queueTestSender!=null)queueTestSender(t,item);
                }else Submit(t,item);
                // A synchronous refusal (for example a moved file) has no
                // asynchronous finally block. Preserve the pending head.
                if(t.QueueSending==item&&!t.Sending)QueueAfterSubmit(t,item,false);
            }));
        }

        private void RemovePending(Chat t,QueuedMessage item)
        {
            if(t.QueueSending==item||!t.Outbox.Remove(item))return;
            ReleaseFiles(item.Files);
            if(t.QueueSelection==item)t.QueueSelection=null;
            if(!t.HasQueue)ResetQueue(t);
            Repaint();
        }
        private void EditPending(Chat t,QueuedMessage item)
        {
            if(t!=active||!t.QueuePaused||t.Sending||t.Steering||t.Unknown||Pasting(t)||t.QueueSending!=null)return;
            if(t.Draft!=""||t.Files.Count>0){
                Message(L.T("请先保留或清空输入框里的草稿和附件，再编辑排队消息。","Save or clear the current draft and attachments before editing a queued message."));return;
            }
            if(!t.Outbox.Remove(item))return;
            if(t.QueueSelection==item)t.QueueSelection=null;
            if(!t.HasQueue)ResetQueue(t);
            t.Files.AddRange(item.Files);t.Mentions.Clear();
            if(item.Mentions!=null)foreach(var pair in item.Mentions)t.Mentions[pair.Key]=pair.Value;
            Draft.Text=item.Text;Draft.CaretIndex=Draft.Text.Length;Draft.Focus();Repaint();
            Message(L.T("消息已放回输入框。请核对当前项目、模型和思考强度。","Message moved back to the draft. Check the project, model and effort before sending."));
        }
        private void ConfirmRemovePending(Chat t,QueuedMessage item)
        {
            if(active!=t||t.QueueSending==item||!t.Outbox.Contains(item)||preview)return;
            t.QueueConfirming=true;
            try{
                var result=MessageBox.Show(window,L.T("移除这条排队消息和它的附件？输入框里的草稿将保留。\n\n","Remove this message and its attachments from the queue? Your current draft won’t change.\n\n")+item.Summary,
                    L.T("移除排队消息","Remove queued message"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
                if(result==MessageBoxResult.Yes)RemovePending(t,item);
            }finally{t.QueueConfirming=false;ScheduleQueue(t);}
        }
        private void InspectPending(Chat t,QueuedMessage item)
        {
            if(active!=t||!t.Outbox.Contains(item)||preview)return;
            string model=item.Input.S("model"),effort=item.Input.S("effort");
            string info=(model==""?L.T("跟随会话","Chat default"):model)+(effort==""?"":"    ·    "+effort)+
                (item.Files.Length==0?"":L.T("\n附件\n","\nAttachments\n")+String.Join("\n",item.Files.Select(f=>f.Path)));
            var content=new TextBox{Text=info+"\n\n"+item.Text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12),FontSize=14};
            var dialog=new Window{Owner=window,Title=L.T("排队消息  ·  ","Queued message  ·  ")+Label(t),Width=490,Height=310,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=content,ShowInTaskbar=false};
            dialog.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
                if(e.Key==System.Windows.Input.Key.Escape)dialog.Close();
            };
            dialog.ShowDialog();
        }
        private void DrawQueue(Chat t)
        {
            var bar=Ui<StackPanel>("QueueBar");bar.Children.Clear();
            Display(bar,t!=null&&t.HasQueue);
            if(t==null||!t.HasQueue)return;
            int i=Math.Max(0,t.Outbox.IndexOf(t.QueueSelection)),n=t.Outbox.Count;
            var item=t.Outbox[i];
            var row=new DockPanel{Margin=new Thickness(5,4,5,4)};
            var state=Text((item.Unconfirmed?L.T("待核对","Check"):t.QueuePaused?L.T("已暂停","Paused"):t.QueueSending==null?L.T("待发送","Queued"):L.T("发送中","Sending"))+"  "+(i+1)+"/"+n,
                12,t.QueuePaused?"#8D3816":"#123F62");
            state.FontWeight=FontWeights.Bold;state.Margin=new Thickness(4,0,6,0);row.Children.Add(state);
            Func<string,Action,Button> add=delegate(string label,Action action){
                var b=ButtonFor(label,action);b.Padding=new Thickness(8,4,8,4);b.Margin=new Thickness(3,0,0,0);
                b.FontSize=12;b.Foreground=Paint("#202430");b.Background=Paint("#E6E6E4");
                DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);return b;
            };
            add(t.QueuePaused?L.T("继续","Resume"):L.T("暂停","Pause"),delegate{
                if(t.QueuePaused)ResumeQueue(t);else{PauseQueue(t);Repaint();}
            }).IsEnabled=t.QueueSending==null;
            add(L.T("移除","Remove"),()=>ConfirmRemovePending(t,item)).IsEnabled=t.QueueSending!=item;
            add(L.T("查看","View"),()=>InspectPending(t,item));
            if(t.QueuePaused)add(L.T("编辑","Edit"),()=>EditPending(t,item)).IsEnabled=!t.Unknown&&!t.Sending&&!t.Steering;
            if(n>1){
                add("▶",delegate{t.QueueSelection=t.Outbox[(i+1)%n];DrawQueue(t);}).ToolTip=L.T("下一条","Next");
                add("◀",delegate{t.QueueSelection=t.Outbox[(i+n-1)%n];DrawQueue(t);}).ToolTip=L.T("上一条","Previous");
            }
            // A queued turn keeps its own effort, even after the dial moves.
            string saved=item.Input.S("effort");
            if(saved!=""){
                int signal=SignalLevel(new string[0],saved);
                var label=Text(EffortName(saved),12,"#FFFFFF");
                label.FontWeight=FontWeights.Bold;
                row.Children.Add(new Border{Background=EffortColor(saved,signal),Child=label,
                    Padding=new Thickness(5,1,5,1),VerticalAlignment=VerticalAlignment.Center,ToolTip=L.T("入队时的思考强度    ","Effort when queued    ")+saved});
            }
            var caption=Text(item.Summary,12.5,"#252A37");caption.Margin=new Thickness(7,0,4,0);
            row.Children.Add(new Border{Background=Paint("#F7F7F4"),BorderBrush=Paint("#8C9298"),
                BorderThickness=new Thickness(1,1,0,0),Child=caption});
            bar.Children.Add(new Border{Child=row,Background=Paint("#D5D6D5"),BorderBrush=Paint("#7C8184"),
                BorderThickness=new Thickness(0,0,1,1),Margin=new Thickness(0,0,0,5)});
        }
    }
}
