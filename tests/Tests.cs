using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace DeskRewind
{
    internal static class Tests
    {
        static int count;
        static void Assert(bool value,string key)
        {
            if(!value)throw new Exception(key);
            count++;
        }
        static void Throws<T>(Action action,string key) where T:Exception
        {
            try{action();}catch(T){count++;return;}
            throw new Exception(key);
        }
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var m=Workspace.New();
            var w1=new WindowRef{Handle=new IntPtr(52042),App="Synthetic",Title="HiddenCaption",Started=1,Pid=2};
            var w2=new WindowRef{Handle=new IntPtr(52044),App="Synthetic",Title="HiddenCaption",Started=1,Pid=2};
            m.Bind(0,w1);m.Bind(1,w2);
            Assert(m.Find(w1.Handle)==0 && m.Find(w2.Handle)==1,"same-title identity");
            var topic=Guid.NewGuid();
            Guid parsed;
            Assert(AlertTicket.Parse("codex://threads/"+topic.ToString("D"),out parsed)&&parsed==topic,"parse chat address");
            Assert(!AlertTicket.Parse("codex://threads/new",out parsed)&&!AlertTicket.Parse("https://example.org/",out parsed),"reject arbitrary links");
            m.Desks[1].Link(topic);
            Assert(AlertTicket.Receive(m,topic,"question",m.Desks[1].LinkedAt.AddMilliseconds(-1))==null,"ignore queued notices predating binding");
            Assert(AlertTicket.Receive(m,Guid.NewGuid(),"question")==null,"ignore unrelated conversation");
            Assert(AlertTicket.Receive(m,topic,"untrusted")==null,"reject unrelated event");
            var old=AlertTicket.Receive(m,topic,"turn-complete");
            var latest=AlertTicket.Receive(m,topic,"question");
            int opens=0;
            Func<WindowRef,bool> switcher=win=>{opens++;return win==w2;};
            Assert(!old.Open(m,w=>true,switcher)&&opens==0,"discard obsolete click");
            Assert(!latest.Open(m,w=>false,switcher)&&opens==0,"dead target never replaced");
            m.Swap(0,1);
            Assert(latest.Resolve(m,w=>true)==0&&latest.Open(m,w=>true,switcher)&&opens==1,"notify only intended binding after reorder");
            Assert(!latest.Open(m,w=>true,switcher)&&opens==1,"already consumed");
            m.Swap(0,1);
            var stale=AlertTicket.Receive(m,topic,"question");
            m.Bind(1,null);m.Bind(1,w2);
            Assert(!stale.Open(m,w=>true,switcher)&&opens==1,"unbind invalidates outstanding alerts");
            m.Desks[1].Link(topic);
            Assert(AlertTicket.Receive(m,topic,"question",m.Desks[1].LinkedAt)==null&&m.Desks[1].Pending==null,"ambiguous same-time notices must not cross bindings");
            var denied=AlertTicket.Receive(m,topic,"question");
            Assert(!denied.Open(m,w=>true,w=>false)&&m.Desks[1].Pending==denied,"no link fallback on refusal");
            Throws<InvalidOperationException>(()=>m.Bind(2,w1),"duplicate handle");
            m.Desks[0].Name="Sunset & 城堡";
            m.Desks[0].Bookmark="v3  /  入口";
            m.Desks[0].ColorId=7;
            m.SavePair(0,1,"draft");m.SavePair(0,1,"Daylight");
            Assert(m.Pairs.Count==1&&m.Pairs[0].Name=="Daylight","pair rename");
            Throws<ArgumentException>(()=>m.SavePair(1,1,""),"same slot");
            m.Swap(0,3);
            Assert(m.Pairs[0].Left==3&&m.Find(w1.Handle)==3,"move preserves pairing");
            m.Remove(0);
            Assert(m.Pairs[0].Left==2&&m.Pairs[0].Right==0,"remove preserves pairing");
            m.English=true;m.Office=true;m.Shortcuts=false;
            string file=Path.Combine(Path.GetTempPath(),"DeskRewind-test-"+Guid.NewGuid().ToString("N")+".xml");
            try
            {
                Assert(LocalStore.Read(file).Desks.Count==5,"fresh profile");
                LocalStore.Write(file,m);LocalStore.Write(file,m);
                string xml=File.ReadAllText(file);
                Assert(!xml.Contains("HiddenCaption")&&!xml.Contains("Synthetic")&&!xml.Contains("52042")&&!xml.Contains(topic.ToString()),"no foreign window or conversation identity persisted");
                Workspace saved=LocalStore.Read(file);
                Assert(saved.Desks[2].Target==null&&saved.Desks[2].Name=="Sunset & 城堡"&&saved.Desks[2].Bookmark=="v3  /  入口","labels only on restart");
                Assert(saved.Desks[2].ColorId==7&&saved.Desks[2].Mode=="Chat"&&saved.Pairs[0].Right==0,"pair survives");
                Assert(saved.English&&saved.Office&&!saved.Shortcuts,"preferences");
                saved.Desks[0].ColorId=999;
                Throws<InvalidDataException>(()=>LocalStore.Write(file,saved),"bad palette");
                Assert(xml==File.ReadAllText(file),"invalid save left file intact");
                File.WriteAllText(file,"<Workspace><Desks /></Workspace>");
                Throws<InvalidDataException>(()=>LocalStore.Read(file),"invalid profile");
            }
            finally{if(File.Exists(file))File.Delete(file);}
            Assert(m.Refresh(w=>w.Handle!=w1.Handle)&&m.Desks[2].Expired&&m.Desks[2].Target==null&&m.Desks[0].Target==w2,"closed window retirement");
            m.Remove(2);Assert(m.Pairs.Count==0,"related pairs removed");
            while(m.Desks.Count<9)m.Add();
            Throws<InvalidOperationException>(m.Add,"slot limit");
            Assert(!WindowBridge.IsAlive(null),"unbound window cannot be active");
            var folder=Environment.GetEnvironmentVariable("DESKREWIND_TEST_IMAGES");
            foreach(var n in new[]{1,5,9})
            {
                var data=Workspace.New();while(data.Desks.Count<n)data.Add();while(data.Desks.Count>n)data.Remove(0);
                using(var bar=new DeskBar(data,null,true))
                {
                    foreach(bool office in new[]{false,true})
                    foreach(float scale in new[]{1f,1.5f,2f})
                    {
                        data.Office=office;
                        bar.Strip.ScaleFactor=scale;
                        bar.LayoutStrip(false);
                        var strip=bar.Strip;
                        Assert(strip.Height==strip.IdealHeight,"height");
                        for(int i=0;i<n;i++)
                        {
                            var box=strip.Segment(i);
                            Assert(strip.Hit(new Point(box.Left+box.Width/2,box.Bottom-10))==i,"number target");
                            Assert(strip.Hit(new Point(box.Left+box.Width/2,box.Top+5))==i,"office target");
                        }
                        using(var bitmap=new Bitmap(strip.Width,strip.Height))
                        {
                            strip.DrawToBitmap(bitmap,strip.ClientRectangle);
                            if(n==5&&scale==1f&&folder!=null)bitmap.Save(Path.Combine(folder,office?"empty.png":"first.png"));
                        }
                    }
                }
            }
            var fresh=Workspace.New();
            using(var dialog=new DeskEditor(fresh,1,null,new System.Collections.Generic.List<WindowRef>()))
            {
                foreach(Control c in dialog.Controls)
                {
                    var box=c as TextBox;
                    if(box!=null)box.Text=box.Multiline?"scene 3":"Design";
                }
                typeof(DeskEditor).GetMethod("Choose",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(dialog,new object[]{4});
                typeof(DeskEditor).GetMethod("ApplySelection",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(dialog,null);
                Assert(dialog.DialogResult==DialogResult.OK&&fresh.Desks[1].Name=="Design"&&fresh.Desks[1].ColorId==4&&fresh.Desks[1].Bookmark=="scene 3","editor changes model");
                if(folder!=null)using(var img=new Bitmap(dialog.Width,dialog.Height))
                {dialog.DrawToBitmap(img,dialog.ClientRectangle);img.Save(Path.Combine(folder,"editor.png"));}
            }
            using(var dialog=new PairEditor(fresh))
                Assert(dialog.Controls.Count>=7,"pair editor");
            NoticeFeedTests.Run();
            Console.WriteLine("PASS "+count+" assertions. Model, notification routing, persistence, editors, pixel rendering, hit targets.");
        }
    }
}
