using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;
using Drawing=System.Drawing;
using Window=System.Windows.Window;
[assembly:AssemblyTitle("DeskRewind Studio")]
[assembly:AssemblyVersion("0.5.0.0")]
[assembly:AssemblyFileVersion("0.5.0.0")]
[assembly:AssemblyProduct("DeskRewind")]
[assembly:AssemblyCopyright("Copyright 2026 DeskRewind contributors")]

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        internal string Id,Title,Folder="",Draft="",Image="",More,Turn="",Status="",Detail="",Notice="";
        internal string Model="",ServerProject="";
        internal int Worker=-1;
        internal bool Steering,Completed;
        internal readonly Dictionary<string,string> Efforts=new Dictionary<string,string>();
        internal bool Ready,Reading,Sending,Live,Attached,External,Unknown;
        internal Transcript View;
        internal int Revision;
        internal Dictionary<string,string> Streams=new Dictionary<string,string>();
        internal Dictionary<string,string> Changes=new Dictionary<string,string>();
        internal List<Map> Prompts=new List<Map>();
        internal bool Busy {get{return Sending||Steering||Live||Prompts.Count>0;}}
        internal bool New {get{return Id.StartsWith("new-");}}
        internal Chat(string id,string title){Id=id;Title=title;}
        internal string Project
        {
            get {try{return Standalone?L.T("独立对话","Other chats"):Folder==""?L.T("本机","Local"):Path.GetFileName(Folder.TrimEnd('\\','/'));}catch{return L.T("本机","Local");}}
        }
    }
    internal sealed partial class Studio
    {
        internal readonly Grid Root;
        private Window window;
        private readonly Dictionary<string,Chat> catalog=new Dictionary<string,Chat>();
        private readonly List<Chat> recent=new List<Chat>(), tabs=new List<Chat>(),warm=new List<Chat>();
        private readonly string[] palette={"#765BE7","#E88749","#159F92","#D45F86","#4383CA","#A18231"};
        private ViewState prefs=new ViewState();
        private Pipe pipe;
        private Chat active;
        private bool editing,connected,shutting,loggedIn,preview;
        private int indexGeneration;
        private string nextIndex,settings;
        private Func<string> accountLabel=()=>"", accountSummary=()=>"", configSummary=()=>L.T("读取中…","Loading…"),
            modelSummary=()=>"", restoreWarning=()=>"", skillsSummary=()=>L.T("检查中…","Checking…"), mcpSummary=()=>L.T("检查中…","Checking…");
        private readonly DispatcherTimer searchDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(320)};
        private readonly DispatcherTimer saveDelay=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
        private string roomSignature="";
        private readonly Dictionary<string,BitmapSource[]> rooms=new Dictionary<string,BitmapSource[]>();
        private readonly List<OfficeClip> movingSeats=new List<OfficeClip>();
        private readonly DispatcherTimer officeTimer=new DispatcherTimer(DispatcherPriority.Background);
        private int officeTick,roomPitch;
        private sealed class OfficeClip
        {
            internal Image Target;
            internal BitmapSource[] Frames;
            internal int Offset;
            internal void Show(int tick){
                int index=(Offset+(Frames.Length==2?tick/4:tick))%Frames.Length;
                if(Target.Source!=Frames[index])Target.Source=Frames[index];
            }
        }
        private readonly Dictionary<Chat,Button> rows=new Dictionary<Chat,Button>();
        private Button nextPage;
        internal T Ui<T>(string key) where T:FrameworkElement {return (T)Root.FindName(key);}
        private Button B(string k){return Ui<Button>(k);}
        private TextBlock Txt(string k){return Ui<TextBlock>(k);}
        private TextBox Draft {get{return Ui<TextBox>("Draft");}}
        private string Query {get{return Ui<TextBox>("Search").Text.Trim();}}
        private static readonly Dictionary<string,SolidColorBrush> paletteBrushes=new Dictionary<string,SolidColorBrush>();
        private static SolidColorBrush Paint(string value){
            SolidColorBrush b;
            if(paletteBrushes.TryGetValue(value,out b))return b;
            b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));b.Freeze();paletteBrushes[value]=b;return b;
        }
        private static void Display(UIElement element,bool visible){element.Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
        private static Button ButtonFor(string label,Action click)
        {
            var b=new Button{Content=label,HorizontalContentAlignment=HorizontalAlignment.Left};
            b.Click+=delegate{click();};return b;
        }
        private static TextBlock Text(string value,double size,string color)
        {
            return new TextBlock{Text=value,FontSize=size,Foreground=Paint(color),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        }
        private string Label(Chat t)
        {
            if(t.New&&!String.IsNullOrWhiteSpace(t.DraftTitle))return t.DraftTitle.Trim();
            string alias;
            if(prefs.Aliases.TryGetValue(t.Id,out alias)&&!String.IsNullOrWhiteSpace(alias))return alias;
            return t.New&&String.IsNullOrEmpty(t.Title)?L.T("新对话","New chat"):t.Title;
        }
        private int ColorOf(Chat t)
        {
            int index;
            return prefs.Colors.TryGetValue(t.Id,out index)&&index>=0&&index<6?index:Json.ColorIndex(t.Id);
        }
        private string Tone(Chat t){return palette[ColorOf(t)];}
        private string Badge(Chat t)
        {
            if(t.Prompts.Count>0)return L.T("等你回复","Needs reply");
            if(t.QueuePaused&&t.HasQueue)return L.T("队列暂停","Paused");
            if(t.Notice!="")return t.Notice;
            if(t.Live)return t.HasQueue?L.T("排队 ","Queued · ")+t.Outbox.Count:L.T("进行中","Running");
            if(t.Sending)return L.T("发送中","Sending");
            if(t.Reading)return L.T("读取中","Loading");
            if(t.HasQueue)return L.T("排队 ","Queued · ")+t.Outbox.Count;
            if(t.Draft.Length>0||t.Image!="")return L.T("草稿","Draft");
            return "";
        }
        private void Message(string value)
        {
            Txt("Footer").Text=value;Txt("Footer").ToolTip=value;
        }
        private void ShowInfo(string title,string content)
        {
            MessageBox.Show(window,content,title,MessageBoxButton.OK,MessageBoxImage.Information);
        }

        internal Studio(bool demo)
        {
            preview=demo;
            if(!demo)folderLauncher=LaunchFolder;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("DeskRewind.Studio.xaml"))
                Root=(Grid)XamlReader.Load(stream);
            ApplyShellLanguage();
            B("LanguageChoice").Click+=delegate{ChooseLanguage();};
            using(var icon=StudioArt.CreateIcon())
            {
                var src=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();Ui<Image>("Logo").Source=src;
            }
            B("Office").Click+=delegate{prefs.Office=!prefs.Office;DrawOffice();Persist();};
            B("Chrome").Click+=delegate{ChromeMenu();};
            B("OpenFolder").Click+=delegate{OpenWorkspace();};
            B("New").Click+=delegate{NewChat();};
            B("Refresh").Click+=async delegate{if(!connected)await Connect();else await RefreshProjects();};
            B("Clear").Click+=delegate{Ui<TextBox>("Search").Clear();};
            B("Older").Click+=async delegate{if(active!=null)await Read(active,true);};
            B("Sync").Click+=async delegate{if(active!=null)await Read(active,false);};
            B("Customize").Click+=delegate{if(active!=null)Customize(active);};
            B("Submit").Click+=delegate{SendNow();};
            B("Stop").Click+=delegate{if(active!=null)StopOrRespond(active);};
            B("Enqueue").Click+=delegate{EnqueueActive();};
            B("Attach").Click+=delegate{SelectImage();};
            B("Models").Click+=delegate{if(active!=null)ChooseModel(active);};
            B("Attachment").Click+=delegate{if(active!=null){ClearAttachment(active);Header();}};
            B("Details").Click+=delegate{ShowInfo(L.T("本机连接","Local connection"),accountSummary()+"\n\n"+configSummary()+modelSummary()+restoreWarning()+L.T("\n技能    ","\nSkills    ")+skillsSummary()+"\nMCP    "+mcpSummary()+
                L.T("\n\n对话由本机 Codex 服务提供。此处显示服务报告的配置，不保证包含桌面端专属工具或全部插件。普通 ChatGPT 历史未接入。\n\n本地工位、别名和阅读位置由 Windows 用户加密保护。草稿只存内存。","\n\nDeskRewind uses your local Codex service. It may not have every desktop tool or plugin. ChatGPT history isn’t available here.\n\nWindows protects saved tabs, local names and reading positions with your user account. Drafts only stay in memory."));};
            Ui<TextBox>("Search").TextChanged+=delegate{
                Display(Txt("Hint"),Query.Length==0);
                searchDelay.Stop();++indexGeneration;searchDelay.Start();
            };
            searchDelay.Tick+=async delegate{searchDelay.Stop();if(connected)await LoadIndex(false);};
            saveDelay.Tick+=delegate{Persist();CheckFocusDay();};
            Draft.TextChanged+=delegate{
                if(!editing&&active!=null){active.Draft=Draft.Text;Display(Txt("Placeholder"),Draft.Text.Length==0);}
            };
            Ui<System.Windows.Controls.Primitives.UniformGrid>("Room").SizeChanged+=delegate{DrawOffice();};
            var note=Txt("ComposerNote");
            note.SizeChanged+=delegate{note.Opacity=note.ActualWidth<102?0:1;};
            SetupDraft();SetupDial();SetupQuota();SetupPaste();SetupProjects();SetupDot();SetupMentions();
            SetupCompatibility();SetupProgress();
            Root.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.G){
                    if(!e.IsRepeat)ToggleProgress();e.Handled=true;return;
                }
                if(progressOpen&&e.Key==Key.Escape){
                    if(pickingFocus||showActivity||showWall)ShowFocus(false);else CloseProgress();
                    e.Handled=true;return;
                }
                if(progressOpen&&(Keyboard.Modifiers&ModifierKeys.Control)!=0&&(e.Key==Key.Enter||e.Key==Key.O)){
                    e.Handled=true;return;
                }
                if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.Enter&&Draft.IsKeyboardFocusWithin){
                    if(!e.IsRepeat)EnqueueActive();e.Handled=true;return;
                }
                if(Keyboard.Modifiers!=ModifierKeys.Control)return;
                if(e.Key==Key.O){e.Handled=true;if(!e.IsRepeat)OpenWorkspace();return;}
                int slot=(int)e.Key-(int)Key.D1;
                if(slot>=0&&slot<tabs.Count){Select(tabs[slot]);e.Handled=true;}
                if(e.Key==Key.Tab&&tabs.Count>0){Select(tabs[(tabs.IndexOf(active)+1)%tabs.Count]);e.Handled=true;}
                if(e.Key==Key.Enter&&Draft.IsKeyboardFocusWithin&&active!=null){
                    if(!e.IsRepeat)SendNow();
                    e.Handled=true;
                }
                if(e.Key==Key.K){
                    if(progressOpen&&showWall){e.Handled=true;return;}
                    if(progressOpen&&!showActivity&&!pickingFocus)ShowFocus(true);
                    Ui<TextBox>(!progressOpen?"Search":showActivity?"ProgressSearch":"FocusSearch").Focus();e.Handled=true;
                }
            };
            Welcome();Repaint();
        }
        internal Window Open()
        {
            window=new Window{Title="DeskRewind Studio   ·   0.5.0",Width=Math.Min(1320,SystemParameters.WorkArea.Width),
                Height=Math.Min(890,SystemParameters.WorkArea.Height),MinHeight=620,MinWidth=900,Content=Root,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,Icon=Ui<Image>("Logo").Source};
            officeTimer.Tick+=delegate{AdvanceOffice();};
            window.StateChanged+=delegate{UpdatePlayback();};
            window.IsVisibleChanged+=delegate{UpdatePlayback();};
            window.Deactivated+=delegate{CloseMentions();};
            window.Loaded+=async delegate{saveDelay.Start();MonitorCompatibility();await Connect();};
            window.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){
                e.Cancel=true;
                if(!ConfirmExit())return;
                e.Cancel=false;
                shutting=true;officeTimer.Stop();CloseMentions();saveDelay.Stop();searchDelay.Stop();quotaTimer.Stop();compatibilityTimer.Stop();Persist();if(pipe!=null)pipe.Dispose();ClosePaste();
            };
            return window;
        }
        private void Welcome()
        {
            var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            var title=Text(L.T("今天，接着做什么？","Where did you leave off?"),25,"#29293B");title.FontWeight=FontWeights.Bold;panel.Children.Add(title);
            var blurb=Text(L.T("从左侧选对话，输入框左边就会出现思考强度旋钮。","Open a chat to see the effort dial beside the message box."),14,"#787990");
            blurb.Margin=new Thickness(0,13,0,18);panel.Children.Add(blurb);
            var tip=Text(L.T("Ctrl + K   搜索       Ctrl + 1 – 6   切换工位","Ctrl + K   Search       Ctrl + 1 – 6   Switch tabs"),12,"#6755CC");panel.Children.Add(tip);
            Ui<Border>("Body").Child=panel;
        }
        private void UpdatePlayback()
        {
            int interval=PlaybackInterval(prefs.Office&&!progressOpen,window!=null&&window.IsVisible&&!shutting,
                window==null||window.WindowState==WindowState.Minimized);
            if(interval==0){officeTimer.Stop();return;}
            if(officeTimer.Interval.TotalMilliseconds!=interval)officeTimer.Interval=TimeSpan.FromMilliseconds(interval);
            if(!officeTimer.IsEnabled)officeTimer.Start();
        }
        private int PlaybackInterval(bool open,bool visible,bool minimized)
        {
            if(!open||!visible||minimized||movingSeats.Count==0)return 0;
            return movingSeats.Any(c=>c.Frames.Length==4)?250:1000;
        }
        private void AdvanceOffice()
        {
            // The timer only swaps frozen frames. No drawing, file I/O, or UI rebuild.
            officeTick=(officeTick+(officeTimer.Interval.TotalMilliseconds==1000?4:1))%8;
            foreach(var clip in movingSeats)clip.Show(officeTick);
        }
        private void TrackMotion(Image image,BitmapSource[] frames,int worker)
        {
            if(frames.Length==1)return;
            var clip=new OfficeClip{Target=image,Frames=frames,Offset=worker};
            clip.Show(officeTick);movingSeats.Add(clip);
        }
        private void DrawOffice()
        {
            var strip=Ui<System.Windows.Controls.Primitives.UniformGrid>("Room");
            Display(strip,prefs.Office);
            B("Office").Content=prefs.Office?L.T("收起办公室","Hide office"):L.T("像素办公室","Office");
            Display(Ui<Grid>("Teams"),prefs.Office&&tabs.Count>0);
            if(!prefs.Office){officeTimer.Stop();return;}
            int n=Math.Max(5,tabs.Count);
            int pitch=SeatPitch(strip.ActualWidth,n);
            string stamp=String.Join("|",tabs.Select(t=>t.Id+"-"+ColorOf(t)+"-"+Label(t)+"-"+RoleFor(t)+"-"+StateFor(t)+"-"+WorkerFor(t)+"-"+TeamKey(t)+"-"+TeamLabel(t)))+":"+tabs.IndexOf(active)+":"+pitch+":"+connected;
            if(stamp==roomSignature){UpdatePlayback();return;}
            roomSignature=stamp;movingSeats.Clear();
            if(roomPitch!=pitch||rooms.Count>24){rooms.Clear();roomPitch=pitch;}
            RenderTeams(n);
            TrimPanel(strip,n);
            for(int i=0;i<n;i++){
                var seat=i<tabs.Count?tabs[i]:null;
                bool selected=seat!=null&&seat==active;
                string tone=seat==null?"#9392AE":Tone(seat);
                int worker=seat==null?i:WorkerFor(seat);
                string role=RoleFor(seat),state=StateFor(seat);
                string key=worker+":"+role+":"+state+":"+pitch+":"+tone+":"+selected+":"+(seat!=null);
                BitmapSource[] frames;
                if(!rooms.TryGetValue(key,out frames)){
                    int count=seat==null?1:state=="busy"?4:state=="idle"?2:1;
                    frames=new BitmapSource[count];
                    var color=Drawing.ColorTranslator.FromHtml(tone);
                    for(int step=0;step<count;step++){
                        var pixels=StudioArt.SeatPixels(pitch,worker,color,seat!=null,selected,role,state,step);
                        frames[step]=BitmapSource.Create(pitch,StudioArt.SeatHeight,96,96,PixelFormats.Bgr32,null,pixels,pitch*4);
                        frames[step].Freeze();
                    }
                    rooms[key]=frames;
                }
                var art=frames[0];
                string tip=seat==null?L.T("新建对话","New chat"):Label(seat)+"\n"+RoleName(role)+"   "+(seat.Completed?L.T("本轮完成","Done"):Badge(seat))+L.T("\n右键更换工位工具","\nRight-click to change the desk setup");
                if(i<strip.Children.Count){
                    var existing=(Button)strip.Children[i];
                    if(existing.Tag==seat){
                        var border=(Border)existing.Content;
                        var image=(Image)((Grid)border.Child).Children[0];
                        image.Source=art;TrackMotion(image,frames,worker);
                        existing.ToolTip=tip;existing.IsEnabled=seat!=null||connected;
                        System.Windows.Automation.AutomationProperties.SetName(existing,(i+1)+" "+tip);
                        border.BorderBrush=Paint(selected?tone:"#7E8181");continue;
                    }
                }
                var picture=new Image{Source=art,Stretch=Stretch.UniformToFill,SnapsToDevicePixels=true};
                RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.NearestNeighbor);
                var frame=new Grid{ClipToBounds=true,Height=120,Background=Paint("#F4F3F9")};
                if(seat==null)picture.Opacity=.54;
                frame.Children.Add(picture);TrackMotion(picture,frames,worker);
                var cell=ButtonFor("",delegate{if(seat==null)NewChat();else if(tabs.Contains(seat))Select(seat);});
                cell.Margin=new Thickness(5,0,5,1);cell.Padding=new Thickness(0);
                cell.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                cell.Template=(ControlTemplate)Root.FindResource("Flat");
                cell.ToolTip=tip;cell.Tag=seat;cell.IsEnabled=seat!=null||connected;
                if(seat!=null)cell.MouseRightButtonUp+=delegate{Customize(seat);};
                System.Windows.Automation.AutomationProperties.SetName(cell,(i+1)+" "+cell.ToolTip);
                cell.Content=new Border{Child=frame,BorderThickness=new Thickness(0,0,0,4),
                    BorderBrush=Paint(selected?tone:"#7E8181")};
                Place(strip,i,cell);
            }
            UpdatePlayback();
        }
        internal static int SeatPitch(double stripWidth,int count){
            return Math.Max(50,Math.Min(4096,(int)Math.Ceiling((stripWidth/count-10)*StudioArt.SeatHeight/120.0)));
        }
        private void RenderLibrary()
        {
            LibraryStyle();if(showingTree){RenderProjects();return;}
            var list=Ui<StackPanel>("Library");
            Txt("Count").Text=(Query==""?L.T("最近对话","Recent"):L.T("搜索结果","Results"))+"   "+recent.Count;
            if(list.Children.Count<recent.Count||recent.Where((item,i)=>i>=list.Children.Count||!rows.ContainsKey(item)||list.Children[i]!=rows[item]).Any()){
                list.Children.Clear();rows.Clear();
            }
            if(recent.Count==0){list.Children.Clear();rows.Clear();}
            int index=0;
            foreach(Chat entry in recent)
            {
                var t=entry;
                string status=Badge(t);
                string project=MembershipLabel(t);
                var signature=Tuple.Create(Label(t),t.Folder,status,t==active,ColorOf(t),project);
                Button prior;
                if(rows.TryGetValue(t,out prior)&&signature.Equals(prior.Tag)){index++;continue;}
                var b=ButtonFor("",()=>Select(t));b.Template=(ControlTemplate)Root.FindResource("Flat");b.Background=Brushes.White;b.Padding=new Thickness(9,6,7,6);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.Margin=new Thickness(0,1,0,2);
                if(t==active)b.Background=Paint("#D8E6F7");
                b.ToolTip=Label(t)+"\n"+t.Folder;
                var dock=new DockPanel();
                dock.Children.Add(new Border{Width=4,Height=31,CornerRadius=new CornerRadius(2),Background=Paint(Tone(t)),Margin=new Thickness(0,0,10,0)});
                var lines=new StackPanel();
                var top=Text(Label(t),13.5,t==active?"#443693":"#303146");top.FontWeight=FontWeights.SemiBold;lines.Children.Add(top);
                var sub=Text((status!=""?status+"    ·    ":"")+project,11.5,status!=""?Tone(t):"#818299");
                sub.Margin=new Thickness(0,4,0,0);lines.Children.Add(sub);dock.Children.Add(lines);
                b.Tag=signature;b.Content=dock;b.Click+=delegate{Draft.Focus();};
                if(prior!=null)list.Children.Remove(prior);
                list.Children.Insert(index++,b);rows[t]=b;
            }
            while(list.Children.Count>recent.Count)list.Children.RemoveAt(list.Children.Count-1);
            if(!String.IsNullOrEmpty(nextIndex)){
                if(nextPage==null)nextPage=ButtonFor(L.T("加载更多对话  ↓","More chats  ↓"),async delegate{await LoadIndex(true);});
                list.Children.Add(nextPage);
            }
            else if(recent.Count==0&&connected)list.Children.Add(Text(L.T("   暂无匹配的本机对话","   No matching chats"),12,"#8C8DA0"));
        }
        private void Repaint()
        {
            GroupSeats();AllocateWorkers();RenderLibrary();DrawOffice();
            var row=Ui<System.Windows.Controls.Primitives.UniformGrid>("Tabs");int index=0;
            var inbox=Ui<WrapPanel>("Inbox");inbox.Children.Clear();
            foreach(Chat entry in tabs)
            {
                var t=entry;bool selected=t==active;
                var stamp=Tuple.Create(t,Label(t),selected,ColorOf(t),t.Live,t.Prompts.Count>0,t.Notice);
                if(index<row.Children.Count&&stamp.Equals(((Button)row.Children[index]).Tag)){
                    index++;
                }else{
                var b=ButtonFor("",()=>Select(t));b.Tag=stamp;b.Padding=new Thickness(10,4,8,4);b.Margin=new Thickness(5,6,5,5);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.ToolTip=Label(t)+"    Ctrl + "+(tabs.IndexOf(t)+1)+L.T("\n右键管理工位","\nRight-click for tab options");
                b.Background=Paint(selected?"#F9FAF7":"#DADBD8");
                b.MouseRightButtonUp+=delegate{Customize(t);};
                var line=new DockPanel();
                var num=new Border{Background=Paint(Tone(t)),Width=20,Height=20,CornerRadius=new CornerRadius(0),Margin=new Thickness(0,0,7,0)};
                num.Child=new TextBlock{Text=(tabs.IndexOf(t)+1).ToString(),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,FontSize=11,FontWeight=FontWeights.Bold,Foreground=Brushes.White};
                line.Children.Add(num);
                var label=Text(Label(t),13,selected?"#11236C":"#34384C");
                if(selected)label.FontWeight=FontWeights.Bold;
                if(t.Prompts.Count>0||t.Notice!=""||t.Live){
                    var mark=Text(t.Live&&t.Prompts.Count==0?"▸":"●",13,t.Live&&t.Prompts.Count==0?"#19865C":"#EA8B1B");
                    DockPanel.SetDock(mark,Dock.Right);line.Children.Add(mark);
                }
                line.Children.Add(label);
                b.Content=line;Place(row,index++,b);
                }
                if(t.Prompts.Count>0||t.Notice!="")
                {
                    var btn=ButtonFor("●   "+Json.Short(Label(t),18)+"    "+Badge(t)+"   ›",delegate{Select(t);if(t.Prompts.Count>0)Prompt(t);});
                    btn.Foreground=Paint("#704212");btn.Background=Brushes.Transparent;btn.Template=(ControlTemplate)Root.FindResource("Flat");btn.Padding=new Thickness(9,4,9,4);btn.FontWeight=FontWeights.SemiBold;inbox.Children.Add(btn);
                }
            }
            TrimPanel(row,index);
            while(row.Children.Count<5){
                var b=ButtonFor(L.T("＋  新对话","+  New chat"),NewChat);b.IsEnabled=connected;b.HorizontalContentAlignment=HorizontalAlignment.Center;
                b.Margin=new Thickness(5,6,5,5);b.Foreground=Paint("#808098");b.Background=Paint("#F9F9FC");row.Children.Add(b);
            }
            Display(Ui<Border>("Notices"),inbox.Children.Count>0);Header();ProgressChanged();
        }
        private void Header()
        {
            var t=active;
            B("New").IsEnabled=connected;
            B("Customize").IsEnabled=t!=null;
            B("Sync").IsEnabled=connected&&t!=null&&!t.New&&!t.Busy&&!t.Reading;
            B("Older").IsEnabled=connected&&t!=null&&!String.IsNullOrEmpty(t.More)&&!t.Reading&&!t.Busy&&!t.Unknown;
            Txt("Headline").Text=t==null?L.T("我的工作台","Workspace"):Label(t);
            Display(Ui<Grid>("Composer"),t!=null);
            if(t==null){Display(B("Stop"),false);Display(B("Sync"),true);}
            RefreshFolderButton(t);ShowDraft(t);DrawQueue(t);
            if(t==null){Txt("Context").Text=L.T("本机 Codex","Local Codex");Txt("Context").ToolTip=null;return;}
            Txt("Context").Text=(t.New?L.T("新对话","New chat"):t.Live?L.T("执行中","Running"):t.Attached?L.T("已连接","Connected"):L.T("本机历史","Local history"))+"   /   "+MembershipLabel(t)+(t.Detail!=""?"    ·    "+t.Detail:"");
            Txt("Context").ToolTip=t.Folder;
            bool locked=t.Sending||t.Steering;
            bool ready=connected&&t.Ready&&!locked&&!t.Reading&&loggedIn&&!t.Unknown;
            B("Submit").IsEnabled=ready&&t.Prompts.Count==0;
            B("Enqueue").IsEnabled=ready&&(t.Live||t.HasQueue)&&!t.External;
            Display(B("Stop"),t.Live||t.Prompts.Count>0);
            Display(B("Sync"),!t.Live&&t.Prompts.Count==0);
            B("Stop").Content=t.Prompts.Count>0?L.T("处理请求","Review"):L.T("停止","Stop");
            B("Stop").IsEnabled=connected&&!locked;
            B("Mention").IsEnabled=B("Attachment").IsEnabled=B("Attach").IsEnabled=!locked;
            if(locked)CloseMentions();
            Txt("ComposerNote").Text=t.Live?L.T("发送可立即补充","Ctrl + Enter to steer"):L.T("Ctrl + Enter 发送","Ctrl + Enter to send");
            ModelLabel(t);ChromeStatus(t);
            UpdateDial(t);
            Display(B("Attachment"),t.Image!="");
            if(t.Image!="")B("Attachment").Content=Path.GetFileName(t.Image)+"    ×";
            Display(Txt("Placeholder"),Draft.Text.Length==0);
            Draft.IsReadOnly=locked;
        }
    }
}
