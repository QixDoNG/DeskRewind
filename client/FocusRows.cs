using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private static Button FocusAction(string label,Action action,bool primary)
        {
            var b=ButtonFor(label,action);b.Padding=new Thickness(11,6,11,6);
            b.HorizontalContentAlignment=HorizontalAlignment.Center;
            b.Background=Paint(primary?"#1A457F":"#ECEEEB");
            b.Foreground=primary?Brushes.White:Paint("#234679");
            b.FontSize=13;
            return b;
        }
        private static TextBlock FocusText(string value,double size,string color,bool strong)
        {
            var line=Text(value,size,color);
            if(strong)line.FontWeight=FontWeights.SemiBold;
            line.TextWrapping=TextWrapping.Wrap;line.LineHeight=Math.Round(size*1.6);
            return line;
        }
        private void DrawChoices(StackPanel list)
        {
            var all=ProjectNotes();var names=new Dictionary<string,string>();
            foreach(var project in projects.Items)names["p:"+project.Id]=project.Name;
            foreach(var t in tabs.Concat(recent).Concat(projectExtras).Distinct()){
                var key=TeamKey(t);
                if(Trackable(key)&&!names.ContainsKey(key))names[key]=TeamLabel(t);
            }
            foreach(var pair in notes)if(!names.ContainsKey(pair.Key))names[pair.Key]=pair.Value.Name;
            string query=Ui<TextBox>("FocusSearch").Text.Trim();
            foreach(var pair in names.OrderByDescending(x=>all.ContainsKey(x.Key)&&all[x.Key].Paused).ThenBy(x=>x.Value)){
                string key=pair.Key,title=pair.Value;
                var project=key.StartsWith("p:",StringComparison.Ordinal)?projects.Find(key.Substring(2)):null;
                string location=project!=null?String.Join("  ·  ",project.Roots):key.StartsWith("dir:",StringComparison.Ordinal)?key.Substring(4):L.T("项目暂未载入","Project not loaded");
                if(location==""||names.Values.Count(name=>name==title)>1)location+=(location==""?"":"   ·   ")+key.Substring(2);
                if(query!=""&&(title+"\n"+location).IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                FocusNote note;
                bool exists=all.TryGetValue(key,out note);
                string action=!exists?L.T("＋ 加入总览","+ Add"):note.Paused?L.T("恢复","Restore"):L.T("移出总览","Hide project");
                var row=new DockPanel{Margin=new Thickness(17,9,14,9)};
                var button=FocusAction(action,delegate{
                    if(exists)SetFocusFlag(key,note,false);else EditFocus(key,title);
                },exists&&note.Paused);
                button.IsEnabled=CanEditFocus;
                button.Width=111;button.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);
                var left=new StackPanel{Margin=new Thickness(0,0,15,0)};
                left.Children.Add(FocusText(title,14,"#183766",true));
                var line=Text(location,12,"#64718A");line.ToolTip=location;left.Children.Add(line);
                row.Children.Add(left);
                list.Children.Add(new Border{Child=row,Background=Brushes.White,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Paint("#D4DCE9")});
            }
            Txt("FocusHeading").Text=L.T("已移出 ","Hidden ")+all.Values.Count(n=>n.Paused)+L.T(" 个项目"," projects");
            if(list.Children.Count==0){
                var hint=FocusText(query==""?L.T("暂无可选项目。载入左侧项目后再试。","No projects available yet. Load the project list in the sidebar first."):L.T("没有匹配的项目。","No matching projects."),14,"#475D7C",false);
                hint.Margin=new Thickness(18,18,18,18);list.Children.Add(hint);
            }
        }
        private Border FocusRow(string key,FocusNote note)
        {
            bool ready=note.Ready(focusDay);
            var due=FocusNote.Date(note.Due);
            string when=!due.HasValue?L.T("未设提醒","No reminder"):ready?(due.Value==focusDay?L.T("今天推进","Due today"):L.T("已到提醒日","Overdue")):
                due.Value==focusDay.AddDays(1)?L.T("明天提醒","Tomorrow"):due.Value.ToString(L.T("M 月 d 日提醒","MMM d"),L.Culture);
            bool compact=note.Next==""&&note.Progress==""&&!ready;
            var body=new StackPanel();
            var head=new DockPanel{Background=Paint(note.Priority?"#FFEAB3":ready?"#FDEED1":"#E9F0F9"),LastChildFill=true};
            var remove=ProgressLink(L.T("移出","Hide"),()=>SetFocusFlag(key,note,false));
            remove.IsEnabled=CanEditFocus;remove.ToolTip=L.T("仅从 DR 总览移出，可在管理项目中恢复","Hide from this overview only. Restore it in Manage.");
            remove.Foreground=Paint("#586B84");remove.Padding=new Thickness(9,6,13,6);
            DockPanel.SetDock(remove,Dock.Right);head.Children.Add(remove);
            var award=ProgressLink(L.T("＋ 成就","+ Entry"),()=>EditAward(key,null));award.ToolTip=L.T("收录到成就墙","Add to the gallery");
            award.Padding=new Thickness(7,6,7,6);DockPanel.SetDock(award,Dock.Right);head.Children.Add(award);
            var pin=ProgressLink(note.Priority?"★":"☆",()=>SetFocusFlag(key,note,true));
            pin.IsEnabled=CanEditFocus;pin.ToolTip=note.Priority?L.T("取消优先","Unstar project"):L.T("优先推进，排在其他项目之前","Move this project above unstarred projects");
            pin.Foreground=Paint(note.Priority?"#964909":"#587292");pin.FontSize=19;pin.Padding=new Thickness(12,1,6,2);
            System.Windows.Automation.AutomationProperties.SetName(pin,pin.ToolTip+" "+note.Name);
            head.Children.Add(pin);
            var label=Text(when,13,ready?"#873E00":"#425E83");label.FontWeight=FontWeights.Bold;
            label.Margin=new Thickness(10,0,15,0);label.ToolTip=note.Due;DockPanel.SetDock(label,Dock.Right);head.Children.Add(label);
            var name=Text(note.Name,16,"#132F60");name.FontWeight=FontWeights.Bold;name.ToolTip=key.Substring(2);
            name.Margin=new Thickness(2,8,10,8);head.Children.Add(name);body.Children.Add(head);
            var row=new DockPanel{Margin=new Thickness(15,compact?5:8,14,compact?5:9)};
            var actions=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,0,0),Width=106};
            var edit=FocusAction(L.T("更新进度","Edit notes"),()=>EditFocus(key,note.Name),true);
            edit.IsEnabled=CanEditFocus;actions.Children.Add(edit);
            if(ready){
                var later=FocusAction(L.T("明天再看","Snooze"),delegate{
                    var moved=note.Edit(note.Name,note.Progress,note.Next,focusDay.AddDays(1),false,focusDay);
                    if(SaveFocus(key,moved))DrawFocus();
                    else Txt("FocusFoot").Text=L.T("提醒未能保存，原日期已保留。","Couldn’t save the reminder. The previous date still applies.");
                },false);
                later.Margin=new Thickness(0,5,0,0);actions.Children.Add(later);
            }
            DockPanel.SetDock(actions,Dock.Right);row.Children.Add(actions);
            var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            Action<string,string,bool> field=(title,value,main)=>{
                var line=new DockPanel{Margin=new Thickness(0,2,0,3)};
                var sub=FocusText(title,13,main?"#235C85":"#63728A",true);
                sub.VerticalAlignment=VerticalAlignment.Top;sub.Width=72;sub.Margin=new Thickness(0,main?2:1,0,0);line.Children.Add(sub);
                line.Children.Add(FocusText(value,main?15:14,main?"#152F5C":"#354860",main));info.Children.Add(line);
            };
            if(!compact)field(L.T("下一步","Next"),note.Next==""?L.T("尚未填写","Not set"):note.Next,true);
            if(!compact)field(L.T("当前进展","Progress"),note.Progress==""?L.T("尚未记录","No notes yet"):note.Progress,false);
            var bottom=new WrapPanel{Margin=new Thickness(0,compact?0:5,0,0)};
            var last=FocusNote.Date(note.Advanced);
            var stamp=Text(last.HasValue?L.T("上次推进  ","Updated  ")+last.Value.ToString(L.T("yyyy-MM-dd","MMM d, yyyy"),L.Culture):L.T("尚未记录进展","No updates yet"),12,"#63718A");
            stamp.Margin=new Thickness(0,0,15,0);bottom.Children.Add(stamp);
            var activity=ProgressLink(L.T("相关对话  ›","Chats ›"),()=>ShowActivity(key,note.Name));
            activity.Padding=new Thickness(2,3,5,3);bottom.Children.Add(activity);
            info.Children.Add(bottom);row.Children.Add(info);body.Children.Add(row);
            return new Border{Tag=key,Child=body,Background=Brushes.White,Margin=new Thickness(0,0,0,6),
                BorderThickness=new Thickness(4,0,0,0),BorderBrush=Paint(note.Priority?"#C08312":ready?"#BB690B":"#4973AB")};
        }
    }
}
