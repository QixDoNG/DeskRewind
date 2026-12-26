using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void SetupProgressFixture()
        {
            Check(preview,"progress tests are offline");
            Sample();
            var work=tabs[2];work.Attached=true;work.Turn="demo-plan";
            ProcessEvent(Packet(new{method="turn/started",@params=new{threadId=work.Id,turn=new{id=work.Turn}}}));
            ProcessEvent(Packet(new{method="turn/plan/updated",@params=new{threadId=work.Id,turnId=work.Turn,plan=new[]{
                new{step="导出两版窗灯动画",status="completed"},
                new{step="对比灯光亮起的快慢，检查远景的节奏",status="inProgress"},
                new{step="在小尺寸预览中复查闪烁",status="pending"}}}}));
            tabs[0].LastResult="已确定黄昏色板，下一稿用冷色城墙衬托暖色窗灯。";
            tabs[0].LastTurnStatus="completed";
            tabs[3].LastResult="桥和街灯已放进场景，生成了夜景预览。";
            prefs.Highlights[work.Id]=true;prefs.Highlights[tabs[3].Id]=true;
            for(int i=0;i<recent.Count;i++)recent[i].Updated=new DateTimeOffset(2026,12,20,10,45-5*i,0,TimeSpan.FromHours(11)).ToUnixTimeSeconds();
            B("ProgressButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            B("ProgressMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ToggleProgressDetail(work);
        }
        private void SeedFocus()
        {
            focusDay=new DateTime(2026,12,20);
            Action<string,string,string,int,int?> add=(name,progress,next,days,due)=>{
                var note=new FocusNote().Edit(name,progress,next,due.HasValue?focusDay.AddDays(due.Value):(DateTime?)null,
                    false,focusDay.AddDays(-days));
                SaveFocus("p:"+name,note);
            };
            add(L.T("城堡手记","Castle Studies"),L.T("黄昏的配色已经定了，窗灯做了快慢两版。","Dusk palette locked in. Two window animations are ready to compare."),L.T("把两版放到手机上看，选一版灯光节奏。","Watch both on a phone and pick the better rhythm."),3,0);
            add(L.T("小镇日记","Town Stories"),L.T("画完了桥和街灯，还差开场那一段。","The bridge and streetlights are done. The opening still needs a voice."),L.T("给第一幕写两句旁白。","Write two lines of narration for the opening scene."),1,1);
            add(L.T("夜航","Night Flight"),L.T("选好了两张星图做封面候选。","I’ve narrowed the cover down to two star charts."),L.T("找印厂确认深蓝色的打样效果。","Check the navy blue on a print proof."),6,4);
            var preferred=notes[L.T("p:城堡手记","p:Castle Studies")].Copy();preferred.Priority=true;SaveFocus(L.T("p:城堡手记","p:Castle Studies"),preferred);
            DrawFocus();
        }

        internal void CheckFocus()
        {
            Sample();
            Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var list=Ui<StackPanel>("FocusList");
            var first=active;
            prefs.Highlights[first.Id]=true;
            click(B("ProgressButton"));Layout(900,620);
            Check(progressOpen&&!showActivity&&notes.Count==0&&progressRows.Count==0&&list.Children.Count==5&&
                !indexingProgress&&treeHeads[TeamKey(first)].ContextMenu!=null,"existing projects only, no chat import");
            click(B("ChooseProject"));Ui<TextBox>("FocusSearch").Text="城堡";
            Check(pickingFocus&&list.Children.Count==1,"project picker search");
            click(B("ChooseProject"));
            SeedFocus();Layout(900,620);
            Check(list.Children.Count==5&&((Border)list.Children[0]).Tag.Equals(TeamKey(first))&&
                Txt("FocusBadge").Text=="待推进 1"&&Txt("FocusBadge").ActualWidth>30,"default projects, due order and badge");
            string key=TeamKey(first);
            var old=notes[key];
            int closed=0;
            Func<FocusEditor> build=()=>new FocusEditor(old.Name,notes[key],true,focusDay,n=>SaveFocus(key,n),()=>closed++);
            var editor=build();
            editor.Progress.Text="Discard";click(editor.Cancel);
            Check(notes[key]==old&&closed==1,"cancel keeps the original");
            editor=build();click(editor.Tomorrow);editor.Next.Text="Review";click(editor.Save);
            Check(notes[key].Priority&&notes[key].Next=="Review"&&notes[key].Advanced==old.Advanced&&!notes[key].Ready(focusDay)&&
                notes[key].Ready(focusDay.AddDays(1))&&Txt("FocusBadge").Visibility==Visibility.Collapsed,"changing next or snoozing never advances project");
            editor=build();editor.Progress.Text="Tested on phone";click(editor.Clear);click(editor.Save);
            Check(notes[key].Advanced==FocusNote.Day(focusDay)&&notes[key].Due=="","manual update and clear reminder");
            editor=build();click(editor.Pause);DrawFocus();
            Check(notes[key].Paused&&list.Children.Count==4,"pause preserves notes and hides project");
            click(build().Save);DrawFocus();
            Check(!notes[key].Paused&&list.Children.Count==5&&notes[key].Next=="Review","resume project");
            var unchanged=notes[key];
            first.EndProgress(Packet(new{id="other-turn",status="completed"}));
            Repaint();Layout(900,620);
            Check(notes[key]==unchanged&&list.Children.Count==5&&active==first,"turn completion leaves human progress unchanged");
            ShowActivity(key,old.Name);
            Check(progressRows.Count==3&&progressRows.Keys.All(t=>TeamKey(t)==key),"project conversations scoped by id");
            click(B("ProgressMode"));Check(!showActivity&&active==first,"return to human tracker");
            string account=Path.Combine(Path.GetTempPath(),"deskrewind-focus-"+Guid.NewGuid().ToString("N"));
            string path=account+".focus";
            try{
                LoadFocus(account);
                Check(SaveFocus(key,unchanged)&&File.Exists(path),"save to own file");
                LoadFocus(account+"-other");Check(notes.Count==0,"account isolation");
                LoadFocus(account);Check(notes[key].Progress=="Tested on phone"&&notes[key].Next=="Review","restart");
                File.WriteAllText(path,"damaged");LoadFocus(account);
                Check(focusLocked&&!SaveFocus(key,old)&&File.ReadAllText(path)=="damaged","never overwrite unreadable records");
            }finally{if(File.Exists(path))File.Delete(path);}
            CloseProgress();
            Console.WriteLine("PASS project selection, reminder dates, editing, pause, resume, scoped chats, DPAPI and corrupt record protection.");
        }
        private static Award DemoAward(int i,string project,string title,string detail,string day)
        {
            string thumbnail="";
            if(i!=2){
                var pixels=StudioArt.SeatPixels(138,i%5,System.Drawing.Color.FromArgb(20,115,140),true,false,
                    new[]{"art","media","writing","code","research"}[i%5],"idle",0);
                var image=BitmapSource.Create(138,StudioArt.SeatHeight,96,96,PixelFormats.Bgr32,null,pixels,138*4);
                thumbnail=Award.Preview(new TransformedBitmap(image,new ScaleTransform(3,3)));
            }
            return new Award{Id="test-"+i,Key="p:"+project,Project=project,Title=title,Detail=detail,Day=day,Thumb=thumbnail};
        }
        private void SeedWall()
        {
            string day=FocusNote.Day(focusDay);
            string yesterday=FocusNote.Day(focusDay.AddDays(-1));
            StoreAward(DemoAward(3,L.T("小镇日记","Town Stories"),L.T("夜班工作室","After hours"),L.T("街灯亮起后，留一扇窗给夜班编辑。","One window stays lit for the night editor."),yesterday),false);
            StoreAward(DemoAward(4,L.T("夜航","Night Flight"),L.T("夜空的第一版","First night sky study"),L.T("把主星的位置调高了一格。","Moved the brightest star up one pixel."),yesterday),false);
            StoreAward(DemoAward(2,L.T("小镇日记","Town Stories"),L.T("开场旁白定稿","Opening lines"),L.T("读过三次，留下了最短的那一版。","After three readings, the shortest version won."),day),false);
            StoreAward(DemoAward(1,L.T("夜航","Night Flight"),L.T("第一段配乐","First music cue"),L.T("试了两版节奏，给片尾多留了两秒。","Gave the ending two more seconds."),day),false);
            var cover=DemoAward(0,L.T("城堡手记","Castle Studies"),L.T("窗边的画室","The window seat"),L.T("确定了黄昏的色板，完成第一间像素画室。","Finished my first pixel art studio at dusk."),day);
            cover.Cover=true;StoreAward(cover,false);
            ShowFocus(false,true);
        }
        internal void CheckWall()
        {
            Sample();ToggleProgress();SeedFocus();
            string account=Path.Combine(Path.GetTempPath(),"deskrewind-awards-"+Guid.NewGuid().ToString("N"));
            string file=account+".png";
            try{
                LoadFocus(account);var original=TeamKey(active);var list=Ui<StackPanel>("FocusList");
                Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Layout(900,620);
                var last=(Border)list.Children[4];string key=(string)last.Tag;
                click(Elements<Button>(last).First(b=>Equals(b.Content,"☆")));
                Check(notes[key].Priority&&((Border)list.Children[0]).Tag.Equals(key),"prioritize initial project");
                click(B("PriorityOnly"));Check(list.Children.Count==1,"priority filter");click(B("PriorityOnly"));
                var old=notes[key];SetFocusFlag(key,old,false);
                LoadFocus(account);
                Check(ProjectNotes()[key].Paused&&list.Children.Count==4&&projects.Items.Count==5,"hide survives restart, official index intact");
                SetFocusFlag(key,notes[key],false);
                Check(list.Children.Count==5&&notes[key].Priority&&notes[key].Advanced=="","restore priority without fake progress");
                click(B("WallButton"));Check(showWall&&awards.Count==0,"no invented awards");
                SeedWall();Layout(900,620);
                Check(awards.Count==5&&WallOrder().First().Cover&&Elements<Border>(list).Count(b=>b.Tag is string)==5,"gallery rendered at minimum width");
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(Trophy()));
                using(var output=File.Open(file,FileMode.CreateNew,FileAccess.Write))encoder.Save(output);
                var item=WallOrder().Skip(1).First().Copy();item.Thumb=Award.ReadImage(file);
                item.File=file;item.Cover=true;item.Title="One <tag> & two";item.Detail="Review";
                Check(item.Picture()!=null&&StoreAward(item,false)&&awards.Count(a=>a.Cover)==1,"preview and unique cover");
                File.Delete(file);
                SetFocusFlag(original,ProjectNotes()[original],false);
                LoadFocus(account);ReadWall();
                Check(awards.Count==5&&WallOrder().First().Picture()!=null&&awards.Any(a=>a.Key==original),"art survives project removal and original file move");
                var html=DayPage(item.Day);
                Check(html.Contains("One &lt;tag&gt; &amp; two")&&!html.Contains("夜班工作室")&&!html.Contains(file)&&
                    html.Contains("data:image/jpeg;base64,")&&html.Contains("3 项成就"),"day export scope, escaping, no paths");
                Check(StoreAward(item,true)&&awards.Count==4,"delete single award");
                LoadFocus(account+"-other");ReadWall();Check(awards.Count==0,"account boundaries");
                File.WriteAllText(account+".wall","damaged");LoadFocus(account);ReadWall();
                Check(wallLocked&&!StoreAward(item,false)&&File.ReadAllText(account+".wall")=="damaged","corrupt wall protected");
            }finally{
                foreach(string path in new[]{file,account+".wall",account+".focus"})if(File.Exists(path))File.Delete(path);
            }
            CloseProgress();
            Console.WriteLine("PASS default projects, priority, removal, restoration, gallery, file snapshots, day export, wall and account isolation.");
        }
        internal void RenderProgressFixture(string path,bool wall)
        {
            Sample();ToggleProgress();SeedFocus();
            if(wall)SeedWall();
            const int w=1290,h=843;
            Layout(w,h);Layout(w,h);
            if(wall)Check(Elements<Border>(Ui<StackPanel>("FocusList")).Count(b=>b.Tag is string&&b.ActualHeight>100)==5,
                "rendered wall must show the initial cards without a click");
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(Root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Open(path,FileMode.CreateNew,FileAccess.Write))encoder.Save(file);
        }

        private void SetupTaskSignals()
        {
            Sample();
            tabs.Add(recent[5]);
            foreach(var seat in tabs.ToArray()){
                seat.Live=seat.Attached=true;seat.Notice="";seat.Turn="turn-"+seat.Id;
                ProcessEvent(Packet(new{method="turn/started",@params=new{threadId=seat.Id,turn=new{id=seat.Turn}}}));
            }
            var a=tabs[0];var b=tabs[1];var c=tabs[2];var d=tabs[3];var e=tabs[4];var f=tabs[5];
            ProcessEvent(Packet(new{method="item/started",@params=new{threadId=a.Id,turnId=a.Turn,
                item=new{id="job",type="mcpToolCall",tool="render",status="inProgress"}}}));
            ProcessEvent(Packet(new{method="item/autoApprovalReview/started",@params=new{threadId=b.Id,turnId=b.Turn,
                reviewId="review1",review=new{status="inProgress"}}}));
            ProcessEvent(Packet(new{method="item/started",@params=new{threadId=c.Id,turnId=c.Turn,
                item=new{id="job",type="sleep",durationMs=5000}}}));
            ProcessEvent(Packet(new{method="item/mcpToolCall/progress",@params=new{threadId=a.Id,turnId=a.Turn,
                itemId="job",message=L.T("渲染中 · 第 8 帧，共 12 帧","Rendering frame 8 of 12")}}));
            ProcessEvent(Packet(new{method="item/tool/requestUserInput",id=55,@params=new{threadId=d.Id,turnId=d.Turn,itemId="query"}}));
            ProcessEvent(Packet(new{method="turn/completed",@params=new{threadId=e.Id,turn=new{id=e.Turn,status="failed"}}}));
            ProcessEvent(Packet(new{method="turn/completed",@params=new{threadId=f.Id,turn=new{id=f.Turn,status="completed"}}}));
            Repaint();
        }
        internal void RenderTaskSignals(string path)
        {
            SetupTaskSignals();
            const int w=1490,h=808;
            Layout(w,h);Layout(w,h);
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(Root);
            var area=Ui<DockPanel>("ConversationPane");
            var origin=area.TranslatePoint(new Point(),Root);
            int height=(int)Ui<Border>("Body").TranslatePoint(new Point(),area).Y;
            var crop=new Int32Rect((int)origin.X,(int)origin.Y,(int)area.ActualWidth,height);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bitmap,crop)));
            using(var file=File.Open(path,FileMode.CreateNew,FileAccess.Write))encoder.Save(file);
        }

        private void CheckTaskSignals()
        {
            SetupTaskSignals();
            var a=tabs[0];var b=tabs[1];var c=tabs[2];var d=tabs[3];
            Check(tabs.Select(StateFor).SequenceEqual(new[]{"busy","review","waiting","wait","failed","done"}),
                "six distinct states, only a human request raises a placard");
            Check(NeedsUser(d)&&!NeedsUser(b)&&!NeedsUser(c)&&b.Notice==""&&active==a,
                "auto-review is silent and never requests permission from the user");
            var text=SignalText(a);
            Check(text.Contains("12")&&ProgressSummary(a)==text&&Txt("Context").Text.Contains(text),"live progress in header and activity");
            Action<Chat,string,string,string> update=(t,turn,key,value)=>
                ProcessEvent(Packet(new{method="item/mcpToolCall/progress",@params=new{threadId=t.Id,turnId=turn,itemId=key,message=value}}));
            update(a,"earlier","job","wrong turn");update(a,a.Turn,"unknown","wrong item");
            update(c,c.Turn,"job","other thread");
            update(a,a.Turn,"job","::browser-complete{title=\"hidden\"}");
            Check(SignalText(a)==text&&c.Signals.Progress=="","ignore foreign, hidden and stale signals");
            ProcessEvent(Packet(new{method="item/started",@params=new{threadId=a.Id,turnId=a.Turn,
                item=new{id="second",type="mcpToolCall",tool="export",status="inProgress"}}}));
            update(a,a.Turn,"second","working");
            Check(ProgressSummary(a)=="working","latest overlapping tool wins");
            ProcessEvent(Packet(new{method="item/completed",@params=new{threadId=a.Id,turnId=a.Turn,
                item=new{id="second",type="mcpToolCall",tool="export",status="completed"}}}));
            update(a,a.Turn,"second","stale");
            Check(ProgressSummary(a)==text,"restore progress of remaining active tool");
            Action<string,string> review=(key,stage)=>ProcessEvent(Packet(new{method="item/autoApprovalReview/"+stage,
                @params=new{threadId=b.Id,turnId=b.Turn,reviewId=key,review=new{status=stage=="started"?"inProgress":"approved"}}}));
            review("review2","started");review("review1","completed");
            Check(StateFor(b)=="review","multiple reviews have separate lifetimes");
            review("review2","completed");review("review2","started");
            Check(StateFor(b)=="busy","completed review cannot reopen");
            ProcessEvent(Packet(new{method="item/completed",@params=new{threadId=c.Id,turnId=c.Turn,item=new{id="job",type="sleep"}}}));
            Check(StateFor(c)=="busy","explicit sleep ends without a timer");
            ProcessEvent(Packet(new{method="serverRequest/resolved",@params=new{threadId=d.Id,requestId=55}}));
            Check(StateFor(d)=="busy"&&!NeedsUser(d),"resolved prompt no longer raises a placard");
            Action<string,string,int> goal=(id,objective,time)=>ProcessEvent(Packet(new{method="thread/goal/updated",
                @params=new{threadId=a.Id,turnId=a.Turn,goal=new{threadId=id,status="active",objective=objective,updatedAt=time}}}));
            goal(a.Id,"Keep copper lights",10);goal(b.Id,"Wrong owner",12);goal(a.Id,"Old objective",6);
            Check(Elements<TextBlock>(ProgressDetails(a)).Any(x=>x.Text.Contains("Keep copper lights"))&&notes.Count==0,
                "goal is read-only, with owner and timestamp checks");
            ProcessEvent(Packet(new{method="thread/goal/cleared",@params=new{threadId=a.Id}}));
            Check(a.Signals.Objective=="","clear read-only goal");
            var retired=a.Turn;
            ProcessEvent(Packet(new{method="turn/completed",@params=new{threadId=a.Id,turn=new{id=retired,status="interrupted"}}}));
            update(a,retired,"job","late");
            Check(a.Signals.Progress==""&&!a.Completed&&StateFor(a)=="idle","interruption clears task progress");
            a.Live=true;
            ProcessEvent(Packet(new{method="turn/completed",@params=new{threadId=a.Id,turn=new{id=retired,status="completed"}}}));
            Check(a.Live&&!a.Completed,"retired completion cannot end next turn while waiting for its id");
            Console.WriteLine("PASS six simultaneous offices, progress, sleep, reviews, prompts, failures, late events and read-only goals.");
        }

        internal void CheckProgress()
        {
            new Studio(true).CheckTaskSignals();
            SetupProgressFixture();
            var work=tabs[2];var first=tabs[0];var draft=tabs[4];
            Layout(900,620);
            Check(progressOpen&&progressRows.Count==8&&progressDetail==work&&active==first&&
                Ui<DockPanel>("ConversationPane").Visibility!=Visibility.Visible&&B("ProgressButton").ActualHeight>20,"progress default view");
            Check(work.Steps.Count==3&&ProgressSummary(work).Contains("远景")&&WorkStatus(work)=="进行中","structured plan");
            ProcessEvent(Packet(new{method="turn/plan/updated",@params=new{threadId=work.Id,turnId="old",plan=new object[0]}}));
            Check(work.Steps.Count==3,"ignore stale plan");
            ToggleProgressDetail(recent.Last());Layout(900,620);Layout(900,620);
            Check(Ui<ScrollViewer>("ProgressScroll").VerticalOffset>0,"reveal last expanded row");
            Action<int> filter=i=>((Button)Ui<WrapPanel>("ProgressFilters").Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            filter(1);Check(progressRows.Keys.Single()==work,"working only");
            filter(2);Check(progressRows.Keys.Single()==tabs[1],"action required");
            filter(3);Check(progressRows.Keys.Single()==draft&&ProgressSummary(draft)=="有未发送的内容","draft status without content");
            filter(4);Check(progressRows.Count==2,"both stars");
            ToggleHighlight(work);Check(progressRows.Keys.Single()==tabs[3],"unstar");
            filter(0);
            Ui<TextBox>("ProgressSearch").Text="城堡手记";
            Check(progressRows.Count==3&&progressRows.ContainsKey(first),"search by project");
            Ui<TextBox>("ProgressSearch").Text="unmatched";Check(progressRows.Count==0,"empty search");
            B("ProgressClear").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ProcessEvent(Packet(new{method="item/completed",@params=new{threadId=work.Id,turnId=work.Turn,
                item=new{id="reply",type="agentMessage",phase="final_answer",text="灯光速度已调整"}}}));
            ProcessEvent(Packet(new{method="turn/completed",@params=new{threadId=work.Id,turn=new{id=work.Turn,status="completed"}}}));
            Layout(1290,843);
            Check(ProgressSummary(work)=="灯光速度已调整"&&WorkStatus(work)=="本轮完成"&&progressOpen,"completed turn and latest reply");
            var original=first.View;
            B("ProgressBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!progressOpen&&active==first&&first.View==original&&draft.Draft=="草稿","return to place");
            ToggleProgress();ShowActivity("","");
            progressRows[draft].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!progressOpen&&active==draft&&tabs.Count==5&&Draft.Text=="草稿","return to original seat");
            ToggleProgress();ShowActivity("","");
            for(int i=0;i<7;i++)recent.Add(new Chat("extra-"+i,"More "+i){Folder=first.Folder});
            DrawProgress();
            Check(progressRows.Keys.Count(t=>TeamKey(t)==TeamKey(first))==5,"five per project");
            progressExpanded.Add(TeamKey(first));DrawProgress();
            Check(progressRows.Keys.Count(t=>TeamKey(t)==TeamKey(first))==10,"expand project");
            AddProgressIndex(Packet(new{data=new[]{new{id=first.Id,updatedAt=first.Updated+120,status=new{type="idle"}}}}));
            Check(progressIndex.Single()==first&&first.LastResult==""&&WorkStatus(first)!="本轮完成","stale summary invalidation");
            first.ObserveHistory(Json.Turns(Packet(new{data=new[]{new{id="h",status="completed",items=new[]{
                new{type="agentMessage",phase="commentary",text="::browser-complete{title=\"internal\"}"},
                new{type="agentMessage",phase="final_answer",text="已校对目录"}}}}})).Single());
            Check(ProgressSummary(first)=="已校对目录"&&WorkStatus(first)=="本轮完成","history summary");
            first.BeginProgress();
            Check(first.LastResult==""&&first.LastTurnStatus=="","clear on next turn");
            tabs.Add(recent[5]);foreach(var seat in tabs)seat.Draft="occupied";
            OpenProgressChat(recent[6]);
            Check(progressOpen&&active==draft&&tabs.Count==6&&!tabs.Contains(recent[6]),"full desk respects protected seats");
            CloseProgress();
            Console.WriteLine("PASS progress list, steps, status filters, local stars, project search, expansion, routing, draft preservation.");
        }
    }
}
