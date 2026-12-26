using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Threading;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // Store only display labels. Never copy an unsent prompt, a paste path
        // or an approval payload into the exit review.
        private sealed class ExitSeat
        {
            internal Chat Target;
            internal int Number;
            internal bool Current,HasLink;
            internal string Title,Project,Color,Task="",Queue="",Draft="",Paste="";

            internal bool Same(ExitSeat other)
            {
                return Target==other.Target&&Number==other.Number&&Current==other.Current&&HasLink==other.HasLink&&
                    Title==other.Title&&Project==other.Project&&Color==other.Color&&
                    Task==other.Task&&Queue==other.Queue&&Draft==other.Draft&&Paste==other.Paste;
            }
        }

        private List<ExitSeat> ExitSeats()
        {
            var result=new List<ExitSeat>();
            for(int i=0;i<tabs.Count;i++){
                var t=tabs[i];
                bool pasting=Pasting(t);
                if(!t.Busy&&!t.HasDraft&&!t.HasQueue&&!pasting)continue;
                var seat=new ExitSeat{Target=t,Number=i+1,Current=t==active,Title=Label(t),Project=MembershipLabel(t),Color=Tone(t)};
                seat.HasLink=t.Busy&&connected;
                if(t.Unknown)seat.Task=L.T("发送状态未知","Delivery unknown");
                else if(t.Busy&&!connected)seat.Task=L.T("任务已断线","Disconnected");
                else if(t.Prompts.Count>0){
                    seat.Task=t.Prompts.All(p=>p.S("method")=="item/tool/requestUserInput")?L.T("等你回复","Needs reply"):
                        t.Prompts.Any(p=>p.S("method")=="item/tool/requestUserInput")?L.T("待处理请求","Requests"):L.T("待审批","Approval needed");
                    if(t.Prompts.Count>1)seat.Task+=L.English?" ("+t.Prompts.Count+")":" "+t.Prompts.Count+" 项";
                }else if(t.Steering)seat.Task=L.T("补充发送中","Steering…");
                else if(t.Sending)seat.Task=t.QueueSending==null?L.T("发送中","Sending"):L.T("队列发送中","Sending from queue");
                else if(t.Live)seat.Task=L.T("进行中","Running");

                // An in-flight queue head remains in Outbox until acknowledged.
                int pending=t.Outbox.Count;
                if(t.Sending&&t.QueueSending!=null&&t.Outbox.Contains(t.QueueSending))pending--;
                if(pending>0)seat.Queue=(t.QueuePaused?L.T("队列暂停 ","Paused · "):L.T("排队 ","Queued · "))+pending+L.T(" 条","");
                if(t.Draft!="")seat.Draft=String.IsNullOrWhiteSpace(t.Draft)?L.T("空白草稿","Blank draft"):L.T("文字草稿","Text draft");
                if(t.Files.Any(f=>!f.Image))seat.Draft=(seat.Draft==""?"":seat.Draft+L.T("＋"," + "))+L.Count(t.Files.Count," 个附件","attachment");
                else if(t.Files.Count>0)seat.Draft=seat.Draft==""?L.T("图片草稿","Image draft"):seat.Draft+L.T("＋图片"," + image");
                if(seat.Draft==""&&t.HasDraft)seat.Draft=L.T("标题草稿","Title only");
                if(pasting)seat.Paste=L.T("正在添加附件","Attaching files");
                result.Add(seat);
            }
            return result;
        }

        private static string ExitWarning(List<ExitSeat> seats)
        {
            var effects=new List<string>();
            if(seats.Any(s=>s.HasLink))effects.Add(L.T("断开任务连接","disconnect from running tasks"));
            if(seats.Any(s=>s.Queue!=""))effects.Add(L.T("清空排队消息","clear queued messages"));
            if(seats.Any(s=>s.Draft!=""||s.Paste!=""))effects.Add(L.T("丢弃未发送的草稿（含附件）","discard unsent drafts and attachments"));
            if(effects.Count==0)return seats.Count==0?L.T("可以退出，也可以继续工作。","You can quit now or keep working."):L.T("任务状态无法确认，请先查看对应对话。","Check the chats below. Some tasks have an unknown status.");
            return L.English?"Quitting will "+L.JoinActions(effects)+".":"退出会"+String.Join("、",effects)+"。";
        }

        private sealed class ExitReview
        {
            private readonly Studio studio;
            private readonly Action<bool> finish;
            private readonly TextBlock title=Text("",16,"#FFFFFF"),warning=Text("",13,"#593C18");
            private List<ExitSeat> shown;
            internal readonly DockPanel Panel=new DockPanel{Background=Paint("#DDDEDB"),LastChildFill=true,
                UseLayoutRounding=true,SnapsToDevicePixels=true};
            internal readonly StackPanel List=new StackPanel();
            internal readonly Button Stay,Leave;
            internal Chat Visit;

            internal ExitReview(Studio owner,List<ExitSeat> initial,Action<bool> close)
            {
                studio=owner;finish=close;
                TextElement.SetFontFamily(Panel,new FontFamily("Microsoft YaHei UI"));
                var banner=new DockPanel{Background=(Brush)studio.Root.FindResource("Marine"),Height=44};
                banner.Children.Add(new Image{Source=studio.Ui<Image>("Logo").Source,Width=28,Height=28,Margin=new Thickness(12,0,9,0)});
                title.FontWeight=FontWeights.Bold;banner.Children.Add(title);
                DockPanel.SetDock(banner,Dock.Top);Panel.Children.Add(banner);

                warning.TextWrapping=TextWrapping.Wrap;
                var note=new Border{Background=Paint("#FFF1CE"),Child=warning,Padding=new Thickness(15,10,15,10)};
                DockPanel.SetDock(note,Dock.Top);Panel.Children.Add(note);

                var bar=new DockPanel{Margin=new Thickness(12,0,12,12)};
                Stay=MakeButton(L.T("返回工作台","Keep working"),"#E5EFFC","#163878");
                Stay.IsDefault=true;Stay.IsCancel=true;Stay.FontWeight=FontWeights.Bold;Stay.MinWidth=111;
                Stay.Click+=delegate{finish(false);};
                Leave=MakeButton(L.T("仍然退出","Quit anyway"),"#F7E3DD","#812D1C");
                Leave.Margin=new Thickness(10,0,0,0);Leave.MinWidth=98;
                Leave.Click+=delegate{
                    // Recheck even between ticks, in case a queued turn just started.
                    if(Refresh())return;
                    finish(true);
                };
                var buttons=new StackPanel{Orientation=Orientation.Horizontal};
                buttons.Children.Add(Stay);buttons.Children.Add(Leave);
                DockPanel.SetDock(buttons,Dock.Right);bar.Children.Add(buttons);
                bar.Children.Add(Text(L.T("点击工位可返回对应对话","Choose Review to return to a chat."),12,"#444B62"));
                DockPanel.SetDock(bar,Dock.Bottom);Panel.Children.Add(bar);

                var scroll=new ScrollViewer{Content=List,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
                Panel.Children.Add(new Border{Margin=new Thickness(12,12,12,12),BorderThickness=new Thickness(1),
                    BorderBrush=Paint("#9398A1"),Background=Brushes.White,Child=scroll});
                Draw(initial);
            }
            private Button MakeButton(string label,string background,string color)
            {
                return new Button{Style=(Style)studio.Root.FindResource(typeof(Button)),Content=label,
                    Background=Paint(background),Foreground=Paint(color),Padding=new Thickness(13,7,13,7)};
            }
            private static void Chip(WrapPanel panel,string label,string bg,string fg)
            {
                if(label=="")return;
                var text=Text(label,12,fg);text.FontWeight=FontWeights.SemiBold;
                panel.Children.Add(new Border{Background=Paint(bg),Padding=new Thickness(7,3,7,3),
                    Margin=new Thickness(0,2,5,2),Child=text});
            }
            private Button SeatButton(ExitSeat seat)
            {
                var button=MakeButton("","#FCFCFB","#243967");
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Padding=new Thickness(10,8,10,8);
                button.MouseEnter+=delegate{button.Background=Paint("#E5F1FF");};
                button.MouseLeave+=delegate{button.Background=Paint("#FCFCFB");};
                var row=new DockPanel{MinHeight=46};
                var number=Text(seat.Number.ToString(),14,"#FFFFFF");
                number.HorizontalAlignment=HorizontalAlignment.Center;number.FontWeight=FontWeights.Bold;
                row.Children.Add(new Border{Width=27,Height=27,Background=Paint(seat.Color),Child=number,
                    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,11,0)});
                var link=Text(L.T("查看  ›","Review  ›"),13,"#173E8C");link.FontWeight=FontWeights.SemiBold;
                DockPanel.SetDock(link,Dock.Right);row.Children.Add(link);
                var states=new WrapPanel{Width=211,Margin=new Thickness(12,0,6,0),VerticalAlignment=VerticalAlignment.Center};
                Chip(states,seat.Task,"#FFE6C1","#7C4200");
                Chip(states,seat.Queue,"#ECE6FC","#553780");
                Chip(states,seat.Draft,"#DDECFD","#164A87");
                Chip(states,seat.Paste,"#D9F0E9","#11604D");
                DockPanel.SetDock(states,Dock.Right);row.Children.Add(states);
                var name=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                var caption=Text(seat.Title,14,"#172C52");caption.FontWeight=FontWeights.Bold;
                name.Children.Add(caption);
                var project=Text((seat.Current?L.T("当前  ·  ","Current  ·  "):"")+seat.Project,12,"#535E72");
                project.Margin=new Thickness(0,3,0,0);name.Children.Add(project);
                row.Children.Add(name);button.Content=row;
                var label=L.T("工位 ","Tab ")+seat.Number+"    "+seat.Title+"\n"+seat.Project;
                button.ToolTip=label;
                System.Windows.Automation.AutomationProperties.SetName(button,label+" "+seat.Task+" "+seat.Queue+" "+seat.Draft+" "+seat.Paste+L.T("  查看","  Review"));
                button.Click+=delegate{
                    // Use the original object, never a title or a possibly reordered slot.
                    if(!studio.tabs.Contains(seat.Target)){Refresh();return;}
                    Visit=seat.Target;finish(false);
                };
                return button;
            }
            private void Draw(List<ExitSeat> seats)
            {
                shown=seats;
                title.Text=seats.Count==0?L.T("工位已全部处理完毕","All tabs are clear"):L.English?"Review "+L.Count(seats.Count,"","tab")+" before you quit":"还有 "+seats.Count+" 个工位需要处理";
                warning.Text=ExitWarning(seats);
                Leave.Content=seats.Count==0?L.T("退出","Quit"):L.T("仍然退出","Quit anyway");
                List.Children.Clear();
                foreach(var seat in seats)List.Children.Add(SeatButton(seat));
                if(seats.Count==0){
                    var done=Text(L.T("没有未完成的任务、队列或草稿。","No running tasks, queued messages or drafts."),13,"#525C75");
                    done.Margin=new Thickness(14);List.Children.Add(done);
                }
            }
            internal bool Refresh()
            {
                var next=studio.ExitSeats();
                if(next.Count==shown.Count&&next.Zip(shown,(a,b)=>a.Same(b)).All(equal=>equal))return false;
                Draw(next);
                return true;
            }
        }

        private void VisitExitSeat(Chat t)
        {
            if(t==null||!tabs.Contains(t)||shutting)return;
            CloseProgress();
            if(active!=t)Select(t);
            if(active!=t)return;
            if(t.Prompts.Count==0&&t.HasDraft&&!t.Sending&&!t.Steering)Draft.Focus();
            else if(t.View!=null)t.View.Focus();
        }
        private bool ConfirmExit()
        {
            var seats=ExitSeats();
            if(seats.Count==0)return true;
            CloseMentions();
            var dialog=new Window{Owner=window,Title=L.T("退出 DeskRewind","Quit DeskRewind"),Icon=window.Icon,ShowInTaskbar=false,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
                Width=Math.Min(640,SystemParameters.WorkArea.Width-12),
                Height=Math.Min(201+seats.Count*66,SystemParameters.WorkArea.Height-24)};
            var review=new ExitReview(this,seats,accepted=>dialog.DialogResult=accepted);
            dialog.Content=review.Panel;
            var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(500)};
            timer.Tick+=delegate{review.Refresh();};
            dialog.Loaded+=delegate{review.Stay.Focus();timer.Start();};
            try{
                if(dialog.ShowDialog()==true)return true;
            }finally{timer.Stop();}
            VisitExitSeat(review.Visit);
            return false;
        }
    }
}
