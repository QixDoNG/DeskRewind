using System;
using System.Drawing;
using System.Windows.Forms;

namespace DeskRewind
{
    // Tickets hold the original binding, not a mutable slot number. Nothing
    // in this pipeline opens a URI or sends input to another application.
    internal sealed class AlertTicket
    {
        private readonly Desk desk;
        private readonly WindowRef target;
        private readonly Guid id;
        private readonly string kind;
        private AlertTicket(Desk slot,string type)
        {desk=slot;target=slot.Target;id=slot.ThreadId;kind=type;}
        internal static bool Parse(string link,out Guid thread)
        {
            string text=(link??"").Trim();
            const string prefix="codex://threads/";
            if(text.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) text=text.Substring(prefix.Length);
            return Guid.TryParseExact(text,"D",out thread)&&thread!=Guid.Empty;
        }
        internal static AlertTicket Receive(Workspace m,Guid thread,string type,DateTime? emitted=null)
        {
            if(thread==Guid.Empty||(type!="turn-complete"&&type!="question"&&type!="test"))return null;
            var found=m.Desks.FindAll(slot=>slot.ThreadId==thread&&slot.Target!=null);
            if(found.Count!=1)return null;
            // An event may have waited in the tailer or on the UI queue while
            // this conversation was moved to a different window.
            if(emitted.HasValue && emitted.Value<=found[0].LinkedAt)return null;
            var d=found[0];d.Pending=new AlertTicket(d,type);return d.Pending;
        }
        internal string Caption(Workspace m)
        {
            if(kind=="question")return m.T("等你回复","Needs input");
            if(kind=="test")return m.T("测试提醒","Test alert");
            return m.T("本轮已完成","Turn complete");
        }
        internal int Resolve(Workspace m,Func<WindowRef,bool> alive)
        {
            int index=m.Desks.IndexOf(desk);
            if(index<0||desk.Target!=target||desk.ThreadId!=id||desk.Pending!=this||!alive(target))return -1;
            return index;
        }
        internal bool Open(Workspace m,Func<WindowRef,bool> alive,Func<WindowRef,bool> activate)
        {
            if(Resolve(m,alive)<0||!activate(target))return false;
            desk.Pending=null;
            return true;
        }
    }

    internal sealed class RouteEditor : Editor
    {
        internal RouteEditor(Workspace m,int i) : base(m,m.T("对话提醒","Conversation alerts"),355)
        {
            var d=m.Desks[i];var original=d.ThreadId;
            Caption((i+1)+"    "+m.Label(i)+"     /     "+m.Role(i),22,10,418,24);
            Caption(T("在对应的 Codex 对话按 Ctrl + Alt + L 复制链接，再粘贴到这里。只在本次运行中有效。",
                "Press Ctrl + Alt + L in the matching Codex chat, then paste its link here. Applies to this binding until you quit."),22,36,418,53);
            var link=Field(original==Guid.Empty?"":"codex://threads/"+original.ToString("D"),22,94,420,150);
            Caption(T("保存后，程序会在本机读取 Codex 桌面诊断日志的新增行，匹配对话编号和提醒类型。不保存日志或编号。清空后保存可关闭提醒。",
                "Saving enables local inspection of new Codex desktop diagnostic lines for the conversation ID and event type. No log or ID is saved. Clear the field and save to disable."),22,129,420,76);
            Caption(T("点 DeskRewind 提醒只切到原窗口。官方通知保持原行为。同一窗口换了聊天，请重新绑定。此功能依赖当前日志格式。",
                "Only DeskRewind alerts switch windows. Official alerts keep their own behavior. Rebind when changing chats in this window. Log formats may change."),22,207,420,76);
            Buttons(299,delegate{
                Guid next=Guid.Empty;
                if(!String.IsNullOrWhiteSpace(link.Text)&&!AlertTicket.Parse(link.Text,out next))
                {Warn(T("请输入 codex://threads/ 开头的本机对话链接或有效 UUID。","Use a local codex://threads/ link or UUID."));return;}
                if(next!=Guid.Empty&&m.Desks.Exists(other=>other!=d&&other.ThreadId==next))
                {Warn(T("这个对话已经绑定到另一个工位。","This conversation is already bound to another slot."));return;}
                if(next!=Guid.Empty&&!WindowBridge.IsAlive(d.Target))
                {Warn(T("窗口已失效，请先重新绑定。","Window expired. Bind it again."));return;}
                if(original!=next){if(next==Guid.Empty)d.ClearRoute();else d.Link(next);}
                DialogResult=DialogResult.OK;
            });
        }
    }

    internal sealed class AlertWindow : Form
    {
        private readonly Timer ttl=new Timer {Interval=9500};
        internal readonly AlertTicket Ticket;
        protected override bool ShowWithoutActivation {get{return true;}}
        internal AlertWindow(Workspace model,int slot,AlertTicket ticket,Action open)
        {
            Ticket=ticket;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;TopMost=true;
            BackColor=Color.FromArgb(29,32,43);ForeColor=Color.White;
            float scale;
            using(var g=CreateGraphics())scale=g.DpiX/96f;
            ClientSize=new Size((int)(326*scale),(int)(88*scale));
            var work=Screen.PrimaryScreen.WorkingArea;
            Location=new Point(work.Right-Width-15,work.Top+15);
            var accent=Workspace.Palette[model.Desks[slot].ColorId];
            var bar=new Panel{BackColor=accent,Dock=DockStyle.Left,Width=(int)(5*scale)};
            var go=new Button{Text="DeskRewind    /    "+ticket.Caption(model)+Environment.NewLine+
                (slot+1)+"   "+model.Label(slot),ForeColor=ForeColor,BackColor=BackColor,UseMnemonic=false,
                TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Dock=DockStyle.Fill,
                Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold),FlatStyle=FlatStyle.Flat,Padding=new Padding((int)(8*scale),0,0,0)};
            var dismiss=new Button{Text="×",AccessibleName=model.T("关闭提醒","Dismiss"),ForeColor=accent,BackColor=BackColor,
                Font=new Font("Segoe UI",15),FlatStyle=FlatStyle.Flat,Dock=DockStyle.Right,Width=(int)(40*scale)};
            go.FlatAppearance.BorderSize=dismiss.FlatAppearance.BorderSize=0;
            go.FlatAppearance.MouseOverBackColor=Color.FromArgb(49,53,67);
            go.Click+=delegate{ttl.Stop();open();if(!IsDisposed)Close();};
            dismiss.Click+=delegate{Close();};
            Controls.Add(go);Controls.Add(bar);Controls.Add(dismiss);
            ttl.Tick+=delegate{Close();};Shown+=delegate{ttl.Start();};
        }
        protected override void Dispose(bool disposing){if(disposing)ttl.Dispose();base.Dispose(disposing);}
    }

    internal sealed partial class DeskBar
    {
        private NoticeFeed feed;
        private AlertWindow alert;
        private void StopFeed()
        {
            if(feed!=null){var old=feed;feed=null;old.Dispose();}
            if(alert!=null){alert.Close();alert=null;}
        }
        private void UpdateFeed()
        {
            if(preview||path==null)return;
            if(!model.Desks.Exists(d=>d.Target!=null&&d.ThreadId!=Guid.Empty)){StopFeed();return;}
            if(alert!=null&&alert.Ticket.Resolve(model,WindowBridge.IsAlive)<0)alert.Close();
            if(feed!=null)return;
            StartFeed(NoticeFeed.DefaultRoot);
        }
        internal void StartFeed(string logRoot)
        {
            if(feed!=null||preview||!model.Desks.Exists(d=>d.Target!=null&&d.ThreadId!=Guid.Empty))return;
            NoticeFeed session=null;
            session=new NoticeFeed(logRoot,delegate(Guid id,string kind,DateTime stamp){
                try{
                    if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(delegate{
                        if(!IsDisposed&&feed==session)ReceiveAlert(id,kind,stamp);
                    }));
                }catch(InvalidOperationException){ /* closing */ }
            });
            feed=session;session.Start();
        }
        private void EditRoute(int i)
        {
            if(!WindowBridge.IsAlive(model.Desks[i].Target))
            {Notify(T("先绑定目标窗口，再为它添加对话提醒。","Bind a window before adding alerts."));return;}
            busy=true;
            try
            {
                using(var editor=new RouteEditor(model,i))
                {
                    if(editor.ShowDialog(this)==DialogResult.OK)
                    {
                        UpdateFeed();Strip.Invalidate();
                        Notify(model.Desks[i].ThreadId==Guid.Empty?
                            T("已关闭这个工位的提醒。","Alerts off for this slot."):
                            T("已绑定，可右键选择「测试提醒」。","Linked. Right-click the slot to test."));
                    }
                }
            }finally{busy=false;}
        }
        internal void ReceiveAlert(Guid id,string kind,DateTime? emitted=null)
        {
            if(preview)return;
            var ticket=AlertTicket.Receive(model,id,kind,emitted);
            if(ticket==null)return;
            int i=ticket.Resolve(model,WindowBridge.IsAlive);
            if(i<0){RefreshWindows();return;}
            Strip.Invalidate();
            if(busy)return;
            if(alert!=null&&alert.Ticket.Resolve(model,WindowBridge.IsAlive)>=0)return;
            if(alert!=null)alert.Close();
            var popupWindow=new AlertWindow(model,i,ticket,()=>OpenAlert(ticket));
            alert=popupWindow;
            popupWindow.FormClosed+=delegate{if(alert==popupWindow)alert=null;};
            popupWindow.Show();
        }
        private void OpenAlert(AlertTicket ticket)
        {
            bool ok=ticket.Open(model,WindowBridge.IsAlive,WindowBridge.Activate);
            if(alert!=null&&alert.Ticket==ticket)alert.Close();
            if(!ok)Notify(T("窗口已失效或系统拒绝切换，未打开其他对话。","Target unavailable or focus denied. No chat was opened."));
            RefreshWindows();Strip.Invalidate();
        }
    }
}
