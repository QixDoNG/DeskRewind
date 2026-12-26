using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        internal void RenderFiles(string path)
        {
            Sample();
            var names=L.English?new[]{"Cover.png","Design brief.pdf","Palette.xlsx","Layout.psd"}:
                new[]{"封面参考.png","设计简报.pdf","配色表.xlsx","版式初稿.psd"};
            foreach(var name in names)active.Files.Add(new AttachedFile(@"D:\Demo\"+name));
            Draft.Text=L.T("对照设计简报，帮我看看封面的配色。","Review the cover palette against the design brief.");
            Header();Layout(1170,800);Layout(1170,800);
            var box=Ui<Grid>("Composer");
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(box.ActualWidth),(int)Math.Ceiling(box.ActualHeight),96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();
            using(var draw=visual.RenderOpen()){
                var bounds=new Rect(0,0,box.ActualWidth,box.ActualHeight);
                draw.DrawRectangle(Paint("#D7D8D5"),null,bounds);
                draw.DrawRectangle(new VisualBrush(box),null,bounds);
            }
            bmp.Render(visual);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Open(path,FileMode.CreateNew,FileAccess.Write))encoder.Save(stream);
        }

        private void CheckPaste()
        {
            var a=active;var b=tabs[1];
            var writer=pasteWriter;var exists=pasteFileExists;
            int created=0,released=0;
            const string file=@"C:\design\空 格.webp",doc=@"C:\design\图 01.pdf",other=@"D:\design\图 01.pdf";
            string[] batch={file,doc,other,@"C:\design\a.xlsx",@"C:\design\标题.fig",@"C:\design\audio.mp3",
                @"C:\design\备注",@"C:\design\sample.png",@"C:\design\draft.docx",@"C:\design\movie.mp4"};
            var sample=new DataObject(DataFormats.Bitmap,
                BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[]{1,2,3,255,4,5,6,255},8));
            var text=new DataObject(DataFormats.UnicodeText,"sample");
            Func<string[],DataObject> shell=paths=>new DataObject(DataFormats.FileDrop,paths);
            byte[] last=null;
            pasteWriter=bytes=>{
                last=bytes;created++;
                return Tuple.Create(@"C:\fixture\clipboard-"+created+".png",(Action)delegate{released++;});
            };
            pasteFileExists=path=>batch.Contains(path)||path.StartsWith(@"C:\fixture\clipboard-");
            Action wait=delegate{
                var clock=Stopwatch.StartNew();
                while(Pasting(a)&&clock.ElapsedMilliseconds<5000){
                    System.Threading.Thread.Sleep(5);
                    Root.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                }
                Check(!Pasting(a),"paste completed");
            };
            Action accept=delegate{SentFiles(a,a.Files);a.Files.Clear();};
            string draft=a.Draft,turn=a.Turn;bool live=a.Live,steering=a.Steering;
            try{
                Draft.Text="existing";
                Check(Ui<DockPanel>("ConversationPane").AllowDrop&&Draft.AllowDrop&&Ui<Border>("Body").AllowDrop&&
                    !TryPaste(a,text)&&!AcceptFileDrop(text,DragDropEffects.Copy)&&
                    Draft.Text=="existing","text handled by WPF");
                Check(!AcceptFileDrop(shell(batch),DragDropEffects.Move),"never allow a shell move");
                Check(TryPaste(a,shell(new[]{@"\\host\share\image.png",@"C:\a:stream","relative.txt"}))&&
                    !Pasting(a)&&a.Files.Count==0,"reject UNC, alternate stream and relative path");
                Check(AcceptFileDrop(shell(batch.Concat(new[]{doc,doc.ToUpperInvariant(),@"C:\missing", @"\\host\share\a"}).ToArray()),
                    DragDropEffects.All),"mixed file drop");
                Select(b);wait();
                Check(active==b&&b.Files.Count==0&&a.Files.Select(f=>f.Path).SequenceEqual(batch)&&a.Draft=="existing"&&created==0,
                    "mixed batch order, case insensitive deduplication and tab isolation");
                Select(a);Layout(900,620);
                var tray=Ui<ScrollViewer>("FileTray");
                var chips=Ui<WrapPanel>("FileChips");
                Check(chips.Children.Count==batch.Length&&tray.ActualHeight<=67&&tray.ScrollableHeight>0&&
                    Draft.ActualHeight>=46,"scrollable file chips preserve composer");
                var parts=Packet(TurnInput(a,a.Draft)).Rows("input").ToArray();
                string body=parts[0].S("text");
                Check(parts.Length==3&&body.StartsWith("existing")&&!body.Contains(file)&&
                    a.Files.Where(f=>!f.Image).All(f=>body.Contains("@\""+f.Path+"\""))&&
                    parts[1].S("type")=="localImage"&&parts[1].S("path")==file&&parts[2].S("path")==batch[7],"document references and native images");
                a.Turn="turn-a";
                Check(Packet(SteerInput(a,a.Draft)).Rows("input").First().S("text")==body,"steer uses the same attachments");
                var remove=Elements<Button>(chips.Children[1]).Single();
                remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(!a.Files.Any(f=>f.Path==doc)&&a.Files.Any(f=>f.Path==other)&&released==0,"remove one same-name file");
                ClearAttachment(a);
                var both=shell(new[]{doc,file});both.SetData(DataFormats.UnicodeText,"ignore shell text");
                Check(TryPaste(a,both),"Explorer clipboard files");wait();
                Check(a.Files.Count==2&&a.Files[0].Path==doc&&a.Draft=="existing","clipboard FileDrop priority");
                Check(TryPaste(a,shell(new[]{doc}))&&!Pasting(a)&&a.Files.Count==2,"repeat paste is idempotent");
                Check(TryPaste(a,sample),"add screenshot to files");wait();
                Check(a.Files.Count==3&&created==1&&LocalImagePreview.Decode(last,true).PixelWidth==2,"mixed screenshot PNG encoding");
                var png=new DataObject("PNG",new MemoryStream(last));
                Check(TryPaste(a,png),"additional PNG stream");wait();
                Check(created==2&&a.Files.Count==4,"multiple screenshots");
                a.Live=true;accept();
                Check(released==0,"keep both screenshots through turn");
                TryPaste(a,sample);wait();FinishAttachment(a);a.Live=false;
                Check(released==2&&a.Files.Count==1,"completed turn protects next draft");
                ClearAttachment(a);Check(released==3,"only release owned screenshot");
                Func<AttachedFile[]> enqueue=delegate{
                    TryPaste(a,sample);wait();
                    var files=a.Files.ToArray();a.Files.Clear();return files;
                };
                var first=enqueue();var second=enqueue();
                TryPaste(a,sample);wait();var next=a.Files.Single();
                ReleaseFiles(second);ReleaseFiles(second);
                Check(released==4&&first[0].Cleanup!=null,"discard exactly one queued screenshot");
                a.Live=true;SentFiles(a,first);FinishAttachment(a);a.Live=false;
                Check(released==5&&a.Files.Single()==next,"queued cleanup preserves draft");
                accept();Check(released==6,"early turn completion");
                a.Live=true;TryPaste(a,sample);wait();accept();
                for(int i=0;i<2;i++){
                    a.Steering=true;
                    Check(TryPaste(a,sample)&&!Pasting(a)&&!AcceptFileDrop(shell(batch),DragDropEffects.Copy)&&a.Files.Count==0,"busy steer blocks paste and drop");
                    a.Steering=false;TryPaste(a,sample);wait();accept();
                    Check(a.Files.Count==0&&released==6,"steering keeps all screenshots");
                }
                FinishAttachment(a);a.Live=false;
                Check(released==9,"release original and both steer images");
                var pending=new QueuedMessage{Text="pending",Files=enqueue()};a.Outbox.Add(pending);
                TryPaste(a,sample);wait();ClosePaste();a.Outbox.Remove(pending);
                Check(released==11&&a.Files.Count==0&&Draft.Text=="existing","close releases draft and queue");
                string dir=Path.Combine(Path.GetTempPath(),"deskrewind-files-"+Guid.NewGuid().ToString("N"));
                string testFile=Path.Combine(dir,"报价 01.csv");
                Directory.CreateDirectory(dir);
                try{
                    File.WriteAllText(testFile,"test,42");
                    pasteFileExists=exists;
                    var windowsFiles=new DataObject();
                    windowsFiles.SetFileDropList(new System.Collections.Specialized.StringCollection{testFile,dir});
                    Check(AcceptFileDrop(windowsFiles,DragDropEffects.Copy),"Windows file list");
                    wait();
                    Check(a.Files.Count==1&&a.Files[0].Path==testFile&&FilesReady(a,a.Files),"real local file, skip folders");
                    ClearAttachment(a);
                    Check(File.ReadAllText(testFile)=="test,42","original file intact");
                    Check(TryPaste(a,windowsFiles),"paste Windows file list");wait();
                    File.Delete(testFile);
                    Check(a.Files.Count==1&&!FilesReady(a,a.Files)&&a.Draft=="existing","missing file blocks delivery without losing draft");
                    ClearAttachment(a);
                }finally{
                    if(File.Exists(testFile))File.Delete(testFile);
                    Directory.Delete(dir);
                }
                Console.WriteLine("PASS mixed drops and clipboard, local refs, native images, scrollable chips, deduplication, steering, queue and screenshot cleanup. No system clipboard.");
            }finally{
                ClosePaste();a.Live=live;a.Turn=turn;a.Steering=steering;pasteWriter=writer;pasteFileExists=exists;
                Select(a);Draft.Text=draft;Repaint();
            }
        }
    }
}
