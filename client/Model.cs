using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal static partial class Json
    {
        internal static object Get(this Map value,string key)
        {
            object v;
            return value!=null && value.TryGetValue(key,out v) ? v : null;
        }
        internal static string S(this Map m,string key){return Convert.ToString(Get(m,key))??"";}
        internal static Map M(this Map m,string key){return Get(m,key) as Map;}
        internal static IEnumerable<Map> Rows(this Map m,string key)
        {
            var rows=Get(m,key) as IEnumerable;
            if(rows!=null)foreach(object row in rows)if(row is Map)yield return (Map)row;
        }
        internal static string Short(string s,int n)
        {
            s=(s??"").Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Trim();
            if(s.Length<=n)return s;
            return s.Substring(0,char.IsHighSurrogate(s[n-1])?n-1:n)+"…";
        }
        internal static string Title(Map t)
        {
            string title=Short(t.S("name"),120);
            if(title.Length==0)title=Short(t.S("preview"),100);
            return title.Length==0?L.T("未命名对话","Untitled chat"):title;
        }
        internal static int ColorIndex(string id)
        {
            uint value=0;
            foreach(char c in id)value=unchecked(value*31+c);
            return (int)(value%6);
        }
        internal static string Error(Exception error)
        {
            var rpc=error as RpcFault;
            if(rpc!=null)return L.T("Codex 返回 ","Codex returned ")+rpc.Code+L.T("，请检查客户端版本、工作目录和会话状态。",". Check the app version, working folder and chat status.");
            if(error is TimeoutException)return L.T("等待 Codex 超时。执行状态未知，请先刷新核对。","Codex timed out. The task may still be running. Refresh before trying again.");
            return L.T("无法连接本机 Codex。请检查 CLI 安装和登录状态。","Can’t connect to Codex. Check that the CLI is installed and you’re signed in.");
        }
    }

    // No session transcript, credentials or unsent messages are serialized.
    public sealed class ViewState
    {
        public Dictionary<string,string> Anchors=new Dictionary<string,string>();
        public Dictionary<string,string> Aliases=new Dictionary<string,string>();
        public Dictionary<string,int> Colors=new Dictionary<string,int>();
        public List<string> Tabs=new List<string>();
        public string Current="";
        public bool Office=true,Projects=true;
        public string ChatParent="";
        public Dictionary<string,bool> Independent=new Dictionary<string,bool>();
        public Dictionary<string,bool> Highlights=new Dictionary<string,bool>();
        public Dictionary<string,string> Roles=new Dictionary<string,string>();
        public Dictionary<string,string> LocalTeams=new Dictionary<string,string>();
        internal static string Root {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeskRewind","Studio");}}
        internal static string PathFor(string account)
        {
            if(String.IsNullOrEmpty(account))return null;
            using(var hash=SHA256.Create())
                return Path.Combine(Root,BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(account))).Replace("-","")+".dat");
        }
        internal static ViewState Load(string path)
        {
            if(path==null||!File.Exists(path))return new ViewState();
            var record=ReadPrivate<ViewState>(path);
            if(record==null||record.Tabs==null||record.Colors==null||record.Aliases==null||record.Anchors==null)throw new InvalidDataException();
            if(record.Independent==null)record.Independent=new Dictionary<string,bool>();
            if(record.Highlights==null)record.Highlights=new Dictionary<string,bool>();
            if(record.LocalTeams==null)record.LocalTeams=new Dictionary<string,string>();
            return record;
        }
        internal void Save(string path)
        {
            WritePrivate(path,this);
        }
        internal static T ReadPrivate<T>(string path,int limit=2097152)
        {
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
            return new JavaScriptSerializer{MaxJsonLength=limit}.Deserialize<T>(Encoding.UTF8.GetString(bytes));
        }
        internal static void WritePrivate(string path,object data,int limit=2097152)
        {
            if(path==null)return;
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            byte[] bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer{MaxJsonLength=limit}.Serialize(data));
            try{
                File.WriteAllBytes(tmp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
    internal static class Api
    {
        internal static async Task Begin(Pipe pipe)
        {
            pipe.Start();
            await pipe.Call("initialize",new {clientInfo=new {name="deskrewind",title="DeskRewind",version="0.6.2"},
                capabilities=new {experimentalApi=true,explicitGatewayOauth=true}});
            pipe.Send("initialized",new {});
        }
        internal static Map StartParams(string cwd,string projectId)
        {
            var p=new Map{{"cwd",cwd}};
            if(!String.IsNullOrWhiteSpace(projectId))p.Add("projectId",projectId);
            return p;
        }
        internal static Map ResumeParams(string threadId)
        {
            return new Map{{"threadId",threadId},{"excludeTurns",true}};
        }
        internal static Task<Map> Index(Pipe pipe,string cursor,string search)
        {
            var p=new Map{{"limit",40},{"sortKey","updated_at"},{"sortDirection","desc"},{"useStateDbOnly",true},{"currentAccountOnly",true}};
            if(!String.IsNullOrEmpty(cursor))p.Add("cursor",cursor);
            if(!String.IsNullOrWhiteSpace(search))p.Add("searchTerm",search.Trim());
            return pipe.Call("thread/list",p);
        }
        internal static Task<Map> History(Pipe pipe,string thread,string cursor,int count)
        {
            var p=new Map{{"threadId",thread},{"limit",count},{"sortDirection","desc"},{"itemsView","full"}};
            if(!String.IsNullOrEmpty(cursor))p.Add("cursor",cursor);
            return pipe.Call("thread/turns/list",p,60000);
        }
        internal static Map Turn(string id,string text,IEnumerable<string> images,string model="")
        {
            var parts=new List<object>();
            if(!String.IsNullOrEmpty(text))parts.Add(new {type="text",text=text,text_elements=new object[0]});
            if(images!=null)foreach(string path in images)parts.Add(new {type="localImage",path=path});
            var args=new Map{{"threadId",id},{"input",parts.ToArray()}};
            if(!String.IsNullOrWhiteSpace(model))args["model"]=model;
            return args;
        }
    }
}
