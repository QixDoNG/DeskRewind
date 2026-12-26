using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        internal string DraftTitle="",ParentFolder="";
        internal bool Independent;
        internal bool Standalone {get{return Independent||New&&Folder=="";}}
        internal bool HasDraft {get{return Draft!=""||Files.Count>0||New&&DraftTitle.Trim()!="";}}
        internal string ProposedTitle(string text){
            return DraftTitle.Trim()!=""?DraftTitle.Trim():text.Trim()!=""?Json.Short(text,75):
                Files.Exists(f=>!f.Image)?L.T("文件对话","File chat"):L.T("图片对话","Image chat");
        }
    }

    internal sealed partial class Studio
    {
        private static readonly string DefaultChats=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeskRewind","Chats");
        private string DefaultParent {get{return WorkspacePath(prefs.ChatParent)??DefaultChats;}}
        private bool showingDraft;
        private void SetupDraft()
        {
            B("DraftProject").Click+=delegate{OpenDraftProjects();};
            var field=Ui<System.Windows.Controls.TextBox>("DraftTitle");
            field.TextChanged+=delegate{
                if(showingDraft||active==null||!active.New||active.Sending)return;
                active.DraftTitle=field.Text;
                Display(Txt("TitleHint"),field.Text.Length==0);
                Txt("Headline").Text=Label(active);
            };
            field.KeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
                if(e.Key==System.Windows.Input.Key.Enter){Draft.Focus();e.Handled=true;}
            };
            field.LostKeyboardFocus+=delegate{if(!showingDraft&&active!=null&&active.New)Repaint();};
            B("ParentFolder").Click+=delegate{
                var t=active;
                if(preview||t==null||!t.New||t.Folder!=""||t.Sending)return;
                using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description=L.T("选择新对话的上级目录，发送时会在里面新建同名子文件夹","Choose a parent folder. DeskRewind creates a subfolder when you first send."),SelectedPath=t.ParentFolder,ShowNewFolderButton=true}){
                    if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK&&active==t&&t.New&&!t.Sending){
                        string path=WorkspacePath(dialog.SelectedPath);
                        if(path==null){Message(L.T("请选择盘符路径。","Choose a folder with a drive letter."));return;}
                        t.ParentFolder=path;ShowDraft(t);
                        Message(L.T("已为本次对话更换上级目录。要沿用到以后，请点「设为默认」。","Folder changed for this chat. Choose Set default to use it for future chats."));
                    }
                }
            };
            B("SaveParent").Click+=delegate{
                if(active==null||!active.New||active.Folder!=""||active.Sending)return;
                prefs.ChatParent=active.ParentFolder;Persist();ShowDraft(active);
                Message((settings==null||savedView!=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(prefs)?
                    L.T("本次运行使用默认目录    ","Default folder for this session    "):L.T("已保存新对话的默认目录    ","Default folder saved    "))+DefaultParent);
            };
        }
        private void ShowDraft(Chat t)
        {
            var bar=Ui<System.Windows.Controls.Grid>("DraftOptions");
            Display(bar,t!=null&&t.New);
            if(t==null||!t.New)return;
            showingDraft=true;
            try{
                var field=Ui<System.Windows.Controls.TextBox>("DraftTitle");
                if(field.Text!=t.DraftTitle)field.Text=t.DraftTitle;
                Display(Txt("TitleHint"),field.Text.Length==0);
                bar.IsEnabled=!t.Sending;
                ShowDraftProject(t);
                bool own=t.Folder=="";
                if(own&&t.ParentFolder=="")t.ParentFolder=DefaultParent;
                var path=own?t.ParentFolder:t.Folder;
                var browse=B("ParentFolder");browse.IsEnabled=own;
                Txt("ParentText").Text=path;
                browse.ToolTip=path+(own?L.T("\n点击更换上级目录，首次发送时新建子文件夹。","\nClick to change the parent folder. A new subfolder is created when you first send."):L.T("\n直接使用这个文件夹。","\nUse this folder directly."));
                Txt("PathLabel").Text=own?L.T("新建到","Create in"):L.T("工作目录","Working folder");
                var save=B("SaveParent");
                Display(save,own);
                bool same=String.Equals(path,DefaultParent,StringComparison.OrdinalIgnoreCase);
                save.IsEnabled=!same;save.Content=same?L.T("默认位置","Default folder"):L.T("设为默认","Set default");
            }finally{showingDraft=false;}
        }
        private static string FolderName(string title)
        {
            var clean=Json.Short(title,32);
            foreach(var c in Path.GetInvalidFileNameChars())clean=clean.Replace(c,'_');
            clean=clean.Trim(' ','.');
            if(clean=="")return L.T("对话","Chat");
            if(System.Text.RegularExpressions.Regex.IsMatch(clean.Split('.')[0].TrimEnd(),@"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                clean="_"+clean;
            return clean;
        }
        // Claim the new leaf atomically, never reusing a pre-existing project.
        [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
        private static extern bool CreateDirectoryW(string path,IntPtr securityAttributes);
        private static string ReserveFolder(string parent,string title)
        {
            parent=WorkspacePath(parent);
            if(parent==null)throw new DirectoryNotFoundException();
            if(String.Equals(parent,DefaultChats,StringComparison.OrdinalIgnoreCase))Directory.CreateDirectory(parent);
            if(!Directory.Exists(parent))throw new DirectoryNotFoundException();
            string leaf=FolderName(title);
            for(int i=1;i<=10000;i++){
                var folder=Path.Combine(parent,leaf+(i==1?"":" ("+i+")"));
                if(folder.Length>245)throw new PathTooLongException();
                if(CreateDirectoryW(folder,IntPtr.Zero))return folder;
                int error=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                if(error!=183&&error!=80)throw new IOException("Cannot create conversation folder");
            }
            throw new IOException("Cannot create unique conversation folder");
        }
        private readonly HashSet<Chat> openingFolders=new HashSet<Chat>();
        private Action<ProcessStartInfo> folderLauncher;

        // Only use a directory supplied for this thread. Never interpret a
        // transcript link, a tool's temporary cwd or Studio's process directory.
        private static string WorkspacePath(string raw)
        {
            if(String.IsNullOrWhiteSpace(raw))return null;
            string path=raw.Replace('/','\\');
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal))path=path.Substring(4);
            if(path.Length<3||path[1]!=':'||path[2]!='\\'||
                !((path[0]>='a'&&path[0]<='z')||(path[0]>='A'&&path[0]<='Z')))return null;
            if(path.IndexOfAny(Path.GetInvalidPathChars())>=0||path.IndexOfAny(new[]{'*','?',':'},2)>=0)return null;
            try{
                string full=Path.GetFullPath(path);
                return full.Length>3?full.TrimEnd('\\'):full;
            }catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
            catch(IOException){return null;}
            catch(System.Security.SecurityException){return null;}
        }

        private void UpdateFolder(Chat t,string path)
        {
            if(String.IsNullOrWhiteSpace(path)||t.Folder==path)return;
            if(t.HasQueue&&!ProjectCatalog.SameDirectory(t.Folder,path))PauseQueue(t);
            t.Folder=path;
            RenderLibrary();
            if(t==active)Header();
        }

        private void RefreshFolderButton(Chat t)
        {
            var button=B("OpenFolder");
            Display(button,t!=null);
            bool known=t!=null&&!String.IsNullOrWhiteSpace(t.Folder);
            bool choose=t!=null&&t.New&&!known;
            Txt("FolderAction").Text=choose?L.T("用已有目录","Use folder"):L.T("打开文件夹","Folder");
            System.Windows.Automation.AutomationProperties.SetName(button,choose?L.T("选择工作文件夹（可选）","Choose working folder (optional)"):L.T("打开工作文件夹","Open working folder"));
            button.IsEnabled=choose?!t.Sending:known&&!openingFolders.Contains(t);
            if(choose){button.ToolTip=L.T("直接使用已有目录，不另建子文件夹    Ctrl + O","Use an existing folder without creating a subfolder    Ctrl + O");return;}
            button.ToolTip=known?L.T("在文件资源管理器中打开    Ctrl + O\n","Show in File Explorer    Ctrl + O\n")+t.Folder:L.T("此对话没有工作目录","This chat has no working folder");
        }

        private static void LaunchFolder(ProcessStartInfo request)
        {
            // ShellExecute accepts the directory itself, without a shell command
            // line or any arguments. Explorer can reuse an existing process.
            var process=Process.Start(request);
            if(process!=null)process.Dispose();
        }

        private void BindDraft(Chat t,string folder)
        {
            if(t!=active||!t.New||t.Sending||t.Folder!=""||shutting)return;
            var path=WorkspacePath(folder);
            if(path==null){Message(L.T("请选择本机可用的盘符目录。","Choose an available folder on a local drive."));return;}
            CloseMentions();t.Folder=path;t.Independent=false;FollowProject(t);Repaint();Draft.Focus();
            Message(L.T("已为这条对话选择工作目录    ","Working folder set to    ")+path);
        }
        private async void OpenWorkspace()
        {
            Chat t=active;
            if(t==null||shutting||folderLauncher==null)return;
            if(t.New&&t.Folder==""){
                if(preview||t.Sending)return;
                using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description=L.T("为当前对话选择可信的工作文件夹","Choose a trusted folder for this chat"),ShowNewFolderButton=true}){
                    if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK)BindDraft(t,dialog.SelectedPath);
                }
                return;
            }
            string original=t.Folder;
            string path=WorkspacePath(original);
            if(path==null){Message(L.T("此对话没有可打开的 Windows 盘符目录。","This chat has no folder with a Windows drive letter."));return;}
            if(!openingFolders.Add(t))return;
            RefreshFolderButton(t);
            try{
                // Keep the per-seat guard through this input dispatch even if
                // the thread-pool check completes before its await is reached.
                await Task.Yield();
                if(shutting||active!=t||t.Folder!=original)return;
                // Defer I/O until the click. A removable or mapped drive may
                // take time to answer, so recheck the seat before opening it.
                bool exists=await Task.Run(()=>Directory.Exists(path));
                if(shutting||active!=t||t.Folder!=original)return;
                if(!exists){Message(L.T("找不到工作文件夹，或没有访问权限。  ","Can’t find the folder or access it.  ")+path);return;}
                folderLauncher(new ProcessStartInfo{
                    FileName=path.EndsWith(@"\",StringComparison.Ordinal)?path:path+@"\",
                    UseShellExecute=true,Verb="open",ErrorDialog=false
                });
            }catch(Exception){
                if(!shutting&&active==t)Message(L.T("无法打开工作文件夹，请检查路径和访问权限。  ","Can’t open the folder. Check the path and your permissions.  ")+path);
            }finally{
                openingFolders.Remove(t);
                if(!shutting&&active==t)RefreshFolderButton(t);
            }
        }
    }
}
