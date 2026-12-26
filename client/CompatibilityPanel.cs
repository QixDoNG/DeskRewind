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
            if(preview)ShowSampleCompatibility();
        }
        private void MonitorCompatibility()
        {
            if(preview)return;
            compatibilityTimer.Tick+=delegate{LoadCompatibility();};
            compatibilityTimer.Start();
            LoadCompatibility();
        }
        private void ShowSampleCompatibility()
        {
            ShowCompatibility(CompatibilityReport.PassedLabel,CompatibilityState.Compatible,L.T("示例结果","Sample report"));
        }
        private void ShowChecking()
        {
            ShowCompatibility(L.T("检查中…","Checking…"),CompatibilityState.Incomplete,L.T("正在后台检查，可继续工作。","Checking in the background. You can keep working."));
        }
        private void ShowReport(CompatibilityReport report)
        {
            if(report.Day!=Compatibility.Today||report.Studio!=Compatibility.Version){
                ShowCompatibility(L.T("等待复查","Check pending"),CompatibilityState.Incomplete,
                    L.T("这是上次的报告。点兼容检查旁的刷新按钮，获取当前版本的检查结果。\n\n","This is a previous report. Choose Refresh to check your current setup.\n\n")+report.Details());
                return;
            }
            ShowCompatibility(report.Label,report.State,report.Details());
        }
        private void ShowCompatibility(string label,CompatibilityState state,string details)
        {
            compatibilityDetails=details;
            Txt("CompatibilityLabel").Text=label;
            string background,lamp,text;
            switch(state){
                case CompatibilityState.Issue:background="#FFE0D4";lamp="#B14130";text="#8C2A1B";break;
                case CompatibilityState.Review:background="#FFF2C4";lamp="#BE851E";text="#765109";break;
                case CompatibilityState.Compatible:background="#E4F2E7";lamp="#238062";text="#155742";break;
                default:background="#F1F1EF";lamp="#878C90";text="#484D5A";break;
            }
            Ui<DockPanel>("CompatibilityRow").Background=Paint(background);
            Ui<Border>("CompatibilityLamp").Background=Paint(lamp);
            Txt("CompatibilityLabel").Foreground=Paint(text);
            B("CompatibilityDetails").ToolTip=label+L.T("    ·    点击查看检查报告","    ·    Open report");
        }
        private async void LoadCompatibility()
        {
            if(readingCompatibility||checkingCompatibility||shutting||preview)return;
            readingCompatibility=true;
            try{
                var report=await Task.Run(()=>Compatibility.Read());
                if(report==null||checkingCompatibility||shutting)return;
                ShowReport(report);
            }finally{readingCompatibility=false;}
        }
        private async void RefreshCompatibility()
        {
            if(preview||shutting||checkingCompatibility)return;
            checkingCompatibility=true;
            B("CompatibilityRefresh").IsEnabled=false;
            ShowChecking();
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
                if(!shutting)ShowReport(r);
            }catch(Exception){
                if(!shutting)ShowCompatibility(L.State("稍后重试","Try again later"),CompatibilityState.Incomplete,L.State("检查可能正在运行，或报告暂时无法保存。请稍后再试。","A check may still be running, or the report couldn’t be saved. Try again in a moment."));
            }finally{checkingCompatibility=false;B("CompatibilityRefresh").IsEnabled=true;}
        }
    }
}
