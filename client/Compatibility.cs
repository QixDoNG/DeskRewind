using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DeskRewind
{
    internal sealed class CompatibilityReport
    {
        public string Day="",Time="",Studio="",Fingerprint="",Engine="",Desktop="",Latest="",AppEntry="",LocalProblem="";
        public string LastEngine="",LastDesktop="",LastRelease="",LastEntry="";
        public string[] LocalIssues=new string[0],PublicIssues=new string[0];
        public bool SchemaOk,SmokeOk,ReleaseOk,FeedOk,PublicCompared;
        internal bool Tested{get{return SchemaOk&&SmokeOk&&Engine!=""&&LocalIssues.Length==0;}}
        internal bool Online{get{return FeedOk&&ReleaseOk&&PublicCompared;}}
        internal bool NewRelease{get{return ReleaseCheck.Newer(Latest,Engine);}}
        internal bool EngineChange{get{return (LastEngine!=""&&Engine!=""&&LastEngine!=Engine)||(LastDesktop!=""&&Desktop!=""&&Desktop!=LastDesktop);}}
        internal bool News{get{return (LastEntry!=""&&AppEntry!=""&&LastEntry!=AppEntry)||(LastRelease!=""&&Latest!=""&&LastRelease!=Latest);}}
        internal int Severity{get{return !Tested?2:!Online||PublicIssues.Length>0||EngineChange||News?1:0;}}
        internal string Label{
            get{
                if(!Tested)return L.T("本机需核对","Check setup");
                if(PublicIssues.Length>0)return L.T("新版接口有变化","API changes");
                if(!Online)return L.T("在线检查不完整","Partial check");
                if(EngineChange)return L.T("本机已更新 · 通过","Updated · OK");
                if(News)return L.T("官方有更新","Release news");
                return NewRelease?L.T("本机通过 · 有新版","Update available"):L.T("本机通过","Checks passed");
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
            b.AppendLine();
            b.AppendLine(L.T("本机 Codex","Local Codex"));
            b.AppendLine((Desktop!=""?L.T("桌面版 ","Desktop ")+Desktop:L.T("独立安装","Standalone CLI"))+L.T("    引擎 ","    Engine ")+(Engine==""?L.T("未识别","Unknown"):Engine));
            if(EngineChange)b.AppendLine(L.T("上次桌面版 ","Previous desktop ")+LastDesktop+L.T("    引擎 ","    Engine ")+LastEngine);
            b.AppendLine(L.T("接口检查    ","API check    ")+(!SchemaOk?L.T("未完成","Incomplete"):LocalIssues.Length==0?L.T("通过，含项目交接","Passed, including project handoff"):L.T("需核对 ","Review ")+Names(LocalIssues)));
            b.AppendLine(L.T("隔离连接、对话索引与项目列表    ","Isolated connection, chat index and projects    ")+(SmokeOk?L.T("通过","Passed"):L.T("未通过","Failed")));
            if(LocalProblem!="")b.AppendLine(LocalProblem);
            b.AppendLine();
            b.AppendLine(L.T("OpenAI 官方更新","Updates from OpenAI"));
            b.AppendLine(L.T("Codex CLI 正式版    ","Latest stable CLI    ")+(Latest==""?L.T("未能获取","Unavailable"):Latest+(NewRelease?L.T("，高于本机引擎版本"," (newer than your engine)"):"")));
            b.AppendLine(L.T("桌面相关公告    ","Desktop news    ")+(AppEntry==""?L.T("未能获取","Unavailable"):AppEntry));
            if(News)b.AppendLine(L.T("与上次相比，官方发布记录有更新。","Release notes have changed since the last check."));
            if(!ReleaseOk||!FeedOk)b.AppendLine(L.English?"Couldn’t retrieve "+(!ReleaseOk&&!FeedOk?"GitHub releases or the official changelog":!ReleaseOk?"GitHub releases":"the official changelog")+". Check your connection and try again.":"本次未完整获取"+(!ReleaseOk?" GitHub 发布信息":"")+(!FeedOk?" 官方更新日志":"")+"，联网后可重试。");
            b.AppendLine(L.T("公开协议    ","Public API    ")+(!PublicCompared?L.T("尚未完成核对","Not checked yet"):PublicIssues.Length==0?L.T("所检常用接口未发现缺失","All required calls were present in the checks we ran"):L.T("以下差异可能影响 DR，需复核 ","Review these changes before using affected features in DeskRewind — ")+Names(PublicIssues)));
            b.AppendLine();
            if(!Tested)b.AppendLine(L.T("建议先核对引擎和项目归属，暂停受影响的操作，再点刷新复查。","Pause affected work, check the engine and project assignments, then refresh to test again."));
            else if(PublicIssues.Length>0)b.AppendLine(L.T("建议先保留本机版本，确认差异后再升级。","Keep your current version until you’ve reviewed the differences."));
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
