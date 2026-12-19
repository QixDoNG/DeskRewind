using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private const int PasteLimit=12*1024*1024;
        private readonly Dictionary<Chat,object> pasteJobs=new Dictionary<Chat,object>();
        // Only screenshots created here have a cleanup action. Dropped or
        // manually chosen files always stay in the user's ownership.
        private readonly Dictionary<Chat,Action> pasteDrafts=new Dictionary<Chat,Action>();
        private readonly Dictionary<string,Action> queuedPastes=new Dictionary<string,Action>(StringComparer.Ordinal);
        private readonly Dictionary<Chat,Action> pasteTurns=new Dictionary<Chat,Action>();
        private Func<byte[],Tuple<string,Action>> pasteWriter=SavePaste;
        private Func<string,bool> pasteFileExists=LocalPasteFile;

        private void SetupPaste()
        {
            // TextBox's Paste command can be disabled for bitmap-only data.
            // Inspect Ctrl+V on the editor itself, leaving plain text to WPF.
            Draft.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key!=Key.V||Keyboard.Modifiers!=ModifierKeys.Control||active==null||preview||shutting)return;
                var seat=active;
                try{e.Handled=TryPaste(seat,Clipboard.GetDataObject());}
                catch(Exception){e.Handled=true;Message("无法读取剪贴板，请稍后重新粘贴。");}
            };
        }
        private bool Pasting(Chat t){return t!=null&&pasteJobs.ContainsKey(t);}

        private bool TryPaste(Chat t,IDataObject data)
        {
            if(data==null)return false;
            bool files=data.GetDataPresent(DataFormats.FileDrop,false);
            string png=data.GetDataPresent("PNG",false)?"PNG":data.GetDataPresent("image/png",false)?"image/png":null;
            if(!files&&png==null&&!data.GetDataPresent(DataFormats.Bitmap,true))return false;
            if(t!=active||t.Sending||t.Steering||shutting)return true;
            if(t.Image!=""){Message("已有一张附件，请先点附件上的 × 移除，再粘贴。");return true;}
            if(Pasting(t)){Message("正在读取图片，请稍候。");return true;}
            if(files){
                var paths=data.GetData(DataFormats.FileDrop,false) as string[];
                if(paths==null||paths.Length!=1){Message("一次只能附一张图片，请单独复制一个文件。");return true;}
                string path=WorkspacePath(paths[0]);
                string ext=(Path.GetExtension(path)??"").ToLowerInvariant();
                if(path==null||(ext!=".png"&&ext!=".jpg"&&ext!=".jpeg"&&ext!=".webp")){
                    Message("请粘贴本机 PNG、JPG 或 WebP 图片文件。");return true;
                }
                PreparePaste(t,path,null,null);
                return true;
            }
            // Copy clipboard-owned data on the UI thread, before asynchronous
            // encoding. Never retain the clipboard object or a live stream.
            byte[] source=null;
            if(png!=null){
                object raw=data.GetData(png,false);
                var stream=raw as MemoryStream;
                var bytes=raw as byte[];
                if(stream!=null&&stream.Length<=PasteLimit)source=stream.ToArray();
                if(bytes!=null&&bytes.Length<=PasteLimit)source=(byte[])bytes.Clone();
            }
            BitmapSource image=null;
            if(source==null){
                image=data.GetData(DataFormats.Bitmap,true) as BitmapSource;
                if(image==null||!FitsPaste(image)){Message("无法读取截图，请改用「图片」选择文件。");return true;}
                if(!image.IsFrozen)image=(BitmapSource)image.GetAsFrozen();
            }
            PreparePaste(t,null,source,image);
            return true;
        }
        private static bool FitsPaste(BitmapSource image){
            return image.PixelWidth<=8192&&image.PixelHeight<=8192&&(long)image.PixelWidth*image.PixelHeight<=12000000;
        }
        private static bool LocalPasteFile(string path){
            var type=new DriveInfo(Path.GetPathRoot(path)).DriveType;
            return (type==DriveType.Fixed||type==DriveType.Removable)&&File.Exists(path);
        }
        private static byte[] EncodePaste(byte[] source,BitmapSource bitmap)
        {
            var image=source==null?bitmap:LocalImagePreview.Decode(source,true);
            if(!FitsPaste(image))throw new InvalidDataException();
            using(var stream=new MemoryStream()){
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                encoder.Save(stream);
                if(stream.Length>PasteLimit)throw new InvalidDataException();
                return stream.ToArray();
            }
        }
        private async void PreparePaste(Chat t,string file,byte[] png,BitmapSource image)
        {
            var token=new object();
            pasteJobs.Add(t,token);
            Message("正在读取图片…");
            try{
                byte[] encoded=null;
                if(file==null)encoded=await Task.Run(()=>EncodePaste(png,image));
                else if(!await Task.Run(()=>pasteFileExists(file)))throw new IOException();
                object current;
                if(shutting||!pasteJobs.TryGetValue(t,out current)||current!=token||
                    !tabs.Contains(t)||t.Sending||t.Steering||t.Image!="")return;
                if(file!=null)t.Image=file;
                else{
                    var saved=pasteWriter(encoded);
                    pasteDrafts.Add(t,saved.Item2);t.Image=saved.Item1;
                }
                if(active==t)Message("已附上图片，点击附件上的 × 可移除。");
            }catch(Exception){
                object current;
                if(active==t&&!shutting&&pasteJobs.TryGetValue(t,out current)&&current==token)
                    Message(file==null?"未能粘贴截图。支持 12 MiB、1200 万像素以内，单边至多 8192 像素。":"本机图片不存在或不可读，请重新选择。");
            }finally{
                object current;
                if(pasteJobs.TryGetValue(t,out current)&&current==token){
                    pasteJobs.Remove(t);
                    if(!shutting){RenderLibrary();if(active==t)Header();}
                }
            }
        }

        private static Tuple<string,Action> SavePaste(byte[] png)
        {
            string dir=Path.Combine(ViewState.Root,"Paste");
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"clipboard-"+Guid.NewGuid().ToString("N")+".png");
            // Keep a read handle without delete sharing until cleanup. A
            // successful CreateNew is required before any deletion is possible.
            var writer=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
            FileStream guard=null;
            Action release=delegate{
                if(guard!=null)guard.Dispose();
                File.Delete(path);
            };
            try{
                using(writer){
                    writer.Write(png,0,png.Length);writer.Flush();
                    guard=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                }
                return Tuple.Create(path,release);
            }catch{release();throw;}
        }
        private void ReleasePaste<TKey>(Dictionary<TKey,Action> owners,TKey key)
        {
            Action release;
            if(!owners.TryGetValue(key,out release))return;
            owners.Remove(key);
            foreach(Action cleanup in release.GetInvocationList()){
                try{cleanup();}
                catch(Exception){if(!shutting)Message("临时截图仍被占用，未能移除。");}
            }
        }
        private void ClearAttachment(Chat t){
            pasteJobs.Remove(t);t.Image="";ReleasePaste(pasteDrafts,t);
        }
        private void ReplaceAttachment(Chat t,string path){
            if(t.Sending||t.Steering||t.Image==path)return;
            ClearAttachment(t);t.Image=path;
        }
        // A queued screenshot is independent of the next draft, even when
        // another paste happens on the same seat before this turn starts.
        private void DetachPaste(Chat t){
            Action release;
            if(String.IsNullOrEmpty(t.Image)||!pasteDrafts.TryGetValue(t,out release))return;
            queuedPastes.Add(t.Image,release);
            pasteDrafts.Remove(t);
        }
        private void DiscardQueuedPaste(string path){
            if(!String.IsNullOrEmpty(path))ReleasePaste(queuedPastes,path);
        }
        private void HoldForTurn(Chat t,Action release){
            Action previous;
            pasteTurns.TryGetValue(t,out previous);
            pasteTurns[t]=previous+release;
        }
        private void SentQueuedPaste(Chat t,string path){
            Action release;
            if(String.IsNullOrEmpty(path)||!queuedPastes.TryGetValue(path,out release))return;
            // A fast turn can have completed before turn/start returned.
            if(!t.Live){DiscardQueuedPaste(path);return;}
            queuedPastes.Remove(path);
            HoldForTurn(t,release);
        }
        private void SentAttachment(Chat t){
            Action release;
            if(t.Live&&pasteDrafts.TryGetValue(t,out release)){
                pasteDrafts.Remove(t);HoldForTurn(t,release);
            }
            ClearAttachment(t);
        }
        private void SentSteerPaste(Chat t){SentAttachment(t);}
        private void FinishAttachment(Chat t){ReleasePaste(pasteTurns,t);}
        private void ClosePaste(){
            pasteJobs.Clear();
            foreach(var t in pasteDrafts.Keys.ToArray())ClearAttachment(t);
            foreach(var path in queuedPastes.Keys.ToArray())DiscardQueuedPaste(path);
            foreach(var t in pasteTurns.Keys.ToArray())FinishAttachment(t);
        }
    }
}
