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
                w.Label=minutes%1440==0?L.Count(minutes/1440," 天","day"):minutes%60==0?L.Count(minutes/60," 小时","hour"):L.Count(minutes," 分钟","minute");
            if(Int64.TryParse(data.S("resetsAt"),out unix)&&unix>0&&unix<=253402300799L)
                w.Reset=DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString(L.T("M 月 d 日  HH:mm 重置","\'Resets\' MMM d, HH:mm"),L.Culture);
            return w;
        }
    }

    internal sealed partial class Studio
    {
        private readonly DispatcherTimer quotaTimer=new DispatcherTimer();
        private Pipe quotaSession;
        private bool readingQuota,quotaPending;
        private Map displayedQuota;
        private DateTimeOffset displayedQuotaTime;
        private string quotaInfo="",quotaStamp="";
        private DateTime quotaRead;
        private void SetupQuota()
        {
            quotaTimer.Tick+=delegate{RefreshQuota();};
            B("QuotaRefresh").Click+=delegate{RefreshQuota();};
            B("QuotaDetails").Click+=delegate{ShowInfo(L.T("剩余额度","Quota remaining"),quotaInfo+"\n\n"+Txt("QuotaStamp").Text+L.T("    ·    本地时间","    ·    Local time"));};
            ClearQuota(L.State("等待读取","Waiting for usage data"));
        }
        private void ClearQuota(string reason)
        {
            quotaTimer.Stop();quotaSession=null;displayedQuota=null;
            quotaPending=readingQuota=false;
            quotaInfo=quotaStamp="";
            Ui<StackPanel>("QuotaRows").Children.Clear();
            B("QuotaRefresh").IsEnabled=B("QuotaDetails").IsEnabled=false;
            Txt("QuotaStamp").Text=reason;
        }
        private void StartQuota(Pipe session,string accountType){
            ClearQuota(loggedIn?L.State("此登录方式未提供额度","Quota unavailable for this sign-in method"):L.State("登录后可查看","Sign in to see your quota"));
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
            Txt("QuotaStamp").Text=L.State("正在刷新…","Refreshing…");
            try{
                var response=await session.Call("account/rateLimits/read",new {excludeResetCreditDetails=true},15000);
                if(session==quotaSession&&!shutting)ApplyQuota(response,DateTimeOffset.Now);
            }catch{
                if(session==quotaSession&&!shutting)
                    Txt("QuotaStamp").Text=quotaStamp==""?L.State("暂时无法读取，点右上角重试","Unavailable. Click Refresh to retry."):L.State("刷新失败  ·  上次 ","Refresh failed · Last check ")+quotaStamp;
            }finally{
                if(session==quotaSession&&!shutting){
                    readingQuota=false;quotaRead=DateTime.UtcNow;
                    B("QuotaRefresh").IsEnabled=true;ArmQuotaTimer();
                }
            }
        }
        private void ApplyQuota(Map response,DateTimeOffset now)
        {
            displayedQuota=response;displayedQuotaTime=now;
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
                    lines.Add(L.T("常规用量已受限","Usage limit reached"));
                    if(first)rows.Children.Add(Text(L.T("常规用量已受限","Usage limit reached"),12,"#AF531D"));
                }
                foreach(var w in new[]{QuotaWindow.Read(bucket.M("primary"),L.T("主额度","Primary limit")),QuotaWindow.Read(bucket.M("secondary"),L.T("次额度","Secondary limit"))}){
                    if(w==null)continue;
                    lines.Add(w.Label+L.T("    剩余 ","    Left ")+w.Left+"%"+(w.Reset==""?"":"    "+w.Reset));
                    if(first)DrawQuota(rows,w,blocked);
                }
                var credits=bucket.M("credits");
                if(object.Equals(credits.Get("unlimited"),true))lines.Add(L.T("积分不限量","Unlimited credits"));
                else if(credits.S("balance")!="")lines.Add(L.T("积分余额    ","Credit balance    ")+credits.S("balance"));
                int resets;
                if(Int32.TryParse(bucket.M("rateLimitResetCredits").S("availableCount"),out resets)&&resets>=0)
                    lines.Add(L.T("可用重置次数    ","Resets available    ")+resets);
                if(lines.Count>0)details.Add(title+"\n"+String.Join("\n",lines));
            }
            if(rows.Children.Count==0)rows.Children.Add(Text(details.Count==0?L.T("服务未返回额度","No limits reported"):L.T("查看详情了解其他额度","See details for other limits"),12,"#71718F"));
            quotaInfo=String.Join("\n\n",details);
            if(details.Count>0)quotaInfo+=L.T("\n\n以上按账号返回的额度窗口列出。部分订阅与 ChatGPT 共享额度，同一窗口不重复计算。缺失的额度未知。",
                "\n\nThese limits come from your account. Some plans share usage with ChatGPT. Overlapping windows aren’t additive. Missing limits are unknown.");
            B("QuotaDetails").IsEnabled=details.Count>0;
            quotaStamp=now.ToLocalTime().ToString("HH:mm");
            Txt("QuotaStamp").Text=(L.English?"Updated "+quotaStamp:quotaStamp+" 更新")+(details.Count>1?L.State("   ·   更多额度 ›","   ·   More limits ›"):"");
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
