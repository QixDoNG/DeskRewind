using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DeskRewind
{
    internal enum CompatibilityState { Incomplete, Compatible, Review, Issue }

    internal sealed class CompatibilityReport
    {
        public string Day="",Time="",Studio="",Fingerprint="",Engine="",Desktop="",Latest="",AppEntry="",LocalProblem="";
        public string LastEngine="",LastDesktop="",LastRelease="",LastEntry="";
        public string[] LocalIssues=new string[0],PublicIssues=new string[0],PreviewIssues=new string[0];
        public bool PreviewCompared,HandoffChecked;
        public string Preview="";
        public bool SchemaOk,SmokeAttempted,SmokeOk,ReleaseOk,FeedOk,PublicCompared;
        internal bool Tested{get{return SchemaOk&&SmokeOk&&Engine!=""&&LocalIssues.Length==0;}}
        internal bool Online{get{return FeedOk&&ReleaseOk&&PublicCompared;}}
        internal bool NewRelease{get{return ReleaseCheck.Newer(Latest,Engine);}}
        internal bool EngineChange{get{return (LastEngine!=""&&Engine!=""&&LastEngine!=Engine)||(LastDesktop!=""&&Desktop!=""&&Desktop!=LastDesktop);}}
        internal bool News{get{return (LastEntry!=""&&AppEntry!=""&&LastEntry!=AppEntry)||(LastRelease!=""&&Latest!=""&&LastRelease!=Latest);}}
        // Release dates and version numbers are context, never evidence of a broken API.
        internal CompatibilityState State{
            get{
                if(LocalIssues.Length>0||(SmokeAttempted&&!SmokeOk))return CompatibilityState.Issue;
                if(PublicIssues.Length>0)return CompatibilityState.Review;
                if(!Tested||!Online)return CompatibilityState.Incomplete;
                return CompatibilityState.Compatible;
            }
        }
        internal static string PassedLabel{get{return L.T("兼容正常","Compatible");}}
        internal string Label{
            get{
                switch(State){
                    case CompatibilityState.Issue:return L.T("兼容异常","Compatibility issue");
                    case CompatibilityState.Review:return L.T("需要复核","Review needed");
                    case CompatibilityState.Compatible:return PassedLabel;
                    default:return L.T("检查未完成","Check incomplete");
                }
            }
        }
        private static string Names(string[] names)
        {
            return String.Join(L.T("、",", "),names.Take(7))+(names.Length>7?L.English?" ("+names.Length+" total)":" 等 "+names.Length+" 项":"");
        }
        internal string Details()
        {
            var b=new StringBuilder();
            b.AppendLine(Day+"  "+Time+"    DeskRewind "+Studio+"    "+Label);
            if(State==CompatibilityState.Compatible)
                b.AppendLine(L.T("本机检查通过，所查公开接口也没有发现差异。可继续使用当前版本。","Your local checks passed. The public API checks found no gaps. You can keep using this version."));
            else if(State==CompatibilityState.Issue)
                b.AppendLine(L.T("本机有检查未通过。请先暂停受影响的操作，查看下方原因后再刷新。","A local test failed. Pause the affected task, review the results below and run the check again."));
            else if(State==CompatibilityState.Review)
                b.AppendLine(L.T("公开版接口有变化。升级 Codex 前，请先核对下方列出的差异。","The published API has changed. Review the differences below before updating Codex."));
            else
                b.AppendLine(L.T("本次检查尚无完整结论。请查看未完成的项目，稍后点刷新重试。","Some checks couldn’t finish. See the results below and choose Refresh to try again."));
            b.AppendLine();
            b.AppendLine(L.T("本机 Codex","Local Codex"));
            b.AppendLine((Desktop!=""?L.T("桌面版 ","Desktop ")+Desktop:Engine!=""?L.T("独立安装","Standalone CLI"):"")+L.T("    引擎 ","    Engine ")+(Engine==""?L.T("未识别","Unknown"):Engine));
            if(EngineChange)b.AppendLine(L.T("上次桌面版 ","Previous desktop ")+LastDesktop+L.T("    引擎 ","    Engine ")+LastEngine);
            b.AppendLine(L.T("接口检查    ","API check    ")+(!SchemaOk?L.T("未完成","Incomplete"):LocalIssues.Length==0?L.T("通过，含项目交接","Passed, including project handoff"):L.T("需核对 ","Review ")+Names(LocalIssues)));
            b.AppendLine(L.T("隔离连接、对话索引与项目列表    ","Isolated connection, chat index and projects    ")+(SmokeOk?L.T("通过","Passed"):SmokeAttempted?L.T("未通过","Failed"):L.T("未执行","Not run")));
            if(HandoffChecked)b.AppendLine(L.T("临时项目交接    共用目录的两个示例项目已按编号区分，未发送消息","Isolated handoff    Verified two projects sharing one folder by ID. No messages sent."));
            if(LocalProblem!="")b.AppendLine(LocalProblem);
            b.AppendLine();
            b.AppendLine(L.T("OpenAI 官方更新","Updates from OpenAI"));
            b.AppendLine(L.T("Codex CLI 正式版    ","Latest stable CLI    ")+(Latest==""?L.T("未能获取","Unavailable"):Latest+(NewRelease?L.T("，高于本机引擎版本"," (newer than your engine)"):"")));
            b.AppendLine(L.T("CLI 预览版    ","CLI preview    ")+(String.IsNullOrEmpty(Preview)?L.T("未获取","Unavailable"):Preview)+
                (!PreviewCompared||PreviewIssues==null?L.T("  ·  尚未比对","  ·  Not compared"):PreviewIssues.Length==0?
                 L.T("  ·  所查公开接口齐全，未安装","  ·  Required public calls found. No install."):
                 L.T("  ·  仅供关注  ","  ·  Watch  ")+Names(PreviewIssues)));
            if(NewRelease)b.AppendLine(L.T("这里比较的是 Codex 版本号。仅凭版本差异，无须升级 DeskRewind。","A newer Codex CLI release alone doesn’t require a DeskRewind update."));
            b.AppendLine(L.T("桌面相关公告    ","Desktop news    ")+(AppEntry==""?L.T("未能获取","Unavailable"):AppEntry));
            if(News)b.AppendLine(L.T("与上次相比，官方发布记录有更新。","Release notes have changed since the last check."));
            if(!ReleaseOk||!FeedOk)b.AppendLine(L.English?"Couldn’t retrieve "+(!ReleaseOk&&!FeedOk?"GitHub releases or the official changelog":!ReleaseOk?"GitHub releases":"the official changelog")+". Check your connection and try again.":"本次未完整获取"+(!ReleaseOk?" GitHub 发布信息":"")+(!FeedOk?" 官方更新日志":"")+"，联网后可重试。");
            b.AppendLine(L.T("公开协议    ","Public API    ")+(!PublicCompared?L.T("尚未完成核对","Not checked yet"):PublicIssues.Length==0?L.T("所检常用接口未发现缺失","All required calls were present in the checks we ran"):L.T("以下差异可能影响 DR，需复核 ","Review these changes before using affected features in DeskRewind — ")+Names(PublicIssues)));
            b.AppendLine();
            b.AppendLine(L.T("桌面版内置引擎与公开 CLI 分开发布。公开协议不覆盖全部实验接口，新版项目交接仍需安装后验证。","The desktop engine and CLI ship separately. The public API doesn’t cover every experimental feature. Check project handoff again after upgrading."));
            b.AppendLine(L.T("检查不发送消息、不验证账号或浏览器、不自动升级。","This check won’t send messages, test your sign-in or browser, or install updates."));
            return b.ToString();
        }
    }

    internal static class Compatibility
    {
        internal static string Folder{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeskRewind","Compatibility");}}
        internal static string Version{get{return typeof(Compatibility).Assembly.GetName().Version.ToString(3);}}
        internal static string Today{get{return DateTime.Now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}}
        internal static CompatibilityReport Read()
        {
            try{
                string file=Path.Combine(Folder,"status.json");
                if(!File.Exists(file)||new FileInfo(file).Length>120000)return null;
                var report=new JavaScriptSerializer().Deserialize<CompatibilityReport>(File.ReadAllText(file));
                if(report==null||String.IsNullOrWhiteSpace(report.Day)||report.LocalIssues==null||report.PublicIssues==null||
                    report.Latest==null||report.AppEntry==null||report.Engine==null||report.Desktop==null)return null;
                return report;
            }catch(Exception){return null;}
        }
        internal static bool Current(CompatibilityReport previous,string stamp,string day)
        {
            return previous!=null&&previous.Day==day&&previous.Studio==Version&&previous.Fingerprint==stamp&&
                previous.Online&&previous.Tested;
        }
        private static void Publish(string name,string body)
        {
            string file=Path.Combine(Folder,name);
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(temp,body,new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(temp,file,null);
                else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        private static string Last(string recent,string saved){return String.IsNullOrEmpty(recent)?saved:recent;}
        internal static int Run(bool force)
        {
            try{
                Directory.CreateDirectory(Folder);
                using(new FileStream(Path.Combine(Folder,"check.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                    var previous=Read();var now=DateTime.Now;
                    string cli=Pipe.FindExecutable();
                    string stamp=CompatibilityProbe.Fingerprint(cli);
                    if(!force&&Current(previous,stamp,Today))return 0;
                    var r=new CompatibilityReport{Day=Today,Time=now.ToString("HH:mm",CultureInfo.InvariantCulture),Studio=Version,Fingerprint=stamp};
                    if(previous!=null){
                        r.LastEngine=Last(previous.Engine,previous.LastEngine);
                        r.LastDesktop=Last(previous.Desktop,previous.LastDesktop);
                        r.LastRelease=Last(previous.Latest,previous.LastRelease);
                        r.LastEntry=Last(previous.AppEntry,previous.LastEntry);
                    }
                    CompatibilityProbe.Run(cli,r);
                    ReleaseCheck.Run(r,force?null:previous);
                    Publish("report.txt",r.Details()+"\n"+ReleaseCheck.Changelog+"\nhttps://github.com/openai/codex/releases/latest\n");
                    Publish("status.json",new JavaScriptSerializer().Serialize(r));
                    return r.Online?0:3;
                }
            }catch(IOException){return 4;}
            catch(Exception){return 5;}
        }
    }
}
