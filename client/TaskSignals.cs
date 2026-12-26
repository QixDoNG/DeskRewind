using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        // These signals are transient. Nothing here grants permissions or changes
        // a goal, human progress note, achievement, queue or current selection.
        internal readonly TaskSignals Signals=new TaskSignals();
    }

    internal sealed class TaskSignals
    {
        private readonly Dictionary<string,string> tools=new Dictionary<string,string>();
        private readonly List<string> recentTools=new List<string>();
        private readonly HashSet<string> waits=new HashSet<string>();
        private readonly HashSet<string> reviews=new HashSet<string>();
        private readonly HashSet<string> endedItems=new HashSet<string>(),endedReviews=new HashSet<string>();
        private readonly Queue<string> retiredTurns=new Queue<string>();
        private string currentTurn="";
        internal bool Current(Chat t){return t.Live&&t.Attached&&!t.Unknown&&currentTurn!=""&&currentTurn==t.Turn;}
        internal bool Reviewing{get{return reviews.Count!=0;}}
        internal bool Waiting{get{return waits.Count!=0;}}
        internal string Progress{get{return recentTools.Count==0?"":tools[recentTools[recentTools.Count-1]];}}
        internal bool Retired(string turn){return retiredTurns.Contains(turn);}
        internal void Reset(string finished)
        {
            currentTurn="";
            tools.Clear();recentTools.Clear();waits.Clear();reviews.Clear();
            endedItems.Clear();endedReviews.Clear();
            if(!String.IsNullOrEmpty(finished)){
                retiredTurns.Enqueue(finished);
                if(retiredTurns.Count>12)retiredTurns.Dequeue();
            }
        }
        internal void TrackTurn(string turn)
        {
            if(currentTurn==turn)return;
            Reset(currentTurn);
            currentTurn=turn;
        }

        // A review may be unrelated to a tool, or several reviews may have
        // the same target. Only reviewId uniquely pairs its two notifications.
        internal void Review(Map packet,bool start)
        {
            string key=packet.S("reviewId");
            if(String.IsNullOrWhiteSpace(key))return;
            if(!start){
                reviews.Remove(key);endedReviews.Add(key);
            }else if(!endedReviews.Contains(key)&&packet.M("review").S("status")=="inProgress")
                reviews.Add(key);
        }
        internal void Track(Map item,bool start)
        {
            string kind=item.S("type"),key=item.S("id");
            if(key==""||endedItems.Contains(key))return;
            bool waiting=kind=="sleep"||kind=="collabAgentToolCall"&&item.S("tool")=="wait";
            if(!waiting&&kind!="mcpToolCall")return;
            if(!start){
                endedItems.Add(key);waits.Remove(key);tools.Remove(key);recentTools.Remove(key);
            }else if(waiting)waits.Add(key);
            else if(!tools.ContainsKey(key))tools.Add(key,"");
        }
        internal void Report(Map packet)
        {
            string key=packet.S("itemId");
            if(!tools.ContainsKey(key))return;
            string message=Json.Short(Json.DisplayText(packet.S("message"),false),240);
            if(message=="")return;
            tools[key]=message;recentTools.Remove(key);recentTools.Add(key);
        }

        internal int GoalVersion;
        internal string Objective="",GoalStatus="";
        private long goalStamp;
        internal void AcceptGoal(string thread,Map goal)
        {
            if(goal==null){
                Objective=GoalStatus="";goalStamp=0;
            }else{
                long stamp;
                if(thread!=goal.S("threadId")||!Int64.TryParse(goal.S("updatedAt"),out stamp)||stamp<goalStamp)return;
                goalStamp=stamp;
                Objective=Json.Short(Json.DisplayText(goal.S("objective"),false),400);
                GoalStatus=goal.S("status");
            }
            GoalVersion++;
        }
        internal string GoalCaption()
        {
            switch(GoalStatus){
                case "active":return L.T("进行中","Active");
                case "paused":return L.T("已暂停","Paused");
                case "blocked":return L.T("受阻","Blocked");
                case "usageLimited":return L.T("额度受限","Usage limit");
                case "budgetLimited":return L.T("预算受限","Budget limit");
                case "complete":return L.T("已完成","Complete");
                default:return L.T("状态未知","Status unknown");
            }
        }
    }

    internal sealed partial class Studio
    {
        private static string SignalText(Chat t)
        {
            if(!t.Signals.Current(t)||t.Prompts.Count!=0)return "";
            if(t.Signals.Reviewing)return L.T("自动审批中","Auto-review");
            if(t.Signals.Waiting)return L.T("等待中","Waiting");
            return t.Signals.Progress;
        }
        private void ShowSignalCaption(Chat t)
        {
            string detail=SignalText(t);
            if(t.Prompts.Count!=0)detail=L.T("有请求等待你处理","A request needs your attention");
            else if(detail=="")detail=t.Detail;
            var context=Txt("Context");
            context.Text=(t.New?L.T("新对话","New chat"):t.Live?L.T("执行中","Running"):t.Attached?L.T("已连接","Connected"):L.T("本机历史","Local history"))+
                "   /   "+MembershipLabel(t)+(detail!=""?"    ·    "+detail:"");
            context.ToolTip=detail==""?t.Folder:t.Folder+"\n"+detail;
        }
        private string OfficeStatus(Chat t)
        {
            string signal=SignalText(t);
            if(signal!="")return signal;
            if(t.Prompts.Count>0||t.Notice!="")return Badge(t);
            if(t.Unknown)return L.T("状态待核对","Check status");
            if(t.Completed)return L.T("本轮完成","Done");
            return t.LastTurnStatus=="failed"?L.T("本轮失败","Failed"):Badge(t);
        }

        private bool TaskSignal(Chat t,string method,Map p)
        {
            if(p.S("threadId")!=t.Id)return true;
            var state=t.Signals;
            var turn=p.S("turnId");
            if(turn=="")turn=p.M("turn").S("id");
            if(turn!=""&&state.Retired(turn))return true;
            if(method=="thread/goal/updated"||method=="thread/goal/cleared"){
                if(t.New||turn!=""&&turn!=t.Turn)return true;
                if(method=="thread/goal/cleared")state.AcceptGoal(t.Id,null);
                else if(p.M("goal")!=null)state.AcceptGoal(t.Id,p.M("goal"));
                if(progressDetail==t)ProgressChanged();
                return true;
            }
            bool item=method=="item/started"||method=="item/completed";
            bool report=method=="item/mcpToolCall/progress";
            bool review=method=="item/autoApprovalReview/started"||method=="item/autoApprovalReview/completed";
            if(!item&&!report&&!review)return false;
            if(!t.Attached||!t.Live||t.View==null||turn==""||turn!=t.Turn)return !item;
            state.TrackTurn(turn);
            string prior=SignalText(t),pose=StateFor(t);
            if(report)state.Report(p);
            else if(review)state.Review(p,method=="item/autoApprovalReview/started");
            else state.Track(p.M("item"),method=="item/started");
            if(pose!=StateFor(t))DrawOffice();
            if(prior!=SignalText(t)){
                if(t==active)ShowSignalCaption(t);
                // Progress text changes do not invalidate the cached pixel art.
                if(prefs.Office){
                    int index=tabs.IndexOf(t);
                    var seats=Ui<UniformGrid>("Room");
                    if(index>=0&&index<seats.Children.Count){
                        var seat=seats.Children[index] as Button;
                        if(seat!=null&&seat.Tag==t){
                            var tip=Label(t)+"\n"+RoleName(RoleFor(t))+"   "+OfficeStatus(t)+L.T("\n右键更换工位工具","\nRight-click to change the desk setup");
                            seat.ToolTip=tip;
                            System.Windows.Automation.AutomationProperties.SetName(seat,(index+1)+" "+tip);
                        }
                    }
                }
                ProgressChanged();
            }
            return !item;
        }

        // Read a goal only when the user expands a conversation. Prefer a newer
        // pushed update or clear if it arrives before the response.
        private async void ReadGoal(Chat t)
        {
            if(t.New||!connected||preview||pipe==null||shutting)return;
            var service=pipe;
            string id=t.Id;int generation=++t.Signals.GoalVersion;
            try{
                var result=await service.Call("thread/goal/get",new{threadId=id},5000);
                if(service!=pipe||shutting||!connected||id!=t.Id||generation!=t.Signals.GoalVersion)return;
                t.Signals.AcceptGoal(id,result.M("goal"));
                if(progressDetail==t)ProgressChanged();
            }catch{
                // An older server can lack goals. Never present a cached objective
                // as current if this explicit refresh could not confirm it.
                if(service==pipe&&!shutting&&id==t.Id&&generation==t.Signals.GoalVersion){
                    t.Signals.AcceptGoal(id,null);
                    if(progressDetail==t)ProgressChanged();
                }
            }
        }
    }
}
