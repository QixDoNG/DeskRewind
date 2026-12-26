using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed class ProjectInfo
    {
        internal string Id,Name;
        internal string ServerId="";
        internal bool ServiceOnly;
        internal string[] Roots;
    }

    // Best-effort read-only projection of desktop project metadata. The app
    // server owns thread.projectId, while desktop assignments use legacy IDs.
    internal sealed class ProjectCatalog
    {
        internal readonly List<ProjectInfo> Items=new List<ProjectInfo>();
        internal readonly List<ProjectInfo> Additional=new List<ProjectInfo>();
        private readonly Dictionary<string,ProjectInfo> extraRoots=new Dictionary<string,ProjectInfo>(StringComparer.OrdinalIgnoreCase);
        internal bool Loaded {get;private set;}
        private readonly Dictionary<string,ProjectInfo> projects=new Dictionary<string,ProjectInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,ProjectInfo> aliases=new Dictionary<string,ProjectInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,ProjectInfo> assignments=new Dictionary<string,ProjectInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> projectless=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,ProjectInfo> roots=new Dictionary<string,ProjectInfo>(StringComparer.OrdinalIgnoreCase);
        private const int MaxBytes=16*1024*1024;

        internal static ProjectCatalog Load()
        {
            try{
                string home=Environment.GetEnvironmentVariable("CODEX_HOME");
                if(String.IsNullOrWhiteSpace(home)){
                    var profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    if(String.IsNullOrEmpty(profile))return new ProjectCatalog();
                    home=Path.Combine(profile,".codex");
                }
                home=Normalize(home);
                if(home==null)return new ProjectCatalog();
                string file=Path.Combine(home,".codex-global-state.json");
                // Never block a desktop update or retry against backup files.
                using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    long size=input.Length;
                    if(size<2||size>MaxBytes)return new ProjectCatalog();
                    var bytes=new byte[(int)size];
                    int offset=0;
                    while(offset<bytes.Length){
                        int n=input.Read(bytes,offset,bytes.Length-offset);
                        if(n==0)return new ProjectCatalog();
                        offset+=n;
                    }
                    if(input.Length!=size)return new ProjectCatalog();
                    string json=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');
                    var parser=new JavaScriptSerializer{MaxJsonLength=MaxBytes};
                    return Parse(parser.DeserializeObject(json) as Map);
                }
            }catch{
                // Metadata is optional. Its contents and errors can be private.
                return new ProjectCatalog();
            }
        }

        private static IEnumerable<string> Strings(object value)
        {
            var list=value as IEnumerable;
            if(list==null||value is string)yield break;
            foreach(var v in list)if(v is string&&!String.IsNullOrWhiteSpace((string)v))yield return (string)v;
        }
        private static string Normalize(string raw)
        {
            if(String.IsNullOrWhiteSpace(raw))return null;
            string path=raw.Replace('/','\\');
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal))path=path.Substring(4);
            if(path.Length<3||!Char.IsLetter(path[0])||path[1]!=':'||path[2]!='\\')return null;
            try{
                string full=Path.GetFullPath(path);
                return full.Length>3?full.TrimEnd('\\'):full;
            }catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
            catch(IOException){return null;}
            catch(System.Security.SecurityException){return null;}
        }
        private static void AddUnique(Dictionary<string,ProjectInfo> index,string key,ProjectInfo project)
        {
            if(String.IsNullOrWhiteSpace(key))return;
            ProjectInfo prior;
            // A shared root or ambiguous alias cannot safely identify a project.
            if(index.TryGetValue(key,out prior)&&prior!=project)index[key]=null;
            else index[key]=project;
        }
        private void Add(string id,string label,IEnumerable<string> paths)
        {
            if(String.IsNullOrWhiteSpace(id)||projects.ContainsKey(id))return;
            var folders=paths.Select(Normalize).Where(p=>p!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string name=Json.Short(label,150);
            if(name.Length==0&&folders.Length!=0)name=Path.GetFileName(folders[0]);
            if(String.IsNullOrWhiteSpace(name))name=L.T("未命名项目","Untitled project");
            var project=new ProjectInfo{Id=id,Name=name,Roots=folders};
            projects[id]=project;
            Items.Add(project);
            foreach(string path in folders)AddUnique(roots,path,project);
        }

        internal static ProjectCatalog Parse(Map data)
        {
            var result=new ProjectCatalog{Loaded=data!=null};
            var local=data.M("local-projects")??new Map();
            // The visual order can contain just a subset of all known projects.
            foreach(string key in Strings(data.Get("project-order")).Concat(local.Keys)){
                var item=local.M(key);
                if(item==null)continue;
                string id=item.S("id");
                result.Add(id==""?key:id,item.S("name"),Strings(item.Get("rootPaths")));
            }
            if(result.Items.Count==0){
                var labels=data.M("electron-workspace-root-labels");
                foreach(string raw in Strings(data.Get("electron-saved-workspace-roots"))){
                    string path=Normalize(raw);
                    if(path!=null)result.Add(path,labels.S(raw),new[]{path});
                }
            }
            var hosts=data.M("app-server-project-id-by-legacy-project-id-by-host");
            var candidates=new Dictionary<ProjectInfo,HashSet<string>>();
            if(hosts!=null)foreach(var table in hosts.Values.OfType<Map>()){
                foreach(var row in table){
                    ProjectInfo info;
                    string id=row.Value as string;
                    if(String.IsNullOrWhiteSpace(id)||!result.projects.TryGetValue(row.Key,out info))continue;
                    AddUnique(result.aliases,id,info);
                    if(!candidates.ContainsKey(info))candidates[info]=new HashSet<string>(StringComparer.Ordinal);
                    candidates[info].Add(id);
                }
            }
            // Never pick a destination by matching names, roots or host order.
            foreach(var pair in candidates){
                if(pair.Value.Count!=1)continue;
                string id=pair.Value.Single();
                if(result.aliases[id]==pair.Key&&result.Find(id)==pair.Key)pair.Key.ServerId=id;
            }
            result.projectless.UnionWith(Strings(data.Get("projectless-thread-ids")));
            var mapping=data.M("thread-project-assignments");
            if(mapping!=null)foreach(var pair in mapping){
                var record=pair.Value as Map;
                string id=record==null?pair.Value as string:record.S("projectId");
                string kind=record.S("projectKind");
                if(!String.IsNullOrWhiteSpace(id))
                    result.assignments[pair.Key]=kind==""||kind=="local"?result.Find(id):null;
            }
            return result;
        }
        // Keep the desktop list intact. Empty service projects can include old
        // copies of desktop entries. Only an explicit ID joins a chat to one.
        internal void IncludeServerProjects(IEnumerable<Map> rows)
        {
            foreach(var group in rows.GroupBy(r=>r.S("id"),StringComparer.OrdinalIgnoreCase)){
                string id=group.Key;
                if(String.IsNullOrWhiteSpace(id)||projects.ContainsKey(id)||aliases.ContainsKey(id)||group.Count()!=1)continue;
                var row=group.Single();
                var raw=row.Rows("roots").ToArray();
                var paths=raw.Select(r=>Normalize(r.S("path"))).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var entries=row.Get("roots") as IList;
                if(entries==null||entries.Count!=raw.Length||paths.Contains(null)||String.IsNullOrWhiteSpace(row.S("name")))continue;
                var project=new ProjectInfo{Id=id,ServerId=id,ServiceOnly=true,Name=Json.Short(row.S("name"),150),Roots=paths};
                projects.Add(id,project);Additional.Add(project);
                foreach(string path in paths)AddUnique(extraRoots,path,project);
            }
        }
        internal ProjectInfo ExactAdditionalRoot(string folder)
        {
            ProjectInfo info;
            string path=Normalize(folder);
            return path!=null&&!roots.ContainsKey(path)&&extraRoots.TryGetValue(path,out info)?info:null;
        }
        internal ProjectInfo Find(string projectId)
        {
            if(String.IsNullOrWhiteSpace(projectId))return null;
            ProjectInfo info;
            return projects.TryGetValue(projectId,out info)||aliases.TryGetValue(projectId,out info)?info:null;
        }
        internal bool IsProjectless(string threadId)
        {
            return threadId!=null&&projectless.Contains(threadId);
        }
        internal bool HasAssignment(string threadId)
        {
            return threadId!=null&&assignments.ContainsKey(threadId);
        }
        internal bool Conflict(string threadId,string serverId)
        {
            if(String.IsNullOrEmpty(serverId))return false;
            if(IsProjectless(threadId))return true;
            ProjectInfo legacy;
            return threadId!=null&&assignments.TryGetValue(threadId,out legacy)&&
                (legacy==null||Find(serverId)!=legacy);
        }
        internal static bool SameDirectory(string a,string b)
        {
            var path=Normalize(a);
            return path!=null&&String.Equals(path,Normalize(b),StringComparison.OrdinalIgnoreCase);
        }
        internal static bool MatchesThread(Map reply,string id,string expectedProject,string cwd)
        {
            var t=reply.M("thread");
            if(t.S("id")==""||(id!=""&&id!=t.S("id"))||t.S("projectId")!=expectedProject)return false;
            string folder=t.S("cwd"),opened=reply.S("cwd");
            return (folder!=""||opened!="")&&(folder==""||ProjectCatalog.SameDirectory(cwd,folder))&&
                (opened==""||ProjectCatalog.SameDirectory(cwd,opened));
        }
        internal static bool VerifiedProject(ProjectInfo intended,Map server,string cwd)
        {
            if(intended==null||intended.ServerId==""||server.S("id")!=intended.ServerId||
                Json.Short(server.S("name"),150)!=intended.Name)return false;
            var remote=server.Rows("roots").ToArray();
            var entries=server.Get("roots") as IList;
            if(entries==null||entries.Count!=remote.Length)return false;
            if(intended.Roots.Length==0)return remote.Length==0;
            return intended.Roots.Any(path=>SameDirectory(path,cwd))&&remote.Any(row=>SameDirectory(row.S("path"),cwd));
        }
        internal string[] AssignedIds(string projectId)
        {
            var project=Find(projectId);
            if(project==null)return new string[0];
            return assignments.Where(entry=>entry.Value==project&&!IsProjectless(entry.Key))
                .Select(entry=>entry.Key).ToArray();
        }
        internal ProjectInfo Match(string threadId,string serverProjectId,string folder)
        {
            if(!String.IsNullOrWhiteSpace(serverProjectId))return Find(serverProjectId);
            ProjectInfo info;
            if(IsProjectless(threadId))return null;
            if(threadId!=null&&assignments.TryGetValue(threadId,out info))return info;
            // Walk complete path components. The nearest root wins, including
            // an ambiguous root, so a shared directory never selects its parent.
            string path=Normalize(folder);
            while(path!=null){
                if(roots.TryGetValue(path,out info))return info;
                if(path.Length<=3)break;
                path=path.Substring(0,Math.Max(3,path.LastIndexOf('\\')));
            }
            return null;
        }
    }
}
