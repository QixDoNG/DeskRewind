using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void CheckPaste()
        {
            var a=active;var b=tabs[1];
            var writer=pasteWriter;var exists=pasteFileExists;
            int created=0,released=0;
            string file=@"C:\design\空 格.webp";
            var sample=new DataObject(DataFormats.Bitmap,
                BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[]{1,2,3,255,4,5,6,255},8));
            var text=new DataObject(DataFormats.UnicodeText,"sample");
            var single=new DataObject(DataFormats.FileDrop,new[]{file});
            var several=new DataObject(DataFormats.FileDrop,new[]{file,file});
            byte[] last=null;
            pasteWriter=bytes=>{
                last=bytes;created++;
                return Tuple.Create(@"C:\fixture\clipboard-"+created+".png",(Action)delegate{released++;});
            };
            pasteFileExists=path=>path==file;
            Action wait=delegate{
                var clock=Stopwatch.StartNew();
                while(Pasting(a)&&clock.ElapsedMilliseconds<5000){
                    System.Threading.Thread.Sleep(5);
                    Root.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                }
                Check(!Pasting(a),"paste completed");
            };
            string draft=a.Draft;bool live=a.Live,steering=a.Steering;
            try{
                Draft.Text="existing";
                Check(!TryPaste(a,text)&&Draft.Text=="existing","text handled by WPF");
                Check(TryPaste(a,several)&&a.Image==""&&!Pasting(a),"one attachment only");
                Check(TryPaste(a,new DataObject(DataFormats.FileDrop,new[]{@"\\host\share\image.png"}))&&!Pasting(a),"reject UNC");
                Check(TryPaste(a,single),"image file paste");wait();
                Check(a.Image==file&&created==0,"original file");
                Check(TryPaste(a,sample)&&a.Image==file&&!Pasting(a),"do not overwrite");
                ClearAttachment(a);
                Check(released==0,"never delete selected file");
                Check(TryPaste(a,sample),"bitmap paste");Select(b);wait();
                Check(active==b&&a.Image!=""&&b.Image==""&&!a.Sending&&a.Draft=="existing","paste bound to original draft");
                Check(created==1&&LocalImagePreview.Decode(last,true).PixelWidth==2,"PNG encoding");
                Select(a);
                a.Live=true;SentAttachment(a);
                Check(a.Image==""&&released==0,"keep through turn");
                var png=new DataObject("PNG",new MemoryStream(last));
                Check(TryPaste(a,png),"PNG stream paste");wait();
                Check(created==2&&a.Image!="","new draft during turn");
                FinishAttachment(a);a.Live=false;
                Check(released==1&&a.Image!="","completed turn protects next draft");
                ReplaceAttachment(a,file);Check(a.Image==file&&released==2,"release replaced screenshot");
                DetachPaste(a);ClearAttachment(a);DiscardQueuedPaste(file);
                Check(released==2&&queuedPastes.Count==0,"queued local file is never owned");
                Func<string> enqueue=delegate{
                    Check(TryPaste(a,sample),"queue source bitmap");wait();
                    string path=a.Image;DetachPaste(a);a.Image="";
                    Check(queuedPastes.ContainsKey(path),"queued ownership");return path;
                };
                string first=enqueue(),second=enqueue();
                TryPaste(a,sample);wait();string next=a.Image;
                Check(created==5&&released==2&&next!="","queue and draft coexist");
                DiscardQueuedPaste(second);DiscardQueuedPaste(second);
                Check(released==3&&queuedPastes.ContainsKey(first),"discard exactly one queued screenshot");
                a.Live=true;SentQueuedPaste(a,first);DiscardQueuedPaste(first);
                Check(released==3&&a.Image==next&&queuedPastes.Count==0,"defer queued cleanup through turn");
                FinishAttachment(a);a.Live=false;
                Check(released==4&&a.Image==next,"finish queued turn preserves draft");
                DetachPaste(a);a.Image="";SentQueuedPaste(a,next);
                Check(released==5,"early turn completion");
                a.Live=true;TryPaste(a,sample);wait();SentAttachment(a);
                for(int i=0;i<2;i++){
                    a.Steering=true;
                    Check(TryPaste(a,sample)&&!Pasting(a)&&a.Image=="","busy steer blocks paste");
                    a.Steering=false;TryPaste(a,sample);wait();SentSteerPaste(a);
                    Check(a.Image==""&&released==5,"steering keeps all screenshots");
                }
                FinishAttachment(a);a.Live=false;
                Check(released==8,"release original and both steer images");
                enqueue();TryPaste(a,sample);wait();ClosePaste();
                Check(released==10&&queuedPastes.Count==0&&a.Image==""&&Draft.Text=="existing","close releases draft and queue");
                Console.WriteLine("PASS in-memory paste, ownership, cross-seat isolation, queue, send and cleanup. No system clipboard.");
            }finally{
                ClosePaste();a.Live=live;a.Steering=steering;a.Image="";pasteWriter=writer;pasteFileExists=exists;
                Select(a);Draft.Text=draft;Repaint();
            }
        }
    }
}
