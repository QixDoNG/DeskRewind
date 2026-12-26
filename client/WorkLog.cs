using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Transcript
    {
        // Rows exist only in the active transcript. A folded group keeps row
        // data and stable IDs but owns no off-screen WPF controls.
        private readonly List<Row> current=new List<Row>();
        private readonly Dictionary<string,string> phases=new Dictionary<string,string>(StringComparer.Ordinal);

        internal void BeginWork()
        {
            current.Clear();
            phases.Clear();
        }
        internal void RecordCaption(string key,string role,Func<string> caption)
        {
            Record(key,role,caption());
            Row row;
            if(byKey.TryGetValue(key,out row)&&current.Contains(row))row.Caption=caption;
        }
        internal void Record(string key,string role,string text)
        {
            if(String.IsNullOrEmpty(key)||String.IsNullOrWhiteSpace(text))return;
            Row row;
            if(byKey.TryGetValue(key,out row)){
                if(!current.Contains(row))return;
                if(row.Role==role&&row.Text==text)return;
                row.Role=role;row.Text=text;Forget(row);
            }else{
                row=Create(key,role,text);
                rows.Add(row);current.Add(row);
            }
            Queue();
        }
        private string LiveRole(string key)
        {
            string role;
            return phases.TryGetValue(key,out role)?role:"pending";
        }
        internal void Stream(string key,string text)
        {
            Record(key,LiveRole(key),Json.DisplayText(text,true));
        }
        internal void Receive(Map item,string fallback,bool complete)
        {
            string key=item.S("id");
            if(key=="")key=fallback;
            bool agent=item.S("type")=="agentMessage";
            if(agent&&item.S("phase")!="")phases[key]=Json.AgentRole(item.S("phase"));
            var line=Json.Message(item,fallback,!complete);
            if(line==null){
                if(!agent)return;
                Row prior;
                if(!byKey.TryGetValue(key,out prior)||!current.Contains(prior))return;
                // Some terminal events carry metadata only. Preserve the stream
                // unless the authoritative text was a hidden control message.
                if(complete&&!String.IsNullOrWhiteSpace(item.S("text"))){
                    if(first==prior){first=null;follow=true;inset=0;}
                    Forget(prior);byKey.Remove(key);rows.Remove(prior);current.Remove(prior);Queue();
                }else Record(key,LiveRole(key),prior.Text);
                return;
            }
            Record(key,agent?LiveRole(key):line.Item2,line.Item3);
        }

        internal void FinishWork(Map turn)
        {
            // Some engines send final text or phase only in this snapshot.
            foreach(var item in turn.Rows("items")){
                if(item.S("id")==""||Json.ActionItem(item.S("type")))continue;
                Receive(item,item.S("id"),true);
            }
            if(current.Count>0&&turn.S("status")=="completed"){
                int start=rows.Count-current.Count;
                // Only replace the contiguous live tail. A new kind of
                // out-of-band notice must never be overwritten by a fold.
                if(start<0||!rows.Skip(start).SequenceEqual(current)){BeginWork();return;}
                var finished=ArrangeTurn(current,turn.S("id"),DisplayTurn.Seconds(turn));
                rows.RemoveRange(start,current.Count);
                rows.AddRange(finished);
                Queue();
            }
            BeginWork();
        }
        internal void PrependTurns(List<DisplayTurn> turns,HistoryReader.Page source=null)
        {
            var older=new List<Row>();
            foreach(var turn in turns){
                var batch=new List<Row>();
                foreach(var line in turn.Items){
                    var row=Create(line.Item1,line.Item2,line.Item3);
                    if(row!=null){
                        if(source!=null)source.Images.TryGetValue(row.Key,out row.Pictures);
                        if(line.Item2=="tool")row.Caption=turn.Caption(line.Item1);
                        batch.Add(row);
                    }
                }
                if(source!=null&&source.Summaries.Contains(turn.Id)&&batch.Count>0){
                    var firstAnswer=batch.FindIndex(r=>r.Role=="final"||r.Role=="assistant");
                    var log=Create("work|"+turn.Id+"|0","work",L.T("工作过程","Work log"));
                    if(log!=null){
                        log.Height=36;log.DeferredTurn=turn.Id;log.Cursor=source.Cursor;
                        long seconds=turn.Elapsed;
                        log.Caption=()=>L.T("工作过程","Work log")+(seconds>0?"    ·    "+DisplayTurn.Duration(seconds):"");
                        batch.Insert(firstAnswer<0?batch.Count:firstAnswer,log);
                    }
                    older.AddRange(batch);
                }
                else if(turn.Status=="completed")older.AddRange(ArrangeTurn(batch,turn.Id,turn.Elapsed));
                else older.AddRange(batch);
            }
            rows.InsertRange(0,older);Queue();
        }

        private static bool IsWork(Row row)
        {
            return row.Role=="progress"||row.Role=="plan"||row.Role=="tool";
        }
        private List<Row> ArrangeTurn(List<Row> batch,string id,long elapsed)
        {
            // Keep explicit answers. When phase is absent on older engines,
            // keep the last unclassified reply outside the disclosure.
            bool final=batch.Any(r=>r.Role=="final");
            Row last=final?null:batch.LastOrDefault(r=>r.Role=="assistant"||r.Role=="pending"||r.Role=="partial");
            foreach(var row in batch){
                string role=row.Role;
                if(role=="final"||row==last)role="assistant";
                else if(role=="assistant"||role=="pending")role="progress";
                if(role!=row.Role){row.Role=role;Forget(row);}
            }
            var output=new List<Row>();
            var groups=new List<Row>();
            for(int i=0;i<batch.Count;){
                var row=batch[i];
                if(!IsWork(row)){output.Add(row);i++;continue;}
                int begin=i;
                while(i<batch.Count&&IsWork(batch[i]))i++;
                // A steering message, an answer or a warning separates runs.
                // Never hide it or change its position relative to the work.
                var group=Create("work|"+(id==""?row.Key:id)+"|"+groups.Count,"work",L.T("工作过程","Work log"));
                if(group==null){output.AddRange(batch.GetRange(begin,i-begin));continue;}
                group.Height=36;
                group.Details=batch.GetRange(begin,i-begin);
                foreach(var part in group.Details){
                    part.Group=group;Forget(part);
                    if(first==part){first=group;inset=0;}
                }
                groups.Add(group);output.Add(group);
            }
            long seconds=groups.Count==1?elapsed:0;
            foreach(var group in groups)group.Caption=()=>L.T("工作过程","Work log")+(seconds>0?"    ·    "+DisplayTurn.Duration(seconds):"");
            return output;
        }

        private void ToggleWork(Row group)
        {
            if(group.DeferredTurn!=null){OpenDetails(group);return;}
            Interact();
            int start=rows.IndexOf(group);
            if(start<0)return;
            if(queued)Draw();
            if(follow){
                first=rows[RowAt(offset)];
                inset=offset-first.Top;
                follow=false;
            }
            if(group.Expanded){
                foreach(var part in group.Details){
                    if(first==part){first=group;inset=0;}
                    Forget(part);
                }
                rows.RemoveRange(start+1,group.Details.Count);
            }else rows.InsertRange(start+1,group.Details);
            group.Expanded=!group.Expanded;
            Forget(group);Queue();
        }

        private Button WorkButton(Row row)
        {
            var contents=new DockPanel{LastChildFill=true};
            string title=row.Caption==null?row.Text:row.Caption();
            var action=new TextBlock{Text=row.Loading?L.T("读取中","Loading"):row.Retry?L.T("请重试","Retry"):row.Expanded?L.T("收起","Collapse"):L.T("展开","Expand"),Foreground=Purple,FontSize=12,VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(action,Dock.Right);contents.Children.Add(action);
            contents.Children.Add(new TextBlock{Text=(row.Expanded?"▾   ":"▸   ")+title,FontSize=13,Foreground=Paint(77,84,111),
                TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
            var button=new Button{Content=contents,Cursor=Cursors.Hand,FontFamily=Body,Background=PanelColor,Foreground=Muted,
                BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Padding=new Thickness(10,5,10,5),Margin=new Thickness(0,4,0,5),MinHeight=28};
            System.Windows.Automation.AutomationProperties.SetName(button,action.Text+title);
            button.Click+=delegate{ToggleWork(row);};
            return button;
        }
    }
}
