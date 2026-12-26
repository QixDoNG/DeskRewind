using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        internal bool BrowserHostMissing,ChromeObserved;
        internal string ChromePluginFolder=null;
    }
    internal sealed partial class Studio
    {
        private const string ChromePlugin="plugin://chrome@openai-bundled";
        // Match only a known error from the browser runtime, never user text,
        // page content, an unavailable website or an ordinary login prompt.
        private const string HostError="The browser access host is unavailable";
        internal static string HostHint {get{return L.T("当前任务无法连接浏览器服务。请等任务结束，再点「Chrome」在官方客户端继续。","This task couldn’t reach the browser. Once it finishes, open the Chrome menu to continue in the Codex app.");}}
        internal static bool BrowserHostFailed(Map item)
        {
            if(item.S("type")!="mcpToolCall"||item.S("server")!="cua_repl"||item.S("tool")!="js")return false;
            if(item.M("error").S("message").Trim()==HostError)return true;
            var result=item.M("result");
            foreach(var block in result.Rows("content")){
                if(block.S("type")!="text")continue;
                var text=block.S("text");
                if(item.S("status")=="failed"&&text.Trim()==HostError)return true;
                if(text.Length>200000||text.IndexOf("Browsers: Error: "+HostError,StringComparison.Ordinal)<0||
                    !text.TrimStart().StartsWith("{",StringComparison.Ordinal))continue;
                try{
                    var inventory=new System.Web.Script.Serialization.JavaScriptSerializer{RecursionLimit=16}.Deserialize<Map>(text);
                    var errors=inventory.Get("errors") as System.Collections.IEnumerable;
                    if(inventory.Get("browsers")!=null&&errors!=null&&errors.Cast<object>().Any(x=>x as string=="Browsers: Error: "+HostError))return true;
                }catch(ArgumentException){}catch(InvalidOperationException){}
            }
            return false;
        }
        private static bool ChromeAvailable(Map item)
        {
            // A completed command alone says nothing about available browsers.
            if(item.S("type")!="mcpToolCall"||item.S("server")!="cua_repl"||
                item.S("tool")!="js"||item.S("status")!="completed")return false;
            foreach(var block in item.M("result").Rows("content")){
                string raw=block.S("text");
                if(block.S("type")!="text"||raw.Length>200000||!raw.TrimStart().StartsWith("{",StringComparison.Ordinal))continue;
                try{
                    var host=new System.Web.Script.Serialization.JavaScriptSerializer{RecursionLimit=16}.Deserialize<Map>(raw);
                    if(host.Rows("browsers").Any(b=>b.S("id")=="chrome"))return true;
                }catch(ArgumentException){}catch(InvalidOperationException){}
            }
            return false;
        }
        private static string BrowserLabel(Chat t)
        {
            if(t.BrowserHostMissing)return L.T("未能连接浏览器服务，可到官方继续","Browser unavailable. Continue in the Codex app.");
            if(t.ChromeObserved)return L.T("本轮已发现 Chrome，网站登录状态待核对","Chrome was available this turn. Check site sign-in separately.");
            if(t.ChromePluginFolder==t.Folder)return L.T("已发现插件，浏览器连接待核对","Plugin found. Browser access hasn’t been verified.");
            return L.T("引用插件时检查，或到官方继续","Check for the plugin or continue in Codex.");
        }
        private void ChromeStatus(Chat t)
        {
            var control=B("Chrome");
            control.Content=t.BrowserHostMissing?"Chrome ! ▾":"Chrome ▾";
            control.ToolTip=t.BrowserHostMissing?HostHint:BrowserLabel(t);
            control.Background=Paint(t.BrowserHostMissing?"#FFD884":"#DBDCD9");
            control.Foreground=Paint(t.BrowserHostMissing?"#643000":"#184942");
        }
        private static string OfficialLink(Chat t){
            if(t==null||t.Busy||t.HasQueue||t.Reading||t.Unknown||t.External)return null;
            if(t.New){
                const string start="codex://threads/new?prompt=%40Chrome%20";
                if(t.Folder=="")return start;
                var path=WorkspacePath(t.Folder);
                return path==null?null:start+"&path="+Uri.EscapeDataString(path);
            }
            Guid id;
            return Guid.TryParseExact(t.Id,"D",out id)?"codex://threads/"+id.ToString("D"):null;
        }
        private void ChromeMenu()
        {
            var t=active;
            if(t==null)return;
            var menu=new ContextMenu{PlacementTarget=B("Chrome"),Placement=PlacementMode.Top};
            menu.Items.Add(new MenuItem{Header=BrowserLabel(t),IsEnabled=false});
            var insert=new MenuItem{Header=L.T("在本工位引用 @Chrome","Mention @Chrome in this chat"),IsEnabled=!t.Sending&&!t.Steering};
            insert.Click+=delegate{AddChrome(t);};menu.Items.Add(insert);
            menu.Items.Add(new Separator());
            if(t.New)menu.Items.Add(new MenuItem{Header=t.Folder==""?L.T("官方另建对话，请在官方选择项目和目录","Choose a project and folder in the Codex app"):L.T("会带上工作目录，发送前请在官方核对项目","The folder carries over. Check the project before sending."),IsEnabled=false});
            var launch=new MenuItem{Header=t.New?L.T("到官方新建 @Chrome 对话  ↗","Start a new @Chrome chat in Codex  ↗"):L.T("在官方打开这条对话  ↗","Open this chat in Codex  ↗"),IsEnabled=OfficialLink(t)!=null,
                ToolTip=L.T("打开官方客户端。不会自动提交消息、转移图片或更改本工位。请勿在两端同时发送。","Opens the Codex app. Nothing is sent, images stay here and this tab stays open. Send from one app at a time.")};
            if(t.BrowserHostMissing)launch.FontWeight=FontWeights.Bold;
            launch.Click+=delegate{OpenOfficial(t,false);};menu.Items.Add(launch);
            var copy=new MenuItem{Header=L.T("复制 @Chrome 和草稿文字并在官方打开  ↗","Copy @Chrome and draft, then open Codex  ↗"),IsEnabled=OfficialLink(t)!=null&&t.Draft.Trim()!="",
                ToolTip=L.T("替换剪贴板中的内容。在官方窗口粘贴后核对再发送，附件和自定义设置不随草稿转移。","Replaces your clipboard. Paste and review the text in Codex before sending. Attachments and custom settings stay here.")};
            copy.Click+=delegate{OpenOfficial(t,true);};menu.Items.Add(copy);
            if(OfficialLink(t)==null)menu.Items.Add(new MenuItem{Header=L.T("请先完成任务、处理队列或刷新状态","Finish the task, check the queue or refresh this chat first"),IsEnabled=false});
            menu.IsOpen=true;
        }
        private async void AddChrome(Chat t)
        {
            if(preview||pipe==null||t!=active||Draft.IsReadOnly)return;
            string folder=t.Folder;
            var service=pipe;
            Message(L.T("正在核对本工位的 Chrome 插件…","Checking Chrome support for this chat…"));
            var entries=await ReadMentionCatalog(service,folder,"plugin");
            if(shutting||t!=active||service!=pipe||t.Folder!=folder||Draft.IsReadOnly)return;
            var chrome=entries.FirstOrDefault(e=>e.Path==ChromePlugin);
            if(chrome==null){Message(L.T("没有可用的官方 Chrome 插件。可从 Chrome 菜单在官方客户端继续。","No Chrome plugin available. Open the Chrome menu to continue in the Codex app."));return;}
            t.ChromePluginFolder=folder;ChromeStatus(t);
            string token=InsertToken(t,chrome);
            if(!Draft.Text.Contains(token)){
                int caret=Draft.CaretIndex;
                string prefix=token+" ";
                Draft.Text=prefix+Draft.Text;Draft.CaretIndex=caret+prefix.Length;
            }
            Draft.Focus();CloseMentions();
            Message(L.T("已引用 Chrome。连接和站点登录状态以任务运行时为准。","Chrome added. Browser access and site sign-in will be checked when the task runs."));
        }
        private static string ChromeText(string text){
            var clean=text.Replace("@[Chrome]","@Chrome").Replace("@[chrome]","@Chrome").TrimStart();
            return clean.StartsWith("@Chrome ",StringComparison.OrdinalIgnoreCase)?clean:"@Chrome "+clean;
        }
        private void OpenOfficial(Chat t,bool copy)
        {
            if(preview||shutting||t!=active)return;
            string target=OfficialLink(t);
            if(target==null||Pasting(t)){Message(L.T("请等任务或图片处理结束后再打开。","Wait for the task or image to finish before opening Codex."));return;}
            if(t.New&&t.Folder!=""&&!Directory.Exists(WorkspacePath(t.Folder))){
                Message(L.T("原工作目录不可用，请先核对目录。","The original folder isn’t available. Check its location first."));return;
            }
            if(copy){
                try{Clipboard.SetText(ChromeText(t.Draft));}
                catch{Message(L.T("剪贴板暂不可用，草稿已保留。","Can’t copy right now. Your draft is safe."));return;}
            }
            try{
                using(Process.Start(new ProcessStartInfo(target){UseShellExecute=true,Verb="open",ErrorDialog=false})){}
                Message((copy?L.T("已复制文字，请在官方窗口粘贴并核对。","Text copied. Paste it in Codex and review it before sending."):L.T("已请求打开官方窗口。","Asked Windows to open Codex."))+L.T("两边不要同时发送，返回后可点「重新读取」。","Send from one app at a time. Choose Reload when you return."));
            }catch{Message(L.T("无法启动官方客户端，请检查是否安装了支持 codex 链接的桌面版。","Can’t open Codex. Check that the desktop app is installed and supports codex links."));}
        }
    }
}
