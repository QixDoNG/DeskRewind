using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private Button ProgressLink(string label,Action action)
        {
            var button=FlatButton(action);
            button.Content=label;button.Foreground=Paint("#204E94");button.FontSize=12;
            button.Padding=new Thickness(14,6,12,7);
            return button;
        }
        private void OpenProgressChat(Chat t)
        {
            Select(t);
            if(progressOpen&&!tabs.Contains(t)&&tabs.Count>=6){
                progressMessage=L.T("六个工位都在使用，请先收起一个空闲工位。","All six tabs are in use. Close an idle tab first.");
                Txt("ProgressFooter").Text=progressMessage;
            }
        }
        private void ToggleProgressDetail(Chat t)
        {
            progressDetail=progressDetail==t?null:t;
            revealProgressDetail=progressDetail!=null;
            if(progressDetail!=null)ReadGoal(t);
            if(progressDetail!=null&&t.LastResult==""&&t.LastTurnStatus==""&&!t.New&&!t.Busy&&!t.Reading&&connected&&!preview)
                ReadProgress(t);
            else DrawProgress();
        }
        private static void PutProgress(Grid grid,int column,UIElement child)
        {
            Grid.SetColumn(child,column);grid.Children.Add(child);
        }
        private Border ProgressRow(Chat t)
        {
            bool selected=t==progressDetail,star=Highlighted(t);
            var grid=new Grid{MinHeight=60};
            foreach(int width in new[]{43,-4,-5,104,72})grid.ColumnDefinitions.Add(new ColumnDefinition{
                Width=width<0?new GridLength(-width,GridUnitType.Star):new GridLength(width)});
            var pin=FlatButton(()=>ToggleHighlight(t));
            pin.Content=star?"★":"☆";pin.FontSize=20;pin.Foreground=Paint(star?"#AC6400":"#778598");
            pin.HorizontalContentAlignment=HorizontalAlignment.Center;
            pin.ToolTip=star?L.T("取消对话星标","Unstar chat"):L.T("标星对话","Star chat");
            System.Windows.Automation.AutomationProperties.SetName(pin,pin.ToolTip+" "+Label(t));
            PutProgress(grid,0,pin);

            var open=FlatButton(()=>OpenProgressChat(t));
            var identity=new StackPanel{Margin=new Thickness(0,6,10,6),VerticalAlignment=VerticalAlignment.Center};
            var title=Text(Label(t),13,"#132D57");title.FontWeight=FontWeights.SemiBold;
            identity.Children.Add(title);
            int index=tabs.IndexOf(t);
            string timestamp=t.Updated<=0?"":DateTimeOffset.FromUnixTimeSeconds(t.Updated).LocalDateTime.ToString("MM-dd HH:mm");
            string when=index>=0?L.T("工位 ","Tab ")+(index+1)+(timestamp!=""?"  ·  "+timestamp:""):timestamp;
            if(when=="")when=t.New?L.T("新对话","New chat"):L.T("本机索引","Local index");
            var stamp=Text(when,11,"#58677D");stamp.Margin=new Thickness(0,3,0,0);identity.Children.Add(stamp);
            open.Content=identity;open.ToolTip=L.T("打开 ","Open ")+Label(t)+"\n"+MembershipLabel(t);
            progressRows[t]=open;PutProgress(grid,1,open);

            var detail=FlatButton(()=>ToggleProgressDetail(t));
            string summary=ProgressSummary(t);
            var snippet=Text((selected?"▾  ":"▸  ")+Json.Short(summary,105),12.5,summary==L.T("查看最近一轮  ›","View latest turn  ›")?"#335F9A":"#32465F");
            snippet.TextWrapping=TextWrapping.Wrap;snippet.LineHeight=19;snippet.MaxHeight=39;
            snippet.Margin=new Thickness(0,5,6,5);
            detail.Content=snippet;detail.ToolTip=selected?L.T("收起详情","Hide details"):L.T("查看计划和最近进展","View plan and latest update");
            PutProgress(grid,2,detail);

            bool alert=NeedsUser(t),running=IsWorking(t),done=WorkStatus(t)==L.T("本轮完成","Done");
            var block=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            var status=Text(WorkStatus(t),12,alert?"#80420A":running?"#006151":done?"#245E39":"#495673");
            status.FontWeight=FontWeights.SemiBold;
            block.Children.Add(new Border{Child=status,Background=Paint(alert?"#FFE6B8":running?"#CFF0E7":done?"#DBEFDD":"#ECEEF6"),
                HorizontalAlignment=HorizontalAlignment.Center,Padding=new Thickness(8,3,8,3)});
            string other=t.HasQueue?(t.QueuePaused?L.T("暂停 ","Paused · "):L.T("排队 ","Queued · "))+t.Outbox.Count+L.T(" 条",""):"";
            if(t.HasDraft&&status.Text!=L.T("草稿","Draft"))other+=(other!=""?" · ":"")+L.T("草稿","Draft");
            if(other!=""){
                var note=Text(other,11,"#65427D");note.HorizontalAlignment=HorizontalAlignment.Center;
                note.Margin=new Thickness(0,2,0,0);block.Children.Add(note);
            }
            PutProgress(grid,3,block);
            var visit=ProgressLink(L.T("打开  ›","Open  ›"),()=>OpenProgressChat(t));visit.Padding=new Thickness(7,7,5,7);
            PutProgress(grid,4,visit);
            return new Border{Child=grid,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Paint("#E2E6EC"),
                Background=Paint(selected?"#FFF7D8":star?"#FFFDF3":"#FFFFFF")};
        }
        private Border ProgressDetails(Chat t)
        {
            var panel=new StackPanel();
            Action<string,string> add=(value,color)=>{
                var line=Text(value,13,color);line.TextWrapping=TextWrapping.Wrap;line.LineHeight=21;
                line.Margin=new Thickness(0,2,0,2);panel.Children.Add(line);
            };
            add(MembershipLabel(t)+"   /   "+Label(t),"#17366C");
            if(t.Signals.Objective!="")
                add(L.T("Codex 目标（只读）","Codex goal (read-only)")+"  ·  "+t.Signals.GoalCaption()+"    "+t.Signals.Objective,"#574577");
            string signal=SignalText(t);
            if(signal!="")add(L.T("实时进展    ","Live update    ")+signal,"#006151");
            if(t.Steps.Count!=0){
                add(t.Live?L.T("本轮计划","Current plan"):L.T("上次收到的计划","Last known plan"),"#657488");
                foreach(var step in t.Steps){
                    string state=step.Item1=="inProgress"?(t.Live?L.T("▶  进行中","▶  Running"):L.T("·  当时进行中","·  In progress at last update")):
                        step.Item1=="completed"?L.T("✓  已完成","✓  Done"):step.Item1=="pending"?L.T("○  待进行","○  To do"):L.T("·  未知","·  Unknown");
                    add(state+"    "+step.Item2,step.Item1=="completed"?"#246748":"#324B6C");
                }
            }
            if(t.LastResult!=""){
                string source=t.LastPhase=="progress"?L.T("进度播报","Updates"):t.LastPhase=="plan"?L.T("计划摘要","Plan summary"):L.T("最近回复","Latest reply");
                add(source+"    "+t.LastResult,"#2F3D54");
            }else if(signal==""&&(t.CurrentStep==""||!t.Live))add(ProgressSummary(t),"#536480");
            var actions=new WrapPanel();
            actions.Children.Add(ProgressLink(tabs.Contains(t)?L.T("回到工位  ›","Go to tab  ›"):L.T("打开对话  ›","Open chat  ›"),()=>OpenProgressChat(t)));
            if(!t.New&&!t.Busy&&!t.CheckingResult&&connected&&!preview)
                actions.Children.Add(ProgressLink(L.T("重新读取最近一轮","Reload latest turn"),delegate{ReadProgress(t);ReadGoal(t);}));
            panel.Children.Add(actions);
            return new Border{Child=panel,Background=Paint("#F5F8FB"),Padding=new Thickness(42,7,18,5),
                BorderBrush=Paint("#A1B8D8"),BorderThickness=new Thickness(0,0,0,1)};
        }
    }
}
