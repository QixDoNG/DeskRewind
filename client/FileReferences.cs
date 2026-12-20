using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace DeskRewind
{
    // No file lookup at render time, including while a response is streaming.
    internal static class FileReferences
    {
        private static readonly Regex Citation=new Regex(
            @"\G:{1,2}codex-file-citation\{[ \t]*(?:(?<key>[a-zA-Z_][\w-]*)[ \t]*=[ \t]*""(?<value>[^""\r\n]*)""[ \t]*)+\}",
            RegexOptions.CultureInvariant);
        private static readonly HashSet<string> Documents=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
            ".pdf",".txt",".md",".docx",".xlsx",".pptx",".csv",".odt",".ods",".odp",
            ".png",".jpg",".jpeg",".gif",".webp",".bmp",".tif",".tiff",
            ".mp4",".mov",".m4v",".webm",".mkv",".mp3",".wav",".flac",".m4a",".ogg"
        };

        internal static bool CanOpen(string path){return Documents.Contains(Path.GetExtension(path));}

        // Some history exports wrap between attributes. Never join unrelated
        // paragraphs or change a path inside a quoted value.
        internal static string JoinAttributes(string first,string[] lines,ref int line)
        {
            int pos=first.LastIndexOf(":codex-file-citation{",StringComparison.Ordinal);
            if(pos<0||first.IndexOf('}',pos)>=0)return first;
            string candidate=first;
            for(int i=line+1;i<lines.Length&&i<=line+4;i++){
                if(candidate.Length+lines[i].Length>1535)break;
                var end=candidate.TrimEnd();
                if(!end.EndsWith("\"",StringComparison.Ordinal)&&!end.EndsWith("{",StringComparison.Ordinal))break;
                candidate+=" "+lines[i].Trim();
                if(candidate.IndexOf('}',pos)<0)continue;
                int after;string label;
                if(At(candidate,pos,out after,out label)==null)break;
                line=i;return candidate;
            }
            return first;
        }

        private static string PathTarget(string raw,bool markdown)
        {
            if(raw.StartsWith("file:///",StringComparison.OrdinalIgnoreCase)){
                raw=raw.Substring(8);markdown=true;
            }
            if(markdown&&raw.IndexOf('%')>=0){
                try{raw=Uri.UnescapeDataString(raw);}catch(UriFormatException){return null;}
            }
            if(raw.Length>3&&raw[1]==':'&&raw[2]=='\\'&&raw[3]=='\\')raw=raw.Replace(@"\\",@"\");
            return LocalDisk.LocalPath(raw);
        }
        internal static string At(string text,int index,out int after,out string label)
        {
            after=index;label="";
            if(text[index]==':'){
                var match=Citation.Match(text,index,Math.Min(1536,text.Length-index));
                if(!match.Success)return null;
                var keys=match.Groups["key"].Captures;
                var values=match.Groups["value"].Captures;
                string raw=null;
                for(int j=0;j<keys.Count;j++){
                    if(keys[j].Value!="path")continue;
                    if(raw!=null)return null;
                    raw=values[j].Value;
                }
                if(raw==null)return null;
                after=index+match.Length;
                return PathTarget(raw,false);
            }
            if(text[index]!='['||(index>0&&(text[index-1]=='!'||text[index-1]=='\\')))return null;
            int close=text.IndexOf(']',index,Math.Min(260,text.Length-index));
            if(close<0||close+1>=text.Length||text[close+1]!='('||
                text.IndexOf('[',index+1,close-index-1)>=0)return null;
            int start=close+2,depth=1;
            for(int j=start;j<Math.Min(text.Length,start+1000);j++){
                if(text[j]=='(')depth++;
                if(text[j]!=')'||--depth!=0)continue;
                string raw=text.Substring(start,j-start).Trim();
                if(raw.Length>1&&raw[0]=='<'&&raw[raw.Length-1]=='>')raw=raw.Substring(1,raw.Length-2);
                label=text.Substring(index+1,close-index-1);
                after=j+1;
                return PathTarget(raw,true);
            }
            return null;
        }

        internal static void Open(string path,bool folder,Action<ProcessStartInfo> start)
        {
            if(String.IsNullOrEmpty(path)||path!=LocalDisk.LocalPath(path)||(!folder&&!CanOpen(path)))
                throw new IOException();
            LocalDisk.Access(path,folder,false,(handle,size)=>{
                // For other types even a misleading Markdown caption cannot
                // choose an executable or pass arguments to the shell.
                string target=folder?path.Substring(0,path.LastIndexOf('\\')+1):path;
                start(new ProcessStartInfo{FileName=target,UseShellExecute=true,Verb="open",
                    WorkingDirectory=Environment.SystemDirectory,ErrorDialog=false});
            });
        }
    }

    internal sealed partial class Transcript
    {
        internal Action<ProcessStartInfo> DocumentLauncher=delegate(ProcessStartInfo request){
            using(Process.Start(request)){}
        };

        private Inline FileButton(string path,string label)
        {
            bool folder=!FileReferences.CanOpen(path);
            string name=Path.GetFileName(path);
            string action=folder?L.T("打开所在文件夹","Show in folder"):L.T("打开","Open");
            var button=new Button{
                FontFamily=Body,FontSize=13.5,Foreground=Purple,Background=Tint,
                Content=new TextBlock{Text=action+"   "+name,TextWrapping=TextWrapping.Wrap},
                MaxWidth=Math.Max(50,width-42),Padding=new Thickness(9,2,9,2),
                BorderThickness=new Thickness(1),Cursor=Cursors.Hand,Tag=path,
                ToolTip=(label!=""&&label!=name?label+"\n":"")+path+L.T("\n右键可复制路径或打开所在文件夹","\nRight-click to copy the path or show this file in its folder")
            };
            System.Windows.Automation.AutomationProperties.SetName(button,action+" "+name);
            button.Click+=delegate{OpenDocument(button,path,folder);};
            var menu=new ContextMenu();
            var reveal=new MenuItem{Header=L.T("打开所在文件夹","Show in folder")};
            reveal.Click+=delegate{OpenDocument(button,path,true);};
            var copy=new MenuItem{Header=L.T("复制完整路径","Copy full path")};
            copy.Click+=delegate{
                try{Clipboard.SetText(path);}
                catch(Exception){FileMessage(button,L.T("剪贴板暂时不可用，请稍后重试。","The clipboard is busy. Try again in a moment."));}
            };
            menu.Items.Add(reveal);menu.Items.Add(copy);button.ContextMenu=menu;
            return new InlineUIContainer(button){BaselineAlignment=BaselineAlignment.Center};
        }
        private static void FileMessage(Button b,string message)
        {
            var owner=Window.GetWindow(b);
            if(owner!=null&&owner.IsVisible&&b.IsVisible)
                MessageBox.Show(owner,message,"DeskRewind",MessageBoxButton.OK,MessageBoxImage.Information);
        }
        private void OpenDocument(Button b,string path,bool folder)
        {
            if(!b.IsEnabled)return;
            b.IsEnabled=false;
            var start=DocumentLauncher;
            var ui=b.Dispatcher;
            ThreadPool.QueueUserWorkItem(delegate{
                bool failed=false;
                try{FileReferences.Open(path,folder,start);}
                catch(Exception){failed=true;}
                if(ui.HasShutdownStarted)return;
                ui.BeginInvoke(new Action(delegate{
                    b.IsEnabled=true;
                    if(failed)FileMessage(b,(folder?L.T("无法打开所在文件夹。","Can’t open the containing folder."):L.T("无法打开文件，请检查文件位置和默认应用。","Can’t open the file. Check the path and your default app."))+
                        L.T("\n仅支持本机固定磁盘上的普通路径。可右键复制完整路径。\n\n","\nOnly standard paths on local fixed drives can be opened. Right-click to copy the full path.\n\n")+path);
                }));
            });
        }
    }
}
