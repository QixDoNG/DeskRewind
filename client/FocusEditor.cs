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
                Progress=Field("目前做到哪了",old.Progress);
                Next=Field("下一步想做什么",old.Next);
                Panel.Children.Add(Caption("下次提醒我  ·  可选"));
                var dates=new WrapPanel();
                Due.SelectedDate=FocusNote.Date(old.Due);
                Due.DateValidationError+=delegate(object sender,DatePickerDateValidationErrorEventArgs e){
                    e.ThrowException=false;badDate=true;Error.Text="日期无效，请重新选择或点「不提醒」。";
                };
                Due.SelectedDateChanged+=delegate{badDate=false;Error.Text="";};
                dates.Children.Add(Due);
                Func<string,DateTime?,Button> choose=(label,date)=>{
                    var b=FocusAction(label,delegate{Due.SelectedDate=date;badDate=false;Error.Text="";},false);
                    b.Margin=new Thickness(6,0,0,0);b.Height=31;dates.Children.Add(b);return b;
                };
                choose("今天",day);Tomorrow=choose("明天",day.AddDays(1));choose("一周后",day.AddDays(7));Clear=choose("不提醒",null);
                Panel.Children.Add(dates);
                var hint=FocusText("只有修改进展才会更新推进日期。到提醒日，侧栏会标记待推进的项目。",12,"#475A79",false);
                hint.Margin=new Thickness(0,9,0,0);Panel.Children.Add(hint);
                Error.Margin=new Thickness(0,3,0,3);Panel.Children.Add(Error);
                Action<bool> save=paused=>{
                    if(badDate)return;
                    if(commit(old.Edit(name,Progress.Text,Next.Text,Due.SelectedDate,paused,day)))close();
                    else Error.Text="未能保存。请检查本机目录权限，原记录已保留。";
                };
                var actions=new DockPanel{LastChildFill=false,Margin=new Thickness(0,9,0,0)};
                Save=FocusAction(tracked?"保存":old.Paused?"恢复到总览":"加入总览",()=>save(false),true);
                DockPanel.SetDock(Save,Dock.Right);actions.Children.Add(Save);
                Cancel=FocusAction("取消",close,false);Cancel.Margin=new Thickness(0,0,8,0);
                DockPanel.SetDock(Cancel,Dock.Right);actions.Children.Add(Cancel);
                Pause=FocusAction("保存并移出总览",()=>save(true),false);
                Pause.ToolTip="只移出 DR 总览并暂停提醒。可从「管理项目」恢复。";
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
            var dialog=new Window{Owner=window,Title="DeskRewind   ·   项目进度",WindowStartupLocation=WindowStartupLocation.CenterOwner,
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
