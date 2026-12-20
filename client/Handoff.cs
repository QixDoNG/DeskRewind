using System;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        internal string DraftProjectId="";
    }

    // A pending turn is addressed to a specific thread in a specific workspace.
    // A project rename keeps its ID. Moving the thread invalidates the snapshot.
    internal sealed class ProjectTarget
    {
        private readonly string thread,folder,server,desktop,alias;
        private readonly bool unassigned,assigned;
        internal ProjectTarget(Chat t,ProjectCatalog catalog)
        {
            thread=t.Id;folder=t.Folder;server=t.ServerProject;
            unassigned=catalog.IsProjectless(thread);
            assigned=catalog.HasAssignment(thread);
            var p=catalog.Match(thread,"",null);
            desktop=p==null?"":p.Id;
            var linked=catalog.Find(server);
            alias=linked==null?"":linked.Id;
        }
        internal bool Current(Chat t,ProjectCatalog catalog)
        {
            if(t.Id!=thread||t.ServerProject!=server||
                (folder!=t.Folder&&!ProjectCatalog.SameDirectory(folder,t.Folder))||
                catalog.Conflict(thread,server)||unassigned!=catalog.IsProjectless(thread)||
                assigned!=catalog.HasAssignment(thread))return false;
            var p=catalog.Match(thread,"",null);
            var linked=catalog.Find(server);
            return desktop==(p==null?"":p.Id)&&alias==(linked==null?"":linked.Id);
        }
    }

    internal sealed partial class Studio
    {
        private sealed class ProjectMismatch : Exception
        {
            internal ProjectMismatch():base(L.T("项目或工作目录与原记录不一致，未发送。请点左侧刷新，核对后再试。","Nothing sent. The folder or project no longer matches the original. Refresh the sidebar and check before trying again.")){}
            internal ProjectMismatch(string reason):base(reason){}
        }

        private async Task<string> ConfirmNewProject(Chat t)
        {
            string local;
            if(!prefs.LocalTeams.TryGetValue(t.Id,out local)){
                if(t.DraftProjectId!="")throw new ProjectMismatch();
                return "";
            }
            var current=await Task.Run(()=>ProjectCatalog.Load());
            var project=current.Find(local);
            var selected=projects.Find(local);
            if(project==null||selected==null||t.DraftProjectId==""||
                project.ServerId!=t.DraftProjectId||selected.ServerId!=project.ServerId||selected.Name!=project.Name)
                throw new ProjectMismatch(L.T("无法确认所选项目的 Codex 编号，未发送。请刷新后再点项目旁的 ＋，或在官方 Codex 新建后接续。","Nothing sent. Couldn’t verify the Codex project ID. Refresh, then click + next to the project. You can also start the chat in Codex and resume it here."));
            var read=await pipe.Call("project/read",new{projectId=project.ServerId});
            if(!ProjectCatalog.VerifiedProject(project,read.M("project"),t.Folder))
                throw new ProjectMismatch();
            return project.ServerId;
        }

        private async Task CheckDestination(Chat t,ProjectTarget expected)
        {
            if(expected==null||!expected.Current(t,projects))throw new ProjectMismatch();
            var snapshot=Task.Run(()=>ProjectCatalog.Load());
            // Resume already returns authoritative metadata. An attached seat
            // needs an explicit check because the other client may have moved it.
            if(t.Attached){
                var read=await pipe.Call("thread/read",new{threadId=t.Id,includeTurns=false});
                if(!ProjectCatalog.MatchesThread(read,t.Id,t.ServerProject,t.Folder))throw new ProjectMismatch();
            }
            var current=await snapshot;
            if((projects.Loaded&&!current.Loaded)||!expected.Current(t,current)||!expected.Current(t,projects))
                throw new ProjectMismatch();
        }
    }
}
