using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private readonly DispatcherTimer localPulse=new DispatcherTimer(DispatcherPriority.Background);
        private bool pollingLocal,localIndexPaged;
        private int explicitIndexToken,localActivity;

        private void SetupLocalUpdates()
        {
            if(preview)return;
            localPulse.Tick+=PollLocal;
            window.Activated+=LocalActivated;
            window.Deactivated+=LocalDeactivated;
            ScheduleLocal(30);
        }
        private void StopLocalUpdates()
        {
            localPulse.Stop();localPulse.Tick-=PollLocal;
            window.Activated-=LocalActivated;
            window.Deactivated-=LocalDeactivated;
        }
        private void LocalActivated(object sender,EventArgs e){QueueLocalRefresh();}
        private void LocalDeactivated(object sender,EventArgs e){ScheduleLocal(120);}
        private void QueueLocalRefresh(){ScheduleLocal(0.45);}
        private void ScheduleLocal(double seconds)
        {
            if(preview||shutting||window==null)return;
            localPulse.Stop();
            localPulse.Interval=TimeSpan.FromSeconds(seconds);
            localPulse.Start();
        }
        private bool CreatingLocalThread(){return tabs.Any(t=>t.New&&t.Sending);}
        private void MarkLocalRecent(Chat t)
        {
            // An older list response cannot undo an acknowledged local send.
            localActivity++;
            t.Updated=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(Query!="")return;
            recent.Remove(t);recent.Insert(0,t);
        }
        private bool CurrentLocalPoll(Pipe service,int version,int groups,int activity)
        {
            return connected&&loggedIn&&!shutting&&!starting&&pipe==service&&
                version==indexGeneration&&groups==projectGeneration&&activity==localActivity&&
                explicitIndexToken==0&&!searchDelay.IsEnabled&&Query==""&&!CreatingLocalThread();
        }
        private async void PollLocal(object sender,EventArgs e)
        {
            ScheduleLocal(window.IsActive?30:120);
            if(pollingLocal||pipe==null)return;
            var service=pipe;
            int version=indexGeneration,groups=projectGeneration,activity=localActivity;
            Func<bool> current=()=>CurrentLocalPoll(service,version,groups,activity);
            if(!current())return;
            pollingLocal=true;
            try{
                if(!await VerifySidebarIdentity(service)||!current())return;
                var pages=new List<Map>();
                var cursors=new HashSet<string>();
                string cursor=null;
                int boundary=-1;
                do{
                    var page=await Api.Index(service,cursor,null);
                    if(!current()||!(page.Get("data") is System.Collections.IList))return;
                    var batch=page.Rows("data").ToList();
                    if(batch.Any(item=>String.IsNullOrEmpty(item.S("id"))))return;
                    pages.AddRange(batch);cursor=page.S("nextCursor");
                    if(!localIndexPaged||cursor=="")break;
                    if(!cursors.Add(cursor)||batch.Count==0)return;
                    // Normally the last item on page one is on our previous page one.
                    // A burst of new chats can move that overlap to a later page.
                    string last=batch[batch.Count-1].S("id");
                    boundary=recent.FindIndex(t=>t.Id==last);
                }while(boundary<0);
                bool retitle;
                if(MergeLocalPages(pages,cursor,boundary,out retitle))RedrawLocal(retitle);
            }catch{
                // A failed background check leaves the last good listing intact.
                // The explicit Refresh button still surfaces connection errors.
            }finally{pollingLocal=false;}
        }

        private bool MergeLocalPages(List<Map> pages,string cursor,int boundary,out bool retitle)
        {
            retitle=false;
            bool changed=false;
            var merged=new List<Chat>();
            var ids=new HashSet<string>();
            foreach(var item in pages){
                string id=item.S("id");
                if(!ids.Add(id))continue;
                Chat t;catalog.TryGetValue(id,out t);
                string title=t==null?"":t.Title,folder=t==null?"":t.Folder,project=t==null?"":t.ServerProject;
                long stamp=t==null?0:t.Updated;
                if(t!=null&&(tabs.Contains(t)||t.Busy||t.HasQueue||t.Reading||t.Unknown)){
                    // Reading metadata cannot retarget a seat, resume a turn, clear a
                    // draft, or replace a transcript. Handoff rechecks the destination.
                    if(!t.Busy&&!t.Reading&&!t.Unknown){
                        long updated;
                        if(Int64.TryParse(item.S("updatedAt"),out updated)&&updated>=stamp&&updated<=253402214400L){
                            t.Updated=updated;
                            if(item.S("name")!="")t.Title=Json.Title(item);
                            if(title!=t.Title&&tabs.Contains(t))retitle=true;
                        }
                    }
                }else t=IndexChat(item);
                if(t==null)continue;
                merged.Add(t);
                changed|=stamp!=t.Updated||title!=t.Title||folder!=t.Folder||project!=t.ServerProject;
            }
            if(boundary>=0&&cursor!=""){
                foreach(var old in recent.Skip(boundary+1))if(ids.Add(old.Id))merged.Add(old);
                cursor=nextIndex;
            }
            changed|=!recent.SequenceEqual(merged)||String.IsNullOrEmpty(nextIndex)!=String.IsNullOrEmpty(cursor);
            nextIndex=cursor;
            if(changed){recent.Clear();recent.AddRange(merged);}
            return changed;
        }

        private void RedrawLocal(bool retitle)
        {
            var scroll=Ui<ScrollViewer>("ProjectScroll");
            var list=Ui<StackPanel>("Library");
            double offset=scroll.VerticalOffset;
            var anchor=offset<1?null:list.Children.OfType<FrameworkElement>().FirstOrDefault(
                x=>x.ActualHeight>0&&x.TranslatePoint(new Point(),list).Y+x.ActualHeight>offset);
            double top=anchor==null?0:anchor.TranslatePoint(new Point(),list).Y;
            if(retitle)Repaint();else RenderLibrary();
            if(anchor==null)return;
            var context=anchor.DataContext as Chat;
            var cloud=anchor.DataContext as CloudRow;
            // WPF may have recycled the button. Keep the original pixel offset
            // inside its replacement, but let any intervening user scroll win.
            Root.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                if(shutting||scroll.IsMouseCaptureWithin||Math.Abs(scroll.VerticalOffset-offset)>0.5)return;
                var row=anchor.Parent==list?anchor:context!=null?
                    list.Children.OfType<FrameworkElement>().FirstOrDefault(x=>x.DataContext==context):
                    cloud==null?null:list.Children.OfType<FrameworkElement>().FirstOrDefault(x=>x.DataContext is CloudRow&&((CloudRow)x.DataContext).Id==cloud.Id);
                if(row!=null)scroll.ScrollToVerticalOffset(offset+row.TranslatePoint(new Point(),list).Y-top);
            }));
        }
    }
}
