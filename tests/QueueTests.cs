using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void CheckQueue()
        {
            Check(preview,"queue tests are offline only");
            var original=active;
            var t=new Chat("queue-fixture","Queue"){Ready=true,Live=true,Attached=true,View=new Transcript()};
            var sends=new List<QueuedMessage>();
            var exists=queueImageExists;
            var sender=queueTestSender;
            bool online=connected;
            int released=0;
            const string image=@"C:\sample\image.png";
            Action pump=()=>Root.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            Action<bool> complete=ok=>{t.Live=false;QueueAfterTurn(t,ok);};
            Action<bool> acknowledge=ok=>{
                var pending=t.QueueSending;
                t.Sending=false;
                if(!ok)t.Live=false;
                QueueAfterSubmit(t,pending,ok);
            };
            try{
                catalog.Add(t.Id,t);
                queueImageExists=path=>path==image;
                queueTestSender=(seat,message)=>{
                    Check(t==seat&&!t.Sending&&!t.Live,"wrong or busy destination");
                    sends.Add(message);t.Sending=true;t.Live=true;
                };
                Select(t);
                Draft.Text="first";t.Image=image;pasteDrafts.Add(t,delegate{released++;});
                t.Sending=true;SendOrQueue(t);t.Sending=false;
                t.Steering=true;SendOrQueue(t);t.Steering=false;
                pasteJobs.Add(t,new object());SendOrQueue(t);pasteJobs.Remove(t);
                Check(!t.HasQueue&&t.Draft=="first"&&t.Image==image,"handshakes and paste preserve draft");
                SendOrQueue(t);
                var first=t.Outbox[0];
                Check(t.HasQueue&&first.Text=="first"&&first.Image==image&&first.Input.S("threadId")==t.Id&&
                    !pasteDrafts.ContainsKey(t)&&queuedPastes.ContainsKey(image)&&released==0&&Draft.Text==""&&t.Image=="","owned attachment transfer");
                t.Efforts[configured]="low";Draft.Text="second";SendOrQueue(t);
                var second=t.Outbox[1];
                Check(first.Input.S("effort")=="xhigh"&&second.Input.S("effort")=="low","queued settings snapshot");
                Draft.Text="keep";t.Image="other.png";Header();Layout(910,635);
                var bar=Ui<StackPanel>("QueueBar");
                Check(bar.ActualHeight>0&&bar.ActualHeight<=85&&bar.Children.Count==1,"queue bar geometry");
                t.QueueSelection=first;DrawQueue(t);
                var row=(DockPanel)((Border)bar.Children[0]).Child;
                Check(((TextBlock)((Border)row.Children[row.Children.Count-2]).Child).Text=="超高"&&dial.Value==0,"queue label uses captured effort");
                Select(original);pump();Check(sends.Count==0,"no send before completion");
                t.Steering=true;complete(true);pump();Check(sends.Count==0,"wait for steer");
                t.Steering=false;ResumeAfterSteer(t);ResumeAfterSteer(t);pump();
                Check(sends.Count==1&&sends[0]==first&&t.Outbox.Count==2&&active==original,"single dispatch in background");
                RemovePending(t,first);Check(t.Outbox.Count==2,"cannot remove in-flight head");
                complete(true);pump();Check(sends.Count==1,"completion before acknowledgement");
                DiscardQueuedPaste(first.Image);acknowledge(true);pump();
                Check(sends.Count==2&&sends[1]==second&&t.Outbox.Count==1&&released==1,"FIFO after acceptance");
                acknowledge(false);pump();
                Check(t.QueuePaused&&t.Outbox[0]==second&&t.Draft=="keep"&&t.Image=="other.png","failed submission preserves head");
                Select(t);Check(Draft.Text=="keep","background send preserves visible draft");
                ResumeQueue(t);PauseQueue(t);pump();Check(sends.Count==2&&t.QueuePaused,"pause cancels posted dispatch");
                ResumeQueue(t);pump();Check(sends.Count==3&&sends[2]==second,"explicit retry");
                acknowledge(true);Check(!t.HasQueue&&t.Live,"accepted entry removed");
                t.Image="";Draft.Text="third";SendOrQueue(t);Draft.Text="stay";complete(false);pump();
                Check(t.HasQueue&&t.QueuePaused&&sends.Count==3,"interrupted or failed turn");
                t.Prompts.Add(new Map());ResumeQueue(t);pump();t.Prompts.Clear();
                Check(t.QueuePaused&&sends.Count==3,"pending approval blocks resume");
                ResumeQueue(t);connected=false;pump();connected=online;
                Check(t.QueuePaused&&sends.Count==3,"disconnect before dispatch");
                t.Attached=false;ResumeQueue(t);pump();t.Attached=true;
                Check(t.QueuePaused&&sends.Count==3,"no implicit attach");
                catalog.Remove(t.Id);ResumeQueue(t);pump();catalog.Add(t.Id,t);
                Check(t.QueuePaused&&sends.Count==3,"orphaned thread blocked");
                t.ServerProject="different-project";ResumeQueue(t);pump();
                Check(t.QueuePaused&&t.HasQueue&&sends.Count==3,"project change holds queued text");
                t.ServerProject="";t.Folder=@"D:\other";ResumeQueue(t);pump();
                Check(t.QueuePaused&&t.HasQueue&&sends.Count==3,"workspace change holds queued text");
                t.Folder="";
                t.Steering=true;ResumeAfterSteer(t);t.Steering=false;ResumeAfterSteer(t);pump();
                Check(t.QueuePaused&&sends.Count==3,"steer cannot unpause");
                RemovePending(t,t.Outbox[0]);
                Check(!t.HasQueue&&Draft.Text=="stay"&&t.Draft=="stay","cancel preserves unsent draft");
                t.Live=true;t.Image=image;pasteDrafts.Add(t,delegate{released++;});SendOrQueue(t);
                Draft.Text="after";RemovePending(t,t.Outbox[0]);
                Check(!t.HasQueue&&released==2&&Draft.Text=="after","withdraw queued screenshot");
                Console.WriteLine("PASS per-seat FIFO, completion ordering, steering, approvals, retry, withdrawal, image ownership and draft isolation. Offline.");
            }finally{
                connected=online;queueImageExists=exists;queueTestSender=sender;
                PauseQueue(t);ClearAttachment(t);DiscardQueuedPaste(image);
                tabs.Remove(t);warm.Remove(t);catalog.Remove(t.Id);Select(original);Layout(1290,843);
            }
        }
    }
}
