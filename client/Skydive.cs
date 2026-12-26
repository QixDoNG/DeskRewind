using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;

namespace DeskRewind
{
    // Resolve the registered app identity, never an EXE found in the working
    // directory. The official app owns onboarding, account checks and consent.
    internal static class SkydiveApp
    {
        internal const string Id="OpenAI.Codex_2p2nqsd0c76g0!Skydive";
        private static object Member(object target,string name,BindingFlags invocation,params object[] args)
        {
            return target.GetType().InvokeMember(name,invocation,null,target,args);
        }
        private static void Release(object value)
        {
            if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);
        }
        internal static bool Resolve(bool launch)
        {
            object shell=null,apps=null,entry=null;
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true));
                apps=Member(shell,"NameSpace",BindingFlags.InvokeMethod,"shell:AppsFolder");
                if(apps==null)return false;
                entry=Member(apps,"ParseName",BindingFlags.InvokeMethod,Id);
                if(entry==null||!String.Equals((string)Member(entry,"Path",BindingFlags.GetProperty),Id,StringComparison.OrdinalIgnoreCase))return false;
                if(launch)Member(entry,"InvokeVerb",BindingFlags.InvokeMethod|BindingFlags.OptionalParamBinding);
                return true;
            }catch(Exception){return false;}
            finally{Release(entry);Release(apps);Release(shell);}
        }
    }
    internal sealed partial class Studio
    {
        private Func<bool> openSkydive;
        private void SetupSkydive()
        {
            if(!preview)openSkydive=()=>SkydiveApp.Resolve(true);
            B("Skydive").Click+=delegate{
                if(shutting||openSkydive==null)return;
                if(openSkydive()){
                    Message(L.T("已请求打开 Skydive。首次使用请在官方桌面端完成设置。",
                        "Opening Skydive. Finish first-time setup in the ChatGPT desktop app."));
                }else{
                    string help=L.T("未找到可用的 Skydive 入口。请在 ChatGPT 桌面端更新后，查看头像旁的 Skydive 按钮。若仍未出现，你的账号可能暂未开放。",
                        "Skydive couldn’t open. Update the ChatGPT desktop app and check beside your profile. Access may still be rolling out to your account.");
                    Message(help);
                    if(!preview)ShowInfo("Skydive",help+"\n\nhttps://learn.chatgpt.com/docs/features/skydive");
                }
            };
        }
    }
}
