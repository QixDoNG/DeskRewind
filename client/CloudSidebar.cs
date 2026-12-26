using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private readonly Dictionary<CloudRow,Button> cloudButtons=new Dictionary<CloudRow,Button>();
        private FrameworkElement sourceHeader;
        private bool sourceEnglish;
        private static FrameworkElement CloudMark()
        {
          var grid=new Grid{Width=18,Height=15,VerticalAlignment=VerticalAlignment.Center};
          // Low-resolution cloud silhouette, stepped outline and rim light.
          grid.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M1,7 H3 V5 H5 V3 H7 V2 H11 V3 H13 V5 H14 V7 H17 V12 H15 V13 H3 V12 H1 Z"),
            Fill=Paint("#276595"),SnapsToDevicePixels=true});
          grid.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M2,8 H4 V6 H6 V4 H8 V3 H10 V4 H12 V6 H13 V8 H16 V11 H14 V12 H4 V11 H2 Z"),
            Fill=Paint("#A0D9FF"),SnapsToDevicePixels=true});
          grid.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M3,8 H4 V6 H6 V4 H8 V3 H10 V4 H11 V5 H8 V6 H7 V8 H5 V9 H3 Z"),
            Fill=Brushes.White,SnapsToDevicePixels=true});
          return grid;
        }
        private static FrameworkElement BarMark(string color){
          var g=new Grid{Width=18,Height=16,VerticalAlignment=VerticalAlignment.Center};
          g.Children.Add(new Border{Width=8,Height=13,Background=Paint(color),SnapsToDevicePixels=true});
          return g;
        }
        private FrameworkElement SourceKey()
        {
          var dock=new DockPanel{Height=31,Background=Paint("#E2E7EC"),LastChildFill=false};
          var title=Text(L.T("最近对话","Recents"),12.5,"#203256");title.FontWeight=FontWeights.SemiBold;
          title.Margin=new Thickness(10,0,0,0);dock.Children.Add(title);
          foreach(bool c in new[]{true,false}){
            var text=Text(c?L.T("云端","Cloud"):L.T("本机","Local"),11.5,c?"#145682":"#34455C");
            text.Margin=new Thickness(3,0,8,0);DockPanel.SetDock(text,Dock.Right);dock.Children.Add(text);
            var icon=c?CloudMark():BarMark("#765BE7");DockPanel.SetDock(icon,Dock.Right);dock.Children.Add(icon);
          }
          return dock;
        }

        private void DrawCloudStatus()
        {
            var button=B("CloudStatus");
            Display(button,cloudState!="off"&&(!preview||cloudView!=null));
            if(button.Visibility!=Visibility.Visible)return;
            string state,tip;
            bool stale=false;
            if(cloudView!=null){
                var local=cloudView.CachedUtc.ToLocalTime();
                stale=DateTime.UtcNow-cloudView.CachedUtc>TimeSpan.FromMinutes(30);
                string time=local.ToString(local.Date==DateTime.Today?"HH:mm":"MM-dd HH:mm");
                state=(stale?L.T("旧缓存 ","Older cache "):L.T("缓存 ","Cache "))+time+"  ·  "+cloudView.Rows.Count;
                tip=L.T("官方桌面端写入的最近一页，不代表全部云端历史。","Latest page saved by the desktop app. Older chats may be missing.")+
                    "\n"+local.ToString("yyyy-MM-dd HH:mm:ss")+L.T("  ·  点击管理关联","  ·  Click to manage");
            }else{
                switch(cloudState){
                    case "checking":state=L.T("正在核对","Checking");break;
                    case "pair":state=L.T("关联对话…","Link chats…");break;
                    case "disabled":state=L.T("已关闭","Off");break;
                    case "different":state=L.T("需重新核对","Check account");break;
                    case "missing":state=L.T("暂无列表缓存","No recent cache");break;
                    case "identity":state=L.T("账号未确认","Check sign-in");break;
                    default:state=L.T("缓存不可用","Unavailable");break;
                }
                tip=L.T("只读官方桌面端缓存。点击关联账号或重试，未核对时不显示云端标题。","Read-only desktop cache. Click to link or retry. Unverified titles stay hidden.");
            }
            Txt("CloudTime").Text=state;
            Txt("CloudTime").Foreground=Paint(stale?"#89500D":"#21547B");
            Txt("CloudCaption").Text=L.T("云端","Cloud");
            button.ToolTip=tip;AutomationProperties.SetName(button,Txt("CloudCaption").Text+" "+state);
        }
        private Button CloudEntry(CloudRow row)
        {
            Button b;
            if(cloudButtons.TryGetValue(row,out b)&&Object.Equals(b.Tag,L.English))return b;
            b=FlatButton(()=>OpenCloud(row));b.DataContext=row;b.Tag=L.English;
            b.Background=Paint("#F1F8FF");b.Margin=new Thickness(0,0,0,1);
            b.Padding=new Thickness(4,6,7,6);
            var line=new DockPanel();
            var mark=CloudMark();mark.Margin=new Thickness(0,0,6,0);line.Children.Add(mark);
            var right=Text("↗",14,"#205A92");right.Margin=new Thickness(5,0,0,0);
            DockPanel.SetDock(right,Dock.Right);line.Children.Add(right);
            line.Children.Add(Text(row.Title,12.5,"#153D6C"));b.Content=line;
            string when=DateTimeOffset.FromUnixTimeSeconds(row.Updated).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            var why=L.T("云端 · 用默认浏览器打开 ChatGPT 原对话","Cloud · Open original chat in your browser");
            b.ToolTip=row.Title+"\n"+when+"\n"+why;AutomationProperties.SetName(b,why+" · "+row.Title);
            cloudButtons[row]=b;return b;
        }
        private Button LocalEntry(Chat t)
        {
            string status=Badge(t),project=MembershipLabel(t);
            bool current=t==active;
            var signature=Tuple.Create(Label(t),t.Folder,status,current,ColorOf(t),project,Tuple.Create(t.Completed,L.English,showingTree));
            Button b;
            if(rows.TryGetValue(t,out b)&&signature.Equals(b.Tag))return b;
            b=FlatButton(()=>{Select(t);Draft.Focus();});b.Tag=signature;b.DataContext=t;
            b.Background=Paint(current?"#143983":"#FFFFFF");b.Margin=new Thickness(0,0,0,1);b.Padding=new Thickness(4,6,7,6);
            var line=new DockPanel();var marker=BarMark(Tone(t));marker.Margin=new Thickness(0,0,6,0);line.Children.Add(marker);
            string caption=status!=""?status:t.Completed?"✓":IsSingle(TeamKey(t))?"":TeamLabel(t);
            if(caption!=""){
                var side=Text(caption,11,current?"#FFF2BD":status!=""||t.Completed?(t.Live||t.Completed?"#007164":"#97510B"):"#525F73");
                side.MaxWidth=L.English?71:61;side.Margin=new Thickness(4,0,0,0);
                DockPanel.SetDock(side,Dock.Right);line.Children.Add(side);
            }
            line.Children.Add(Text(Label(t),12.5,current?"#FFFFFF":"#232B42"));b.Content=line;
            b.ToolTip=Label(t)+"\n"+L.T("本机 · ","Local · ")+project+"\n"+t.Folder;
            AutomationProperties.SetName(b,L.T("本机 · ","Local · ")+Label(t)+" · "+project+" · "+status);
            rows[t]=b;return b;
        }
        private void ShowRecentSection(Action<UIElement> show,bool tree)
        {
            DrawCloudStatus();
            var query=Query;
            var web=cloudView==null?new List<CloudRow>():cloudView.Rows.Where(x=>query==""||x.Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            var local=tree?recent.Concat(tabs.Where(t=>IsSingle(TeamKey(t)))).Distinct().ToList():recent;
            if(!tree)Txt("Count").Text=(query==""?L.T("最近 ","Recent "):L.T("结果 ","Results "))+(local.Count+web.Count);
            if(local.Count+web.Count==0){
                if(!tree&&connected)show(Text(L.T("   暂无匹配的对话","   No matching chats"),12,"#8C8DA0"));
                return;
            }
            if(sourceHeader==null||sourceEnglish!=L.English){
                sourceEnglish=L.English;sourceHeader=SourceKey();
            }
            if(cloudView!=null)show(sourceHeader);
            else if(tree){
                var label=Text(L.T("本机最近对话","Recent on this PC"),12,"#34445F");
                label.Margin=new Thickness(10,5,3,5);label.FontWeight=FontWeights.SemiBold;
                show(new Border{Child=label,Background=Paint("#E4E8EE")});
            }
            int at=0;
            foreach(var t in local){
                while(at<web.Count&&web[at].Updated>t.Updated)show(CloudEntry(web[at++]));
                if(tree&&IsSingle(TeamKey(t))){
                    if(cloudView==null)show(ProjectChat(t,false));
                    else{var b=LocalEntry(t);treeRows[t]=b;show(b);}
                }else show(LocalEntry(t));
            }
            while(at<web.Count)show(CloudEntry(web[at++]));
            var visible=new HashSet<Chat>(local);
            foreach(var old in rows.Keys.Where(t=>!visible.Contains(t)).ToArray())rows.Remove(old);
        }
    }
}
