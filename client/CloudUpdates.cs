using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private string sidebarScope="",cloudState="off";
        private int cloudEpoch;
        private bool readingCloud,launchingCloud;
        private readonly HashSet<string> unlinkedScopes=new HashSet<string>();
        private CloudSnapshot cloudView;
        private readonly DispatcherTimer cloudPulse=new DispatcherTimer(DispatcherPriority.Background);
        private Action<string> cloudLaunch;
        private DateTime lastCloudCheck=DateTime.MinValue;
        private void BindSidebarIdentity(Map account)
        {
            ClearCloudSession();sidebarScope=CloudPair.Identity(account);
            if(sidebarScope!=""){cloudState="checking";RequestCloud(true);}
        }
        private void ClearCloudSession()
        {
            ++cloudEpoch;sidebarScope="";cloudPulse.Stop();
            PublishCloud(null,"off");
        }
        private void SetupCloudUpdates()
        {
            if(preview)return;
            cloudLaunch=link=>{
                using(Process.Start(new ProcessStartInfo(link){UseShellExecute=true,Verb="open"})){}
            };
            cloudPulse.Tick+=async delegate{
                cloudPulse.Stop();
                try{await ScanCloud();}catch{if(!shutting)PublishCloud(null,"error");}
                finally{if(!shutting&&sidebarScope!=""&&!cloudPulse.IsEnabled)ScheduleCloud(window.IsActive?30:120);}
            };
            window.Activated+=delegate{RequestCloud(false);};
        }
        private void StopCloudUpdates(){cloudPulse.Stop();++cloudEpoch;}
        private void ScheduleCloud(double seconds)
        {
            if(preview||shutting||sidebarScope==""||window==null)return;
            cloudPulse.Stop();cloudPulse.Interval=TimeSpan.FromSeconds(seconds);cloudPulse.Start();
        }
        private void RequestCloud(bool force)
        {
            if(!force&&(DateTime.UtcNow-lastCloudCheck).TotalSeconds<4)return;
            ScheduleCloud(force?0.15:0.55);
        }
        private void OnAccountNotification()
        {
            ++cloudEpoch;++indexGeneration;PublishCloud(null,"checking");RequestCloud(true);QueueLocalRefresh();
        }
        private async Task<bool> VerifySidebarIdentity(Pipe service)
        {
            if(shutting||service==null||service!=pipe||!connected)return false;
            int epoch=cloudEpoch;
            try{
                var result=await service.Call("account/read",new{refreshToken=false},6500);
                if(shutting||service!=pipe||!connected||epoch!=cloudEpoch)return false;
                Map acct=result.M("account");
                if(acct!=null&&CloudPair.Identity(acct)==sidebarScope)return true;
                ++indexGeneration;Offline(L.State("账号或工作区已改变，请保留草稿并重启工作台。","Account or workspace changed. Save your drafts and restart Studio."));
            }catch{
                if(service==pipe&&epoch==cloudEpoch&&!shutting)PublishCloud(null,"identity");
            }
            return false;
        }
        private void PublishCloud(CloudSnapshot next,string state)
        {
            if((next==cloudView||next!=null&&next.SameAs(cloudView))&&cloudState==state){
                DrawCloudStatus();return;
            }
            cloudView=next;cloudState=state;cloudButtons.Clear();
            if(!shutting)RedrawLocal(false);
        }
        private bool CurrentCloud(Pipe service,int epoch)
        {
            return !shutting&&connected&&loggedIn&&service!=null&&service==pipe&&epoch==cloudEpoch&&sidebarScope!="";
        }
        private async Task ScanCloud()
        {
            int epoch=cloudEpoch;var service=pipe;var scope=sidebarScope;
            if(!CurrentCloud(service,epoch))return;
            if(unlinkedScopes.Contains(scope)){PublishCloud(null,"disabled");return;}
            if(readingCloud){ScheduleCloud(1);return;}
            readingCloud=true;
            try{
                if(!await VerifySidebarIdentity(service)||!CurrentCloud(service,epoch))return;
                var pair=await Task.Run(()=>CloudPair.Read(scope));
                if(!CurrentCloud(service,epoch))return;
                if(pair==null||pair.Disabled){PublishCloud(null,pair==null?"pair":"disabled");return;}
                var next=await Task.Run(()=>CloudSnapshot.Load());
                if(!CurrentCloud(service,epoch))return;
                if(next==null||!pair.Accept(scope,next)){
                    PublishCloud(null,next==null?"missing":"different");return;
                }
                if(!await VerifySidebarIdentity(service)||!CurrentCloud(service,epoch))return;
                if(next.CachedUtc.Ticks>pair.Stamp)
                    pair.Advance(scope,next).Save();
                lastCloudCheck=DateTime.UtcNow;
                PublishCloud(next,"ready");
            }catch(Exception){
                if(CurrentCloud(service,epoch))PublishCloud(null,"error");
            }finally{readingCloud=false;}
        }

        private void CloudOptions()
        {
            var menu=new ContextMenu();
            var reload=new MenuItem{Header=L.T("刷新本机和云端目录","Refresh both lists"),IsEnabled=connected&&!preview};
            reload.Click+=delegate{QueueLocalRefresh();RequestCloud(true);};
            menu.Items.Add(reload);
            var link=new MenuItem{Header=L.T("用两条对话链接关联账号…","Link with two private chat URLs…"),IsEnabled=connected&&!preview&&sidebarScope!=""};
            link.Click+=delegate{PairCloud();};menu.Items.Add(link);
            var off=new MenuItem{Header=L.T("隐藏云端并解除关联","Hide cloud chats and unlink"),IsEnabled=link.IsEnabled&&cloudState!="disabled"};
            off.Click+=delegate{
                if(sidebarScope=="")return;
                unlinkedScopes.Add(sidebarScope);++cloudEpoch;PublishCloud(null,"disabled");
                try{new CloudPair{Scope=sidebarScope,Disabled=true,Marks=new string[0]}.Save();}
                catch{Message(L.T("本次已隐藏。未能写入解除关联的设置，重启前请检查目录权限。","Cloud chats are hidden for this session. Couldn’t save the preference. Check folder permissions before restarting."));}
            };menu.Items.Add(off);
            menu.PlacementTarget=B("CloudStatus");menu.IsOpen=true;
        }
        private async void PairCloud()
        {
            int epoch=cloudEpoch;var service=pipe;string scope=sidebarScope;
            if(!CurrentCloud(service,epoch)||preview)return;
            var panel=new StackPanel{Margin=new Thickness(16)};
            var hint=Text(L.T("在官方桌面端打开最近对话列表。在同一账号的 ChatGPT 网页中，复制两条最近对话的地址栏链接，每行一条。请勿创建分享链接。仅在本机核对，保存加密的编号摘要。","Open Recents in the desktop app. Paste two recent private chat URLs from the same account’s ChatGPT address bar, one per line. Do not create share links. Studio checks locally and saves only protected ID fingerprints."),13,"#163359");
            hint.TextWrapping=TextWrapping.Wrap;panel.Children.Add(hint);
            var box=new TextBox{Height=83,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,10),Background=System.Windows.Media.Brushes.White,Padding=new Thickness(6)};
            panel.Children.Add(box);
            var dialog=new Window{Title=L.T("关联云端目录","Link cloud chats"),Owner=window,Width=465,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel,ResizeMode=ResizeMode.NoResize};
            var ok=ButtonFor(L.T("仅在本机核对","Check on this PC"),()=>dialog.DialogResult=true);
            ok.HorizontalAlignment=HorizontalAlignment.Right;panel.Children.Add(ok);
            if(dialog.ShowDialog()!=true||!CurrentCloud(service,epoch))return;
            var ids=box.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>CloudRow.FromLink(x.Trim())).ToArray();
            box.Clear();
            if(ids.Length!=2||ids.Contains("")||ids.Distinct().Count()!=2){
                Message(L.T("需要两条不同的 https://chatgpt.com/c/… 私人对话链接。","Use two different private URLs starting with https://chatgpt.com/c/…"));return;
            }
            try{
                var seed=CloudPair.Seed(scope,ids);
                var page=await Task.Run(()=>CloudSnapshot.Load());
                if(!CurrentCloud(service,epoch)||!await VerifySidebarIdentity(service)||!CurrentCloud(service,epoch))return;
                if(!seed.Accept(scope,page)){Message(L.T("最近一页里没找到这两条对话，请在官方客户端刷新后再试。","Both chats must be on the most recent page. Refresh the desktop app and retry."));return;}
                seed.Advance(scope,page).Save();unlinkedScopes.Remove(scope);++cloudEpoch;
                PublishCloud(page,"ready");RequestCloud(true);
            }catch{if(CurrentCloud(service,epoch))Message(L.T("关联失败。请检查桌面端缓存和本机权限。","Couldn’t link. Check the desktop cache and folder permissions."));}
        }
        private async void OpenCloud(CloudRow row)
        {
            if(launchingCloud||cloudView==null||!cloudView.Rows.Contains(row)||cloudLaunch==null)return;
            launchingCloud=true;int epoch=cloudEpoch;var service=pipe;string scope=sidebarScope;
            try{
                if(!preview){
                    if(!await VerifySidebarIdentity(service)||!CurrentCloud(service,epoch))return;
                    var page=await Task.Run(()=>CloudSnapshot.Load());
                    if(!CurrentCloud(service,epoch))return;
                    var pair=CloudPair.Read(scope);
                    if(pair==null||!pair.Accept(scope,page)||!page.Rows.Any(t=>t.Id==row.Id)){
                        PublishCloud(null,"different");RequestCloud(true);
                        Message(L.T("云端目录已变化，已取消打开。","The cloud list changed. Opening cancelled."));return;
                    }
                    if(!await VerifySidebarIdentity(service)||!CurrentCloud(service,epoch))return;
                }
                cloudLaunch(CloudRow.Link(row.Id));
                Message(L.T("已请求浏览器打开这条对话，请使用相同的 ChatGPT 账号。","Opening this chat in your browser. Use the same ChatGPT account."));
            }catch{if(!shutting)Message(L.T("暂时无法打开，请检查账号和默认浏览器。","Can’t open the chat. Check your account and default browser."));}
            finally{launchingCloud=false;}
        }
    }
}
