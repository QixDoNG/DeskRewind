using System;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        internal ProjectInfo DraftProject;
    }

    // A pending turn is addressed to a specific thread in a specific workspace.
    // A project rename keeps its ID. Moving the thread invalidates the snapshot.
    internal sealed class ProjectTarget
    {
        private readonly string thread,folder,server,desktop,alias;
        private readonly bool unassigned,assigned;
        private readonly int revision;
        internal ProjectTarget(Chat t,ProjectCatalog catalog)
        {
            thread=t.Id;folder=t.Folder;server=t.ServerProject;revision=t.DestinationRevision;
            unassigned=catalog.IsProjectless(thread);
            assigned=catalog.HasAssignment(thread);
            var p=catalog.Match(thread,"",null);
            desktop=p==null?"":p.Id;
            var linked=catalog.Find(server);
            alias=linked==null||linked.ServiceOnly?"":linked.Id;
        }
        internal bool Current(Chat t,ProjectCatalog catalog)
        {
            if(t.Id!=thread||t.ServerProject!=server||t.DestinationRevision!=revision||
                (folder!=t.Folder&&!ProjectCatalog.SameDirectory(folder,t.Folder))||
                catalog.Conflict(thread,server)||unassigned!=catalog.IsProjectless(thread)||
                assigned!=catalog.HasAssignment(thread))return false;
            var p=catalog.Match(thread,"",null);
            var linked=catalog.Find(server);
            return desktop==(p==null?"":p.Id)&&alias==(linked==null||linked.ServiceOnly?"":linked.Id);
        }
    }

    internal sealed partial class Studio
    {
        private sealed class ProjectMismatch : Exception
        {
            internal ProjectMismatch():base(L.T("项目或工作目录与原记录不一致，未发送。请点左侧刷新，核对后再试。","Nothing sent. The folder or project no longer matches the original. Refresh the sidebar and check before trying again.")){}
            internal ProjectMismatch(string reason):base(reason){}
        }

        private ProjectInfo CurrentProject(ProjectInfo target)
        {
            if(target==null||target.ServerId=="")return null;
            var current=projects.Find(target.Id);
            return current!=null&&current.ServerId==target.ServerId&&current.Name==target.Name&&
                current.ServiceOnly==target.ServiceOnly?current:null;
        }
        private async Task<string> ConfirmNewProject(Chat t)
        {
            var target=t.DraftProject;
            if(target==null)return "";
            var current=await Task.Run(()=>ProjectCatalog.Load());
            var project=CurrentProject(target);
            var local=current.Find(target.Id);
            if(project==null||(projects.Loaded&&!current.Loaded)||
                (!target.ServiceOnly&&(local==null||local.ServerId!=target.ServerId||local.Name!=target.Name))||
                (target.ServiceOnly&&local!=null))
                throw new ProjectMismatch(L.T("项目记录已变更，未发送。刷新后请在草稿上方重新选择项目。","The project listing changed. Refresh and select the project again. Nothing was sent."));
            var read=await pipe.Call("project/read",new{projectId=target.ServerId});
            var server=read.M("project");
            if(t.DraftProject!=target||CurrentProject(target)==null||
                !ProjectCatalog.VerifiedProject(target,server,t.Folder)||!ProjectCatalog.VerifiedProject(project,server,t.Folder)||
                (local!=null&&!ProjectCatalog.VerifiedProject(local,server,t.Folder)))
                throw new ProjectMismatch();
            return target.ServerId;
        }

        private async Task CheckDestination(Chat t,ProjectTarget expected,bool steering=false)
        {
            if(expected==null||!expected.Current(t,projects))throw new ProjectMismatch();
            var snapshot=Task.Run(()=>ProjectCatalog.Load());
            // Resume already returns authoritative metadata. An attached seat
            // needs an explicit check because the other client may have moved it.
            if(t.Attached){
                var read=await pipe.Call("thread/read",new{threadId=t.Id,includeTurns=false});
                if(!ProjectCatalog.MatchesThread(read,t.Id,t.ServerProject,t.Folder))throw new ProjectMismatch();
                string status=read.M("thread").M("status").S("type");
                if(!steering&&status!="idle"){
                    if(status=="notLoaded")t.Attached=false;
                    else t.External=true;
                    throw new DeliveryHold(L.T("未确认这条对话处于空闲状态，已暂停发送。请重新读取核对。","The chat may still be running. Reload to check before sending."));
                }
            }
            var current=await snapshot;
            if((projects.Loaded&&!current.Loaded)||!expected.Current(t,current)||!expected.Current(t,projects))
                throw new ProjectMismatch();
        }
    }
}
