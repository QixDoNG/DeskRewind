using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // Constructed only from an explicit user action. The modal never switches
        // seats or calls the Codex service, even for an unloaded project.
        private sealed class FocusEditor
        {
            internal readonly StackPanel Panel=new StackPanel{Margin=new Thickness(16)};
            internal readonly TextBox Progress,Next;
            internal readonly DatePicker Due=new DatePicker{Width=148,Height=31,FontSize=14};
            internal readonly Button Save,Pause,Cancel,Tomorrow,Clear;
            internal readonly TextBlock Error=FocusText("",12,"#983318",false);
            private bool badDate;
            internal FocusEditor(string name,FocusNote old,bool tracked,DateTime day,Func<FocusNote,bool> commit,Action close)
            {
                var heading=Text(name,18,"#153469");heading.FontWeight=FontWeights.Bold;
                heading.ToolTip=name;Panel.Children.Add(heading);
                Progress=Field(L.T("目前做到哪了","Where did you leave off?"),old.Progress);
                Next=Field(L.T("下一步想做什么","What comes next?"),old.Next);
                Panel.Children.Add(Caption(L.T("下次提醒我  ·  可选","Remind me  ·  Optional")));
                var dates=new WrapPanel();
                Due.SelectedDate=FocusNote.Date(old.Due);
                Due.DateValidationError+=delegate(object sender,DatePickerDateValidationErrorEventArgs e){
                    e.ThrowException=false;badDate=true;Error.Text=L.T("日期无效，请重新选择或点「不提醒」。","Pick a valid date or choose No reminder.");
                };
                Due.SelectedDateChanged+=delegate{badDate=false;Error.Text="";};
                dates.Children.Add(Due);
                Func<string,DateTime?,Button> choose=(label,date)=>{
                    var b=FocusAction(label,delegate{Due.SelectedDate=date;badDate=false;Error.Text="";},false);
                    b.Margin=new Thickness(6,0,0,0);b.Height=31;dates.Children.Add(b);return b;
                };
                choose(L.T("今天","Today"),day);Tomorrow=choose(L.T("明天","Tomorrow"),day.AddDays(1));choose(L.T("一周后","In a week"),day.AddDays(7));Clear=choose(L.T("不提醒","No reminder"),null);
                Panel.Children.Add(dates);
                var hint=FocusText(L.T("只有修改进展才会更新推进日期。到提醒日，侧栏会标记待推进的项目。","Editing the progress note updates the date. The sidebar flags projects when a reminder is due."),12,"#475A79",false);
                hint.Margin=new Thickness(0,9,0,0);Panel.Children.Add(hint);
                Error.Margin=new Thickness(0,3,0,3);Panel.Children.Add(Error);
                Action<bool> save=paused=>{
                    if(badDate)return;
                    if(commit(old.Edit(name,Progress.Text,Next.Text,Due.SelectedDate,paused,day)))close();
                    else Error.Text=L.T("未能保存。请检查本机目录权限，原记录已保留。","Couldn’t save. Check your folder permissions. Your previous notes are intact.");
                };
                var actions=new DockPanel{LastChildFill=false,Margin=new Thickness(0,9,0,0)};
                Save=FocusAction(tracked?L.T("保存","Save"):old.Paused?L.T("恢复到总览","Restore to overview"):L.T("加入总览","Add to overview"),()=>save(false),true);
                DockPanel.SetDock(Save,Dock.Right);actions.Children.Add(Save);
                Cancel=FocusAction(L.T("取消","Cancel"),close,false);Cancel.Margin=new Thickness(0,0,8,0);
                DockPanel.SetDock(Cancel,Dock.Right);actions.Children.Add(Cancel);
                Pause=FocusAction(L.T("保存并移出总览","Save and hide"),()=>save(true),false);
                Pause.ToolTip=L.T("只移出 DR 总览并暂停提醒。可从「管理项目」恢复。","Hide this project here and pause reminders. You can bring it back in Manage.");
                if(tracked)actions.Children.Add(Pause);
                Panel.Children.Add(actions);
            }
            private static TextBlock Caption(string caption)
            {
                var label=FocusText(caption,13,"#374968",true);label.Margin=new Thickness(0,11,0,4);return label;
            }
            private TextBox Field(string label,string value)
            {
                Panel.Children.Add(Caption(label));
                var field=new TextBox{Text=value,MaxLength=600,Height=68,TextWrapping=TextWrapping.Wrap,
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,AcceptsReturn=true,FontSize=14,
                    VerticalContentAlignment=VerticalAlignment.Top,Padding=new Thickness(7,5,7,5),
                    BorderBrush=Paint("#8797A8"),BorderThickness=new Thickness(2,2,1,1),Background=Brushes.White};
                System.Windows.Automation.AutomationProperties.SetName(field,label);
                Panel.Children.Add(field);return field;
            }
        }
        private void EditFocus(string key,string name)
        {
            if(starting||shutting||!Trackable(key))return;
            if(focusLocked||(!preview&&focusPath==null)){
                if(!progressOpen)ToggleProgress();else ShowFocus(false);
                return;
            }
            CheckFocusDay();
            FocusNote old;
            if(!ProjectNotes().TryGetValue(key,out old))old=new FocusNote();
            var dialog=new Window{Owner=window,Title=L.T("DeskRewind   ·   项目进度","DeskRewind   ·   Project notes"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Background=Paint("#EFF1F4"),FontFamily=Txt("ProgressTitle").FontFamily,Width=Math.Min(536,SystemParameters.WorkArea.Width),
                MaxHeight=SystemParameters.WorkArea.Height,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
            bool saved=false;
            var editor=new FocusEditor(name,old,old.Name!=""&&!old.Paused,focusDay,
                note=>saved=SaveFocus(key,note),delegate{dialog.Close();});
            editor.Cancel.IsCancel=true;
            dialog.Content=new ScrollViewer{Content=editor.Panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            dialog.Loaded+=delegate{editor.Next.Focus();editor.Next.CaretIndex=editor.Next.Text.Length;};
            dialog.ShowDialog();
            if(!saved)return;
            if(!progressOpen)ToggleProgress();else ShowFocus(false);
        }
    }
}
