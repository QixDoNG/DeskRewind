using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    // One detent per value published by the selected model. The gap at the
    // bottom keeps a drag from wrapping the highest effort back to the lowest.
    internal sealed class EffortDial : FrameworkElement
    {
        internal int Count { get;private set; }
        internal int Value { get;private set; }
        internal event Action<int> Changed;
        internal event Action Requested;
        private Point start;
        private int remainder;
        private bool dragged;
        internal Brush Accent {get;private set;}
        private static readonly Brush Cap=new SolidColorBrush(Color.FromRgb(80,88,100));
        private static readonly Geometry Pointer=Geometry.Parse("M29,8 L33,17 L25,17 Z");
        private static readonly Typeface NumberFont=new Typeface(new FontFamily("Tahoma"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        private static readonly Brush Dim=new SolidColorBrush(Color.FromRgb(124,128,127));
        private static readonly Brush Face=new SolidColorBrush(Color.FromRgb(219,220,216));
        private static readonly Brush Edge=new SolidColorBrush(Color.FromRgb(55,59,63));
        internal EffortDial(){
            Focusable=true;Cursor=Cursors.Hand;Accent=Dim;Value=-1;
            SnapsToDevicePixels=false;
            MouseEnter+=delegate{InvalidateVisual();};
            MouseLeave+=delegate{InvalidateVisual();};
            GotKeyboardFocus+=delegate{InvalidateVisual();};
            LostKeyboardFocus+=delegate{InvalidateVisual();};
        }
        internal void Configure(int total,int current,string title,Brush accent)
        {
            Count=total;Value=current>=0&&current<total?current:-1;
            Accent=accent;
            AutomationProperties.SetName(this,L.T("思考强度  ","Reasoning effort  ")+title);
            InvalidateVisual();
        }
        private static Point PointOn(double angle,double r)
        {
            double a=angle*Math.PI/180;
            return new Point(29+r*Math.Sin(a),28-r*Math.Cos(a));
        }
        private double Angle(int i){return Count<2?0:-135+270.0*i/(Count-1);}
        internal int IndexFor(Point p)
        {
            if(Count<2)return 0;
            double a=Math.Atan2(p.X-29,28-p.Y)*180/Math.PI;
            if(Math.Abs(a)>156)return Value;
            return Bound((int)Math.Round((a+135)*(Count-1)/270));
        }
        private int Bound(int i){return Math.Max(0,Math.Min(Count-1,i));}
        internal void SetIndex(int i)
        {
            i=Bound(i);
            if(!IsEnabled||Count<2||i==Value)return;
            Value=i;InvalidateVisual();
            if(Changed!=null)Changed(i);
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if(!IsEnabled)return;
            Focus();start=e.GetPosition(this);dragged=false;CaptureMouse();e.Handled=true;
            if((start-new Point(29,28)).Length>=19){dragged=true;SetIndex(IndexFor(start));}
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(!IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;
            var p=e.GetPosition(this);
            if((p-start).Length>3)dragged=true;
            if(dragged&&(p-new Point(29,28)).Length>7)SetIndex(IndexFor(p));
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if(!IsMouseCaptured)return;
            ReleaseMouseCapture();e.Handled=true;
            if(!dragged&&Requested!=null)Requested();
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            remainder+=e.Delta;
            int steps=remainder/120;remainder%=120;
            if(steps!=0)SetIndex(Value+steps);
            e.Handled=true;
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch(e.Key){
                case Key.Up:case Key.Right:SetIndex(Value+1);break;
                case Key.Down:case Key.Left:SetIndex(Value-1);break;
                case Key.Home:SetIndex(0);break;
                case Key.End:SetIndex(Count-1);break;
                case Key.Space:case Key.Enter:if(Requested!=null)Requested();break;
                default:return;
            }
            e.Handled=true;
        }
        // A segmented scale stays legible even without color. Each segment
        // corresponds to an actual detent in the current model's catalog.
        private StreamGeometry Segment(double center,double halfWidth)
        {
            const double r=23.5;
            var shape=new StreamGeometry();
            using(var path=shape.Open()){
                path.BeginFigure(PointOn(center-halfWidth,r),false,false);
                path.ArcTo(PointOn(center+halfWidth,r),new Size(r,r),0,false,SweepDirection.Clockwise,true,false);
            }
            shape.Freeze();return shape;
        }
        protected override void OnRender(DrawingContext g)
        {
            g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,ActualWidth,ActualHeight));
            var c=new Point(29,28);
            double half=Count<2?16:Math.Min(17,112.0/(Count-1));
            for(int i=0;i<Count;i++){
                var arc=Segment(Angle(i),half);
                g.DrawGeometry(null,new Pen(i==Value?Edge:Dim,i==Value?7:5),arc);
                g.DrawGeometry(null,new Pen(i<=Value?Accent:Face,i==Value?5:3.5),arc);
            }
            // The graphite cap keeps the number readable at every setting.
            g.DrawEllipse(Edge,null,new Point(29.5,29),18.5,18.5);
            g.DrawEllipse(Brushes.White,null,new Point(28.5,27),18,18);
            g.DrawEllipse(Dim,null,c,17.5,17.5);
            var ridge=new Pen(Face,1.45);
            for(int i=0;i<24;i++)g.DrawLine(ridge,PointOn(i*15,14),PointOn(i*15,17));
            g.DrawEllipse(Edge,null,c,15.3,15.3);
            g.DrawEllipse(Brushes.White,null,new Point(28.2,27.2),14.4,14.4);
            g.DrawEllipse(Cap,null,c,13.6,13.6);
            if(IsMouseOver&&IsEnabled)g.DrawEllipse(null,new Pen(Brushes.White,1),c,13,13);
            if(Value>=0){
                g.PushTransform(new RotateTransform(Angle(Value),29,28));
                g.DrawGeometry(Brushes.White,new Pen(Edge,1),Pointer);
                g.Pop();
            }
            var digit=new FormattedText(Value<0?"–":(Value+1).ToString(),System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,NumberFont,Value>=9?12:16,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            g.DrawText(digit,new Point(c.X-digit.Width/2,c.Y-digit.Height/2));
            if(IsKeyboardFocused)g.DrawRectangle(null,new Pen(Edge,1){DashStyle=DashStyles.Dot},new Rect(1,1,56,52));
        }
    }

    internal sealed partial class Studio
    {
        private readonly EffortDial dial=new EffortDial();
        private string[] levels=new string[0];
        private string levelModel="";
        private Chat dialSeat;
        private static string EffortName(string raw){
            switch(raw){
                case "none":return L.T("关闭","Off");
                case "minimal":return L.T("极简","Minimal");
                case "low":return L.T("轻量","Low");
                case "medium":return L.T("标准","Medium");
                case "high":return L.T("高","High");
                case "xhigh":return L.T("超高","X-High");
                case "max":return L.T("最大","Max");
                case "ultra":return L.T("极致","Ultra");
                case "persistent":return L.T("持续","Persistent");
                default:return raw==""?L.T("自动","Auto"):Json.Short(raw,6);
            }
        }
        private Map ActiveModel(Chat t)
        {
            string wanted=t.Model==""?configured:t.Model;
            // A server-managed thread may use a different model from the catalog default.
            if(wanted=="")return null;
            return available.FirstOrDefault(m=>m.S("model")==wanted||m.S("id")==wanted);
        }
        private static string[] Levels(Map model){
            return model.Rows("supportedReasoningEfforts").Select(x=>x.S("reasoningEffort"))
                .Where(x=>x!="").Distinct().ToArray();
        }
        private string EffectiveEffort(Chat t,Map model){
            if(model==null)return "";
            string manual;var choices=Levels(model);
            if(t.Efforts.TryGetValue(model.S("model"),out manual)&&choices.Contains(manual))return manual;
            bool local=configured!=""&&(model.S("model")==configured||model.S("id")==configured);
            if(local&&configuredEffort!=""&&choices.Contains(configuredEffort))return configuredEffort;
            var standard=model.S("defaultReasoningEffort");
            if(choices.Length==0||choices.Contains(standard))return standard;
            return choices.Length==1?choices[0]:"";
        }
        private void SetupDial(){
            Ui<Border>("DialHost").Child=dial;
            dial.Changed+=i=>{if(i>=0&&i<levels.Length)ChangeEffort(dialSeat,levelModel,levels[i]);};
            dial.Requested+=EffortMenu;
            B("EffortChoice").Click+=delegate{EffortMenu();};
        }
        internal static int SignalLevel(string[] choices,string effort){
            if(effort=="persistent")return 2;
            if(effort=="ultra")return 1;
            int threshold=Array.IndexOf(choices,"ultra");
            return threshold>=0&&Array.IndexOf(choices,effort)>threshold?2:0;
        }
        private static SolidColorBrush EffortColor(string effort,int signal)
        {
            // Shared by scale marks, lamp, Send, menu swatches and queue labels.
            if(signal>1)return Paint("#A05242");
            if(signal==1)return Paint("#956720");
            switch(effort){
                case "none":return Paint("#575D61");
                case "minimal":return Paint("#436279");
                case "low":return Paint("#496F72");
                case "medium":return Paint("#57714F");
                case "high":return Paint("#4C688A");
                case "xhigh":return Paint("#716287");
                case "max":return Paint("#89566D");
                default:return Paint("#555C6A");
            }
        }
        private void UpdateDial(Chat t)
        {
            var model=ActiveModel(t);
            if(dialSeat!=t||levelModel!=model.S("model"))dial.ReleaseMouseCapture();
            levelModel=model.S("model");levels=Levels(model);dialSeat=t;
            string effort=EffectiveEffort(t,model);
            string name=EffortName(effort);
            bool ready=connected&&!checkingModels&&!t.Sending&&levels.Length>0;
            int index=Array.IndexOf(levels,effort),signal=SignalLevel(levels,effort);
            var accent=EffortColor(effort,signal);
            string position=index<0?"":"   "+(index+1)+"/"+levels.Length;
            dial.IsEnabled=ready&&levels.Length>1;
            dial.Configure(levels.Length,index,name+" "+effort+position,accent);
            Txt("EffortTitle").Text=t.Live?L.T("下轮强度","Next turn"):L.T("思考强度","Effort");
            if(model==null&&connected&&!checkingModels&&available.Count>0)name=L.T("先选模型","Pick model");
            var lamp=Ui<Border>("EffortLamp");
            lamp.Background=accent;
            lamp.ToolTip=signal==0?null:name+L.T("档可能消耗更多额度"," may use more quota");
            // Use the existing status row and a non-interactive outline.
            // Changing levels must never move the caret or intercept a send.
            var warning=Ui<Border>("EffortWarning");
            Display(warning,signal>0);
            Ui<Border>("EffortOutline").BorderBrush=signal>0?accent:null;
            if(signal>0){
                warning.BorderBrush=accent;
                warning.Background=Paint(signal==1?"#FFF0C0":"#FFE1D4");
                var warningText=Txt("EffortWarningText");
                warningText.Text=(t.Live?L.T("下轮 · ","Next turn · "):"")+name+L.T("档可能消耗更多额度"," may use more quota");
                warningText.Foreground=Paint(signal==1?"#73480C":"#803427");
                Ui<System.Windows.Shapes.Path>("EffortTriangle").Fill=accent;
            }
            var button=B("EffortChoice");
            button.IsEnabled=ready;button.Content=name+(ready?"  ▾":"");
            dial.ToolTip=button.ToolTip=ready?name+"  ·  "+effort+position+
                L.T("\n滚轮、拖动或方向键调档，点中心查看全部档位。\n仅作用于本工位的下一次及后续发送。","\nScroll, drag or use the arrow keys. Click the center for all levels.\nApplies to future turns in this tab only."):L.T("此时没有可调整的档位。","No effort levels available right now.");
            // Steering uses the already running turn. Never label a steering
            // action with the effort selected for a future turn.
            bool warn=signal>0&&!t.Live&&!t.Sending&&!t.Steering;
            var send=B("Submit");
            send.Background=accent;
            send.ToolTip=t.Live
                ?L.T("立即补充到当前任务，保持本轮强度    Ctrl + Enter\n按钮颜色表示下轮设置 · ","Steer the current task without changing its effort    Ctrl + Enter\nThe button color shows the next turn’s effort · ")+name
                :L.T("发送消息    Ctrl + Enter\n思考强度 · ","Send    Ctrl + Enter\nReasoning effort · ")+name;
            send.Padding=new Thickness(warn?10:17,4,warn?10:17,4);
            send.Content=t.Sending||t.Steering?L.T("发送中…","Sending…"):warn?L.T("发送 · ","Send · ")+name+" ↑":t.Live&&L.English?"Steer   ↑":L.T("发送   ↑","Send   ↑");
        }
        private void ChangeEffort(Chat t,string model,string value){
            if(t==null||t!=active||t.Sending||checkingModels||!connected||model!=ActiveModel(t).S("model"))return;
            if(value=="")t.Efforts.Remove(model);
            else if(Levels(ActiveModel(t)).Contains(value))t.Efforts[model]=value;
            else return;
            UpdateDial(t);
            var now=EffectiveEffort(t,ActiveModel(t));
            Message((t.Live?L.T("当前任务继续运行。下轮使用","The current task keeps its setting. Next turn · "):L.T("本工位使用","Effort for this tab · "))+EffortName(now)+"  ·  "+now);
        }
        private void EffortMenu()
        {
            var t=active;string model=levelModel;
            if(t==null||t.Sending||levels.Length==0)return;
            var menu=new ContextMenu{PlacementTarget=dial,Placement=PlacementMode.Top};
            var reset=new MenuItem{Header=L.T("恢复默认强度","Use default effort"),IsChecked=!t.Efforts.ContainsKey(model)};
            reset.Click+=delegate{ChangeEffort(t,model,"");};menu.Items.Add(reset);
            menu.Items.Add(new Separator());
            string selected=EffectiveEffort(t,ActiveModel(t));
            foreach(var level in levels){
                string choice=level;
                var entry=new MenuItem{Header=EffortName(choice)+"      "+choice,IsChecked=choice==selected};
                entry.Icon=new Border{Width=12,Height=12,Background=EffortColor(choice,SignalLevel(levels,choice)),BorderBrush=Brushes.DimGray,BorderThickness=new Thickness(1)};
                entry.Click+=delegate{ChangeEffort(t,model,choice);};menu.Items.Add(entry);
            }
            menu.IsOpen=true;
        }
    }
}
