using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private static void Check(bool test,string what){if(!test)throw new InvalidOperationException(what);}
        private static Map Packet(object packet){var j=new JavaScriptSerializer();return j.Deserialize<Map>(j.Serialize(packet));}
        internal void CheckSwitchSpeed()
        {
            Sample();Select(recent[5]);Layout(1290,843);
            var cycle=tabs.ToArray();
            Check(cycle.Length==6,"six independent warm workspaces");
            foreach(var chat in cycle){
                Select(chat);Draft.Text="draft "+chat.Id;
                for(int i=0;i<65;i++)chat.View.Append("row"+i,"assistant","A short, synthetic message");
                Layout(1290,843);
            }
            var times=new double[100];var clock=new Stopwatch();
            for(int i=0;i<times.Length;i++){
                var owner=cycle[i%cycle.Length];
                clock.Restart();Select(owner);Layout(1290,843);clock.Stop();
                times[i]=clock.Elapsed.TotalMilliseconds;
                Check(active==owner&&Draft.Text=="draft "+owner.Id,"timed seat lost its draft");
            }
            Array.Sort(times);
            Console.WriteLine("PASS 100 six-seat cached switches, WPF layout, median {0:F2} ms, p95 {1:F2} ms, peak working set {2:F1} MiB (offscreen).",
                times[49],times[94],Process.GetCurrentProcess().PeakWorkingSet64/1048576.0);
        }
        internal void CheckRefreshAndLaunch()
        {
            Sample();Layout(900,660);
            var owner=active;
            Draft.Text="Don't pass this text";Draft.Select(5,4);
            int launches=0;openSkydive=()=>{launches++;return true;};
            B("Skydive").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(launches==1&&owner==active&&Draft.SelectionStart==5&&Draft.SelectionLength==4&&Draft.Text=="Don't pass this text","launcher keeps draft private");
            openSkydive=()=>false;B("Skydive").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Txt("Footer").Text.Contains("Skydive")&&B("Skydive").ActualWidth>=76&&B("New").ActualWidth>=86,"launcher fallback and sizing");
            prefs.Projects=true;expanded.Add(TeamKey(owner));fullLists.Add(TeamKey(owner));
            var other=tabs[1];other.Prompts.Add(new Map());
            notes[TeamKey(owner)]=new FocusNote{Priority=true};
            Repaint();Layout(960,660);
            B("CollapseProjects").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var toggle=treeHeads[TeamKey(owner)].Children.OfType<Button>().Last();
            var caption=((DockPanel)toggle.Content).Children.OfType<TextBlock>().Select(c=>c.Text);
            Check(!expanded.Any()&&!fullLists.Any()&&active==owner&&caption.Contains("★ ")&&caption.Contains("! 1")&&other.Prompts.Count==1,"collapse retains priority and attention count");
            var prior=new Map{{"model","demo-model"},{"effort","ultra"}};
            Check(SupportsQueuedModel(prior),"old model supported");
            owner.Efforts["demo-model"]="ultra";
            InstallModels(new System.Collections.Generic.List<Map>{Packet(new {model="demo-model",supportedReasoningEfforts=new[]{new{reasoningEffort="high"}}})},"demo-model","high",1);
            Check(!SupportsQueuedModel(prior)&&NeedsModelChoice(owner),"vanished effort does not silently change");
            owner.Model="gone";Header();
            Check(NeedsModelChoice(owner)&&!SupportsQueuedModel(new Map{{"model","gone"}}),"vanished model needs confirmation");
            Check(SupportsQueuedModel(new Map())&&owner.Draft=="Don't pass this text","server-managed model and drafts");
            Console.WriteLine("PASS launch isolated, collapse with notices, stale models and effort guards.");
        }
        private void CheckWorkspace(Chat a,Chat b)
        {
            string temp=Path.Combine(Path.GetTempPath(),"deskrewind-"+Guid.NewGuid().ToString("N"));
            string one=Path.Combine(temp,"A 空格 & 设计"),two=Path.Combine(temp,"B");
            string file=Path.Combine(temp,"普通文件.txt");
            string originalA=a.Folder,originalB=b.Folder;
            var launches=new System.Collections.Generic.List<ProcessStartInfo>();
            var button=B("OpenFolder");
            Action click=()=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Action finish=delegate{
                var timer=Stopwatch.StartNew();
                while(openingFolders.Count!=0&&timer.ElapsedMilliseconds<5000){
                    System.Threading.Thread.Sleep(5);
                    Root.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                }
                Check(openingFolders.Count==0&&active!=null,"directory check completion");
            };
            Check(folderLauncher==null,"demo must not start Explorer");
            folderLauncher=launches.Add;
            try{
                Directory.CreateDirectory(one);Directory.CreateDirectory(two);File.WriteAllText(file,"test");
                foreach(string bad in new[]{null,"","relative","C:relative",@"\rooted","shell:Desktop","file:///C:/",
                    "https://example.invalid/",@"\\.\pipe\invalid",@"\\host\share","C:\\folder\"","C:\\dir:stream"})
                    Check(WorkspacePath(bad)==null,"unsafe folder");
                Check(WorkspacePath(@"\\?\"+one)==one&&WorkspacePath(@"C:\")==@"C:\","drive and extended forms");
                B("New").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var fresh=active;
                Check(fresh.New&&fresh.Folder==""&&fresh.ParentFolder==DefaultParent&&TeamKey(fresh)=="single:"+fresh.Id,"instant independent draft");
                Check(fresh.ProposedTitle("first line")=="first line"&&fresh.ProposedTitle("")=="图片对话","blank title");
                Ui<TextBox>("DraftTitle").Text="Test/标题?";
                Check(fresh.HasDraft&&Label(fresh)=="Test/标题?"&&FolderName(fresh.DraftTitle)=="Test_标题_","title and folder");
                Check(FolderName("CON.txt")=="_CON.txt"&&FolderName("..")=="对话","reserved or relative title");
                fresh.ParentFolder=one;ShowDraft(fresh);B("SaveParent").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Select(a);Select(fresh);
                Check(DefaultParent==one&&Ui<TextBox>("DraftTitle").Text=="Test/标题?"&&Directory.GetDirectories(one).Length==0,"default and title survive switch with no writes");
                var first=ReserveFolder(one,fresh.DraftTitle);
                var second=ReserveFolder(one,fresh.DraftTitle);
                Check(second==first+" (2)"&&Directory.Exists(first)&&Directory.Exists(second),"same title never reuses folder");
                Directory.Delete(second);Directory.Delete(first);
                prefs.ChatParent="";
                BindDraft(fresh,two);Check(fresh.Folder==two&&!fresh.Standalone&&fresh.HasDraft,"use existing directory");
                tabs.Remove(fresh);warm.Remove(fresh);
                a.Folder=one;b.Folder=two;Select(a);
                Console.WriteLine("PASS optional folder, title, duplicate-safe creation, defaults and existing directory.");
                Draft.Text="draft";
                Check(button.IsEnabled&&button.ToolTip.ToString().Contains(one),"first path");
                click();Check(openingFolders.Contains(a)&&launches.Count==0,"folder request stays pending until dispatch");
                click();finish();
                Check(launches.Count==1&&launches[0].FileName==one+@"\"&&launches[0].Arguments==""&&
                    launches[0].UseShellExecute&&launches[0].Verb=="open"&&Draft.Text=="draft"&&active==a,"open one folder only");
                click();Select(b);finish();Check(launches.Count==1,"stale folder suppressed");
                b.Live=true;Header();click();finish();
                Check(launches.Count==2&&launches.Last().FileName==two+@"\"&&b.Live,"active running seat");
                b.Live=false;
                ProcessEvent(Packet(new{method="thread/settings/updated",@params=new{threadId=a.Id,threadSettings=new{cwd=two}}}));
                Check(a.Folder==two&&active==b&&button.ToolTip.ToString().Contains(two),"background folder update");
                ProcessEvent(Packet(new{method="thread/settings/updated",@params=new{threadId=b.Id,threadSettings=new{cwd=one}}}));
                Check(button.ToolTip.ToString().Contains(one),"active path update");
                UpdateFolder(b,file);click();finish();UpdateFolder(b,Path.Combine(temp,"gone"));click();finish();
                Check(launches.Count==2&&button.IsEnabled&&Txt("Footer").Text.Contains("找不到"),"file and unavailable folder rejected");
                b.Folder="";Header();Check(!button.IsEnabled,"missing cwd");
                var draft=new Chat("new-fixture","Draft"){Folder=one,Ready=true};
                Select(draft);click();finish();
                Check(launches.Count==3&&launches.Last().FileName==one+@"\"&&draft.New&&!draft.Attached,"unsent seat");
                tabs.Remove(draft);warm.Remove(draft);
                folderLauncher=delegate{throw new InvalidOperationException();};
                Select(a);click();finish();
                Check(button.IsEnabled&&Txt("Footer").Text.Contains("无法打开")&&Draft.Text=="draft","launcher failure and retry");
                Draft.Clear();
                Console.WriteLine("PASS workspace button, path validation, settings events, draft, active turn, switch cancellation and retry. Explorer mocked.");
            }finally{
                folderLauncher=null;a.Folder=originalA;b.Folder=originalB;Select(a);
                if(File.Exists(file))File.Delete(file);
                foreach(string d in new[]{one,two,temp})if(Directory.Exists(d))Directory.Delete(d);
            }
        }
        private void CheckOfficePlayback()
        {
            Check(StateFor(tabs[0])=="idle"&&StateFor(tabs[1])=="wait"&&StateFor(tabs[2])=="busy"&&StateFor(tabs[3])=="done","poses");
            Check(PlaybackInterval(true,true,false)==250&&PlaybackInterval(false,true,false)==0&&
                PlaybackInterval(true,false,false)==0&&PlaybackInterval(true,true,true)==0,"playback gates");
            var work=movingSeats.Single(c=>c.Frames.Length==4);
            var nap=movingSeats.First(c=>c.Frames.Length==2);
            var working=work.Target.Source;var resting=nap.Target.Source;
            var count=rooms.Count;
            AdvanceOffice();
            Check(work.Target.Source!=working&&nap.Target.Source==resting,"four frames per second vs one");
            for(int i=0;i<3;i++)AdvanceOffice();
            Check(work.Target.Source==working&&nap.Target.Source!=resting&&rooms.Count==count,"cached cycle");
            foreach(var clip in movingSeats){
                Check(clip.Frames.All(f=>f.IsFrozen),"frozen animation");
                var pixels=clip.Frames.Select(f=>{var p=new int[f.PixelWidth*f.PixelHeight];f.CopyPixels(p,f.PixelWidth*4,0);return p;}).ToArray();
                Check(pixels.Skip(1).Any(p=>!p.SequenceEqual(pixels[0])),"real pixel changes");
            }
            tabs[2].Live=false;Repaint();Check(PlaybackInterval(true,true,false)==1000,"idle speed");
            tabs[2].Live=true;Repaint();
            Console.WriteLine("PASS office poses, pixel changes, cached cycle, idle rate, minimized and collapsed playback gates.");
        }
        private void CheckCompatibilityRow(CompatibilityReport report,string label,string lamp)
        {
            ShowReport(report);Layout(900,620);
            var caption=Txt("CompatibilityLabel");
            var full=new TextBlock{Text=label,FontFamily=caption.FontFamily,FontSize=caption.FontSize,FontWeight=caption.FontWeight};
            full.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            Check(caption.Text==label&&Ui<Border>("CompatibilityLamp").Background==Paint(lamp),"compatibility row: "+label);
            Check(caption.ActualWidth+1>=full.DesiredSize.Width&&B("CompatibilityRefresh").ActualWidth>20,"clipped status: "+label);
        }
        private void CheckCompatibility()
        {
            var r=new CompatibilityReport{Day="2030-01-01",Studio=Compatibility.Version,Engine="1.9.0-alpha.3",
                Fingerprint="one",SchemaOk=true,SmokeAttempted=true,SmokeOk=true,ReleaseOk=true,PublicCompared=true};
            ReleaseCheck.Feed("<rss><channel><item><title>Codex CLI Release: 1.10.0</title><pubDate>Tue, 15 Dec 2026 00:00:00 GMT</pubDate></item>"+
                "<item><title>Codex app</title><pubDate>Thu, 10 Dec 2026 00:00:00 GMT</pubDate></item></channel></rss>",r);
            Check(ReleaseCheck.PreviewTag("[{\"tag_name\":\"rust-v1.3.0-alpha.2/../test\",\"prerelease\":true,\"draft\":false},{\"tag_name\":\"rust-v1.3.0-alpha.1\",\"prerelease\":true,\"draft\":false}]")=="1.3.0-alpha.1","preview source constrained");
            r.Preview="1.12.0-alpha.6";r.PreviewCompared=true;r.PreviewIssues=new[]{"model/list"};
            Check(r.State==CompatibilityState.Compatible&&r.Details().Contains(r.Preview),"preview changes are informational");
            Check(r.NewRelease&&r.Online&&r.Tested&&r.AppEntry.Contains("2026-12-10"),"official feed and version comparison");
            Check(ReleaseCheck.Newer("1.9.0",r.Engine)&&!ReleaseCheck.Newer("1.8.3",r.Engine)&&
                ReleaseCheck.Tag("rust-v1.0.0/../test")==""&&ReleaseCheck.Tag("rust-v1.9.1")=="1.9.1","version and tag constraints");
            Check(Compatibility.Current(r,"one",r.Day)&&!Compatibility.Current(r,"two",r.Day)&&
                !Compatibility.Current(r,"one","2030-01-02"),"repeat login cache, new engine, next day");
            r.Day=Compatibility.Today;
            CheckCompatibilityRow(r,"兼容正常","#238062");
            r.LastEngine="1.8.0";r.LastEntry="earlier news";r.LastRelease="1.9.0";
            Check(r.News&&r.EngineChange&&r.Details().Contains("1.10.0")&&r.Details().Contains("无须升级"),"version news in report");
            CheckCompatibilityRow(r,"兼容正常","#238062");
            r.FeedOk=false;
            Check(r.Tested&&!Compatibility.Current(r,"one",r.Day),"partial internet stays retryable");
            CheckCompatibilityRow(r,"检查未完成","#878C90");
            r.FeedOk=true;r.PublicIssues=new[]{"project/read"};
            CheckCompatibilityRow(r,"需要复核","#BE851E");
            var fake=Packet(new{Start=new{properties=new{cwd=new{type="string"}},required=new[]{"cwd","newKey"}}});
            var drift=new System.Collections.Generic.SortedSet<string>();
            ProtocolCheck.Fields(fake,"Start +cwd projectId",drift,true);
            Check(drift.Count==2&&drift.Contains("Start.projectId")&&drift.Any(x=>x.Contains("newKey")),"missing field and newly required parameter");
            r.LocalIssues=drift.ToArray();
            Check(!r.Tested&&r.Details().Contains("Start.projectId"),"local break takes priority");
            CheckCompatibilityRow(r,"兼容异常","#B14130");
            r.LocalIssues=new string[0];r.PublicIssues=new string[0];
            try{
                L.English=true;
                var en=new Studio(true);
                en.CheckCompatibilityRow(r,"Compatible","#238062");
                Check(en.compatibilityDetails.Contains("1.10.0")&&en.compatibilityDetails.Contains("DeskRewind update"),"CLI news retained in English details");
                r.SmokeOk=false;r.PublicCompared=false;
                en.CheckCompatibilityRow(r,"Compatibility issue","#B14130");
                r.SmokeAttempted=false;
                en.CheckCompatibilityRow(r,"Check incomplete","#878C90");
                Check(en.compatibilityDetails.Contains("Not run"),"unavailable test must not report failure");
                r.SmokeAttempted=r.SmokeOk=r.PublicCompared=true;
                r.PublicIssues=new[]{"thread/list"};
                en.CheckCompatibilityRow(r,"Review needed","#BE851E");
                r.Studio="0.5.0";
                en.CheckCompatibilityRow(r,"Check pending","#878C90");
            }finally{L.English=false;}
            bool rejected=false;
            try{ReleaseCheck.Feed("<!DOCTYPE rss [<!ENTITY test 'untrusted'>]><rss/>",r);}catch(System.Xml.XmlException){rejected=true;}
            Check(rejected,"reject DTDs");
            ShowSampleCompatibility();
            Console.WriteLine("PASS compatibility labels, lamp colors, bilingual layout, release news, public and local drift, daily cache, pending and incomplete checks.");
        }
        private void CheckDashboard(Chat a,Chat b)
        {
            Console.WriteLine("Dial steps={0} current={1} enabled={2} size={3}x{4}",dial.Count,dial.Value,dial.IsEnabled,dial.ActualWidth,dial.ActualHeight);
            Check(dial.Count==7&&dial.Value==3&&dial.IsEnabled&&Math.Abs(dial.ActualWidth-58)<1&&Math.Abs(dial.ActualHeight-54)<1,"initial dial geometry and config");
            Check(dial.IndexFor(new Point(29,3))==3&&dial.IndexFor(new Point(11,46))==0&&dial.IndexFor(new Point(47,46))==6,"dial angles");
            var lamp=Ui<Border>("EffortLamp");
            var panel=Ui<Border>("EffortPanel");
            var warning=Ui<Border>("EffortWarning");
            var edge=Ui<Border>("EffortOutline");
            var painted=new System.Collections.Generic.HashSet<string>();
            foreach(var choice in levels.ToArray()){
                int step=Array.IndexOf(levels,choice);
                dial.SetIndex(step);Layout(910,635);
                Check(dial.Value==step&&painted.Add(dial.Accent.ToString())&&dial.Accent==lamp.Background,"distinct scale and lamp accents");
                Check(TurnInput(a,"test").S("effort")==choice,"visible level = outgoing effort");
                Check(B("Submit").Content.ToString().Contains(EffortName(choice))==(step>=5),"send warning follows effort");
                Check(panel.Background.ToString()=="#FFD6D7D4"&&B("EffortChoice").Background.ToString()=="#FFDBDCD9","neutral panel and selector");
                Check(B("Submit").Background==lamp.Background&&B("Submit").ToolTip.ToString().Contains(EffortName(choice)),"send follows the dial");
                Check(B("Enqueue").Background.ToString()=="#FFEAEAE7","queue stays pale");
                Check((warning.Visibility==Visibility.Visible)==(step>=5)&&!warning.IsHitTestVisible&&!edge.IsHitTestVisible,"no blocking warning");
                Check(edge.BorderBrush==(step>=5?lamp.Background:null),"only expensive levels outline the composer");
                if(step>=5)Check(warning.ActualWidth>100&&Txt("EffortWarningText").Text.Contains(EffortName(choice)+"档可能消耗更多额度"),"visible narrow-window quota warning");
                Check((lamp.ToolTip!=null)==(step>=5),"high effort tooltip");
                Check(B("Submit").ActualWidth>=75&&B("Models").ActualWidth>86,"narrow controls");
                Check(System.Windows.Automation.AutomationProperties.GetName(dial).Contains((step+1)+"/7"),"position announced");
            }
            ChangeEffort(a,configured,"");
            Check(dial.Value==3&&lamp.Background==Paint("#716287")&&SignalLevel(new[]{"high","max"},"max")==0&&SignalLevel(new[]{"high","persistent"},"persistent")==2,"ordinary signal");
            dial.SetIndex(5);Check(lamp.Background==Paint("#956720"),"amber ultra");
            var before=TurnInput(a,"test");
            Check(before.S("effort")=="ultra"&&TurnInput(b,"test").S("effort")=="xhigh","effort crossed seats");
            Select(b);Check(dial.Value==3&&lamp.Background==Paint("#716287")&&B("Submit").Background==lamp.Background&&!B("Submit").Content.ToString().Contains("极致"),"other seat");
            Select(a);Check(dial.Value==5&&B("Submit").Background==Paint("#956720"),"effort restore");
            a.Live=true;Header();dial.SetIndex(6);Check(lamp.Background==Paint("#A05242"),"terracotta persistent");
            Check(Txt("EffortWarningText").Text.StartsWith("下轮")&&edge.BorderBrush==lamp.Background,"steering only changes next effort");
            Check(before.S("effort")=="ultra"&&TurnInput(a,"test").S("effort")=="persistent"&&Txt("EffortTitle").Text=="下轮强度","live effort");
            Check(!B("Submit").Content.ToString().Contains("持续")&&B("Submit").Background==lamp.Background&&B("Submit").ToolTip.ToString().Contains("下轮"),"steer explains the next-turn color");
            a.Live=false;Header();Check(B("Submit").Content.ToString().Contains("持续"),"warning returns when idle");
            a.Sending=true;Header();dial.SetIndex(0);Check(dial.Value==6,"sending");
            a.Sending=false;a.Model="other";
            available.Add(Packet(new{model="other",defaultReasoningEffort="low",
                supportedReasoningEfforts=new[]{new{reasoningEffort="low"},new{reasoningEffort="high"}}}));
            Header();Check(dial.Count==2&&dial.Value==0&&dial.Accent==Paint("#496F72"),"model levels");
            dial.SetIndex(1);Check(TurnInput(a,"test").S("effort")=="high","second model choice");
            a.Model="unlisted";Header();Check(dial.Value==-1&&!dial.IsEnabled&&B("Submit").Background==Paint("#555C6A")&&panel.Background.ToString()=="#FFD6D7D4","unknown effort stays neutral");
            Check(warning.Visibility==Visibility.Collapsed&&edge.BorderBrush==null,"no stale effort alert");
            a.Model="";Header();Check(dial.Value==6,"model restore");
            Console.WriteLine("PASS seven dial, lamp and Send colors, pale Queue, high-effort labels, steering, switching and unknown model.");
            ChangeEffort(a,configured,"");Check(dial.Value==3,"reset effort");
            var rows=Ui<StackPanel>("QuotaRows");
            Check(rows.Children.OfType<Grid>().Count()==2&&quotaInfo.Contains("76%")&&quotaInfo.Contains("58%"),"sample quota");
            ApplyQuota(Packet(new{rateLimitsByLimitId=new{codex=new{primary=new{usedPercent=143,windowDurationMins=10080},
                credits=new{balance="12.5"},ordinaryUsageAllowed=false},other=new{secondary=new{usedPercent=-1}}}}),DateTimeOffset.Now);
            Check(rows.Children.OfType<Grid>().Count()==1&&quotaInfo.Contains("7 天    剩余 0%")&&quotaInfo.Contains("12.5")&&
                quotaInfo.Contains("受限")&&quotaInfo.Contains("100%")&&!quotaInfo.Contains("重置"),"single quota/credits/bounds");
            ApplyQuota(Packet(new{rateLimits=new{primary=new{windowDurationMins=300}}}),DateTimeOffset.Now);
            Check(rows.Children.OfType<Grid>().Count()==0&&quotaInfo=="","no invented quota");
            ClearQuota("未连接");
            foreach(int width in new[]{910,1800,1290}){
                Layout(width,width==910?635:843);
                Check(B("OpenFolder").ActualWidth>=94&&Txt("Headline").ActualWidth>=120,"folder and title at each width");
                var room=Ui<System.Windows.Controls.Primitives.UniformGrid>("Room");
                var labels=Ui<System.Windows.Controls.Primitives.UniformGrid>("Tabs");
                Check(room.Children.Count==5&&room.IsEnabled&&room.ActualWidth>0,"office visible");
                int i=0;
                foreach(Button seat in room.Children){
                    var frame=(Grid)((Border)seat.Content).Child;
                    var art=(Image)frame.Children[0];
                    var src=(System.Windows.Media.Imaging.BitmapSource)art.Source;
                    var label=(Button)labels.Children[i++];
                    Check(Math.Abs(seat.ActualWidth-label.ActualWidth)<2&&seat.Margin.Left+seat.Margin.Right>=9&&
                        Math.Abs(seat.TranslatePoint(new Point(),Root).X-label.TranslatePoint(new Point(),Root).X)<2,"office partitions");
                    Check(art.Stretch==System.Windows.Media.Stretch.UniformToFill&&src.PixelHeight==66&&
                        Math.Abs(src.PixelWidth*120.0/66-frame.ActualWidth)<4&&frame.ActualHeight==120,"unstretched seat");
                }
                Check(dial.TranslatePoint(new Point(58,0),Root).X<Draft.TranslatePoint(new Point(),Root).X,"dial position");
            }
            var buttons=Ui<System.Windows.Controls.Primitives.UniformGrid>("Room");
            ((Button)buttons.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(active==b,"second office click");Select(a);
            Select(recent[5]);Layout(910,635);
            Check(buttons.Children.Count==6&&buttons.Children.OfType<Button>().All(cell=>cell.ActualWidth>90),"six offices at minimum width");
            tabs.Remove(recent[5]);Select(a);Layout(1290,843);
            Console.WriteLine("PASS dial, outgoing efforts, quota windows, office partitions at three widths and seat click.");
        }
        internal void Exercise()
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(
                new System.Windows.Threading.DispatcherSynchronizationContext(Root.Dispatcher));
            Sample();Layout(1290,843);
            var a=active;var b=tabs[1];
            CheckOfficePlayback();CheckWorkLog();
            CheckProjects();CheckWorkspace(a,b);CheckPaste();CheckQueue();
            CheckCompatibility();CheckDashboard(a,b);available.Clear();
            configured="unavailable";
            available.Add(Packet(new {model="fixture",isDefault=true,defaultReasoningEffort="low"}));
            Header();
            Check(MissingModel&&B("Models").Content.ToString().Contains("请选择"),"missing model warning");
            a.Model="fixture";
            Check(TurnInput(a,"test").S("model")=="fixture"&&TurnInput(a,"test").S("effort")=="low","per-turn model override");
            Check(!TurnInput(b,"test").ContainsKey("model")&&!TurnInput(b,"test").ContainsKey("effort"),"model setting crossed tab boundary");
            configured="local-model";configuredEffort="high";a.Model="";
            available.Add(Packet(new {model="local-model",defaultReasoningEffort="low",supportedReasoningEfforts=new[]{new {reasoningEffort="high"}}}));
            Header();
            Check(!MissingModel&&B("Models").Content.ToString().Contains(configured)&&TurnInput(a,"test").S("model")==configured&&
                TurnInput(a,"test").S("effort")=="high","restore configured model and effort after a previous alternative");
            configured="";configuredEffort="";available.Clear();
            a.View=new Transcript();
            for(int n=0;n<250;n++)a.View.Append("message"+n,"assistant","示例消息  "+n);
            Select(a);a.View.Restore("v1|11.5|message140");Layout(1290,843);
            string anchor=a.View.Anchor();
            Check(anchor!="end","missing reading anchor");
            Draft.Text="draft A";
            b.Attached=true;b.Live=true;b.Turn="b-turn";b.Notice="";
            var denied=new{type="mcpToolCall",id="chrome-offline",server="cua_repl",tool="js",status="failed",
                result=new{content=new[]{new{type="text",text=HostError}}}};
            var noBrowser=new{type="mcpToolCall",id="chrome-empty",server="cua_repl",tool="js",status="completed",
                result=new{content=new[]{new{type="text",text="{\"browsers\":[],\"errors\":[\"Browsers: Error: "+HostError+"\"]}"}}}};
            var chromeInventory=Packet(new{type="mcpToolCall",server="cua_repl",tool="js",status="completed",
                result=new{content=new[]{new{type="text",text="{\"browsers\":[{\"id\":\"chrome\"}]}"}}}});
            Check(ChromeAvailable(chromeInventory)&&!ChromeAvailable(Packet(noBrowser))&&!ChromeAvailable(Packet(denied)),"Chrome inventory, failure and plugin are separate");
            Check(BrowserHostFailed(Packet(noBrowser))&&!BrowserHostFailed(Packet(new{type="agentMessage",text=HostError})),
                "browser inventory and untrusted text");
            Check(!BrowserHostFailed(Packet(new{type="mcpToolCall",server="cua_repl",tool="js",status="completed",
                result=new{content=new[]{new{type="text",text=HostError}}}})),"page content is not a host error");
            ProcessEvent(Packet(new{method="item/completed",@params=new{threadId=b.Id,turnId=b.Turn,item=denied}}));
            Check(b.BrowserHostMissing&&!a.BrowserHostMissing&&b.View.ContainsKey("chrome-offline")&&active==a&&
                !B("Chrome").Content.ToString().Contains("!"),"browser hint routed to seat");
            Console.WriteLine("PASS browser host diagnostics, user text ignored and failure isolated by thread.");
            ProcessEvent(Packet(new {method="item/agentMessage/delta",@params=new {threadId=b.Id,turnId=b.Turn,itemId="delta",delta="hello 你好"}}));
            Check(SteerInput(b,"more").S("expectedTurnId")==b.Turn&&!SteerInput(b,"more").ContainsKey("model"),"target active turn");
            Check(b.View.ContainsKey("delta")&&!a.View.ContainsKey("delta"),"cross-thread response");
            ProcessEvent(Packet(new {method="item/agentMessage/delta",@params=new {threadId=b.Id,turnId="stale",itemId="late",delta="no"}}));
            Check(!b.View.ContainsKey("late"),"ignored stale data");
            ProcessEvent(Packet(new {id="ticket",method="item/tool/requestUserInput",@params=new {threadId=b.Id,turnId=b.Turn,questions=new object[0]}}));
            Check(active==a&&b.Prompts.Count==1&&Ui<WrapPanel>("Inbox").Children.Count==1&&Draft.Text=="draft A","request stole focus");
            ProcessEvent(Packet(new {method="serverRequest/resolved",@params=new {threadId=b.Id,requestId="ticket"}}));
            Check(b.Prompts.Count==0,"resolved ticket");
            ProcessEvent(Packet(new {method="turn/completed",@params=new {threadId=b.Id,turn=new {id=b.Turn,status="completed"}}}));
            Check(active==a&&!b.Live&&b.Completed&&StateFor(b)=="done"&&b.Notice!=""&&Draft.Text=="draft A","completion stole focus");
            var alert=Ui<WrapPanel>("Inbox").Children.OfType<Button>().Single();
            alert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(active==b&&a.Draft=="draft A"&&Draft.Text==""&&b.Notice=="","alert click changed another view");
            Check(B("Chrome").Content.ToString().Contains("!"),"browser hint shown when returning to owner");
            Draft.Text="draft B";
            Select(a);Layout(1290,843);
            Check(a.View.Anchor()==anchor&&Draft.Text=="draft A"&&b.Draft=="draft B","switch lost position");
            var clock=Stopwatch.StartNew();
            for(int n=0;n<30;n++){Select(n%2==0?b:a);Layout(1290,843);}
            clock.Stop();
            Check(a.View.Anchor()==anchor&&a.View.ContainsKey("message140"),"many switches");
            Console.WriteLine("PASS 30 cached synthetic WPF switches including layout. Mean {0:F2} ms. No model or foreground.",clock.Elapsed.TotalMilliseconds/30);
            Layout(910,635);Layout(1480,935);Check(a.View.Anchor()==anchor,"resize position");
            var state=new ViewState{ChatParent=@"D:\example"};state.Independent[a.Id]=true;state.Anchors[a.Id]=anchor;state.Tabs.Add(a.Id);state.Colors[a.Id]=2;
            string scratch=Path.Combine(Path.GetTempPath(),"deskrewind-state-"+Guid.NewGuid().ToString("N")+".dat");
            try{
                state.Highlights[a.Id]=true;
                state.Save(scratch);state.Save(scratch);
                var copy=ViewState.Load(scratch);
                Check(copy.Highlights.ContainsKey(a.Id),"progress star saved");
                Check(copy.ChatParent==state.ChatParent&&copy.Independent.ContainsKey(a.Id),"default saved");
                Check(copy.Anchors[a.Id]==anchor&&copy.Tabs.Single()==a.Id&&copy.Colors[a.Id]==2,"saved position");
            }finally{if(File.Exists(scratch))File.Delete(scratch);}
            Console.WriteLine("PASS drafts, request/response routing, click-to-return, stream isolation, encrypted view state, resize.");
        }

        // Optional catalog-only probe. Does not read, resume or create threads.
        internal void VerifyPicker()
        {
            var frame=new System.Windows.Threading.DispatcherFrame();
            bool ok=false;
            Root.Dispatcher.BeginInvoke(new Action(async delegate{
                try{
                    var exe=Pipe.FindExecutable();
                    pipe=new Pipe(exe,Environment.CurrentDirectory);
                    await Api.Begin(pipe);
                    Sample();
                    ModelInfo(pipe);
                    for(int n=0;checkingModels&&n<400;n++)await System.Threading.Tasks.Task.Delay(100);
                    Check(!checkingModels&&available.Count>0,"catalog");
                    var payload=TurnInput(active,"local fixture");
                    Console.WriteLine("PASS desktop={0}, choices={1}, missing={2}, picker shows configured={3}, draft model matches={4}, effort matches={5}",
                        exe.EndsWith(@"\app\resources\codex.exe"),available.Count,MissingModel,
                        B("Models").Content.ToString().Contains(configured),payload.S("model")==configured,
                        payload.S("effort")==configuredEffort);
                    var auth=await pipe.Call("account/read",new{refreshToken=false});
                    StartQuota(pipe,auth.M("account").S("type"));
                    for(int n=0;readingQuota&&n<180;n++)await System.Threading.Tasks.Task.Delay(100);
                    Check(!readingQuota&&quotaStamp!=""&&B("QuotaRefresh").IsEnabled,"account quota refresh");
                    var count=Ui<StackPanel>("QuotaRows").Children.OfType<Grid>().Count();
                    Console.WriteLine("Quota windows={0}, local time={1}, supported dial levels={2}",count,quotaStamp,dial.Count);
                    foreach(var line in quotaInfo.Split('\n').Where(s=>s.Contains("    剩余 ")))Console.WriteLine(line);
                    for(int i=0;i<levels.Length;i++){
                        dial.SetIndex(i);Check(TurnInput(active,"unsent").S("effort")==levels[i],"unsent effort");
                    }
                    Console.WriteLine("PASS all supported efforts in unsent payloads.");
                    ClearQuota("done");
                    ok=true;
                }finally{shutting=true;if(pipe!=null)pipe.Dispose();frame.Continue=false;}
            }));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            Check(ok,"catalog probe");
        }

        // Optional local desktop check. Only the selected thread is read. Never
        // resume, request model output, write user preferences or print identifiers.
        internal void VerifyRead(string thread)
        {
            Guid valid;if(!Guid.TryParse(thread,out valid))throw new ArgumentException("Set a specific local conversation UUID");
            var frame=new System.Windows.Threading.DispatcherFrame();
            bool ok=false;
            Root.Dispatcher.BeginInvoke(new Action(async delegate{
                try{
                    await Connect();
                    Check(connected&&recent.Count>0&&settings==null,"private read probe");
                    if(!catalog.ContainsKey(thread))await RecoverTab(pipe,thread);
                    var t=catalog[thread];
                    Select(t);await Read(t,false);
                    Check(t.Ready&&active==t&&!t.Attached&&!t.Sending,"read without resume");
                    var lines=Json.Turns(await Api.History(pipe,thread,null,2)).SelectMany(turn=>turn.Items).ToList();
                    Check(lines.Count>0&&lines.Any(l=>t.View.ContainsKey(l.Item1)),"stable history ids");
                    for(int n=0;checkingModels&&n<80;n++)await System.Threading.Tasks.Task.Delay(100);
                    Check(!checkingModels&&available.Count>0,"model catalog");
                    var simulated=TurnInput(t,"unsent probe");
                    Console.WriteLine("Model catalog size={0}, selection required={1}, configured model in picker={2}, unsent payload matches config={3}, effort matches={4}",
                        available.Count,MissingModel,B("Models").Content.ToString().Contains(configured),simulated.S("model")==configured,simulated.S("effort")==configuredEffort);
                    Layout(1190,840);
                    Console.WriteLine("PASS WPF startup, live connection, read-only history, matching item ids. Signed in={0}, list rows={1}, recent entries={2}, older page={3}",
                        loggedIn,recent.Count,lines.Count,t.More!="");
                    ok=true;
                }catch(Exception e){Console.Error.WriteLine("Probe step failed: "+e.GetType().Name);}
                finally{shutting=true;if(pipe!=null)pipe.Dispose();frame.Continue=false;}
            }));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            Check(ok,"startup probe");
        }
    }
    internal static class StudioTests
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try{
                if(args.Length==2&&args[0].StartsWith("--render-")&&args[0].EndsWith("-en")){
                    L.English=true;args[0]=args[0].Substring(0,args[0].Length-3);
                }
                if(args.Length==2&&args[0]=="--render-switch"){new Studio(true).RenderSwitch(args[1]);return 0;}
                if(args.Length==2&&args[0]=="--render-signals"){new Studio(true).RenderTaskSignals(args[1]);return 0;}
                if(args.Length==2&&args[0]=="--render-files"){new Studio(true).RenderFiles(args[1]);return 0;}
                if(args.Length==2&&args[0]=="--render-project"){new Studio(true).RenderDraftProject(args[1]);return 0;}
                if(args.Length==2&&(args[0]=="--render-progress"||args[0]=="--render-wall")){
                    new Studio(true).RenderProgressFixture(args[1],args[0]=="--render-wall");return 0;
                }
                if(args.Length==2&&args[0]=="--render-exit"){new Studio(true).RenderExitFixture(args[1]);return 0;}
                if(args.Length==1&&args[0]=="--cloud-check"){new Studio(true).CheckCloudCache(false);return 0;}
                if(args.Length==1&&args[0]=="--cloud-link"){new Studio(true).CheckCloudCache(true);return 0;}
                if(args.Length==2&&args[0]=="--render-cloud"){new Studio(true).RenderCloudList(args[1]);return 0;}
                if(args.Length==1&&args[0]=="--projects-probe"){new Studio(true).VerifyProjects();return 0;}
                if(args.Length==1&&args[0]=="--catalog-probe"){new Studio(true).VerifyPicker();return 0;}
                if(args.Length==1&&args[0]=="--read-probe"){
                    new Studio(true).VerifyRead(Environment.GetEnvironmentVariable("DESKREWIND_TEST_THREAD"));return 0;
                }
                if(args.Length==1&&args[0]=="--bench"){new Studio(true).CheckSwitchSpeed();return 0;}
                if(args.Length==1&&args[0]=="--skydive-probe"){bool resolved=SkydiveApp.Resolve(false);Console.WriteLine("Skydive entry resolved={0}. No activation.",resolved);return resolved?0:1;}
                if(args.Length!=0)return 2;
                CloudReaderTests.Run();
                CloudDecoderTests.Run();
                new Studio(true).CheckCloudUpdates();
                new Studio(true).CheckLocalUpdates();
                new Studio(true).CheckRefreshAndLaunch();
                new Studio(true).CheckLanguages();
                ReadingTests.Run();
                Console.WriteLine("PASS virtualized reading tests.");
                new Studio(true).CheckExitReview();
                new Studio(true).CheckProgress();
                new Studio(true).CheckFocus();
                new Studio(true).CheckWall();
                new Studio(true).Exercise();return 0;
            }catch(Exception e){
                if(args.Length==0)Console.Error.WriteLine(e);
                else Console.Error.WriteLine("Probe failed: "+e.GetType().Name);
                return 1;
            }
        }
    }
}
