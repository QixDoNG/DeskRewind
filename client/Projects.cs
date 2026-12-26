using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private ProjectCatalog projects=new ProjectCatalog();
        private readonly HashSet<string> expanded=new HashSet<string>(),loadedGroups=new HashSet<string>();
        private const int ProjectPreviewCount=5;
        private readonly HashSet<string> fullLists=new HashSet<string>();
        private readonly Dictionary<string,Button> listToggles=new Dictionary<string,Button>();
        private readonly HashSet<Chat> projectExtras=new HashSet<Chat>();
        private readonly string[] teamPalette={"#163D90","#006D66","#753E83","#954127","#505886","#366936"};
        private readonly Dictionary<string,string> teamColors=new Dictionary<string,string>();
        private int projectGeneration;
        private bool showingTree;
        private readonly Dictionary<Chat,Button> treeRows=new Dictionary<Chat,Button>();
        private readonly Dictionary<string,DockPanel> treeHeads=new Dictionary<string,DockPanel>();
        private readonly Dictionary<string,Button> teamButtons=new Dictionary<string,Button>();
        private Button moreProjects;
        private static void Place(Panel panel,int index,UIElement element)
        {
            if(index<panel.Children.Count&&panel.Children[index]==element)return;
            if(panel.Children.Contains(element))panel.Children.Remove(element);
            if(index<panel.Children.Count)panel.Children.RemoveAt(index);
            panel.Children.Insert(index,element);
        }
        private static void TrimPanel(Panel panel,int count)
        {
            if(panel.Children.Count>count)panel.Children.RemoveRange(count,panel.Children.Count-count);
        }
        private void SetupDot()
        {
            var dot=B("Dot");
            dot.Content="● Dot ↗";
            dot.ToolTip=L.T("用浏览器打开官方 Dot，保留此处的工位和草稿","Open Dot in your browser. Your tabs and drafts stay here.");
            dot.Click+=delegate{
                if(preview)return;
                try{
                    using(Process.Start(new ProcessStartInfo("https://chatgpt.com/dots"){UseShellExecute=true,Verb="open"})){}
                }catch{Message(L.T("无法启动浏览器。Dot 地址为 https://chatgpt.com/dots","Couldn’t open the browser. Visit https://chatgpt.com/dots"));}
            };
        }
        private void SetupProjects()
        {
            B("Projects").Click+=delegate{SwitchLibrary(true);};
            B("CollapseProjects").Click+=delegate{
                if(!prefs.Projects||Query!="")return;
                expanded.Clear();fullLists.Clear();RenderLibrary();
                Ui<ScrollViewer>("ProjectScroll").ScrollToTop();
            };
            B("Recents").Click+=delegate{SwitchLibrary(false);};
        }
        private void SwitchLibrary(bool tree)
        {
            prefs.Projects=tree;
            if(Query!="")Ui<TextBox>("Search").Clear();
            if(tree&&active!=null)FollowProject(active);
            Ui<ScrollViewer>("ProjectScroll").ScrollToTop();
            RenderLibrary();Persist();QueueLocalRefresh();RequestCloud(false);
        }
        private static async Task<List<Map>> ServerProjects(Pipe service)
        {
            var list=new List<Map>();
            if(service==null)return list;
            string cursor=null;
            var seen=new HashSet<string>();
            try{
                do{
                    var page=await service.Call("project/list",new{limit=100,cursor=cursor},5000);
                    list.AddRange(page.Rows("data"));cursor=page.S("nextCursor");
                    if(cursor!=""&&!seen.Add(cursor))return new List<Map>();
                }while(cursor!="");
                return list;
            }catch{return new List<Map>();}
        }
        private async Task<bool> RefreshProjects()
        {
            loadedTools=null;
            int generation=++projectGeneration;
            var listings=ServerProjects(pipe);
            var snapshot=await Task.Run(()=>ProjectCatalog.Load());
            snapshot.IncludeServerProjects(await listings);
            if(shutting||generation!=projectGeneration)return false;
            projects=snapshot;projectExtras.Clear();loadedGroups.Clear();treeHeads.Clear();teamButtons.Clear();roomSignature="";
            if(progressOpen&&!showActivity&&!showWall)DrawFocus();
            if(active!=null)expanded.Add(TeamKey(active));
            bool ok=await LoadIndex(false);
            if(ok&&!shutting&&generation==projectGeneration)await RefreshOpenProjects(generation);
            if(ok&&prefs.Projects)foreach(var p in projects.Items.Concat(projects.Additional).Where(x=>expanded.Contains("p:"+x.Id)))LoadGroup(p);
            return ok;
        }
        private async Task RefreshOpenProjects(int generation)
        {
            var ids=tabs.Where(t=>!t.New&&!t.Busy&&!recent.Contains(t)).Select(t=>t.Id).ToArray();
            if(ids.Length==0||pipe==null)return;
            try{
                var r=await pipe.Call("thread/list",new{includedThreadIds=ids,limit=ids.Length,useStateDbOnly=true,currentAccountOnly=true});
                if(shutting||generation!=projectGeneration)return;
                foreach(var item in r.Rows("data"))if(ids.Contains(item.S("id")))IndexChat(item);
                Repaint();
            }catch{if(!shutting)Message(L.T("部分工位的项目归属未能刷新，发送前会重新核对。","Some project assignments couldn’t be refreshed. We’ll check again before sending."));}
        }
        private Chat IndexChat(Map item)
        {
            string id=item.S("id");if(id==""||(CreatingLocalThread()&&!catalog.ContainsKey(id)))return null;
            Chat t;
            if(!catalog.TryGetValue(id,out t))catalog[id]=t=new Chat(id,Json.Title(item));
            t.ObserveIndex(item);
            if(!t.Busy)t.Title=Json.Title(item);
            if(!t.Busy){
                string folder=item.S("cwd"),server=item.ContainsKey("projectId")?item.S("projectId"):t.ServerProject;
                if(folder=="")folder=t.Folder;
                if(t.ServerProject!=server||(t.Folder!=folder&&!ProjectCatalog.SameDirectory(t.Folder,folder))){
                    if(t.HasQueue)PauseQueue(t);
                    t.Attached=false;
                }
                t.Folder=folder;t.ServerProject=server;t.Independent=prefs.Independent.ContainsKey(id);
            }
            return t;
        }
        private ProjectInfo Official(Chat t)
        {
            if(t.New&&t.DraftProject!=null)return CurrentProject(t.DraftProject);
            if(projects.Conflict(t.Id,t.ServerProject))return null;
            if(t.ServerProject!=""||projects.HasAssignment(t.Id)||projects.IsProjectless(t.Id))
                return projects.Match(t.Id,t.ServerProject,null);
            string own;
            if(prefs.LocalTeams.TryGetValue(t.Id,out own)&&projects.Find(own)!=null)return projects.Find(own);
            if(t.Standalone)return null;
            var match=projects.Match(t.Id,t.ServerProject,t.Folder);
            if(match!=null||IsConversationFolder(WorkspacePath(t.Folder)))return match;
            return projects.ExactAdditionalRoot(t.Folder);
        }
        private string MembershipLabel(Chat t)
        {
            if(t.New&&t.DraftProject!=null)return t.DraftProject.Name+(CurrentProject(t.DraftProject)==null?
                L.T(" · 请重新选择"," · Select again"):L.T(" · 新建到项目"," · New in project"));
            if(t.New&&t.Folder!="")return L.T("不加入项目 · 使用已有目录","No project · Existing folder");
            string label=TeamLabel(t);
            if(t.ServerProject!=""||projects.HasAssignment(t.Id)||Official(t)==null)return label;
            if(prefs.LocalTeams.ContainsKey(t.Id))return label+L.T(" · 本机分组"," · Local group");
            return label+L.T(" · 按目录显示"," · Folder match");
        }
        // Codex can generate either a default name or a title-derived name
        // under a day folder. Only infer this after resolving real projects.
        private static readonly Regex ChatFolder=new Regex(@"\Anew[-_ ]chat(?:[-_ ][0-9]+| \([0-9]+\))?\z",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        private static bool IsConversationFolder(string dir)
        {
            if(dir==null)return false;
            if(ChatFolder.IsMatch(Path.GetFileName(dir)))return true;
            string parent=Path.GetFileName(Path.GetDirectoryName(dir));
            DateTime day;
            return parent!=null&&parent.Length==10&&DateTime.TryParseExact(parent,"yyyy-MM-dd",
                CultureInfo.InvariantCulture,DateTimeStyles.None,out day);
        }
        private static bool IsSingle(string key){return key.StartsWith("single:",StringComparison.Ordinal);}
        private string TeamKey(Chat t)
        {
            var p=Official(t);
            if(p!=null)return "p:"+p.Id;
            if(t.New&&t.DraftProject!=null||projects.Conflict(t.Id,t.ServerProject)||projects.HasAssignment(t.Id))return "single:"+t.Id;
            if(t.ServerProject!="")return "id:"+t.ServerProject;
            string dir=WorkspacePath(t.Folder);
            if(dir==null||t.Standalone||projects.IsProjectless(t.Id)||IsConversationFolder(dir))return "single:"+t.Id;
            return "dir:"+dir.ToUpperInvariant();
        }
        private string TeamLabel(Chat t)
        {
            var p=Official(t);
            if(p!=null)return p.Name;
            if(projects.Conflict(t.Id,t.ServerProject))return L.T("项目待核对","Check project");
            if(t.ServerProject!="")return L.T("未匹配项目 · ","Unknown project · ")+Json.Short(t.ServerProject,8);
            if(projects.HasAssignment(t.Id)&&!projects.IsProjectless(t.Id))return L.T("未匹配项目","Unknown project");
            if(t.ServerProject==""&&IsConversationFolder(WorkspacePath(t.Folder)))return L.T("独立对话","Other chats");
            return projects.IsProjectless(t.Id)?L.T("未分组","Ungrouped"):t.Project;
        }
        private string TeamTone(string key)
        {
            string color;
            if(!teamColors.TryGetValue(key,out color))teamColors[key]=color=teamPalette[teamColors.Count%teamPalette.Length];
            return color;
        }
        private void GroupSeats()
        {
            var ordered=tabs.GroupBy(TeamKey).SelectMany(g=>g).ToArray();
            if(!tabs.SequenceEqual(ordered)){tabs.Clear();tabs.AddRange(ordered);}
        }
        private void FollowProject(Chat t)
        {
            expanded.Add(TeamKey(t));
            var project=Official(t);
            if(project!=null&&prefs.Projects&&Query==""&&!starting)LoadGroup(project);
        }
        private void RevealRow(FrameworkElement row)
        {
            // Keep a small gap at fractional DPI when status rows change the viewport.
            var scroll=Ui<ScrollViewer>("ProjectScroll");
            scroll.UpdateLayout();
            row.BringIntoView(new Rect(0,-3,1,row.ActualHeight+6));
        }
        private void RenderTeams(int count)
        {
            var strip=Ui<Grid>("Teams");
            if(strip.ColumnDefinitions.Count!=count){
                strip.ColumnDefinitions.Clear();
                for(int i=0;i<count;i++)strip.ColumnDefinitions.Add(new ColumnDefinition());
            }
            int start=0,index=0;
            foreach(var team in tabs.GroupBy(TeamKey)){
                Chat seat=team.First();string key=team.Key;
                int size=team.Count();
                bool single=IsSingle(key);
                string label=single?Label(seat):TeamLabel(seat);
                var stamp=Tuple.Create(seat,label,size);
                Button cached;
                if(teamButtons.TryGetValue(key,out cached)&&stamp.Equals(cached.Tag)){
                    Grid.SetColumn(cached,start);Place(strip,index++,cached);start+=size;continue;
                }
                var b=FlatButton(delegate{
                    if(single){
                        SwitchLibrary(true);
                        Button row;
                        if(treeRows.TryGetValue(seat,out row))RevealRow(row);
                        return;
                    }
                    expanded.Clear();
                    SwitchLibrary(true);
                    expanded.Add(key);RenderLibrary();
                    var p=Official(seat);if(p!=null)LoadGroup(p);
                    foreach(FrameworkElement item in Ui<StackPanel>("Library").Children)
                        if(object.Equals(item.Tag,key)){RevealRow(item);break;}
                });
                b.Background=Paint(TeamTone(key));b.Margin=new Thickness(5,0,5,0);
                b.Padding=new Thickness(7,1,7,1);
                var name=Text(label+(size>1?"   /   "+size+L.T(" 人"," desks"):"") ,12,"#FFFFFF");
                name.FontWeight=FontWeights.Bold;name.HorizontalAlignment=HorizontalAlignment.Center;
                b.Content=name;b.ToolTip=label+(single?L.T("    ·    在侧栏定位对话，右键收起空闲工位","    ·    Locate in sidebar. Right-click to close idle tabs."):L.T("    ·    展开项目对话，右键清空小组工位","    ·    Show project chats. Right-click to clear idle tabs in this group."));
                var menu=new ContextMenu();
                var clear=new MenuItem{Header=L.T("清空小组工位","Close idle tabs in group"),ToolTip=L.T("只收起空闲工位，保留项目、对话历史、草稿和任务","Keeps projects, chat history, drafts and active tasks")};
                clear.Click+=delegate{ClearTeam(key);};menu.Items.Add(clear);b.ContextMenu=menu;
                Grid.SetColumn(b,start);Grid.SetColumnSpan(b,size);b.Tag=stamp;teamButtons[key]=b;Place(strip,index++,b);start+=size;
            }
            TrimPanel(strip,index);
            foreach(var key in teamButtons.Keys.Where(k=>!tabs.Any(t=>TeamKey(t)==k)).ToArray())teamButtons.Remove(key);
        }
        private void ClearTeam(string key)
        {
            var all=tabs.Where(t=>TeamKey(t)==key).ToArray();
            var cleared=all.Where(t=>!t.Busy&&!t.Reading&&!t.HasDraft&&!t.HasQueue&&!Pasting(t)&&!t.Unknown&&
                !t.External&&t.Notice==""&&!openingFolders.Contains(t)).ToArray();
            if(cleared.Length>0){
                bool switchSeat=cleared.Contains(active);
                if(switchSeat){Remember(active);CloseMentions();active=null;}
                foreach(var t in cleared){
                    tabs.Remove(t);
                    if(t.New){warm.Remove(t);prefs.Colors.Remove(t.Id);prefs.Roles.Remove(t.Id);prefs.LocalTeams.Remove(t.Id);prefs.Aliases.Remove(t.Id);}
                }
                if(switchSeat&&tabs.Count>0){
                    var next=tabs.LastOrDefault(t=>t.Notice=="")??tabs.Last();
                    string notice=next.Notice;
                    Select(next);
                    if(notice!=""){next.Notice=notice;Repaint();}
                }
                else{if(switchSeat)Welcome();Repaint();}
                Persist();
            }
            int kept=all.Length-cleared.Length;
            Message(L.English?"Closed "+L.Count(cleared.Length,"","tab")+". Chat history is intact."+(kept>0?" Kept "+L.Count(kept,"","tab")+" with tasks, drafts or alerts.":""):
                "已收起 "+cleared.Length+" 个工位，历史对话保留。"+(kept>0?"另有 "+kept+" 个工位含任务、草稿或提醒，已保留。":""));
        }
        private Button FlatButton(Action click)
        {
            var b=ButtonFor("",click);b.Template=(ControlTemplate)Root.FindResource("Flat");
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Background=Brushes.Transparent;b.Padding=new Thickness(0);
            return b;
        }
        // Additional queries only pull indexed metadata. A known assignment may
        // be far older than the newest page, or outside a project's root paths.
        private async void LoadGroup(ProjectInfo project)
        {
            if(!connected||preview||pipe==null||!loadedGroups.Add(project.Id))return;
            int version=projectGeneration;
            var service=pipe;
            var ids=projects.AssignedIds(project.Id);
            try{
                var queries=new List<Map>();
                for(int i=0;i<ids.Length;i+=100)
                    queries.Add(new Map{{"includedThreadIds",ids.Skip(i).Take(100).ToArray()}});
                if(project.Roots.Length>0)queries.Add(new Map{{"cwd",project.Roots}});
                if(project.ServerId!="")queries.Add(new Map{{"projectId",project.ServerId}});
                foreach(var q in queries){
                    q["limit"]=100;q["useStateDbOnly"]=true;q["currentAccountOnly"]=true;q["sortKey"]="updated_at";q["sortDirection"]="desc";
                    var cursors=new HashSet<string>();
                    do{
                        var results=await service.Call("thread/list",q);
                        if(shutting||version!=projectGeneration||service!=pipe)return;
                        foreach(var item in results.Rows("data")){
                            if(q.ContainsKey("projectId")&&item.S("projectId")!=project.ServerId)continue;
                            var chat=IndexChat(item);if(chat!=null&&Official(chat)==project)projectExtras.Add(chat);
                        }
                        string cursor=results.S("nextCursor");
                        if(cursor==""||!cursors.Add(cursor))break;
                        q["cursor"]=cursor;
                    }while(cursors.Count<10);
                }
            }catch{
                if(version!=projectGeneration||shutting)return;
                loadedGroups.Remove(project.Id);Message(L.T("项目的部分历史未能读取，可刷新后重试。","Some project history couldn’t load. Refresh to try again."));
            }
            if(!shutting&&version==projectGeneration)Repaint();
        }
        private void NewInProject(ProjectInfo project,Chat fallback,Button anchor)
        {
            if(!connected||starting||preview)return;
            string id=project==null?"":project.Id;
            var folders=project==null?new[]{fallback.Folder}:project.Roots;
            if(folders.Length==0&&fallback!=null&&!fallback.Standalone)folders=new[]{fallback.Folder};
            if(folders.Length==0){CreateDraft("",id);return;}
            Action<string> open=folder=>{
                if(project!=null&&CurrentProject(project)!=project){
                    Message(L.T("项目列表有变化，请重新选择。","The project list changed. Choose the project again."));return;
                }
                var path=WorkspacePath(folder);
                if(path==null||!Directory.Exists(path)){Message(L.T("工作目录不可用，请检查项目路径。","Folder unavailable. Check the project path."));return;}
                CreateDraft(path,id);
            };
            if(folders.Length==1){open(folders[0]);return;}
            var menu=new ContextMenu{PlacementTarget=anchor};
            foreach(string path in folders){
                string choice=path;
                var option=new MenuItem{Header=new TextBlock{Text=choice}};
                option.Click+=delegate{open(choice);};menu.Items.Add(option);
            }
            menu.IsOpen=true;
        }
        private void LibraryStyle()
        {
            bool tree=prefs.Projects&&Query=="";
            Display(B("CollapseProjects"),tree);
            B("CollapseProjects").IsEnabled=expanded.Any(k=>!IsSingle(k));
            if(showingTree!=tree){
                Ui<StackPanel>("Library").Children.Clear();rows.Clear();showingTree=tree;
            }
            B("Projects").Background=Paint(tree?"#FFFFFF":"#D7D8D5");
            B("Recents").Background=Paint(!tree?"#FFFFFF":"#D7D8D5");
            B("Projects").Foreground=Paint(tree?"#123783":"#535664");
            B("Recents").Foreground=Paint(!tree?"#123783":"#535664");
        }
        private void RenderProjects()
        {
            var list=Ui<StackPanel>("Library");int index=0;
            Action<UIElement> show=e=>Place(list,index++,e);
            var groups=recent.Concat(tabs).Concat(projectExtras).Distinct().GroupBy(TeamKey).ToDictionary(g=>g.Key,g=>g.ToList());
            // Never interleave directory headers with standalone chat titles.
            var keys=projects.Items.Select(x=>"p:"+x.Id).Concat(groups.Keys).Distinct()
                .OrderBy(k=>IsSingle(k)?2:k.StartsWith("p:",StringComparison.Ordinal)?0:1).ToArray();
            int projectCount=keys.Count(k=>k.StartsWith("p:",StringComparison.Ordinal));
            int grouped=keys.Count(k=>!IsSingle(k));
            Txt("Count").Text=projectCount>0?L.Count(projectCount," 个项目","project"):grouped>0?L.Count(grouped," 组","group"):L.Count(keys.Length," 条对话","chat");
            foreach(var key in keys){
                List<Chat> seats;
                if(!groups.TryGetValue(key,out seats))seats=new List<Chat>();
                var project=key.StartsWith("p:",StringComparison.Ordinal)?projects.Find(key.Substring(2)):null;
                if(seats.Count>ProjectPreviewCount&&active!=null&&active.New&&seats.Remove(active))seats.Insert(0,active);
                var first=seats.FirstOrDefault();
                if(project==null&&first==null)continue;
                if(IsSingle(key))continue;
                var title=project!=null?project.Name:TeamLabel(first);
                bool open=expanded.Contains(key),current=seats.Contains(active);
                FocusNote note;
                bool starred=notes.TryGetValue(key,out note)&&!note.Paused&&note.Priority;
                int needs=seats.Count(c=>c.Prompts.Count!=0||c.QueuePaused&&c.HasQueue||c.Unknown||c.Notice!=""&&!c.Completed&&!c.Live);
                DockPanel cached;var stamp=Tuple.Create(title,open,current,seats.Count,first,connected,project,Tuple.Create(starred,needs));
                if(treeHeads.TryGetValue(key,out cached)&&stamp.Equals(cached.DataContext)){
                    show(cached);
                }else{
                var head=new DockPanel{Tag=key,DataContext=stamp,Background=Paint(current?"#E1EBFA":"#F7F7F3"),Margin=new Thickness(0,1,0,0)};
                if(Trackable(key))AttachFocusMenu(head,key,title);
                Button add=null;add=FlatButton(delegate{NewInProject(project,first,add);});
                add.Content="＋";add.Padding=new Thickness(6,2,6,2);add.ToolTip=L.T("在此项目中新建对话","Start a chat in this project");add.IsEnabled=connected;
                if(key.StartsWith("id:",StringComparison.Ordinal)||project!=null&&project.ServerId==""){
                    add.IsEnabled=false;add.ToolTip=L.T("这个项目尚未匹配到本机目录，请在官方 Codex 新建，或先刷新。","No local folder matches this project. Refresh or start a new chat in the Codex app.");
                }
                DockPanel.SetDock(add,Dock.Right);head.Children.Add(add);
                var toggle=FlatButton(delegate{
                    if(expanded.Remove(key))fullLists.Remove(key);
                    else{expanded.Add(key);if(project!=null)LoadGroup(project);}
                    RenderLibrary();
                });
                toggle.ToolTip=title+"\n"+(project!=null?String.Join("\n",project.Roots):first.Folder);
                toggle.Padding=new Thickness(6,6,1,6);
                var line=new DockPanel();
                var count=Text(seats.Count.ToString(),11,"#525B6F");count.Margin=new Thickness(4,0,1,0);
                DockPanel.SetDock(count,Dock.Right);line.Children.Add(count);
                if(needs>0){
                    var attention=Text("! "+needs,11,"#9D321E");
                    attention.ToolTip=L.T("需要处理的对话","Chats needing attention");
                    attention.Margin=new Thickness(3,0,1,0);
                    DockPanel.SetDock(attention,Dock.Right);line.Children.Add(attention);
                }
                var glyph=Text(open?"−":"+",12,"#23354F");glyph.HorizontalAlignment=HorizontalAlignment.Center;
                line.Children.Add(new Border{Child=glyph,Background=Brushes.White,BorderBrush=Paint("#9096A3"),BorderThickness=new Thickness(1),Width=14,Height=14,Margin=new Thickness(0,0,6,0)});
                var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(open?"M0,2 L6,2 8,4 15,4 15,6 18,6 15,15 0,15Z M0,15 L3,6 15,6":"M0,2 L6,2 8,4 16,4 16,15 0,15Z M0,5 L15,5"),
                    Fill=Paint(open?"#FFDB77":"#FFCD55"),Stroke=Paint("#94621C"),StrokeThickness=1,Width=19,Height=16,Margin=new Thickness(0,0,5,0)};
                line.Children.Add(icon);
                if(project==null&&key.StartsWith("dir:",StringComparison.Ordinal)){
                    var folder=Text(L.T("目录","Folder"),10.5,"#7C6542");folder.Margin=new Thickness(3,0,2,0);
                    DockPanel.SetDock(folder,Dock.Right);line.Children.Add(folder);
                    add.ToolTip=L.T("使用此目录，不加入项目","Use this folder without joining a project");
                }
                if(starred){var star=Text("★ ",12,"#9A6013");line.Children.Add(star);}
                var name=Text(title,13,current?TeamTone(key):"#21273C");name.FontWeight=FontWeights.SemiBold;
                line.Children.Add(name);toggle.Content=line;head.Children.Add(toggle);treeHeads[key]=head;show(head);
                }
                if(!open)continue;
                if(seats.Count==0){
                    var empty=Text(L.T("暂无已加载的对话","No chats loaded"),12,"#6B7485");empty.Margin=new Thickness(27,5,0,6);show(empty);
                }
                bool all=fullLists.Contains(key);
                foreach(var entry in seats.Take(all?seats.Count:ProjectPreviewCount))show(ProjectChat(entry,true));
                if(seats.Count>ProjectPreviewCount){
                    Button more;
                    if(!listToggles.TryGetValue(key,out more)){
                        more=FlatButton(delegate{
                            bool folding=fullLists.Remove(key);
                            if(!folding)fullLists.Add(key);
                            RenderLibrary();
                            DockPanel heading;
                            if(folding&&treeHeads.TryGetValue(key,out heading))heading.BringIntoView();
                        });
                        more.Padding=new Thickness(36,4,3,6);
                        more.FontSize=12;more.Foreground=Paint("#245589");
                        listToggles[key]=more;
                    }
                    more.Content=all?L.T("▴  收起","▴  Show less"):L.T("▾  展开全部（还有 ","▾  Show all (+")+(seats.Count-ProjectPreviewCount)+L.T(" 条）",")");
                    show(more);
                }
            }
            ShowRecentSection(show,true);
            if(!String.IsNullOrEmpty(nextIndex)){
                if(moreProjects==null)moreProjects=ButtonFor(L.T("加载更多对话  ↓","More chats  ↓"),async delegate{await LoadIndex(true);});show(moreProjects);
            }
            if(keys.Length==0&&connected)show(Text(L.T("  暂无本机项目","  No local projects"),13,"#565965"));
            TrimPanel(list,index);
            foreach(var old in treeRows.Keys.Where(k=>treeRows[k].Parent==null).ToArray())treeRows.Remove(old);
            foreach(var old in listToggles.Keys.Where(k=>listToggles[k].Parent==null).ToArray())listToggles.Remove(old);
            foreach(var old in treeHeads.Keys.Where(k=>treeHeads[k].Parent==null).ToArray())treeHeads.Remove(old);
        }
        private Button ProjectChat(Chat entry,bool indent)
        {
            bool current=active==entry;
            var info=MembershipLabel(entry)+"\n"+entry.Folder;
            var stamp=Tuple.Create(indent,current,Label(entry),info,Badge(entry),entry.Completed,ColorOf(entry));
            Button cached;
            if(treeRows.TryGetValue(entry,out cached)&&stamp.Equals(cached.Tag))return cached;
            var b=FlatButton(()=>{Select(entry);Draft.Focus();});
            b.ToolTip=Label(entry)+"\n"+info;
            b.Background=Paint(current?"#143983":"#FFFFFF");
            b.Padding=new Thickness(indent?22:7,6,7,6);
            var line=new DockPanel();
            var status=Badge(entry);
            if(status!=""||entry.Completed){
                var mark=Text(status!=""?Json.Short(status,L.English?14:5):"✓",11,current?"#FFE796":entry.Live||entry.Completed?"#007164":"#985007");
                mark.Margin=new Thickness(4,0,0,0);DockPanel.SetDock(mark,Dock.Right);line.Children.Add(mark);
            }
            line.Children.Add(new Border{Background=Paint(Tone(entry)),Width=7,Height=12,Margin=new Thickness(0,0,7,0)});
            line.Children.Add(Text(Label(entry),12.5,current?"#FFFFFF":"#232B42"));b.Content=line;b.Tag=stamp;b.DataContext=entry;treeRows[entry]=b;return b;
        }
    }
}
