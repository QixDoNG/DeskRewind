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
        private void SetupExitFixture()
        {
            Check(preview,"exit tests are offline");
            Sample();
            var wait=tabs[1];wait.Live=true;
            wait.Prompts.Add(Packet(new{method="item/tool/requestUserInput"}));
            var work=tabs[2];work.Live=true;
            for(int i=0;i<2;i++)work.Outbox.Add(new QueuedMessage{Text="private queue"});
            tabs[4].Draft="private draft";tabs[4].Files.Add(new AttachedFile(@"D:\private\sketch.png"));
            Select(work);
        }

        private static void ArrangeExit(ExitReview review,int width,int height)
        {
            review.Panel.Measure(new Size(width,height));
            review.Panel.Arrange(new Rect(0,0,width,height));
            review.Panel.UpdateLayout();
        }
        internal void RenderExitFixture(string path)
        {
            SetupExitFixture();
            var review=new ExitReview(this,ExitSeats(),delegate{});
            const int w=624,h=354;
            ArrangeExit(review,w,h);
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(review.Panel);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Open(path,FileMode.CreateNew,FileAccess.Write))encoder.Save(file);
        }

        internal void CheckExitReview()
        {
            SetupExitFixture();
            var first=tabs[0];var wait=tabs[1];var work=tabs[2];var done=tabs[3];var draft=tabs[4];
            var seats=ExitSeats();
            Check(seats.Select(s=>s.Number).SequenceEqual(new[]{2,3,5})&&seats[1].Current&&
                seats[0].Task=="等你回复"&&seats[1].Task=="进行中"&&seats[1].Queue=="排队 2 条"&&
                seats[2].Draft=="文字草稿＋图片","exit seat numbers and simultaneous states");
            bool? result=null;
            var review=new ExitReview(this,seats,close=>result=close);
            ArrangeExit(review,624,368);
            var labels=String.Join("\n",Elements<TextBlock>(review.Panel).Select(t=>t.Text));
            Check(labels.Contains("小镇日记")&&labels.Contains("城堡手记")&&labels.Contains(draft.Title)&&
                !labels.Contains("private")&&!labels.Contains("sketch.png"),"project and label without message content");
            Check(review.Stay.IsDefault&&review.Stay.IsCancel&&!review.Leave.IsDefault&&
                review.List.Children.Count==3&&!review.Refresh(),"safe default and stable refresh");
            Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            click(review.Stay);
            Check(result==false&&review.Visit==null&&active==work,"return safely");
            // Two identical aliases must never send a jump to the wrong object.
            prefs.Aliases[wait.Id]=prefs.Aliases[draft.Id]="同名";
            Check(review.Refresh(),"alias refresh");
            var target=(Button)review.List.Children[2];result=null;
            tabs.Reverse();
            click(target);
            Check(result==false&&review.Visit==draft,"jump tracks the chat, not the index");
            tabs.Reverse();
            VisitExitSeat(review.Visit);
            Check(active==draft&&Draft.Text=="private draft"&&draft.Files.Single().Path.EndsWith("sketch.png")&&
                work.Outbox.Count==2&&wait.Prompts.Count==1,"jump preserved draft, queue and request");

            first.Draft="\r\n ";done.Files.Add(new AttachedFile("photo.png"));
            var extra=new Chat("new-exit","新对话"){DraftTitle="仅有标题",Ready=true};tabs.Add(extra);
            pasteJobs[wait]=new object();
            work.QueuePaused=true;
            wait.Prompts.Add(Packet(new{method="item/fileChange/requestApproval"}));
            done.Unknown=true;
            var full=ExitSeats();
            Check(full.Count==6&&full.Any(s=>s.Draft=="标题草稿"&&s.Title=="仅有标题")&&
                full.Any(s=>s.Draft=="空白草稿")&&full.Any(s=>s.Draft=="图片草稿"&&s.Task=="发送状态未知")&&
                full.Any(s=>s.Paste!=""&&s.Task=="待处理请求 2 项")&&full.Any(s=>s.Queue=="队列暂停 2 条"),"all draft sources");
            result=null;
            review=new ExitReview(this,full,close=>result=close);
            ArrangeExit(review,520,295);
            Check(Elements<ScrollViewer>(review.Panel).Any(s=>s.ScrollableHeight>0),"scrolling at constrained height");
            work.QueuePaused=false;work.Sending=true;work.QueueSending=work.Outbox[0];
            click(review.Leave);
            Check(!result.HasValue&&ExitSeats().Any(s=>s.Queue=="排队 1 条"&&s.Task=="队列发送中"),"recheck before exit, no duplicate head");
            click(review.Leave);Check(result==true,"explicit exit only");
            tabs.Remove(extra);pasteJobs.Clear();first.Draft="";done.Files.Clear();done.Unknown=false;
            wait.Prompts.Clear();wait.Live=false;
            work.Sending=work.Live=false;work.QueueSending=null;work.Outbox.Clear();
            Draft.Clear();draft.Files.Clear();first.External=true;
            Check(review.Refresh()&&ExitSeats().Count==0&&ConfirmExit(),"idle and external work do not prompt");
            Console.WriteLine("PASS per-seat exit review, task and queue transitions, title, text, image and paste drafts, safe return and exact chat routing.");
        }
    }
}
