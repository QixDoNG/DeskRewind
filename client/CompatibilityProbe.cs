using System;
using System.Diagnostics;
using System.IO;
using System.Collections;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DeskRewind
{
    // The probe never inherits the user's home, credentials or real project.
    internal sealed class CompatibilityProbe
    {
        private readonly string cli,dir,profile;
        private CompatibilityProbe(string path)
        {
            cli=path;
            dir=Path.Combine(Path.GetFullPath(Path.GetTempPath()),"deskrewind-check-"+Guid.NewGuid().ToString("N"));
            profile=Path.Combine(dir,"home");
        }
        private void Prepare(ProcessStartInfo start)
        {
            var env=start.EnvironmentVariables;
            string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            env.Clear();
            env["WINDIR"]=env["SystemRoot"]=windows;
            env["PATH"]=Environment.SystemDirectory+";"+windows;
            env["USERPROFILE"]=env["HOME"]=dir;
            env["CODEX_HOME"]=env["CODEX_SQLITE_HOME"]=profile;
            env["APPDATA"]=env["LOCALAPPDATA"]=env["TEMP"]=env["TMP"]=env["TMPDIR"]=dir;
            env["XDG_CONFIG_HOME"]=env["XDG_CACHE_HOME"]=dir;
            env["HTTP_PROXY"]=env["HTTPS_PROXY"]=env["ALL_PROXY"]="http://127.0.0.1:1";
            env["CI"]=env["NO_COLOR"]=env["GIT_CONFIG_NOSYSTEM"]="1";
        }
        private string Command(string arguments)
        {
            var start=new ProcessStartInfo(cli,arguments){
                WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true
            };
            Prepare(start);
            using(var proc=Process.Start(start)){
                proc.StandardInput.Close();
                var output=proc.StandardOutput.ReadToEndAsync();
                proc.BeginErrorReadLine();
                if(!proc.WaitForExit(20000)){
                    try{proc.Kill();}catch(InvalidOperationException){}
                    throw new TimeoutException();
                }
                if(proc.ExitCode!=0||!output.Wait(2000))throw new IOException();
                return output.Result.Trim();
            }
        }
        internal static string Fingerprint(string path)
        {
            if(String.IsNullOrEmpty(path))return "";
            var f=new FileInfo(path);
            // A rebuilt checker can consume a different contract at the same version.
            return typeof(CompatibilityProbe).Module.ModuleVersionId.ToString("N")+"|"+Package(path)+"|"+f.Length+"|"+f.LastWriteTimeUtc.Ticks;
        }
        private static string Package(string path)
        {
            return Regex.Match(path,@"(?i)\\OpenAI\.Codex_([0-9.]+)_").Groups[1].Value;
        }
        internal static void Run(string executable,CompatibilityReport report)
        {
            if(String.IsNullOrEmpty(executable)){
                report.LocalProblem=L.T("未找到 DR 使用的 Codex 引擎。","DeskRewind couldn’t find the local Codex engine.");return;
            }
            var probe=new CompatibilityProbe(executable);
            report.Desktop=Package(executable);
            try{
                if(Directory.Exists(probe.dir))return;
                Directory.CreateDirectory(probe.dir);
                try{probe.Check(report);}
                finally{probe.Clean();}
            }catch(Exception){report.LocalProblem=L.T("本机测试环境不可用，尚未完成核对。","Couldn’t start an isolated test. Compatibility is still unknown.");}
        }
        private void Check(CompatibilityReport result)
        {
            Directory.CreateDirectory(profile);
            File.WriteAllText(Path.Combine(profile,"config.toml"),
                "cli_auth_credentials_store = \"ephemeral\"\ncheck_for_update_on_startup = false\n"+
                "analytics.enabled = false\nfeedback.enabled = false\nfeatures.apps = false\nfeatures.plugins = false\n"+
                "web_search = \"disabled\"\nsandbox_mode = \"read-only\"\nmodel_provider = \"dr-local-check\"\nmodel = \"dr-smoke\"\n"+
                "[model_providers.dr-local-check]\nname = \"Isolated DR check\"\nbase_url = \"http://127.0.0.1:1/v1\"\n"+
                "wire_api = \"responses\"\nrequires_openai_auth = false\nsupports_websockets = false\n",new UTF8Encoding(false));
            try{
                result.Engine=Regex.Match(Command("--version"),@"\b\d+\.\d+\.\d+(?:-[\w.-]+)?").Value;
            }catch(Exception){result.Engine="";}
            try{
                Command("app-server generate-json-schema --experimental --out schema");
                string path=Path.Combine(dir,"schema","codex_app_server_protocol.schemas.json");
                if(new FileInfo(path).Length>ProtocolCheck.MaxBytes)throw new IOException();
                result.LocalIssues=ProtocolCheck.Inspect(File.ReadAllText(path),true);
                result.SchemaOk=true;
            }catch(Exception){result.LocalProblem=L.T("未能读取引擎协议，接口变化待核实。","Couldn’t read the engine’s API definition. Changes haven’t been checked.");}
            string step=L.T("连接","connection");
            result.SmokeAttempted=true;
            try{
                using(var pipe=new Pipe(cli,dir,Prepare)){
                    Api.Begin(pipe).GetAwaiter().GetResult();
                    step=L.T("隔离环境","sandbox");
                    var account=pipe.Call("account/read",new{refreshToken=false},10000).GetAwaiter().GetResult();
                    if(!account.ContainsKey("account")||account.Get("account")!=null)
                        throw new InvalidOperationException();
                    step=L.T("对话索引","chat index");
                    var rows=pipe.Call("thread/list",new{limit=1,useStateDbOnly=true},10000).GetAwaiter().GetResult().Get("data") as IList;
                    if(rows==null||rows.Count!=0)throw new InvalidDataException();
                    step=L.T("项目列表","project list");
                    var projects=pipe.Call("project/list",new{limit=1},10000).GetAwaiter().GetResult().Get("data") as IList;
                    if(projects==null||projects.Count!=0)throw new InvalidDataException();
                    step=L.T("临时项目交接","isolated project handoff");
                    var config=pipe.Call("config/read",new{includeLayers=false},10000).GetAwaiter().GetResult().M("config");
                    if(config.S("model_provider")!="dr-local-check"||
                        config.M("model_providers").M("dr-local-check").S("base_url")!="http://127.0.0.1:1/v1")
                        throw new InvalidOperationException();
                    var cwd=Directory.CreateDirectory(Path.Combine(dir,"sample")).FullName;
                    foreach(string name in new[]{"Desk A","Desk B"})
                        pipe.Call("project/create",new{name,idempotencyKey=name,roots=new[]{new{path=cwd}}},10000).GetAwaiter().GetResult();
                    var items=pipe.Call("project/list",new{limit=3},10000).GetAwaiter().GetResult().Rows("data").ToArray();
                    if(items.Length!=2)throw new InvalidDataException();
                    var id=items.Single(p=>p.S("name")=="Desk B").S("id");
                    if(id==""||items.Any(p=>p.S("name")=="Desk A"&&p.S("id")==id))throw new InvalidDataException();
                    var check=pipe.Call("project/read",new{projectId=id},10000).GetAwaiter().GetResult().M("project");
                    if(!ProjectCatalog.VerifiedProject(new ProjectInfo{ServerId=id,Name="Desk B",Roots=new[]{cwd}},check,cwd))
                        throw new InvalidDataException();
                    var opened=pipe.Call("thread/start",Api.StartParams(cwd,id),15000).GetAwaiter().GetResult();
                    if(!ProjectCatalog.MatchesThread(opened,"",id,cwd)||opened.S("modelProvider")!="dr-local-check")
                        throw new InvalidDataException();
                    result.HandoffChecked=result.SmokeOk=true;
                }
            }catch(Exception){result.LocalProblem+=L.T("本机","Local ")+step+L.T("测试未通过。"," test failed.");}
        }
        private void Clean()
        {
            var target=new DirectoryInfo(dir);
            if(!Regex.IsMatch(target.Name,@"\Adeskrewind-check-[0-9a-f]{32}\z")||
                !String.Equals(target.Parent.FullName.TrimEnd('\\'),Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase))return;
            for(int attempt=0;attempt<4;attempt++){
                try{
                    target.Refresh();
                    if(!target.Exists||(target.Attributes&FileAttributes.ReparsePoint)!=0)return;
                    target.Delete(true);return;
                }catch(IOException){Thread.Sleep(250);}
                catch(UnauthorizedAccessException){return;}
            }
        }
    }
}
