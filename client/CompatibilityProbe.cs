using System;
using System.Diagnostics;
using System.IO;
using System.Collections;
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
                "web_search = \"disabled\"\nsandbox_mode = \"read-only\"\n",new UTF8Encoding(false));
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
                    result.SmokeOk=true;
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
