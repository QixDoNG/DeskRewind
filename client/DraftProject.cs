using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        // Switching projects must be reversible even after choosing an existing folder.
        internal string UnassignedFolder="";
    }

    internal sealed partial class Studio
    {
        private void ShowDraftProject(Chat t)
        {
            var button=B("DraftProject");
            var target=t.DraftProject;
            var missing=target!=null&&CurrentProject(target)==null;
            string name=missing?L.T("请重新选择","Select again"):target!=null?target.Name:L.T("独立对话","No project");
            Txt("DraftProjectName").Text=name;
            button.Background=Paint(missing?"#FFF2CA":target==null?"#F9F9F6":"#E0EDFF");
            button.ToolTip=target==null?L.T("选择 Codex 项目。只选工作目录不会加入项目。","Choose a Codex project. A working folder alone doesn’t assign the chat."):
                target.Name+"\n"+t.Folder+"\n"+L.T("更换项目或工作目录","Change project or working folder");
            System.Windows.Automation.AutomationProperties.SetName(button,L.T("选择项目 ","Choose project ")+name);
        }

        private void OpenDraftProjects()
        {
            var t=active;
            if(t==null||!t.New||t.Sending||shutting||progressOpen)return;
            CloseMentions();
            var menu=DraftProjectsMenu(t);
            menu.PlacementTarget=B("DraftProject");
            menu.Placement=PlacementMode.Bottom;
            menu.IsOpen=true;
        }

        private ContextMenu DraftProjectsMenu(Chat t)
        {
            var menu=new ContextMenu{MinWidth=225,MaxWidth=570};
            string unassigned=t.DraftProject==null?t.Folder:t.UnassignedFolder;
            var independent=new MenuItem{Header=L.T("独立对话","No project"),IsChecked=t.DraftProject==null,
                ToolTip=unassigned==""?L.T("不加入项目，按标题新建工作目录。","Create a separate working folder for this chat."):
                    L.T("沿用已有目录\n","Use the original working folder\n")+unassigned};
            independent.Click+=delegate{SetDraftProject(t,null,"");};
            menu.Items.Add(independent);
            menu.Items.Add(new Separator());
            var displayed=recent.Concat(tabs).Concat(projectExtras).Select(Official).Where(p=>p!=null).Distinct().ToList();
            var more=new MenuItem{Header=L.T("更多 Codex 项目","More Codex projects")};
            var all=projects.Items.Concat(projects.Additional).ToList();
            foreach(var p in all){
                var selected=t.DraftProject!=null&&t.DraftProject.Id==p.Id&&t.DraftProject.ServerId==p.ServerId;
                bool unique=all.Count(other=>String.Equals(other.Name,p.Name,StringComparison.OrdinalIgnoreCase))==1;
                string caption=p.Name;
                if(!unique)caption+="    ["+Json.Short(p.ServerId,10)+"]    "+(p.Roots.FirstOrDefault()??"");
                var item=new MenuItem{Header=new TextBlock{Text=caption,MaxWidth=480,TextTrimming=TextTrimming.CharacterEllipsis},
                    Tag=p,IsChecked=selected,IsEnabled=p.ServerId!="",ToolTip=p.Name+"\n"+String.Join("\n",p.Roots)+"\n"+p.ServerId};
                if(!item.IsEnabled){
                    item.ToolTip=L.T("未能确认项目编号，请先刷新项目列表。","Refresh projects to verify this project’s ID.");
                    ToolTipService.SetShowOnDisabled(item,true);
                }else if(p.Roots.Length<=1){
                    item.Click+=delegate{SetDraftProject(t,p,p.Roots.FirstOrDefault()??"");};
                }else foreach(string root in p.Roots){
                    var choice=new MenuItem{Header=new TextBlock{Text=root,MaxWidth=510,TextTrimming=TextTrimming.CharacterEllipsis},
                        ToolTip=root,IsChecked=selected&&ProjectCatalog.SameDirectory(root,t.Folder)};
                    choice.Click+=delegate{SetDraftProject(t,p,root);};
                    item.Items.Add(choice);
                }
                if(p.ServiceOnly&&!displayed.Contains(p))more.Items.Add(item);
                else menu.Items.Add(item);
            }
            if(more.Items.Count>0)menu.Items.Add(more);
            if(all.Count==0)menu.Items.Add(new MenuItem{Header=L.T("暂无可选项目","No projects available"),IsEnabled=false});
            var refresh=new MenuItem{Header=L.T("刷新项目列表","Refresh projects"),IsEnabled=connected&&!starting&&!preview};
            refresh.Click+=async delegate{
                if(active!=t||!t.New||t.Sending||shutting)return;
                if(await RefreshProjects()&&!shutting&&active==t&&t.New&&!t.Sending)OpenDraftProjects();
            };
            menu.Items.Add(new Separator());menu.Items.Add(refresh);
            return menu;
        }

        private void SetDraftProject(Chat t,ProjectInfo project,string folder)
        {
            if(t!=active||!t.New||t.Sending||shutting||progressOpen)return;
            if(project!=null){
                if(project!=CurrentProject(project)||
                   (project.Roots.Length==0?folder!="":!project.Roots.Any(r=>ProjectCatalog.SameDirectory(r,folder)))){
                    Message(L.T("项目列表有变化，请重新选择。草稿已保留。","The project list changed. Choose again. Your draft is safe."));return;
                }
                if(folder!=""&&!preview&&!Directory.Exists(folder)){
                    Message(L.T("工作目录不可用，未更改项目。","That folder is unavailable. Your project selection hasn’t changed."));return;
                }
                if(t.DraftProject==null)t.UnassignedFolder=t.Folder;
            }else folder=t.DraftProject==null?t.Folder:t.UnassignedFolder;
            CloseMentions();
            t.DraftProject=project;t.Folder=folder;t.Independent=false;
            t.Detail="";t.Notice="";
            FollowProject(t);Repaint();
            Draft.Focus();
            Message(project==null?L.T("这条对话将独立创建。","This chat will be created without a project."):
                L.T("新对话将加入「"+project.Name+"」。","This chat will be created in "+project.Name+"."));
        }
    }
}
