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
    // Only a screenshot created by this process carries a cleanup action.
    // A path in a file drop, including one in the Paste folder, never grants ownership.
    internal sealed class AttachedFile
    {
        internal readonly string Path;
        internal readonly bool Image;
        internal Action Cleanup;
        internal AttachedFile(string path,Action cleanup=null)
        {
            Path=path;Cleanup=cleanup;
            string ext=System.IO.Path.GetExtension(path).ToLowerInvariant();
            Image=ext==".png"||ext==".jpg"||ext==".jpeg"||ext==".webp";
        }
    }

    internal sealed partial class Chat
    {
        internal readonly List<AttachedFile> Files=new List<AttachedFile>();
    }

    internal sealed partial class Studio
    {
        private const int PasteLimit=12*1024*1024;
        private readonly Dictionary<Chat,object> pasteJobs=new Dictionary<Chat,object>();
        private readonly Dictionary<Chat,List<AttachedFile>> pasteTurns=new Dictionary<Chat,List<AttachedFile>>();
        private Func<byte[],Tuple<string,Action>> pasteWriter=SavePaste;
        private Func<string,bool> pasteFileExists=LocalPasteFile;

        private void SetupPaste()
        {
            SetupFileDrop();
            // WPF can disable the normal Paste command for non-text formats.
            Draft.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(!(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control||
                    e.Key==Key.Insert&&Keyboard.Modifiers==ModifierKeys.Shift)||active==null||preview||shutting)return;
                var seat=active;
                try{e.Handled=TryPaste(seat,Clipboard.GetDataObject());}
                catch(Exception){e.Handled=true;Message(L.T("无法读取剪贴板，请稍后重新粘贴。","Can’t read the clipboard. Try pasting again."));}
            };
        }
        private bool Pasting(Chat t){return t!=null&&pasteJobs.ContainsKey(t);}
        private bool CanAttach(Chat t)
        {
            return t!=null&&t==active&&!progressOpen&&!shutting&&!t.Sending&&!t.Steering&&!Pasting(t);
        }
        private bool TryPaste(Chat t,IDataObject data)
        {
            if(data==null)return false;
            bool files=data.GetDataPresent(DataFormats.FileDrop,false);
            string png=data.GetDataPresent("PNG",false)?"PNG":data.GetDataPresent("image/png",false)?"image/png":null;
            if(!files&&png==null&&!data.GetDataPresent(DataFormats.Bitmap,true))return false;
            if(!CanAttach(t)){
                if(t==active&&Pasting(t))Message(L.T("正在添加附件，请稍候。","Wait for the attachments to finish loading."));
                return true;
            }
            if(files){
                AddFiles(t,data.GetData(DataFormats.FileDrop,false) as string[]);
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
                if(image==null||!FitsPaste(image)){Message(L.T("无法读取截图，请点「＋ 文件」选择图片。","Can’t read the screenshot. Choose + Files to attach it instead."));return true;}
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
        private void AddFiles(Chat t,string[] paths)
        {
            if(!CanAttach(t))return;
            if(paths==null||paths.Length==0){
                Message(L.T("请先将文件保存到本机，再添加附件。","Save the files to a local drive first."));return;
            }
            var seen=new HashSet<string>(t.Files.Select(f=>f.Path),StringComparer.OrdinalIgnoreCase);
            var pending=new List<string>();
            int invalid=0;
            foreach(var raw in paths){
                string path=WorkspacePath(raw);
                if(path==null||LocalDisk.LocalPath(path)!=path){invalid++;continue;}
                if(seen.Add(path))pending.Add(path);
            }
            if(pending.Count==0){
                Message(invalid>0?L.T("请选择本机上的普通文件。","Choose files on a local drive."):
                    L.T("这些文件已在草稿中。","These files are already attached."));return;
            }
            PreparePaste(t,pending,null,null,invalid);
        }
        private bool FileReady(string path)
        {
            try{return pasteFileExists(path);}catch(Exception){return false;}
        }
        private bool FilesReady(Chat t,IEnumerable<AttachedFile> files)
        {
            var missing=files.FirstOrDefault(f=>!FileReady(f.Path));
            if(missing==null)return true;
            if(t==active)Message(L.T("未发送，附件已移动或不可用。请核对 ","Not sent. Check the missing or unavailable file ")+Path.GetFileName(missing.Path));
            return false;
        }
        private async void PreparePaste(Chat t,List<string> files,byte[] png,BitmapSource image,int skipped=0)
        {
            var token=new object();
            pasteJobs.Add(t,token);
            Message(L.T("正在添加附件…","Adding attachments…"));
            try{
                byte[] encoded=null;
                List<string> valid=null;
                if(files==null)encoded=await Task.Run(()=>EncodePaste(png,image));
                else valid=await Task.Run(()=>files.Where(FileReady).ToList());
                object current;
                if(shutting||!pasteJobs.TryGetValue(t,out current)||current!=token||
                    !tabs.Contains(t)||t.Sending||t.Steering)return;
                if(files==null){
                    var saved=pasteWriter(encoded);
                    t.Files.Add(new AttachedFile(saved.Item1,saved.Item2));
                }else{
                    skipped+=files.Count-valid.Count;
                    foreach(string path in valid)t.Files.Add(new AttachedFile(path));
                }
                if(active==t){
                    string count=files==null?L.T("已粘贴截图。","Screenshot attached."):
                        L.T("已添加 "+valid.Count+" 个文件。",L.Count(valid.Count," 个文件","file")+" attached.");
                    Message(count+(skipped>0?L.T(" 已跳过 "+skipped+" 项，请检查文件夹、路径或文件是否可用。"," Skipped "+skipped+" folders or unavailable files."):
                        t.Files.Any(f=>!f.Image)?L.T(" 文档等按本机路径引用，请保留原文件。"," Documents are linked by local path. Keep the originals in place."):
                        L.T(" 点 × 可移除。"," Click × to remove.")));
                }
            }catch(Exception){
                object current;
                if(active==t&&!shutting&&pasteJobs.TryGetValue(t,out current)&&current==token)
                    Message(files==null?L.T("未能粘贴截图。支持 12 MiB、1200 万像素以内，单边至多 8192 像素。","Couldn’t paste. Use an image up to 12 MiB and 12 megapixels, with no side longer than 8,192 pixels."):L.T("未能添加文件，请重新选择。","Couldn’t attach the files. Choose them again."));
            }finally{
                object current;
                if(pasteJobs.TryGetValue(t,out current)&&current==token){
                    pasteJobs.Remove(t);
                    if(!shutting){RenderLibrary();if(active==t)Header();ScheduleQueue(t);}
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
        private void ReleaseFiles(IEnumerable<AttachedFile> files)
        {
            foreach(var file in files){
                var cleanup=file.Cleanup;
                if(cleanup==null)continue;
                file.Cleanup=null;
                try{cleanup();}
                catch(Exception){if(!shutting)Message(L.T("临时截图仍被占用，未能移除。","The temporary screenshot is still in use. Couldn’t remove it."));}
            }
        }
        private void ClearAttachment(Chat t)
        {
            pasteJobs.Remove(t);ReleaseFiles(t.Files);t.Files.Clear();
        }
        private void SentFiles(Chat t,IEnumerable<AttachedFile> files)
        {
            // A turn can finish before the acknowledgement. Keep only temporary
            // screenshots until completion, including any sent while steering.
            if(!t.Live){ReleaseFiles(files);return;}
            foreach(var file in files.Where(f=>f.Cleanup!=null)){
                List<AttachedFile> held;
                if(!pasteTurns.TryGetValue(t,out held))pasteTurns[t]=held=new List<AttachedFile>();
                held.Add(file);
            }
        }
        private void FinishAttachment(Chat t)
        {
            List<AttachedFile> held;
            if(!pasteTurns.TryGetValue(t,out held))return;
            pasteTurns.Remove(t);ReleaseFiles(held);
        }
        private void ClosePaste()
        {
            pasteJobs.Clear();
            foreach(var t in tabs){
                ClearAttachment(t);
                foreach(var item in t.Outbox)ReleaseFiles(item.Files);
            }
            foreach(var t in pasteTurns.Keys.ToArray())FinishAttachment(t);
        }
    }
}
