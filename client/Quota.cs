using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed class QuotaWindow
    {
        internal int Left;
        internal string Label,Reset;
        internal static QuotaWindow Read(Map data,string fallback)
        {
            int used,minutes;long unix;
            if(!Int32.TryParse(data.S("usedPercent"),out used))return null;
            var w=new QuotaWindow{Left=100-Math.Min(100,Math.Max(0,used)),Label=fallback,Reset=""};
            if(Int32.TryParse(data.S("windowDurationMins"),out minutes)&&minutes>0)
                w.Label=minutes%1440==0?minutes/1440+" 天":minutes%60==0?minutes/60+" 小时":minutes+" 分钟";
            if(Int64.TryParse(data.S("resetsAt"),out unix)&&unix>0&&unix<=253402300799L)
                w.Reset=DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("M 月 d 日  HH:mm")+" 重置";
            return w;
        }
    }

    internal sealed partial class Studio
    {
        private readonly DispatcherTimer quotaTimer=new DispatcherTimer();
        private Pipe quotaSession;
        private bool readingQuota,quotaPending;
        private string quotaInfo="",quotaStamp="";
        private DateTime quotaRead;
        private void SetupQuota()
        {
            quotaTimer.Tick+=delegate{RefreshQuota();};
            B("QuotaRefresh").Click+=delegate{RefreshQuota();};
            B("QuotaDetails").Click+=delegate{ShowInfo("剩余额度",quotaInfo+"\n\n"+Txt("QuotaStamp").Text+"    ·    本地时间");};
            ClearQuota("等待读取");
        }
        private void ClearQuota(string reason)
        {
            quotaTimer.Stop();quotaSession=null;
            quotaPending=readingQuota=false;
            quotaInfo=quotaStamp="";
            Ui<StackPanel>("QuotaRows").Children.Clear();
            B("QuotaRefresh").IsEnabled=B("QuotaDetails").IsEnabled=false;
            Txt("QuotaStamp").Text=reason;
        }
        private void StartQuota(Pipe session,string accountType){
            ClearQuota(loggedIn?"此登录方式未提供额度":"登录后可查看");
            if(!loggedIn||accountType!="chatgpt")return;
            quotaSession=session;RefreshQuota();
        }
        // Account update notifications may contain only one bucket. Fetch the
        // complete snapshot, collapsing a burst of events into one request.
        private void ScheduleQuotaRefresh()
        {
            if(quotaSession==null||shutting||quotaPending)return;
            quotaPending=true;
            if(!readingQuota)ArmQuotaTimer();
        }
        private void ArmQuotaTimer(){
            quotaTimer.Stop();
            double wait=quotaPending?Math.Max(2,15-(DateTime.UtcNow-quotaRead).TotalSeconds):300;
            quotaTimer.Interval=TimeSpan.FromSeconds(Math.Min(300,wait));quotaTimer.Start();
        }
        private async void RefreshQuota()
        {
            var session=quotaSession;
            if(session==null||readingQuota||shutting||session!=pipe)return;
            quotaTimer.Stop();quotaPending=false;readingQuota=true;
            B("QuotaRefresh").IsEnabled=false;
            Txt("QuotaStamp").Text="正在刷新…";
            try{
                var response=await session.Call("account/rateLimits/read",new {excludeResetCreditDetails=true},15000);
                if(session==quotaSession&&!shutting)ApplyQuota(response,DateTimeOffset.Now);
            }catch{
                if(session==quotaSession&&!shutting)
                    Txt("QuotaStamp").Text=quotaStamp==""?"暂时无法读取，点右上角重试":"刷新失败  ·  上次 "+quotaStamp;
            }finally{
                if(session==quotaSession&&!shutting){
                    readingQuota=false;quotaRead=DateTime.UtcNow;
                    B("QuotaRefresh").IsEnabled=true;ArmQuotaTimer();
                }
            }
        }
        private void ApplyQuota(Map response,DateTimeOffset now)
        {
            var byId=response.M("rateLimitsByLimitId")??new Map();
            var main=byId.M("codex")??response.M("rateLimits");
            var groups=new List<KeyValuePair<string,Map>>();
            string id=main.S("limitId");
            if(main!=null)groups.Add(new KeyValuePair<string,Map>(id==""?"codex":id,main));
            foreach(var entry in byId)
                if(entry.Value is Map&&!groups.Any(g=>g.Key==entry.Key||g.Value==entry.Value))
                    groups.Add(new KeyValuePair<string,Map>(entry.Key,(Map)entry.Value));
            var rows=Ui<StackPanel>("QuotaRows");rows.Children.Clear();
            var details=new List<string>();
            foreach(var group in groups){
                var bucket=group.Value;
                bool first=bucket==groups[0].Value;
                string title=bucket.S("limitName");
                if(title=="")title=group.Key=="codex"?"Codex":group.Key;
                var lines=new List<string>();
                bool blocked=object.Equals(bucket.Get("ordinaryUsageAllowed"),false);
                if(blocked){
                    lines.Add("常规用量已受限");
                    if(first)rows.Children.Add(Text("常规用量已受限",12,"#AF531D"));
                }
                foreach(var w in new[]{QuotaWindow.Read(bucket.M("primary"),"主额度"),QuotaWindow.Read(bucket.M("secondary"),"次额度")}){
                    if(w==null)continue;
                    lines.Add(w.Label+"    剩余 "+w.Left+"%"+(w.Reset==""?"":"    "+w.Reset));
                    if(first)DrawQuota(rows,w,blocked);
                }
                var credits=bucket.M("credits");
                if(object.Equals(credits.Get("unlimited"),true))lines.Add("积分不限量");
                else if(credits.S("balance")!="")lines.Add("积分余额    "+credits.S("balance"));
                int resets;
                if(Int32.TryParse(bucket.M("rateLimitResetCredits").S("availableCount"),out resets)&&resets>=0)
                    lines.Add("可用重置次数    "+resets);
                if(lines.Count>0)details.Add(title+"\n"+String.Join("\n",lines));
            }
            if(rows.Children.Count==0)rows.Children.Add(Text(details.Count==0?"服务未返回额度":"查看详情了解其他额度",12,"#71718F"));
            quotaInfo=String.Join("\n\n",details);
            B("QuotaDetails").IsEnabled=details.Count>0;
            quotaStamp=now.ToLocalTime().ToString("HH:mm");
            Txt("QuotaStamp").Text=quotaStamp+" 更新"+(details.Count>1?"   ·   更多额度 ›":"");
        }
        private static void DrawQuota(StackPanel rows,QuotaWindow w,bool blocked)
        {
            var label=new DockPanel{Margin=new Thickness(0,5,0,4)};
            string color=blocked||w.Left<=15?"#C75B21":"#6454D5";
            var amount=Text(w.Left+"%",13,color);amount.FontWeight=FontWeights.Bold;
            DockPanel.SetDock(amount,Dock.Right);label.Children.Add(amount);label.Children.Add(Text(w.Label,12,"#53536B"));
            rows.Children.Add(label);
            var track=new Grid{Height=5,Margin=new Thickness(0,0,0,3)};
            track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w.Left,GridUnitType.Star)});
            track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-w.Left,GridUnitType.Star)});
            var background=new Border{Background=Paint("#EDECF6"),CornerRadius=new CornerRadius(3)};
            Grid.SetColumnSpan(background,2);track.Children.Add(background);
            if(w.Left>0)track.Children.Add(new Border{Background=Paint(color),CornerRadius=new CornerRadius(3)});
            rows.Children.Add(track);
            if(w.Reset!="")rows.Children.Add(Text(w.Reset,11.5,"#737489"));
        }
    }
}
