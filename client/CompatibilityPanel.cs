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
        private string compatibilityDetails="尚未检查。点右侧刷新按钮检查官方公告、公开接口和本机引擎。";

        private void SetupCompatibility()
        {
            B("CompatibilityDetails").Click+=delegate{ShowInfo("Codex 兼容检查",compatibilityDetails);};
            B("CompatibilityDetails").ToolTip="查看最近一次检查和对 DR 的影响";
            B("CompatibilityRefresh").Click+=delegate{RefreshCompatibility();};
            if(preview)ShowCompatibility("本机通过 · 有新版",0,"示例结果");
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
            B("CompatibilityDetails").ToolTip=label+"    ·    点击查看检查报告";
        }
        private async void LoadCompatibility()
        {
            if(readingCompatibility||checkingCompatibility||shutting||preview)return;
            readingCompatibility=true;
            try{
                var report=await Task.Run(()=>Compatibility.Read());
                if(report==null||checkingCompatibility||shutting)return;
                bool stale=report.Day!=Compatibility.Today||report.Studio!=Compatibility.Version;
                ShowCompatibility(stale?"上次结果 · 待复查":report.Label,stale?1:report.Severity,
                    (stale?"当前显示上次报告。点兼容检查旁的刷新按钮复查。\n\n":"")+report.Details());
            }finally{readingCompatibility=false;}
        }
        private async void RefreshCompatibility()
        {
            if(preview||shutting||checkingCompatibility)return;
            checkingCompatibility=true;
            B("CompatibilityRefresh").IsEnabled=false;
            ShowCompatibility("检查中…",-1,"正在后台检查，可继续工作。");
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
                if(!shutting)ShowCompatibility("稍后重试",1,"检查可能正在运行，或报告暂时无法保存。请稍后再试。");
            }finally{checkingCompatibility=false;B("CompatibilityRefresh").IsEnabled=true;}
        }
    }
}
