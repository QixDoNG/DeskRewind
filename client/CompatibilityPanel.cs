using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private readonly DispatcherTimer compatibilityTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMinutes(1)};
        private bool checkingCompatibility,readingCompatibility;
        private string compatibilityDetails=L.State("尚未检查。点右侧刷新按钮检查官方公告、公开接口和本机引擎。","No results yet. Choose Refresh to check release notes, public APIs and your local engine.");

        private void SetupCompatibility()
        {
            B("CompatibilityDetails").Click+=delegate{ShowInfo(L.T("Codex 兼容检查","Codex compatibility"),compatibilityDetails);};
            B("CompatibilityDetails").ToolTip=L.T("查看最近一次检查和对 DR 的影响","View the latest compatibility report");
            B("CompatibilityRefresh").Click+=delegate{RefreshCompatibility();};
            if(preview)ShowCompatibility(L.State("本机通过 · 有新版","Update available"),0,L.State("示例结果","Sample report"));
        }
        private void MonitorCompatibility()
        {
            if(preview)return;
            compatibilityTimer.Tick+=delegate{LoadCompatibility();};
            compatibilityTimer.Start();
            LoadCompatibility();
        }
        private void ShowCompatibility(string label,int level,string details)
        {
            compatibilityDetails=details;
            Txt("CompatibilityLabel").Text=label;
            Ui<DockPanel>("CompatibilityRow").Background=Paint(level==2?"#FFE0D4":level==1?"#FFF2C4":level==0?"#E4F2E7":"#F1F1EF");
            Ui<Border>("CompatibilityLamp").Background=Paint(level==2?"#B14130":level==1?"#BE851E":level==0?"#238062":"#878C90");
            Txt("CompatibilityLabel").Foreground=Paint(level==2?"#8C2A1B":level==1?"#765109":level==0?"#155742":"#484D5A");
            B("CompatibilityDetails").ToolTip=label+L.T("    ·    点击查看检查报告","    ·    Open report");
        }
        private async void LoadCompatibility()
        {
            if(readingCompatibility||checkingCompatibility||shutting||preview)return;
            readingCompatibility=true;
            try{
                var report=await Task.Run(()=>Compatibility.Read());
                if(report==null||checkingCompatibility||shutting)return;
                bool stale=report.Day!=Compatibility.Today||report.Studio!=Compatibility.Version;
                ShowCompatibility(stale?L.State("上次结果 · 待复查","Recheck needed"):report.Label,stale?1:report.Severity,
                    (stale?L.T("当前显示上次报告。点兼容检查旁的刷新按钮复查。\n\n","You’re seeing a previous report. Choose Refresh next to Compatibility to run a new check.\n\n"):"")+report.Details());
            }finally{readingCompatibility=false;}
        }
        private async void RefreshCompatibility()
        {
            if(preview||shutting||checkingCompatibility)return;
            checkingCompatibility=true;
            B("CompatibilityRefresh").IsEnabled=false;
            ShowCompatibility(L.State("检查中…","Checking…"),-1,L.State("正在后台检查，可继续工作。","Checking in the background. You can keep working."));
            try{
                string path=Assembly.GetExecutingAssembly().Location;
                int code=await Task.Run(()=>{
                    var info=new ProcessStartInfo(path,"--compat-refresh"){UseShellExecute=false,
                        CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory};
                    using(var p=Process.Start(info))return p.WaitForExit(155000)?p.ExitCode:5;
                });
                if(code!=0&&code!=3)throw new InvalidOperationException();
                var r=await Task.Run(()=>Compatibility.Read());
                if(r==null||r.Studio!=Compatibility.Version)throw new InvalidOperationException();
                if(!shutting)ShowCompatibility(r.Label,r.Severity,r.Details());
            }catch(Exception){
                if(!shutting)ShowCompatibility(L.State("稍后重试","Try again later"),1,L.State("检查可能正在运行，或报告暂时无法保存。请稍后再试。","A check may still be running, or the report couldn’t be saved. Try again in a moment."));
            }finally{checkingCompatibility=false;B("CompatibilityRefresh").IsEnabled=true;}
        }
    }
}
