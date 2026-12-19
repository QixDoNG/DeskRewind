using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // Explicit local opt-in. Report counts only. Never resume a thread,
        // request a turn, save the view or record project names and paths.
        internal void VerifyProjects()
        {
            var frame=new System.Windows.Threading.DispatcherFrame();bool ok=false;
            Root.Dispatcher.BeginInvoke(new Action(async delegate{
                try{
                    pipe=new Pipe(Pipe.FindExecutable(),Environment.CurrentDirectory);
                    await Api.Begin(pipe);connected=true;
                    Check(await RefreshProjects(),"index");
                    var folder=System.IO.Path.Combine(Environment.CurrentDirectory,"work","DeskRewind");
                    if(!System.IO.Directory.Exists(folder))folder=Environment.CurrentDirectory;
                    var tools=await SearchTools(pipe,folder);
                    var files=await SearchFiles(pipe,folder,"Studio.cs");
                    Console.WriteLine("Mention tools={0}, files={1}",String.Join(", ",tools.GroupBy(t=>t.Kind).Select(g=>g.Key+"="+g.Count())),files.Count);
                    var project=projects.Items.OrderByDescending(p=>projects.AssignedIds(p.Id).Length).FirstOrDefault();
                    Check(project!=null,"project metadata");
                    var ids=projects.AssignedIds(project.Id).Take(100).ToArray();
                    int matched=0;
                    if(ids.Length>0){
                        var entries=await pipe.Call("thread/list",new{includedThreadIds=ids,useStateDbOnly=true,limit=100});
                        foreach(var entry in entries.Rows("data")){
                            var t=IndexChat(entry);
                            if(Official(t)==project){projectExtras.Add(t);matched++;}
                        }
                    }
                    if(project.Roots.Length>0)await pipe.Call("thread/list",new{cwd=project.Roots,useStateDbOnly=true,limit=5});
                    expanded.Add("p:"+project.Id);
                    Repaint();Layout(1240,820);
                    Console.WriteLine("PASS projects={0} recent={1} assigned in sample={2} matched={3} tree rows={4}",
                        projects.Items.Count,recent.Count,ids.Length,matched,treeRows.Count);
                    ok=true;
                }catch(Exception ex){Console.Error.WriteLine("Project probe failed: "+ex.GetType().Name);}
                finally{shutting=true;if(pipe!=null)pipe.Dispose();frame.Continue=false;}
            }));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            Check(ok,"project probe");
        }
        private void CheckProjectPreview(Chat a,Chat b)
        {
            var key=TeamKey(a);var other=TeamKey(b);
            var fixture=Enumerable.Range(1,17).Select(i=>new Chat("extra-"+i,"Extra "+i){Folder=i<=13?a.Folder:b.Folder}).ToArray();
            recent.AddRange(fixture);
            expanded.Add(key);expanded.Add(other);RenderLibrary();
            Func<string,int> count=k=>treeRows.Keys.Count(t=>TeamKey(t)==k);
            Check(count(key)==5&&count(other)==5&&listToggles[key].Content.ToString().Contains("11"),"five per project");
            listToggles[key].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(count(key)==16&&count(other)==5&&active==a,"expand one");
            Repaint();Check(count(key)==16,"stay expanded on redraw");
            listToggles[key].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(count(key)==5&&count(other)==5,"fold again");
            foreach(var item in fixture)recent.Remove(item);
            Repaint();
            Check(!listToggles.ContainsKey(key)&&!listToggles.ContainsKey(other),"no toggle under limit");
            var saved=tabs.ToArray();
            ((MenuItem)teamButtons[other].ContextMenu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(!tabs.Contains(b)&&tabs.Contains(saved[4])&&saved[4].HasDraft&&active==a&&recent.Contains(b),"keep draft while clearing team");
            saved[1].Notice="等你回复";
            ClearTeam(key);
            Check(!tabs.Contains(a)&&tabs.Contains(saved[1])&&tabs.Contains(saved[2])&&recent.Contains(a)&&active!=a,"protected attention and work");
            tabs.Clear();tabs.AddRange(saved);Select(a);
            Console.WriteLine("PASS 16 -> 5 -> 16 -> 5, independent projects, team clearing and protected seats.");
        }
        private void CheckStandaloneRows()
        {
            connected=true;
            var folders=new[]{
                @"D:\Chats\2026-01-01\new-chat",@"\\?\D:\Chats\2026-01-02\NEW-CHAT\",
                @"D:\Chats\2026-01-02\new-chat-2","D:/Chats/2026-01-03/New Chat",
                @"D:\Chats\2026-01-01\new-chat",@"D:\Chats\new-chat (2)",
                @"D:\Chats\2026-01-02\xy",@"\\?\D:\Chats\2026-01-02\mail-sketch-example\",
                "D:/Chats/2024-02-29/短标题",@"D:\Chats\2026-01-02\xy"
            };
            var entries=folders.Select((path,i)=>IndexChat(new Map{
                {"id","history-"+i},{"cwd",path},{"name","Conversation "+i}
            })).ToArray();
            recent.AddRange(entries);
            prefs.Aliases[entries[0].Id]="Local title";
            Repaint();Layout(940,690);
            Check(treeHeads.Count==0&&treeRows.Count==entries.Length&&listToggles.Count==0,"no placeholder folder or per-chat toggle");
            foreach(var entry in entries){
                var row=treeRows[entry];
                var title=((DockPanel)row.Content).Children.OfType<TextBlock>().Last();
                Check(title.Text==Label(entry)&&row.Parent==Ui<StackPanel>("Library")&&TeamKey(entry)=="single:"+entry.Id,"top-level title per thread");
                Check(TeamLabel(entry)=="独立对话"&&row.ToolTip.ToString().Contains(entry.Folder),"keep generated paths in tooltips only");
            }
            treeRows[entries[0]].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(active==entries[0]&&active.Folder==folders[0]&&Txt("Headline").Text=="Local title","select by title without changing cwd");
            treeRows[entries[4]].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(active==entries[4]&&tabs.Count==2&&teamButtons.Count==2,"shared default path keeps separate seats");
            Check(Txt("Context").Text.Contains("独立对话")&&((TextBlock)teamButtons[TeamKey(entries[0])].Content).Text=="Local title","clear header and strip labels");
            recent.InsertRange(0,Enumerable.Range(0,24).Select(i=>new Chat("filler-"+i,"Sketch "+i){Folder=folders[0]}));
            B("Recents").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Layout(940,690);
            teamButtons[TeamKey(entries[0])].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Layout(940,690);Layout(940,690);
            var scroll=Ui<ScrollViewer>("ProjectScroll");
            var target=treeRows[entries[0]];
            double y=target.TranslatePoint(new Point(),scroll).Y;
            Check(showingTree&&active==entries[4]&&treeRows.Count==recent.Count,"standalone navigation retains selection");
            Check(scroll.VerticalOffset>0&&y>=0&&y+target.ActualHeight<=scroll.ActualHeight,"strip reveals a standalone row below the fold");
            Check(TeamKey(new Chat("ordinary","test"){Folder=@"D:\new-chat-design"}).StartsWith("dir:"),"ordinary folder preserved");
            foreach(string ordinary in new[]{@"D:\Clients\xy",@"D:\Jobs\2026-02-29\xy",@"D:\Jobs\2026-01-01\client\art"})
                Check(TeamKey(new Chat("ordinary","test"){Folder=ordinary}).StartsWith("dir:"),"only direct children of valid day folders");
            treeRows[entries[6]].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(active==entries[6]&&active.Folder==folders[6]&&Txt("Context").Text.Contains("独立对话")&&
                ((TextBlock)teamButtons[TeamKey(active)].Content).Text==Label(active),"dated slug opens by title with the original cwd and seat");
            projects=ProjectCatalog.Parse(new Map{
                {"local-projects",new Map{{"p",new Map{{"name","Workspace"},{"rootPaths",new[]{folders[2],folders[7]}}}}}},
                {"thread-project-assignments",new Map{{entries[0].Id,"p"},{entries[6].Id,"p"}}}
            });
            prefs.LocalTeams[entries[1].Id]="p";entries[3].ServerProject="remote";
            entries[8].ServerProject="remote";
            Repaint();
            Check(entries.Take(3).All(t=>TeamKey(t)=="p:p"&&!treeRows.ContainsKey(t))&&treeHeads.ContainsKey("p:p"),"assignment, local choice and root beat placeholder");
            Check(TeamKey(entries[3])=="id:remote"&&treeHeads.ContainsKey("id:remote")&&treeRows.ContainsKey(entries[4]),"server project and standalone can coexist");
            Check(TeamKey(entries[6])=="p:p"&&TeamKey(entries[7])=="p:p"&&TeamKey(entries[8])=="id:remote"&&
                !treeRows.ContainsKey(entries[6])&&treeRows.ContainsKey(entries[9]),"dated paths respect assignments, roots, server projects and independent siblings");
            Check(entries.Select(t=>t.Folder).SequenceEqual(folders)&&prefs.Independent.Count==0,"display only, no folder or preference migration");
            Console.WriteLine("PASS dated and default conversation folders, direct titles, same-directory seats, ordinary folders and project precedence.");
        }
        private void CheckHandoff()
        {
            const string shared=@"D:\Shared";
            var local=new Map{
                {"a",new {name="Twin",rootPaths=new[]{shared}}},
                {"b",new {name="Twin",rootPaths=new[]{shared}}},
                {"c",new {name="Other",rootPaths=new[]{@"D:\Other"}}}
            };
            var data=new Map{
                {"local-projects",local},{"projectless-thread-ids",new[]{"none"}},
                {"thread-project-assignments",new Map{{"old","a"},{"remote",new{projectId="c",projectKind="remote"}}}},
                {"app-server-project-id-by-legacy-project-id-by-host",new{host=new{a="sa",b="sb",c="sc"}}}
            };
            projects=ProjectCatalog.Parse(Packet(data));
            var a=projects.Find("a");var b=projects.Find("b");
            Check(a.ServerId=="sa"&&b.ServerId=="sb"&&projects.Find("sa")==a,"verified reverse mapping");
            var record=Packet(new{id="sa",name="Twin",roots=new[]{new{path=shared}}});
            Check(ProjectCatalog.VerifiedProject(a,record,"d:/shared/")&&!ProjectCatalog.VerifiedProject(b,record,shared)&&
                !ProjectCatalog.VerifiedProject(a,record,@"D:\Other"),"same label and shared directory do not establish identity");
            Check(Api.StartParams(shared,a.ServerId).S("projectId")=="sa"&&!Api.StartParams(shared,"").ContainsKey("projectId")&&
                Api.ResumeParams("old").Count==2&&!Api.ResumeParams("old").ContainsKey("cwd")&&!Api.ResumeParams("old").ContainsKey("projectId"),"no project override on resume or implicit join");
            var old=new Chat("old","source"){Folder=shared};
            prefs.LocalTeams["old"]="b";
            Check(Official(old)==a,"desktop assignment overrides local hint");
            var target=new ProjectTarget(old,projects);
            old.ServerProject="sb";
            Check(!target.Current(old,projects)&&Official(old)==null&&IsSingle(TeamKey(old))&&TeamLabel(old)=="项目待核对","contradiction blocks delivery");
            old.ServerProject="";
            var ok=Packet(new{thread=new{id="old",projectId="sa",cwd=shared},cwd=shared});
            Check(ProjectCatalog.MatchesThread(ok,"old","sa",shared)&&!ProjectCatalog.MatchesThread(ok,"old","sb",shared)&&
                !ProjectCatalog.MatchesThread(ok,"different","sa",shared)&&!ProjectCatalog.MatchesThread(ok,"old","",shared),"validate returned thread and project");
            ok["cwd"]=@"D:\Unexpected";
            Check(!ProjectCatalog.MatchesThread(ok,"old","sa",shared),"changed active directory blocked");
            prefs.LocalTeams["none"]="a";prefs.LocalTeams["remote"]="a";
            Check(Official(new Chat("none","unassigned"){Folder=@"D:\Other"})==null&&
                Official(new Chat("remote","remote"){Folder=@"D:\Other"})==null,"explicit exclusion beats local hint and cwd");
            var updated=IndexChat(Packet(new{id="moved",cwd=shared,projectId="sa"}));updated.Attached=true;
            IndexChat(Packet(new{id="moved",cwd=shared,projectId="sb"}));
            Check(!updated.Attached&&Official(updated)==b,"refresh invalidates stale attachment");
            data["thread-project-assignments"]=new Map{{"old","b"}};
            data["app-server-project-id-by-legacy-project-id-by-host"]=new {first=new{a="sa",b="sb",c="sb"},other=new{a="sa2"}};
            var changed=ProjectCatalog.Parse(Packet(data));
            Check(!target.Current(old,changed)&&changed.Items.All(x=>x.ServerId==""),"no guessing across changed assignments, duplicate IDs or multiple hosts");
            Console.WriteLine("PASS two-way project identity, independent and remote threads, metadata conflicts and move detection.");
        }
        private void CheckProjects()
        {
            new Studio(true).CheckHandoff();
            new Studio(true).CheckStandaloneRows();
            Check(TriggerAt("hi@example.com",14)<0&&TriggerAt("参考@图",4)==2&&TriggerAt("＠",1)==0,"at trigger");
            var chromeSeat=new Chat(Guid.NewGuid().ToString("D"),"sample"){Draft="private draft"};
            var chromeToken=InsertToken(chromeSeat,new MentionChoice{Kind="plugin",Name="Chrome",Path=ChromePlugin});
            var chromeInput=Packet(TurnInput(chromeSeat,chromeToken+" sample","")).Rows("input").ToArray();
            Check(chromeInput[0].S("text")=="@Chrome sample"&&chromeInput[1].S("path")==ChromePlugin,"explicit Chrome mention");
            Check(OfficialLink(chromeSeat)=="codex://threads/"+chromeSeat.Id&&ChromeText(chromeToken+" sample")=="@Chrome sample","safe official link");
            chromeSeat.Live=true;Check(OfficialLink(chromeSeat)==null&&OfficialLink(new Chat("x?prompt=no","bad"))==null,"no handoff on busy or invalid id");
            Check(!OfficialLink(new Chat("new-draft","test"){Draft="secret"}).Contains("secret"),"no private text in URL");
            const string workspace=@"D:\Shared\设计 & 文档";
            var draft=new Chat("new-draft","test"){Folder=workspace,Draft="secret"};
            Check(OfficialLink(draft).EndsWith("&path="+Uri.EscapeDataString(workspace))&&!OfficialLink(draft).Contains("secret"),"only the selected path in new-chat link");
            draft.Folder=@"\\server\remote";
            Check(OfficialLink(draft)==null,"invalid workspaces cannot silently open in the default folder");
            var tag=new MentionChoice{Kind="skill",Path="skill://sample/unit",Name="sample"};
            var app=new MentionChoice{Kind="app",Path="app://demo",Name="My App"};
            var file=new MentionChoice{Kind="file",Path=@"D:\资料 图\配色.png",Name="配色.png"};
            var test=new Chat("fake","test"){Turn="turn1"};
            string line=InsertToken(test,tag)+" "+InsertToken(test,app)+" "+InsertToken(test,file);
            var request=Packet(TurnInput(test,line,""));
            Check(request.Rows("input").First().S("text").Contains("$sample $my-app")&&request.Rows("input").First().S("text").Contains(file.Path)&&
                request.Rows("input").Count()==3&&request.Rows("input").Last().S("path")=="app://demo","at payload");
            Check(Packet(SteerInput(test,line,"")).Rows("input").Count()==3&&Packet(TurnInput(active,line,"")).Rows("input").Count()==1,"steer and separate seats");
            Draft.Text="参考@图";Draft.CaretIndex=4;mentionStart=2;choices.Add(file);mentionFilter="全部";
            DisplayMentions();PickMention(0);Check(Draft.Text.Contains(file.Path),"mention inserts selection");Draft.Clear();
            Console.WriteLine("PASS mention triggers, candidate insertion, structured inputs, isolation and steering.");
            var local=new Map{
                {"a",new {name="Studio",rootPaths=new[]{@"D:\same",@"D:\a"}}},
                {"b",new {name="Studio",rootPaths=new[]{@"D:\same",@"D:\a\sub"}}}
            };
            var source=ProjectCatalog.Parse(Packet(new Map{
                {"local-projects",local},{"project-order",new[]{"b"}},
                {"thread-project-assignments",new Map{{"known",new {projectId="a"}}}},
                {"projectless-thread-ids",new[]{"none"}},
                {"app-server-project-id-by-legacy-project-id-by-host",new {host=new {b="server"}}}
            }));
            Check(source.Items.Count==2&&source.Items[0].Id=="b"&&source.AssignedIds("a").Single()=="known","project identifiers");
            Check(source.Match("known","server",@"D:\a").Id=="b"&&source.Match("known","",@"D:\same").Id=="a","assignment priority");
            Check(source.Match("other","",@"D:\same")==null&&source.Match("other","",@"D:\abc")==null&&
                source.Match("none","",@"D:\a")==null&&source.Match("normal","",@"\\?\d:\a\sub\x").Id=="b","shared folder ambiguity");
            var original=tabs.ToArray();var a=original[0];var b=original[3];var worker=b.Worker;
            tabs.Remove(b);tabs.Insert(1,b);Repaint();
            Check(tabs.SequenceEqual(original)&&b.Worker==worker&&active==a,"stable team order");
            var teams=Ui<Grid>("Teams");
            Check(teams.Children.Count==2&&Grid.GetColumnSpan(teams.Children[0])==3&&Grid.GetColumnSpan(teams.Children[1])==2,"team strips");
            B("Recents").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!showingTree,"recent list");
            ((Button)teams.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(showingTree&&expanded.Contains(TeamKey(b))&&active==a,"team opens sidebar without stealing seat");
            Check(B("Enqueue").IsEnabled==false,"idle queue");
            Select(original[2]);Layout(910,635);
            Check(B("Stop").IsVisible||B("Stop").Visibility==Visibility.Visible,"independent stop");
            Check(B("Submit").Content.ToString().Contains("发送")&&B("Enqueue").IsEnabled&&
                B("Enqueue").TranslatePoint(new Point(),Root).X+200<B("Submit").TranslatePoint(new Point(),Root).X,"separate send and queue");
            Select(a);Layout(1290,843);
            CheckProjectPreview(a,b);
            Console.WriteLine("PASS project matching, shared-root ambiguity, team seats, employee identity, navigation and split controls.");
        }
    }
}
