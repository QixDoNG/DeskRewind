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
        internal bool BrowserHostMissing;
    }
    internal sealed partial class Studio
    {
        private const string ChromePlugin="plugin://chrome@openai-bundled";
        // Match only a known error from the browser runtime, never user text,
        // page content, an unavailable website or an ordinary login prompt.
        private const string HostError="The browser access host is unavailable";
        internal const string HostHint="当前任务无法连接浏览器服务。请等任务结束，再点「Chrome」在官方客户端继续。";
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
        private void ChromeStatus(Chat t)
        {
            var control=B("Chrome");
            control.Content=t.BrowserHostMissing?"Chrome ! ▾":"Chrome ▾";
            control.ToolTip=t.BrowserHostMissing?HostHint:"引用已安装的 Chrome 插件，或在官方客户端继续";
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
            if(t.BrowserHostMissing)menu.Items.Add(new MenuItem{Header="上次未能连接浏览器服务",IsEnabled=false});
            var insert=new MenuItem{Header="在本工位引用 @Chrome",IsEnabled=!t.Sending&&!t.Steering};
            insert.Click+=delegate{AddChrome(t);};menu.Items.Add(insert);
            menu.Items.Add(new Separator());
            if(t.New)menu.Items.Add(new MenuItem{Header=t.Folder==""?"官方另建对话，请在官方选择项目和目录":"会带上工作目录，发送前请在官方核对项目",IsEnabled=false});
            var launch=new MenuItem{Header=t.New?"到官方新建 @Chrome 对话  ↗":"在官方打开这条对话  ↗",IsEnabled=OfficialLink(t)!=null,
                ToolTip="打开官方客户端。不会自动提交消息、转移图片或更改本工位。请勿在两端同时发送。"};
            if(t.BrowserHostMissing)launch.FontWeight=FontWeights.Bold;
            launch.Click+=delegate{OpenOfficial(t,false);};menu.Items.Add(launch);
            var copy=new MenuItem{Header="复制 @Chrome 和草稿文字并在官方打开  ↗",IsEnabled=OfficialLink(t)!=null&&t.Draft.Trim()!="",
                ToolTip="替换剪贴板中的内容。在官方窗口粘贴后核对再发送，附件和自定义设置不随草稿转移。"};
            copy.Click+=delegate{OpenOfficial(t,true);};menu.Items.Add(copy);
            if(OfficialLink(t)==null)menu.Items.Add(new MenuItem{Header="请先完成任务、处理队列或刷新状态",IsEnabled=false});
            menu.IsOpen=true;
        }
        private async void AddChrome(Chat t)
        {
            if(preview||pipe==null||t!=active||Draft.IsReadOnly)return;
            string folder=t.Folder;
            var service=pipe;
            Message("正在核对本工位的 Chrome 插件…");
            var entries=await ReadMentionCatalog(service,folder,"plugin");
            if(shutting||t!=active||service!=pipe||t.Folder!=folder||Draft.IsReadOnly)return;
            var chrome=entries.FirstOrDefault(e=>e.Path==ChromePlugin);
            if(chrome==null){Message("没有可用的官方 Chrome 插件。可从 Chrome 菜单在官方客户端继续。");return;}
            string token=InsertToken(t,chrome);
            if(!Draft.Text.Contains(token)){
                int caret=Draft.CaretIndex;
                string prefix=token+" ";
                Draft.Text=prefix+Draft.Text;Draft.CaretIndex=caret+prefix.Length;
            }
            Draft.Focus();CloseMentions();
            Message("已引用 Chrome。连接和站点登录状态以任务运行时为准。");
        }
        private static string ChromeText(string text){
            var clean=text.Replace("@[Chrome]","@Chrome").Replace("@[chrome]","@Chrome").TrimStart();
            return clean.StartsWith("@Chrome ",StringComparison.OrdinalIgnoreCase)?clean:"@Chrome "+clean;
        }
        private void OpenOfficial(Chat t,bool copy)
        {
            if(preview||shutting||t!=active)return;
            string target=OfficialLink(t);
            if(target==null||Pasting(t)){Message("请等任务或图片处理结束后再打开。");return;}
            if(t.New&&t.Folder!=""&&!Directory.Exists(WorkspacePath(t.Folder))){
                Message("原工作目录不可用，请先核对目录。");return;
            }
            if(copy){
                try{Clipboard.SetText(ChromeText(t.Draft));}
                catch{Message("剪贴板暂不可用，草稿已保留。");return;}
            }
            try{
                using(Process.Start(new ProcessStartInfo(target){UseShellExecute=true,Verb="open",ErrorDialog=false})){}
                Message((copy?"已复制文字，请在官方窗口粘贴并核对。":"已请求打开官方窗口。")+"两边不要同时发送，返回后可点「重新读取」。");
            }catch{Message("无法启动官方客户端，请检查是否安装了支持 codex 链接的桌面版。");}
        }
    }
}
