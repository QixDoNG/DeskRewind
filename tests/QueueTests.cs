using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void CheckDeliveryGuard(Chat t,Action pump)
        {
            var opened=Packet(new{approvalPolicy="on-request",approvalsReviewer="user",
                sandbox=new{type="workspaceWrite",networkAccess=false}});
            var same=Packet(new{approvalPolicy="on-request",approvalsReviewer="user",cwd=@"D:\Workspace",
                sandboxPolicy=new{networkAccess=false,type="workspaceWrite"}});
            t.Folder=@"D:\Workspace";t.Turn="active-turn";t.Live=true;
            RememberPermissions(t,opened);
            var target=new ProjectTarget(t,projects);
            ObservePermissions(t,same);
            Check(!t.ReviewDestination&&target.Current(t,projects),"equivalent permissions ignore JSON map order");

            Draft.Text="same text";
            var steering=PrepareDelivery(t,null,t.Draft,true);
            var next=PrepareDelivery(t,null,t.Draft,true);
            var messageId=steering.Request.S("clientUserMessageId");
            Check(messageId!=""&&messageId!=next.Request.S("clientUserMessageId")&&
                steering.Request.S("expectedTurnId")==t.Turn,"identical drafts receive distinct submission IDs");
            bool rejected=false;
            try{ConfirmDelivery(t,steering,new Map{{"turnId","other-turn"}});}
            catch(InvalidOperationException){rejected=true;}
            Check(rejected,"ignore mismatched steer response");
            t.Live=false;t.Turn="";
            ConfirmDelivery(t,steering,new Map{{"turnId","active-turn"}});
            Draft.Clear();Draft.Text="same text";
            AcceptDraft(t,steering);
            Check(t.Draft=="same text"&&Draft.Text==t.Draft,"late acknowledgment cannot erase a newer identical draft");
            t.Live=true;t.Turn="active-turn";
            var update=PrepareDelivery(t,null,t.Draft,true);
            MarkDeliveryUnknown(t,update);
            Func<string,string,Map> receipt=(turn,id)=>Packet(new{data=new[]{new{id=turn,
                items=new[]{new{type="userMessage",clientId=id}}}}});
            ReconcileDelivery(t,receipt("active-turn",messageId));
            ReconcileDelivery(t,receipt("wrong-turn",update.Request.S("clientUserMessageId")));
            var running=receipt("active-turn",update.Request.S("clientUserMessageId"));
            running.Rows("data").Single()["status"]="inProgress";
            ReconcileDelivery(t,running);
            Check(t.Unknown&&t.Unconfirmed==update&&t.Draft!="","wrong receipt cannot acknowledge delivery");
            ReconcileDelivery(t,receipt("active-turn",update.Request.S("clientUserMessageId")));
            Check(t.Unconfirmed==null&&t.Draft==""&&Draft.Text=="","history confirms only the exact steer");
            t.Unknown=false;

            Draft.Text="first queued";SendOrQueue(t);
            Draft.Text="second queued";SendOrQueue(t);
            var first=t.Outbox.First();
            var sent=PrepareDelivery(t,first,first.Text);
            MarkDeliveryUnknown(t,sent);
            t.Live=false;t.Turn="";t.Unknown=false;
            ResumeQueue(t);pump();
            Check(t.QueuePaused&&t.Outbox.Count==2&&first.Unconfirmed,"unknown submission cannot resume automatically");
            ReconcileDelivery(t,receipt("stored-turn",sent.Request.S("clientUserMessageId")));
            pump();
            Check(t.Outbox.Count==1&&t.QueuePaused&&t.Outbox.First()!=first,"late delivery does not release following messages");
            var kept=t.Outbox[0];
            same["approvalsReviewer"]="auto_review";
            ObservePermissions(t,same);
            ResumeQueue(t);pump();
            Check(t.ReviewDestination&&!target.Current(t,projects)&&t.QueuePaused,"permission changes invalidate a queued destination");
            EditPending(t,kept);
            Check(t.Draft=="second queued"&&!t.HasQueue,"restore a held message for review");
            Draft.Clear();t.ReviewDestination=false;t.Live=true;
            Draft.Text="model removed";SendOrQueue(t);
            var item=t.Outbox.First();
            item.Input["model"]="no-such-model";
            RefreshQueues();
            Check(t.QueuePaused&&t.QueueSelection==item,"removed queue model pauses its tab");
            Draft.Text="new draft";EditPending(t,item);
            Check(t.Outbox.Contains(item)&&Draft.Text=="new draft","editing queued text never overwrites a draft");
            Draft.Clear();EditPending(t,item);
            Check(!t.HasQueue&&Draft.Text=="model removed","edit with current settings");
            Draft.Clear();
            Console.WriteLine("PASS delivery receipts, late acknowledgements, permission drift, missing queue models and safe recovery.");
        }
        private void CheckQueue()
        {
            Check(preview,"queue tests are offline only");
            var original=active;
            var t=new Chat("queue-fixture","Queue"){Ready=true,Live=true,Attached=true,View=new Transcript()};
            var sends=new List<QueuedMessage>();
            var exists=pasteFileExists;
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
                const string doc=@"C:\sample\报价 01.pdf";
                bool docExists=true;
                pasteFileExists=path=>path==image||(path==doc&&docExists);
                queueTestSender=(seat,message)=>{
                    Check(t==seat&&!t.Sending&&!t.Live,"wrong or busy destination");
                    sends.Add(message);t.Sending=true;t.Live=true;
                };
                Select(t);
                Draft.Text="first";t.Files.Add(new AttachedFile(image,delegate{released++;}));
                t.Sending=true;SendOrQueue(t);t.Sending=false;
                t.Steering=true;SendOrQueue(t);t.Steering=false;
                pasteJobs.Add(t,new object());SendOrQueue(t);pasteJobs.Remove(t);
                Check(!t.HasQueue&&t.Draft=="first"&&t.Files[0].Path==image,"handshakes and paste preserve draft");
                t.Files.Add(new AttachedFile(doc));SendOrQueue(t);
                var first=t.Outbox[0];
                Check(t.HasQueue&&first.Text=="first"&&first.Files.Length==2&&first.Files[0].Path==image&&first.Files[1].Path==doc&&first.Input.S("threadId")==t.Id&&
                    first.Files[0].Cleanup!=null&&released==0&&Draft.Text==""&&t.Files.Count==0,"owned attachment transfer");
                t.Efforts[configured]="low";Draft.Text="second";SendOrQueue(t);
                var second=t.Outbox[1];
                Check(first.Input.S("effort")=="xhigh"&&second.Input.S("effort")=="low","queued settings snapshot");
                Draft.Text="keep";t.Files.Add(new AttachedFile("other.png"));Header();Layout(910,635);
                var bar=Ui<StackPanel>("QueueBar");
                Check(bar.ActualHeight>0&&bar.ActualHeight<=85&&bar.Children.Count==1,"queue bar geometry");
                t.QueueSelection=first;DrawQueue(t);
                var row=(DockPanel)((Border)bar.Children[0]).Child;
                Check(((TextBlock)((Border)row.Children[row.Children.Count-2]).Child).Text=="超高"&&dial.Value==0,"queue label uses captured effort");
                Select(original);pump();Check(sends.Count==0,"no send before completion");
                t.Steering=true;complete(true);pump();Check(sends.Count==0,"wait for steer");
                docExists=false;t.Steering=false;ResumeAfterSteer(t);pump();
                Check(sends.Count==0&&t.QueuePaused&&t.Outbox[0]==first&&released==0,"missing document pauses entire batch");
                docExists=true;ResumeQueue(t);ResumeAfterSteer(t);pump();
                Check(sends.Count==1&&sends[0]==first&&t.Outbox.Count==2&&active==original,"single dispatch in background");
                RemovePending(t,first);Check(t.Outbox.Count==2,"cannot remove in-flight head");
                complete(true);pump();Check(sends.Count==1,"completion before acknowledgement");
                ReleaseFiles(first.Files);acknowledge(true);pump();
                Check(sends.Count==2&&sends[1]==second&&t.Outbox.Count==1&&released==1,"FIFO after acceptance");
                acknowledge(false);pump();
                Check(t.QueuePaused&&t.Outbox[0]==second&&t.Draft=="keep"&&t.Files.Count==1&&t.Files[0].Path=="other.png","failed submission preserves head");
                Select(t);Check(Draft.Text=="keep","background send preserves visible draft");
                ResumeQueue(t);PauseQueue(t);pump();Check(sends.Count==2&&t.QueuePaused,"pause cancels posted dispatch");
                ResumeQueue(t);pump();Check(sends.Count==3&&sends[2]==second,"explicit retry");
                acknowledge(true);Check(!t.HasQueue&&t.Live,"accepted entry removed");
                t.Files.Clear();Draft.Text="third";SendOrQueue(t);Draft.Text="stay";complete(false);pump();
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
                t.Live=true;t.Files.Add(new AttachedFile(image,delegate{released++;}));SendOrQueue(t);
                Draft.Text="after";RemovePending(t,t.Outbox[0]);
                Check(!t.HasQueue&&released==2&&Draft.Text=="after","withdraw queued screenshot");
                Draft.Clear();t.Files.Add(new AttachedFile(doc));SendOrQueue(t);
                Check(t.HasQueue&&t.Outbox[0].Text==""&&t.Outbox[0].Files.Length==1&&
                    Packet(t.Outbox[0].Input).Rows("input").First().S("text").Contains(doc),"file-only queue snapshot");
                RemovePending(t,t.Outbox[0]);
                CheckDeliveryGuard(t,pump);
                Console.WriteLine("PASS per-seat FIFO, completion ordering, steering, approvals, retry, withdrawal, image ownership and draft isolation. Offline.");
            }finally{
                connected=online;pasteFileExists=exists;queueTestSender=sender;
                PauseQueue(t);ClearAttachment(t);
                tabs.Remove(t);warm.Remove(t);catalog.Remove(t.Id);Select(original);Layout(1290,843);
            }
        }
    }
}
