using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private static string DemoGuid(int i){return "10000000-0000-4000-9000-"+i.ToString("D12");}
        private static CloudSnapshot CloudFixture()
        {
            var serializer=new JavaScriptSerializer();
            var items=new object[]{
                new{id=DemoGuid(1),title=L.T("月光下的蓝","Moonlit blues"),update_time=1782000060},
                new{id=DemoGuid(2),title=L.T("小镇的第一场雪","First snowfall"),update_time=1782000040},
                new{id=DemoGuid(3),title=L.T("城堡的黄昏配色","Castle at dusk"),update_time="1782000020.7"},
                new{id=DemoGuid(3),title="old",update_time=1782000000},
                new{id=DemoGuid(4),title="hidden",is_archived=true,update_time=1782000010},
                new{id=DemoGuid(5),title="hidden",is_temporary_chat=true,update_time=1782000010},
                new{id=DemoGuid(6),title="hidden",is_deleted=true,update_time=1782000010},
                new{id="https://invalid.example/",title="hidden",update_time=1782000010}
            };
            return CloudSnapshot.Parse(new CloudListPage{Json=serializer.Serialize(new{offset=0,limit=40,items=items}),IsFirst=true,
                CachedUtc=new DateTime(2026,6,21,12,15,0,DateTimeKind.Utc)});
        }
        private void PrepareCloudDemo()
        {
            Sample();Select(recent[5]);
            foreach(var extra in recent.Skip(6).ToArray()){catalog.Remove(extra.Id);recent.Remove(extra);}
            projects.Items.RemoveRange(3,projects.Items.Count-3);
            expanded.Clear();prefs.Projects=true;
            int index=0;
            foreach(var item in recent)item.Updated=1782000070-20*index++;
            PublishCloud(CloudFixture(),"ready");
            Layout(1290,900);Layout(1290,900);
        }
        internal void RenderCloudList(string file)
        {
            PrepareCloudDemo();
            Txt("CloudTime").Text=L.T("示例缓存  14:15","Demo cache  14:15");
            Txt("CloudTime").Foreground=Paint("#21547B");
            Layout(1290,900);
            var bmp=new RenderTargetBitmap(1935,1350,144,144,PixelFormats.Pbgra32);bmp.Render(Root);
            var sc=Ui<ScrollViewer>("ProjectScroll");
            int y=(int)((sc.TranslatePoint(new Point(),Root).Y-36)*1.5);
            var crop=new CroppedBitmap(bmp,new Int32Rect(0,y,396,1350-y));
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));
            using(var stream=File.Open(file,FileMode.Create,FileAccess.Write))png.Save(stream);
        }
        internal void CheckCloudUpdates()
        {
            var a=CloudPair.Identity(Packet(new {type="chatgpt",email="one@example.invalid",workspaceName="Lab",planType="free"}));
            var b=CloudPair.Identity(Packet(new {type="chatgpt",email="one@example.invalid",workspaceName="Team",planType="free"}));
            var c=CloudPair.Identity(Packet(new {type="chatgpt",email="two@example.invalid",workspaceName="Lab",planType="free"}));
            var proof=CloudPair.Seed(a,new[]{DemoGuid(1),DemoGuid(2)});
            var other=CloudPair.Identity(Packet(new {type="chatgpt",email="one@example.invalid",workspaceName="Lab",workspaceId="another",planType="free"}));
            Check(other!=a,"workspace identity");
            var first=CloudFixture();
            Check(first.Rows.Count==3&&first.Rows.Last().Id==DemoGuid(3)&&first.Rows.Last().Title!="old","latest safe cloud IDs");
            Check(!proof.Accept(b,first)&&!proof.Accept(c,first)&&!proof.Accept("",first)&&proof.Accept(a,first),"scope isolation");
            var linked=proof.Advance(a,first);
            first.CachedUtc=first.CachedUtc.AddMinutes(-1);
            Check(!linked.Accept(a,first),"rollback");
            first.CachedUtc=first.CachedUtc.AddMinutes(2);
            first.Rows.Insert(0,new CloudRow{Id=DemoGuid(22),Title="new",Updated=1782000080});
            Check(linked.Accept(a,first),"new page with original evidence");
            first.Rows.RemoveAt(1);Check(!linked.Accept(a,first),"shared chats never become identity evidence");
            first.Rows.Add(first.Rows[1]);Check(!linked.Accept(a,first),"one anchor twice");
            foreach(var url in new[]{"http://chatgpt.com/c/","https://chatgpt.com.evil/c/","https://chatgpt.com/share/","file://","https://chatgpt.com/c/../"})
                Check(CloudRow.FromLink(url+DemoGuid(1))=="","reject unsafe link");
            PrepareCloudDemo();
            var list=Ui<StackPanel>("Library");
            Check(cloudButtons.Count==3&&tabs.Count==6&&rows.Count==6,"merged project recents, all seats full");
            var cloud=cloudView.Rows[2];var firstLocal=recent[0];
            Check(Label(firstLocal)==cloud.Title&&list.Children.IndexOf(rows[firstLocal])<list.Children.IndexOf(cloudButtons[cloudView.Rows[0]])&&
                list.Children.IndexOf(rows[recent[1]])>list.Children.IndexOf(cloudButtons[cloudView.Rows[0]]),"merged chronology");
            var desks=tabs.ToArray();var view=active.View;var anchor=view.Anchor();
            Draft.Text="Keep my draft";Draft.Select(3,5);
            string opened=null;cloudLaunch=uri=>opened=uri;
            var button=cloudButtons[cloud];
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(opened=="https://chatgpt.com/c/"+cloud.Id&&tabs.SequenceEqual(desks)&&view==active.View&&view.Anchor()==anchor&&
                Draft.Text=="Keep my draft"&&Draft.SelectionStart==3&&Draft.SelectionLength==5&&!catalog.ContainsKey(cloud.Id),"cloud never claims a seat");
            opened=null;B("Recents").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Layout(900,660);rows[firstLocal].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(opened==null&&active==firstLocal,"same title opens local chat by ID");
            Ui<TextBox>("Search").Text=cloud.Title;RenderLibrary();
            Check(list.Children.OfType<Button>().Count(x=>x.DataContext is CloudRow)==1,"cloud search");
            Ui<TextBox>("Search").Clear();searchDelay.Stop();
            ClearCloudSession();button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(opened==null&&cloudView==null&&!list.Children.OfType<Button>().Any(x=>x.DataContext is CloudRow),"old account stale click ignored");
            Console.WriteLine("PASS cloud isolation, continuity, merge, source labels, private links, six desks, duplicate titles, stale clicks.");
        }
        // Explicit, local test harness only. No credentials, names or thread IDs
        // are logged. Standard input comes from the user's verified desktop list.
        internal void CheckCloudCache(bool link)
        {
            var payload=new JavaScriptSerializer().Deserialize<Map>(Console.ReadLine());
            var target=payload.Rows("cloud").Select(x=>CloudRow.Normalize(x.S("id"))).Distinct().ToArray();
            var local=payload.Rows("local").Select(x=>CloudRow.Normalize(x.S("id"))).Distinct().ToArray();
            Check(target.Length==11&&local.Length==5&&!target.Contains("")&&!local.Contains(""),"sample size");
            var page=CloudSnapshot.Load();
            Check(page!=null,"desktop list");
            int matches=page.Rows.Count(x=>target.Contains(x.Id));
            Console.WriteLine("Read desktop metadata. Rows={0}, verified IDs={1}/11, captured={2:o}",page.Rows.Count,matches,page.CachedUtc);
            Check(matches>=2,"insufficient overlap");
            using(var service=new Pipe(Pipe.FindExecutable(),Environment.CurrentDirectory)){
                Api.Begin(service).GetAwaiter().GetResult();
                var acct=service.Call("account/read",new{refreshToken=false}).GetAwaiter().GetResult().M("account");
                var scope=CloudPair.Identity(acct);Check(scope!="","signed in");
                var latest=service.Call("thread/list",new{includedThreadIds=local,currentAccountOnly=true,useStateDbOnly=true,limit=40}).GetAwaiter().GetResult();
                Check(latest.Rows("data").Select(t=>t.S("id")).Distinct().Count(id=>local.Contains(id))==local.Length,"verify local sample");
                var bound=CloudPair.Seed(scope,target).Advance(scope,page);
                Check(bound.Accept(scope,page),"active user link");
                var old=CloudPair.Read(scope);
                if(old!=null)Check(!old.Disabled&&old.Accept(scope,page),"existing binding changed");
                if(link&&old==null){
                    Check(CloudPair.Identity(service.Call("account/read",new{refreshToken=false}).GetAwaiter().GetResult().M("account"))==scope,"identity changed");
                    bound.Save();
                }
                if(link||old!=null)Check(CloudPair.Read(scope).Accept(scope,page),"private pairing read back");
                var last=page.Rows.Where(r=>target.Contains(r.Id)).ToArray();
                foreach(var row in last)Check(CloudRow.FromLink(CloudRow.Link(row.Id))==row.Id,"route");
                if(link||old!=null){
                    bool verified=false;
                    var frame=new System.Windows.Threading.DispatcherFrame();
                    Root.Dispatcher.BeginInvoke(new Action(async delegate{
                        try{
                            pipe=service;connected=true;loggedIn=true;prefs.Projects=true;
                            BindSidebarIdentity(acct);
                            var index=await Api.Index(service,null,null);
                            bool retitle;
                            MergeLocalPages(index.Rows("data").ToList(),index.S("nextCursor"),-1,out retitle);
                            await ScanCloud();Layout(1290,843);
                            var list=Ui<StackPanel>("Library");
                            int localSeen=list.Children.OfType<Button>().Where(x=>x.DataContext is Chat)
                                .Select(x=>((Chat)x.DataContext).Id).Distinct().Count(id=>local.Contains(id));
                            int webSeen=list.Children.OfType<Button>().Where(x=>x.DataContext is CloudRow)
                                .Select(x=>((CloudRow)x.DataContext).Id).Distinct().Count(id=>target.Contains(id));
                            Console.WriteLine("Offscreen Projects sidebar: local={0}/5 cloud={1}/11",localSeen,webSeen);
                            verified=cloudView!=null&&cloudState=="ready"&&webSeen==matches&&localSeen>0;
                        }catch{verified=false;}
                        finally{pipe=null;frame.Continue=false;}
                    }));
                    System.Windows.Threading.Dispatcher.PushFrame(frame);
                    Check(verified,"linked sidebar");
                }
                Console.WriteLine("PASS account, local sample and cloud link targets. Pairing available={0}. No activation or turns.",link||old!=null);
            }
        }
    }
}
