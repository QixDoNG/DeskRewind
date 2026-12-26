using System;
using System.Collections;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    // A client message ID identifies one submission, not the text the user wrote.
    // Never infer delivery or retry safety from identical text, a timeout, or elapsed time.
    internal sealed class Delivery
    {
        internal Map Request;
        internal Pipe Session;
        internal string Draft;
        internal long DraftRevision;
        internal AttachedFile[] Files;
        internal QueuedMessage Queued;
    }

    internal sealed partial class Chat
    {
        internal long DraftRevision;
        internal Delivery Unconfirmed;
        internal string Permissions;
        internal int DestinationRevision;
        internal bool ReviewDestination;
    }

    internal sealed partial class Studio
    {
        private sealed class DeliveryHold : Exception
        {
            internal DeliveryHold(string reason):base(reason){}
        }

        private Delivery PrepareDelivery(Chat t,QueuedMessage queued,string text,bool steer=false)
        {
            var input=queued!=null?new Map(queued.Input):steer?SteerInput(t,text):TurnInput(t,text);
            input["clientUserMessageId"]=Guid.NewGuid().ToString("D");
            return new Delivery{Request=input,Session=pipe,Draft=t.Draft,DraftRevision=t.DraftRevision,
                Files=queued==null?t.Files.ToArray():queued.Files,Queued=queued};
        }

        private void CheckDelivery(Chat t,Delivery d)
        {
            Chat owner;
            bool steering=d.Request.ContainsKey("expectedTurnId");
            if(!connected||!loggedIn||pipe!=d.Session||!t.Attached||t.Unknown||t.ReviewDestination||
                !catalog.TryGetValue(t.Id,out owner)||owner!=t||t.Prompts.Count!=0||
                (steering&&(!t.Live||t.Turn!=d.Request.S("expectedTurnId")))||
                (d.Queued!=null&&(t.QueuePaused||t.QueueSending!=d.Queued||t.Id!=d.Request.S("threadId"))))
                throw new DeliveryHold(L.T("对话状态有变化，请先核对。消息已保留。","The destination changed. Check the chat before sending. Your message is safe."));
            if(!steering&&(checkingModels||!SupportsQueuedModel(d.Request)))
                throw new DeliveryHold(L.T("请重新核对模型和思考强度，消息已保留。","Check the model and effort before sending. Your message is safe."));
            // New drafts receive their real thread ID only after thread/start.
            d.Request["threadId"]=t.Id;
        }

        private void ConfirmDelivery(Chat t,Delivery d,Map response)
        {
            string expected=d.Request.S("expectedTurnId");
            string id=expected==""?response.M("turn").S("id"):response.S("turnId");
            if(pipe!=d.Session||t.Id!=d.Request.S("threadId")||String.IsNullOrWhiteSpace(id)||
                (expected!=""&&id!=expected)||(t.Turn!=""&&t.Turn!=id))
                throw new InvalidOperationException("Unexpected turn acknowledgement");
        }

        private void AcceptDraft(Chat t,Delivery d)
        {
            if(t.DraftRevision!=d.DraftRevision||t.Draft!=d.Draft||!t.Files.SequenceEqual(d.Files))return;
            t.Draft="";t.Mentions.Clear();t.Files.Clear();t.DraftRevision++;
            if(t==active&&Draft.Text==d.Draft){
                editing=true;
                try{Draft.Clear();}finally{editing=false;}
            }
            SentFiles(t,d.Files);
        }

        private void MarkDeliveryUnknown(Chat t,Delivery d)
        {
            t.Unconfirmed=d;t.Unknown=true;
            if(d.Queued!=null)d.Queued.Unconfirmed=true;
            PauseQueue(t);
        }

        // Only a matching server-persisted userMessage confirms delivery after a
        // lost acknowledgement. A newer draft or a paused next message stays put.
        private void ReconcileDelivery(Chat t,Map history)
        {
            var d=t.Unconfirmed;
            if(d==null||d.Request.S("threadId")!=t.Id)return;
            var id=d.Request.S("clientUserMessageId");
            var expected=d.Request.S("expectedTurnId");
            // The server may still need an attached screenshot for a running turn.
            if(id==""||!history.Rows("data").Any(turn=>turn.S("status")!="inProgress"&&(expected==""||turn.S("id")==expected)&&
                turn.Rows("items").Any(i=>i.S("type")=="userMessage"&&i.S("clientId")==id)))return;
            t.Unconfirmed=null;
            if(d.Queued==null)AcceptDraft(t,d);
            else if(t.Outbox.Contains(d.Queued))RemovePending(t,d.Queued);
            PauseQueue(t);
        }

        // Notifications and open responses use different names for sandbox.
        // Compare nested permission objects independent of JSON property order.
        private static string PolicyValue(object value)
        {
            var map=value as Map;
            if(map!=null)return "{"+String.Join(",",map.Keys.OrderBy(k=>k,StringComparer.Ordinal)
                .Select(k=>PolicyValue(k)+":"+PolicyValue(map[k])))+"}";
            var values=value as IList;
            if(values!=null)return "["+String.Join(",",values.Cast<object>().Select(PolicyValue))+"]";
            return new JavaScriptSerializer().Serialize(value);
        }
        private static string PermissionSnapshot(Map settings)
        {
            var sandbox=settings.Get("sandboxPolicy")??settings.Get("sandbox");
            if(sandbox==null||settings.Get("approvalPolicy")==null||settings.Get("approvalsReviewer")==null)return null;
            return PolicyValue(new[]{settings.Get("approvalPolicy"),settings.Get("approvalsReviewer"),
                settings.Get("activePermissionProfile"),sandbox});
        }
        private void DestinationChanged(Chat t)
        {
            t.DestinationRevision++;t.ReviewDestination=true;
            PauseQueue(t);
            t.Detail=L.State("项目、目录或权限有变化","Project, folder or permissions changed");
            if(t==active)Message(t.Detail);else t.Notice=L.State("请核对设置","Review changes");
        }
        private void ObservePermissions(Chat t,Map settings)
        {
            if(!t.Attached)return;
            string next=PermissionSnapshot(settings);
            if(next==null||t.Permissions!=next||!ProjectCatalog.SameDirectory(t.Folder,settings.S("cwd"))){
                t.Permissions=next;
                DestinationChanged(t);
                if(!t.Busy&&next==null)t.Attached=false;
                Repaint();
            }
        }
        private void RememberPermissions(Chat t,Map opened)
        {
            var next=PermissionSnapshot(opened);
            if(next==null||t.Permissions!=null&&t.Permissions!=next){
                t.Permissions=next;
                DestinationChanged(t);
                throw new DeliveryHold(L.T("未能确认沿用原有权限，消息已保留。请核对权限后重试。","Couldn’t confirm the original permissions. Check the settings before retrying. Your message is safe."));
            }
            t.Permissions=next;
        }
        private bool ConfirmDestinationChange(Chat t)
        {
            if(!t.ReviewDestination)return true;
            if(t!=active||preview||shutting)return false;
            if(t.Attached&&t.Permissions==null){
                if(t.Live){Message(L.T("无法确认权限，请等本轮结束再重新接手。","Wait for this turn to end, then reconnect to verify permissions."));return false;}
                t.Attached=false;
            }
            var revision=t.DestinationRevision;
            var result=MessageBox.Show(window,Label(t)+"\n"+MembershipLabel(t)+"\n"+t.Folder+"\n\n"+
                L.T("项目、目录或权限已变化。请核对 Codex 中的当前权限。按现有设置发送这条消息？已暂停的队列不会自动继续。",
                    "The project, folder or permissions changed. Review the current settings in Codex. Send this message under those settings? Paused messages will stay in the queue."),
                L.T("核对发送位置和权限","Review destination and permissions"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No);
            if(result!=MessageBoxResult.Yes||t.DestinationRevision!=revision||t!=active)return false;
            t.ReviewDestination=false;return true;
        }
    }
}
