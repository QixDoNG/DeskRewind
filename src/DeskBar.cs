using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeskRewind
{
    internal sealed partial class DeskBar : Form
    {
        private readonly Workspace model;
        internal readonly Ribbon Strip;
        private readonly bool preview;
        private readonly string path;
        private readonly Timer refresh = new Timer { Interval=1050 };
        private readonly Timer notice = new Timer { Interval=6000 };
        private readonly Timer confirmPair = new Timer { Interval=100 };
        private WindowRef pendingLeft,pendingRight;
        private readonly List<int> hotkeys = new List<int>();
        private readonly List<string> unavailable = new List<string>();
        private ContextMenuStrip popup;
        private NotifyIcon tray;
        private bool busy;
        private string T(string zh, string en){return model.T(zh,en);}

        [DllImport("user32.dll",SetLastError=true)]
        private static extern bool RegisterHotKey(IntPtr hWnd,int id,uint mods,uint key);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd,int id);
        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        internal DeskBar(Workspace data,string settingsPath,bool renderOnly)
        {
            model=data;path=settingsPath;preview=renderOnly;
            Text="DeskRewind";AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;MaximizeBox=false;MinimizeBox=false;
            StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
            Icon=StudioArt.CreateIcon();
            Strip=new Ribbon(model);Controls.Add(Strip);
            Strip.Clicked+=HandleClick;
            Strip.Dragged+=delegate(Point p){Left+=p.X;Top+=p.Y;};
            Strip.Dropped+=delegate{LayoutStrip(false);RememberPosition();};
            refresh.Tick+=delegate{RefreshWindows();};
            notice.Tick+=delegate{notice.Stop();Strip.Message="";LayoutStrip(false);};
            confirmPair.Tick+=delegate {
                confirmPair.Stop();
                if(!WindowBridge.PlaceCompanion(pendingLeft,pendingRight))
                    Notify(T("已调整尺寸。若左窗被遮挡，请点左侧工位。","Resized. Select the left slot if its window is covered."));
                pendingLeft=pendingRight=null;
            };
            if(!preview)
            {
                TopMost=true;
                if(model.HasPosition)Location=new Point(model.X,model.Y);
                else Location=Screen.PrimaryScreen.WorkingArea.Location;
            }
        }

        protected override bool ShowWithoutActivation {get{return true;}}
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if(preview)return;
            LayoutStrip(!model.HasPosition);
            if(path==null)return; // Isolated UI fixtures do not own the tray or register system shortcuts.
            tray=new NotifyIcon { Icon=Icon, Text="DeskRewind",Visible=true };
            tray.MouseClick+=delegate(object o,MouseEventArgs a){
                if(a.Button==MouseButtons.Left)Reveal();else if(a.Button==MouseButtons.Right) MainMenuAt(Cursor.Position);
            };
            RegisterKeys();
            refresh.Start();
        }
        private void RegisterKeys()
        {
            if(preview)return;
            ReleaseKeys();unavailable.Clear();
            if(!model.Shortcuts)return;
            for(int i=0;i<=model.Desks.Count;i++)
            {
                AddKey(i,0x4003,(uint)(48+i),"Ctrl+Alt+"+i);
                if(i>0)AddKey(10+i,0x4007,(uint)(48+i),"Ctrl+Alt+Shift+"+i);
            }
            if(unavailable.Count>0)Notify(T("快捷键已被占用，请用鼠标。详见菜单。","Shortcut conflict. See menu or use the mouse."));
        }
        private void AddKey(int id,uint mods,uint key,string text)
        {
            if(RegisterHotKey(Handle,100+id,mods,key))hotkeys.Add(100+id);
            else unavailable.Add(text);
        }
        private void ReleaseKeys()
        {
            if(IsHandleCreated)foreach(int key in hotkeys)UnregisterHotKey(Handle,key);
            hotkeys.Clear();
        }
        private void Reveal()
        {
            if(!Visible)Show();
            LayoutStrip(false);
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x0312 && model.Shortcuts && !preview && !busy && Enabled)
            {
                int id=m.WParam.ToInt32()-100;
                if(id==0){if(Visible)Hide();else Reveal();}
                else if(id>=11 && id<=10+model.Desks.Count)
                {
                    var win=WindowBridge.CaptureForeground();
                    Reveal();
                    if(win==null)Notify(T("当前窗口不可绑定，点工位从列表选择。","This window cannot be bound. Click a slot to choose."));
                    else Edit(id-11,win);
                }
                else if(id>=1&&id<=model.Desks.Count) Go(id-1);
                return;
            }
            base.WndProc(ref m);
            if((m.Msg==0x02E0||m.Msg==0x007E)&&!preview&&IsHandleCreated&&Visible)
                BeginInvoke(new Action(()=>{if(!IsDisposed) LayoutStrip(false);}));
        }
        internal void LayoutStrip(bool reset)
        {
            if(preview){ClientSize=new Size(Strip.IdealWidth,Strip.IdealHeight);Strip.Invalidate();return;}
            if(!IsHandleCreated)return;
            var screen=reset?Screen.PrimaryScreen:Screen.FromRectangle(Bounds);
            Rectangle area=screen.WorkingArea;
            try{uint dpi=GetDpiForWindow(Handle);Strip.ScaleFactor=dpi==0?1:dpi/96f;}catch(EntryPointNotFoundException){Strip.ScaleFactor=1;}
            if(area.Width<Strip.IdealWidth+10)
                Strip.ScaleFactor=Math.Max(.68f, Math.Min(Strip.ScaleFactor,(area.Width-10f)/Math.Max(440f,model.Desks.Count*108f)));
            int w=Math.Min(area.Width,Strip.IdealWidth),h=Math.Min(area.Height,Strip.IdealHeight);
            int x=reset?area.Left+(area.Width-w)/2:Left+(Width-w)/2;
            int y=reset?area.Bottom-h-Strip.U(6):Top;
            if(!reset&&Math.Abs(Bottom-area.Bottom)<Strip.U(30))y=Bottom-h;
            x=Math.Max(area.Left,Math.Min(x,area.Right-w));y=Math.Max(area.Top,Math.Min(y,area.Bottom-h));
            Bounds=new Rectangle(x,y,w,h);
            Strip.Invalidate();
        }
        private void RememberPosition()
        {
            model.X=Left;model.Y=Top;model.HasPosition=true;Save();
        }
        private void Save()
        {
            if(path==null)return;
            try{LocalStore.Write(path,model);}
            catch(Exception){Notify(T("无法写入设置。当前修改仅本次有效。","Settings could not be saved. Changes apply to this session only."));}
        }
        private void Notify(string message)
        {
            Strip.Message=message;
            if(!Visible&&!preview)Reveal();
            LayoutStrip(false);notice.Stop();notice.Start();
        }
        private void RefreshWindows()
        {
            if(busy||preview)return;
            bool dirty=model.Refresh(WindowBridge.KeepBinding);
            int current=model.Find(WindowBridge.Foreground);
            if(Strip.Active!=current){Strip.Active=current;Strip.Invalidate();}
            if(dirty){UpdateFeed();LayoutStrip(false);}
        }
        private void HandleClick(int id, MouseButtons button)
        {
            if(preview||busy)return;
            if(button==MouseButtons.Right)
            {
                if(id<0)MainMenuAt(Cursor.Position);else SlotMenu(id);
                return;
            }
            if(button!=MouseButtons.Left)return;
            if(id==Ribbon.Menu)MainMenuAt(Cursor.Position);
            else if(id==Ribbon.Pairs)PairMenu();
            else if(id==Ribbon.Office){model.Office=!model.Office;LayoutStrip(false);RememberPosition();}
            else if(id==Ribbon.HideBar)Hide();
            else if(id>=0)Go(id);
        }
        private void Go(int i)
        {
            confirmPair.Stop();
            RefreshWindows();
            if(model.Desks[i].Pending!=null){OpenAlert(model.Desks[i].Pending);return;}
            WindowRef w=model.Desks[i].Target;
            if(w==null){Reveal();Edit(i,null);return;}
            if(!WindowBridge.Activate(w))
            {
                RefreshWindows();
                Notify(T("未切换。请检查窗口是否仍打开或被系统限制。","Unable to switch. Check the window and Windows focus restrictions."));
            }
            else {Strip.Active=i;Strip.Invalidate();}
        }
        private void Edit(int i,WindowRef captured)
        {
            if(busy)return;
            busy=true;
            try
            {
                model.Refresh(WindowBridge.KeepBinding);
                var open=WindowBridge.ListWindows();
                open.Sort((a,b)=>Priority(a).CompareTo(Priority(b)));
                using(var dialog=new DeskEditor(model,i,captured,open))
                {
                    if(dialog.ShowDialog(this)==DialogResult.OK)
                    { Save();Strip.Invalidate(); }
                }
            }finally{busy=false;UpdateFeed();LayoutStrip(false);}
        }
        private static int Priority(WindowRef w)
        {
            return string.Equals(w.App,"chatgpt",StringComparison.OrdinalIgnoreCase)||
                   string.Equals(w.App,"codex",StringComparison.OrdinalIgnoreCase)?0:1;
        }
        private void NewPair()
        {
            if(model.Desks.Count<2){Notify(T("请先添加第二个工位。","Add a second slot first."));return;}
            busy=true;
            try{using(var dialog=new PairEditor(model)) if(dialog.ShowDialog(this)==DialogResult.OK)Save();}
            finally{busy=false;}
        }
        internal void Tile(Pair p)
        {
            confirmPair.Stop();
            RefreshWindows();
            var l=model.Desks[p.Left].Target;var r=model.Desks[p.Right].Target;
            if(l==null||r==null){Notify(T("请先绑定工位 ","Bind slot ")+((l==null?p.Left:p.Right)+1));return;}
            Rectangle area=Screen.FromRectangle(Bounds).WorkingArea;
            if(Visible)
            {
                int gap=Strip.U(10);
                if(Top-area.Top<gap*3 && area.Bottom-Bottom>=Strip.U(340))
                    area=Rectangle.FromLTRB(area.Left,Bottom+gap,area.Right,area.Bottom);
                else if(area.Bottom-Bottom<gap*3 && Top-area.Top>=Strip.U(340))
                    area.Height=Top-area.Top-gap;
            }
            if(!WindowBridge.Arrange(l,r,area))
            {Notify(T("无法并排。请检查两个窗口是否可用。","Cannot tile these windows."));return;}
            // One gesture, one focus request. Posting the companion placement
            // gives the selected window's owner time to process activation.
            if(!WindowBridge.Activate(r))
            { Notify(T("已并排，Windows 限制了前台切换。","Tiled. Windows denied a foreground request."));return; }
            pendingLeft=l;pendingRight=r;confirmPair.Start();
        }
        private ContextMenuStrip MenuFor()
        {
            if(popup!=null)popup.Dispose();
            popup=new ContextMenuStrip { ShowImageMargin=false,Font=Font };
            return popup;
        }
        private static void Item(ToolStripDropDown menu,string text,Action action)
        {
            var item=new ToolStripMenuItem(text.Replace("&","&&"));
            item.Click+=delegate{action();};menu.Items.Add(item);
        }
        private void ShowMenu(ContextMenuStrip menu,Point point)
        {
            var area=Screen.FromPoint(point).WorkingArea;
            menu.Show(point,point.Y>area.Top+area.Height/2?ToolStripDropDownDirection.AboveRight:ToolStripDropDownDirection.BelowRight);
        }
        private void SlotMenu(int i)
        {
            var menu=MenuFor();
            Item(menu,T("编辑标签、窗口、书签","Edit label, window and note")+"   ·   "+(i+1),()=>Edit(i,null));
            Item(menu,T("对话提醒…","Conversation alerts…"),()=>EditRoute(i));
            if(model.Desks[i].ThreadId!=Guid.Empty)
                Item(menu,T("测试提醒","Test alert"),()=>ReceiveAlert(model.Desks[i].ThreadId,"test"));
            if(model.Desks[i].Target!=null)
                Item(menu,T("解除绑定，保留短名","Unbind and keep label"),delegate{model.Bind(i,null);UpdateFeed();LayoutStrip(false);});
            if(i>0)Item(menu,T("向左移动","Move left"),delegate{model.Swap(i,i-1);Save();RefreshWindows();Strip.Invalidate();});
            if(i+1<model.Desks.Count)Item(menu,T("向右移动","Move right"),delegate{model.Swap(i,i+1);Save();RefreshWindows();Strip.Invalidate();});
            if(model.Desks.Count>1)
            {
                menu.Items.Add(new ToolStripSeparator());
                Item(menu,T("删除工位…","Remove slot…"),delegate{
                    if(MessageBox.Show(this,T("删除此工位的标签、书签和相关窗组？已打开的窗口会保留。","Remove the slot, note and associated pairs? Open windows stay open."),"DeskRewind",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                    {model.Remove(i);UpdateFeed();Save();RegisterKeys();RefreshWindows();LayoutStrip(false);}
                });
            }
            ShowMenu(menu,Cursor.Position);
        }
        private string PairName(Pair p)
        {
            return (p.Name==""?"":p.Name+"    ·    ")+(p.Left+1)+" "+model.Label(p.Left)+"   +   "+(p.Right+1)+" "+model.Label(p.Right);
        }
        private void PairMenu()
        {
            var menu=MenuFor();
            Item(menu,T("＋  新建窗组…","＋  Save a pair…"),NewPair);
            if(model.Pairs.Count>0)
            {
                menu.Items.Add(new ToolStripSeparator());
                var remove=new ToolStripMenuItem(T("移除窗组","Remove a pair"));
                foreach(var pair in model.Pairs)
                {
                    var p=pair;
                    Item(menu,PairName(p),()=>Tile(p));
                    Item(remove.DropDown,PairName(p),delegate{model.Pairs.Remove(p);Save();});
                }
                menu.Items.Add(new ToolStripSeparator());menu.Items.Add(remove);
            }
            ShowMenu(menu,Cursor.Position);
        }
        private void MainMenuAt(Point origin)
        {
            var menu=MenuFor();
            Item(menu,Visible?T("隐藏到托盘","Hide to tray"):T("显示任务条","Show strip"),delegate{if(Visible)Hide();else Reveal();});
            Item(menu,T("回到主屏底部","Move to primary display"),delegate{Reveal();LayoutStrip(true);RememberPosition();});
            if(model.Desks.Count<Workspace.Max)Item(menu,T("＋  添加工位","＋  Add a slot"),delegate{model.Add();RegisterKeys();Reveal();Save();});
            Item(menu,(model.Shortcuts?"✓   ":"     ")+T("全局快捷键","Global shortcuts"),delegate{model.Shortcuts=!model.Shortcuts;RegisterKeys();Save();Strip.Invalidate();});
            if(unavailable.Count>0) Item(menu,T("查看快捷键冲突…","Shortcut conflicts…"),delegate{MessageBox.Show(this,string.Join(Environment.NewLine,unavailable),"DeskRewind");});
            if(feed!=null)
            {
                Item(menu,feed.Available?T("提醒已开启 · 全部关闭","Alerts on · disable all"):T("未发现通知日志 · 关闭监听","No logs found · disable alerts"),delegate{
                    foreach(var d in model.Desks)d.ClearRoute();
                    UpdateFeed();Strip.Invalidate();
                });
            }
            menu.Items.Add(new ToolStripSeparator());
            Item(menu,model.English?"切换至中文":"English",delegate{model.English=!model.English;Strip.Message="";LayoutStrip(false);Save();});
            Item(menu,T("使用说明与许可","Help and license"),Help);
            Item(menu,T("退出 DeskRewind","Quit DeskRewind"),Close);
            ShowMenu(menu,origin);
        }
        private void Help()
        {
            string help=T("拖动左上角移动任务条。点空位绑定，右键改名、配色、写书签或移动。窗口对应一个工位，同一窗口换对话后可手动调整标签。重启后请重新绑定。","Drag the header to move. Click to bind. Right-click to edit, bookmark or reorder. Each slot represents a window. Update the label if you change chats in it. Bind again after restarting.");
            help+=Environment.NewLine+Environment.NewLine+T("绑定当前窗口","Bind active window")+"    Ctrl + Alt + Shift + 1–9"+Environment.NewLine+
                T("切换工位","Switch slot")+"    Ctrl + Alt + 1–9"+Environment.NewLine+T("显示或隐藏","Show or hide")+"    Ctrl + Alt + 0"+
                Environment.NewLine+Environment.NewLine+"DeskRewind 0.1.0   ·   MIT    /    AppSwitcherBar (MIT)"+Environment.NewLine+LocalStore.FileName;
            MessageBox.Show(this,help,"DeskRewind",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                StopFeed();
                ReleaseKeys(); refresh.Dispose();notice.Dispose(); confirmPair.Dispose();
                if(tray!=null){tray.Visible=false;tray.Dispose();}
                if(popup!=null)popup.Dispose();
                var ico=Icon;Icon=null;if(ico!=null)ico.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
