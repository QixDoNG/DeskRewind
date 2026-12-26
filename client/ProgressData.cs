using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;
using Line=System.Tuple<string,string,string>;

namespace DeskRewind
{
    // Transient evidence for the progress list. No replies or step text go into ViewState.
    internal sealed partial class Chat
    {
        internal long Updated;
        internal string LastResult="",LastPhase="",LastTurnStatus="",IndexState="";
        internal bool HighlightDraft,CheckingResult;
        internal int ProgressVersion;
        internal string ReadIssue="";
        internal readonly List<Tuple<string,string>> Steps=new List<Tuple<string,string>>();
        internal string CurrentStep{
            get{
                var step=Steps.FirstOrDefault(x=>x.Item1=="inProgress");
                return step==null?"":step.Item2;
            }
        }
        internal void ObserveIndex(Map row)
        {
            if(Busy)return;
            long stamp;
            if(Int64.TryParse(row.S("updatedAt"),out stamp)&&stamp>Updated&&stamp<=253402214400L){
                Updated=stamp;
                if(LastTurnStatus!=""||LastResult!=""||CheckingResult){
                    LastTurnStatus=LastResult=LastPhase=ReadIssue="";
                    Steps.Clear();ProgressVersion++;
                }
            }
            IndexState=row.M("status").S("type");
        }
        internal void BeginProgress()
        {
            Signals.Reset("");
            ProgressVersion++;
            LastResult=LastPhase=LastTurnStatus=ReadIssue=IndexState="";
            Steps.Clear();
            Updated=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        internal void ObservePlan(Map packet)
        {
            Steps.Clear();
            foreach(var step in packet.Rows("plan").Take(100)){
                string text=Json.Short(step.S("step"),300);
                if(!String.IsNullOrWhiteSpace(text))Steps.Add(Tuple.Create(step.S("status"),text));
            }
        }
        internal void ObserveLine(Line line)
        {
            if(line==null)return;
            string role=line.Item2;
            if(role!="final"&&role!="partial"&&role!="assistant"&&role!="progress"&&role!="plan")return;
            if(LastPhase=="final"&&role!="final")return;
            if(LastResult!=""&&(role=="progress"||role=="plan")&&(LastPhase=="assistant"||LastPhase=="partial"))return;
            LastPhase=role;
            LastResult=Json.Short(line.Item3.Replace("**",""),420);
        }
        internal void EndProgress(Map turn)
        {
            Signals.Reset(turn.S("id")!=""?turn.S("id"):Turn);
            foreach(var item in turn.Rows("items"))
                if(item.S("type")=="agentMessage")ObserveLine(Json.Message(item,""));
            LastTurnStatus=turn.S("status");Updated=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            ProgressVersion++;
        }
        internal void ObserveHistory(DisplayTurn turn)
        {
            if(turn==null||Busy)return;
            LastResult=LastPhase=ReadIssue="";
            LastTurnStatus=turn.Status;
            foreach(var item in turn.Items)ObserveLine(item);
            ProgressVersion++;
        }
    }

    internal sealed partial class Studio
    {
        private readonly HashSet<Chat> progressIndex=new HashSet<Chat>();
        private bool indexingProgress;
        private int progressGeneration;
        private string progressCursor="",progressMessage="";
        private bool Highlighted(Chat t)
        {
            return t.New?t.HighlightDraft:prefs.Highlights.ContainsKey(t.Id);
        }
        private void ToggleHighlight(Chat t)
        {
            if(t.New)t.HighlightDraft=!t.HighlightDraft;
            else{
                if(!prefs.Highlights.Remove(t.Id))prefs.Highlights[t.Id]=true;
                Persist();
            }
            progressMessage=settings==null||t.New?L.State("星标仅在本次会话保留。","Stars will only last until you quit."):"";
            DrawProgress();
        }
        // Do not disturb the user's sidebar search, its cursor or tab membership.
        // Resolve older pinned IDs separately. A name is never a routing key.
        private async void LoadProgressIndex(bool earlier)
        {
            if(preview||indexingProgress||pipe==null||!connected||starting||shutting||!progressOpen)return;
            var service=pipe;
            int generation=++progressGeneration;
            string cursor=earlier?progressCursor:"";
            indexingProgress=true;progressMessage="";
            DrawProgress();
            try{
                var request=new Map{{"limit",100},{"useStateDbOnly",true},{"currentAccountOnly",true},{"sortKey","updated_at"},{"sortDirection","desc"}};
                if(cursor!="")request.Add("cursor",cursor);
                var data=await service.Call("thread/list",request);
                if(service!=pipe||generation!=progressGeneration||shutting)return;
                if(!earlier)progressIndex.Clear();
                AddProgressIndex(data);
                progressCursor=data.S("nextCursor");
                if(progressCursor==cursor)progressCursor="";
                if(!earlier){
                    var missing=prefs.Highlights.Keys.Where(key=>!catalog.ContainsKey(key)).ToArray();
                    for(int i=0;i<missing.Length;i+=100){
                        var extra=await service.Call("thread/list",new{includedThreadIds=missing.Skip(i).Take(100).ToArray(),limit=100,useStateDbOnly=true,currentAccountOnly=true});
                        if(service!=pipe||generation!=progressGeneration||shutting)return;
                        AddProgressIndex(extra);
                    }
                }
            }catch{if(generation==progressGeneration)progressMessage=L.State("索引读取不完整，显示已载入的对话。可点刷新重试。","The index is incomplete. Showing loaded chats. Refresh to try again.");}
            finally{
                if(generation==progressGeneration){indexingProgress=false;if(!shutting&&progressOpen)DrawProgress();}
            }
        }
        private void AddProgressIndex(Map data)
        {
            foreach(var item in data.Rows("data")){
                Chat t;
                if(!catalog.TryGetValue(item.S("id"),out t)||!tabs.Contains(t))t=IndexChat(item);
                else t.ObserveIndex(item);
                if(t!=null)progressIndex.Add(t);
            }
        }
        private async void ReadProgress(Chat t)
        {
            if(t.CheckingResult||preview||t.New||t.Busy||t.Reading||!connected||pipe==null||shutting)return;
            var service=pipe;
            int rev=t.ProgressVersion;
            t.CheckingResult=true;t.ReadIssue="";
            DrawProgress();
            try{
                var data=await Api.History(service,t.Id,null,1);
                var turn=await Task.Run(()=>Json.Turns(data).LastOrDefault());
                if(shutting||pipe!=service||t.Busy||rev!=t.ProgressVersion)return;
                if(turn==null)t.ReadIssue=L.State("暂无可读取的轮次。","No turns to show.");
                else t.ObserveHistory(turn);
            }catch{if(rev==t.ProgressVersion)t.ReadIssue=L.State("未能读取上一轮，可重试。","Couldn’t load the last turn. Try again.");}
            finally{
                t.CheckingResult=false;
                if(!shutting&&progressOpen)DrawProgress();
            }
        }
    }
}
