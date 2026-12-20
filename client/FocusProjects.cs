using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeskRewind
{
    // These are the user's own notes. Neither thread activity nor assistant
    // output is evidence that a project advanced.
    public sealed class FocusNote
    {
        public string Name="",Progress="",Next="",Advanced="",Due="";
        public bool Paused,Priority;
        internal FocusNote Copy(){return (FocusNote)MemberwiseClone();}
        internal static string Day(DateTime date){return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
        internal static DateTime? Date(string day)
        {
            DateTime d;
            return DateTime.TryParseExact(day,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)?d:(DateTime?)null;
        }
        internal bool Ready(DateTime today){return !Paused&&Date(Due)<=today.Date;}
        internal FocusNote Edit(string name,string progress,string next,DateTime? due,bool paused,DateTime today)
        {
            progress=progress.Trim();
            return new FocusNote{Name=name,Progress=progress,Next=next.Trim(),Paused=paused,Priority=Priority,
                Advanced=progress==""?"":progress==Progress?Advanced:Day(today),Due=due.HasValue?Day(due.Value):""};
        }
    }

    internal sealed partial class Studio
    {
        private bool showActivity,pickingFocus,focusLocked,priorityOnly,showWall;
        private string activityKey="",focusPath;
        private DateTime focusDay=DateTime.Today;
        private Dictionary<string,FocusNote> notes=new Dictionary<string,FocusNote>();
        private static bool Trackable(string key)
        {
            return key.StartsWith("p:",StringComparison.Ordinal)||key.StartsWith("dir:",StringComparison.Ordinal);
        }
        private void LoadFocus(string accountFile)
        {
            ResetWall(accountFile);priorityOnly=false;
            focusPath=accountFile==null?null:accountFile+".focus";
            notes=new Dictionary<string,FocusNote>();focusLocked=false;
            if(focusPath!=null&&File.Exists(focusPath)){
                try{
                    var saved=ViewState.ReadPrivate<Dictionary<string,FocusNote>>(focusPath);
                    if(saved==null||saved.Any(x=>!Trackable(x.Key)||x.Value==null||String.IsNullOrWhiteSpace(x.Value.Name)||
                        x.Value.Progress==null||x.Value.Next==null||x.Value.Due!=""&&!FocusNote.Date(x.Value.Due).HasValue||
                        x.Value.Advanced!=""&&!FocusNote.Date(x.Value.Advanced).HasValue))throw new InvalidDataException();
                    notes=saved;
                }catch{focusLocked=true;}
            }
            UpdateFocusBadge();
            if(progressOpen)ShowFocus(false);
        }
        private bool SaveFocus(string key,FocusNote note)
        {
            if(focusLocked||!Trackable(key)||(!preview&&focusPath==null))return false;
            var copy=new Dictionary<string,FocusNote>(notes);
            copy[key]=note;
            try{
                if(focusPath!=null)ViewState.WritePrivate(focusPath,copy);
            }catch{return false;}
            notes=copy;UpdateFocusBadge();
            return true;
        }
        private void CheckFocusDay()
        {
            if(focusDay==DateTime.Today||shutting)return;
            focusDay=DateTime.Today;UpdateFocusBadge();
            if(progressOpen&&!showActivity&&!pickingFocus)DrawFocus();
        }
        private void UpdateFocusBadge()
        {
            var due=notes.Values.Count(n=>n.Ready(focusDay));
            Txt("FocusBadge").Text=due==0?"":L.English?due+" due":"待推进 "+due;
            Display(Txt("FocusBadge"),due!=0);
            B("ProgressButton").ToolTip=due==0?L.T("项目总览    Ctrl + G","Overview    Ctrl + G"):L.T("今天要看的项目\n","Due today\n")+
                String.Join("\n",notes.Values.Where(n=>n.Ready(focusDay)).Select(n=>n.Name).Take(8));
        }
        private void SetupFocus()
        {
            B("WallButton").Click+=delegate{ShowFocus(false,!showWall);};
            B("PriorityOnly").Click+=delegate{
                priorityOnly=!priorityOnly;Ui<ScrollViewer>("FocusScroll").ScrollToTop();DrawFocus();
            };
            B("ProgressMode").Click+=delegate{if(showActivity||pickingFocus)ShowFocus(false);else ShowActivity("","");};
            B("ChooseProject").Click+=delegate{if(showWall)EditAward(null,null);else ShowFocus(!pickingFocus);};
            Ui<TextBox>("FocusSearch").TextChanged+=delegate{
                if(pickingFocus){Ui<ScrollViewer>("FocusScroll").ScrollToTop();DrawFocus();}
            };
        }
        private void FocusCaptions(bool choose,bool wall)
        {
            Txt("ProgressTitle").Text=choose?L.T("/   管理项目","/   Manage projects"):wall?L.T("/   成就墙","/   Gallery"):L.T("/   项目进度","/   Projects");
            B("WallButton").Content=wall?L.T("返回项目","Projects"):L.T("★ 成就墙","★ Gallery");Display(B("WallButton"),!choose);
            Display(B("PriorityOnly"),!choose&&!wall);
            B("ProgressMode").Content=L.T("对话状态","Chats");Display(B("ProgressMode"),!choose);
            B("ChooseProject").Content=choose?L.T("完成","Done"):wall?L.T("＋ 记成就","+ Entry"):L.T("管理项目","Manage");
            Display(Ui<Border>("FocusFind"),choose);
        }
        private void ShowFocus(bool choose,bool wall=false)
        {
            if(!progressOpen)return;
            showWall=wall;showActivity=false;activityKey="";progressGeneration++;indexingProgress=false;progressDetail=null;
            Ui<StackPanel>("ProgressList").Children.Clear();progressRows.Clear();
            Display(Ui<DockPanel>("ActivityPane"),false);Display(Ui<DockPanel>("FocusPane"),true);
            pickingFocus=false;Ui<TextBox>("FocusSearch").Clear();pickingFocus=choose;
            FocusCaptions(choose,wall);
            Ui<ScrollViewer>("FocusScroll").ScrollToTop();
            DrawFocus();
            if(choose)Ui<TextBox>("FocusSearch").Focus();
        }
        private void ShowActivity(string key,string name)
        {
            if(!progressOpen)return;
            pickingFocus=false;showActivity=true;showWall=false;activityKey=key;
            Display(B("WallButton"),true);B("WallButton").Content=L.T("★ 成就墙","★ Gallery");
            Txt("ProgressTitle").Text=L.T("/   对话状态","/   Activity");
            Txt("ActivityProject").Text=name;Display(Txt("ActivityProject"),key!="");
            B("ProgressMode").Content=L.T("返回项目","Projects");Display(B("ProgressMode"),true);
            Display(Ui<DockPanel>("FocusPane"),false);Display(Ui<DockPanel>("ActivityPane"),true);
            progressFilter=0;progressMessage="";Ui<TextBox>("ProgressSearch").Clear();
            ResetProgressFilter();
            var project=key.StartsWith("p:",StringComparison.Ordinal)?projects.Find(key.Substring(2)):null;
            if(project!=null)LoadGroup(project);
            LoadProgressIndex(false);
        }
        private void AttachFocusMenu(DockPanel head,string key,string name)
        {
            var menu=new ContextMenu();
            var edit=new MenuItem{Header=L.T("更新项目进度…","Update project…")};
            menu.Opened+=delegate{
                edit.Header=notes.ContainsKey(key)&&notes[key].Paused?L.T("恢复到总览…","Restore project…"):L.T("更新项目进度…","Update project…");
                edit.IsEnabled=!starting;
            };
            edit.Click+=delegate{EditFocus(key,name);};
            menu.Items.Add(edit);head.ContextMenu=menu;
        }
        // Overlay explicit user choices on the official project index. Never
        // infer new projects from recent chat folders or write to Codex.
        private Dictionary<string,FocusNote> ProjectNotes()
        {
            var result=new Dictionary<string,FocusNote>();
            foreach(var p in projects.Items){
                var key="p:"+p.Id;
                FocusNote saved;
                var note=notes.TryGetValue(key,out saved)?saved.Copy():new FocusNote();
                note.Name=p.Name;result[key]=note;
            }
            foreach(var pair in notes)if(!result.ContainsKey(pair.Key))result[pair.Key]=pair.Value;
            return result;
        }
        private bool CanEditFocus{get{return !focusLocked&&(preview||focusPath!=null);}}
        private void SetFocusFlag(string key,FocusNote note,bool priority)
        {
            var update=note.Copy();
            if(priority)update.Priority=!note.Priority;else update.Paused=!note.Paused;
            if(!SaveFocus(key,update)){Txt("FocusFoot").Text=L.T("未能保存，原来的记录已保留。","Couldn’t save. Your previous notes are intact.");return;}
            DrawFocus();
            if(!priority)Txt("FocusFoot").Text=update.Paused?L.T("已移出「","Hid “")+note.Name+L.T("」。可从「管理项目」恢复，原对话和成就均保留。","”. Restore it in Manage. Chats and gallery entries are unchanged."):L.T("已恢复「","Restored “")+note.Name+L.T("」。","”.");
        }
        private void DrawFocus()
        {
            if(!progressOpen||showActivity)return;
            var list=Ui<StackPanel>("FocusList");list.Children.Clear();
            if(showWall){DrawWall(list);return;}
            string notice=focusLocked?L.T("项目记录读取失败，已保留原文件并停用写入。","Can’t read project notes. We kept the original file and disabled saving."):
                focusPath==null&&!preview?L.T("请登录可识别的 Codex 账户后重新打开工作台，以保存项目设置。","Sign in to Codex with a recognized account, then reopen DeskRewind to save project settings."):"";
            B("ChooseProject").IsEnabled=notice=="";
            Txt("FocusFoot").Text=notice!=""?notice:pickingFocus?L.T("移出仅影响 DR 总览。恢复后可继续使用原来的笔记和提醒。","Hiding a project only affects this overview. Restore it to use your notes and reminders again."):
                L.T("点 ☆ 将项目排到前面。移出后可在「管理项目」恢复。进度由你记录。","Star a project to move it up. Choose Manage to restore hidden projects. Add progress notes as you go.");
            if(pickingFocus){DrawChoices(list);return;}
            var tracked=ProjectNotes().Where(x=>!x.Value.Paused).OrderByDescending(x=>x.Value.Priority)
                .ThenBy(x=>x.Value.Due==""?"9999-12-31":x.Value.Due,StringComparer.Ordinal)
                .ThenByDescending(x=>x.Value.Advanced,StringComparer.Ordinal).ToList();
            int count=tracked.Count(x=>x.Value.Ready(focusDay));
            int stars=tracked.Count(x=>x.Value.Priority);
            B("PriorityOnly").Content=priorityOnly?L.T("查看全部","Show all"):L.T("★ 只看优先 ","★ Starred ")+stars;
            B("PriorityOnly").Background=Paint(priorityOnly?"#FFE3A0":"#F1F1EB");
            Txt("FocusHeading").Text=L.Count(tracked.Count," 个项目","project")+(L.English?"    ·    "+count+" due today":"    ·    今天待推进 "+count+" 项");
            foreach(var pair in tracked.Where(x=>!priorityOnly||x.Value.Priority))list.Children.Add(FocusRow(pair.Key,pair.Value));
            if(list.Children.Count==0){
                var info=FocusText(priorityOnly?L.T("暂无优先项目。点「查看全部」，再点项目旁的 ☆。","No starred projects. Choose Show all and click the star next to a project."):
                    L.T("暂无显示的项目。可从「管理项目」恢复项目，或刷新左侧的 Codex 项目。","No projects to show. Choose Manage to restore one or refresh the Codex project list."),14,"#435678",false);
                info.Margin=new Thickness(24,30,24,30);list.Children.Add(info);
            }
        }
    }
}
