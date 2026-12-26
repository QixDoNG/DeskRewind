using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed class MentionChoice
    {
        internal string Kind,Name,Path;
        internal string Category{
            get{return Kind=="skill"?L.T("技能","Skills"):Kind=="app"?L.T("应用","Apps"):Kind=="plugin"?L.T("插件","Plugins"):Kind=="directory"?L.T("目录","Folders"):L.T("文件","Files");}
        }
        internal bool Local{get{return Kind=="file"||Kind=="directory";}}
        internal string Slug{
            get{return Kind=="skill"?Name:Regex.Replace(Name.ToLowerInvariant(),@"[^\p{L}\p{Nd}_.-]+","-").Trim('-');}
        }
    }
    internal sealed partial class Chat
    {
        internal readonly Dictionary<string,MentionChoice> Mentions=new Dictionary<string,MentionChoice>();
    }
    internal sealed partial class Studio
    {
        private readonly DispatcherTimer mentionTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(115)};
        private readonly Popup mentionPopup=new Popup{Placement=PlacementMode.Top,StaysOpen=true,Focusable=false};
        private readonly ListBox mentionList=new ListBox{Focusable=false,BorderThickness=new Thickness(0),
            HorizontalContentAlignment=HorizontalAlignment.Stretch,MaxHeight=195};
        private readonly TextBlock mentionHeading=Text("",12,"#FFFFFF");
        private int mentionRevision,mentionStart;
        private string mentionFilter="",toolRoot="";
        private Task<List<MentionChoice>> loadedTools;
        private readonly List<MentionChoice> choices=new List<MentionChoice>();
        private readonly List<Button> categories=new List<Button>();

        private static string[] MentionCategories(){return new[]{L.T("全部","All"),L.T("文件","Files"),L.T("技能","Skills"),L.T("应用","Apps"),L.T("插件","Plugins")};}
        private void SetupMentions()
        {
            var panel=new StackPanel{Background=Paint("#D8D9D6")};
            panel.Children.Add(new Border{Background=Paint("#163B85"),Padding=new Thickness(7,4,7,4),Child=mentionHeading});
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(2)};
            foreach(var category in MentionCategories()){
                Button b=null;
                b=ButtonFor(category,delegate{mentionFilter=(string)b.Content;DisplayMentions();});
                b.Focusable=false;b.Style=(Style)Root.FindResource(typeof(Button));
                b.FontSize=12;b.Padding=new Thickness(10,4,10,4);
                categories.Add(b);buttons.Children.Add(b);
            }
            panel.Children.Add(buttons);
            ScrollViewer.SetHorizontalScrollBarVisibility(mentionList,ScrollBarVisibility.Disabled);
            panel.Children.Add(mentionList);
            mentionPopup.PlacementTarget=Draft;
            mentionPopup.Child=new Border{Child=panel,BorderBrush=Paint("#393C48"),BorderThickness=new Thickness(1),Padding=new Thickness(2),Background=Paint("#FFFFFF")};
            B("Mention").Click+=delegate{
                if(active==null||Draft.IsReadOnly)return;
                Draft.Focus();
                var start=Draft.SelectionStart;
                string marker=(start>0&&IsAddressChar(Draft.Text[start-1]))?" @":"@";
                Draft.SelectedText=marker;Draft.Select(start+marker.Length,0);RequestMentions();
            };
            Draft.SelectionChanged+=delegate{RequestMentions();};
            Draft.TextChanged+=delegate{
                if(!editing&&active!=null){
                    foreach(var key in active.Mentions.Keys.Where(k=>!Draft.Text.Contains(k)).ToArray())active.Mentions.Remove(key);
                }
                RequestMentions();
            };
            Draft.LostKeyboardFocus+=delegate{CloseMentions();};
            Draft.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(!mentionPopup.IsOpen||Keyboard.Modifiers!=ModifierKeys.None)return;
                if(e.Key==Key.Escape){CloseMentions();e.Handled=true;return;}
                if(mentionList.Items.Count==0)return;
                if(e.Key==Key.Down||e.Key==Key.Up){
                    int n=mentionList.Items.Count;
                    mentionList.SelectedIndex=(mentionList.SelectedIndex+(e.Key==Key.Down?1:n-1))%n;
                    mentionList.ScrollIntoView(mentionList.SelectedItem);e.Handled=true;
                }else if(e.Key==Key.Tab||e.Key==Key.Enter){e.Handled=true;PickMention(mentionList.SelectedIndex);}
            };
            mentionTimer.Tick+=delegate{mentionTimer.Stop();FindMentions();};
        }
        private static bool IsAddressChar(char c){
            return c<128&&(Char.IsLetterOrDigit(c)||c=='.'||c=='-'||c=='_'||c=='+'||c=='@');
        }
        private static int TriggerAt(string text,int caret)
        {
            if(caret<1||caret>text.Length)return -1;
            for(int i=caret-1;i>=Math.Max(0,caret-96);i--){
                char c=text[i];
                if(c=='@'||c=='＠')return i>0&&IsAddressChar(text[i-1])?-1:i;
                if(Char.IsWhiteSpace(c)||c=='"'||c==96||c=='['||c==']')break;
            }
            return -1;
        }
        private void CloseMentions()
        {
            ++mentionRevision;mentionTimer.Stop();mentionPopup.IsOpen=false;
            mentionList.Items.Clear();choices.Clear();
        }
        private void RequestMentions()
        {
            if(preview||editing||shutting||active==null||Draft.IsReadOnly||!Draft.IsKeyboardFocusWithin||
               Draft.SelectionLength!=0||TriggerAt(Draft.Text,Draft.CaretIndex)<0){CloseMentions();return;}
            ++mentionRevision;mentionTimer.Stop();mentionTimer.Start();
            if(mentionPopup.IsOpen){mentionList.Items.Clear();choices.Clear();mentionHeading.Text=L.T("正在查找…","Searching…");}
        }
        private bool CurrentMention(int version,Chat t,string folder){
            return !shutting&&version==mentionRevision&&active==t&&t.Folder==folder&&!Draft.IsReadOnly&&Draft.IsKeyboardFocusWithin;
        }
        private async void FindMentions()
        {
            var seat=active;
            int version=mentionRevision,caret=Draft.CaretIndex;
            int start=TriggerAt(Draft.Text,caret);
            if(start<0||seat==null||pipe==null||!connected)return;
            string query=Draft.Text.Substring(start+1,caret-start-1),folder=seat.Folder;
            if(!CurrentMention(version,seat,folder))return;
            try{
                if(!mentionPopup.IsOpen)mentionFilter=L.T("全部","All");
                mentionStart=start;
                mentionPopup.Child.SetValue(FrameworkElement.WidthProperty,Math.Min(520,Math.Max(340,Draft.ActualWidth)));
                mentionHeading.Text=L.T("正在查找…","Searching…");mentionList.Items.Clear();choices.Clear();
                mentionPopup.IsOpen=true;
                if(toolRoot!=folder||loadedTools==null||loadedTools.IsFaulted){
                    toolRoot=folder;loadedTools=SearchTools(pipe,folder);
                }
                var tools=loadedTools;
                var files=SearchFiles(pipe,folder,query);
                var pending=new List<Task<List<MentionChoice>>>{files,tools};
                while(pending.Count!=0){
                    var done=await Task.WhenAny(pending);pending.Remove(done);
                    if(!CurrentMention(version,seat,folder))return;
                    if(done.Status==TaskStatus.RanToCompletion){
                        if(done==files)choices.InsertRange(0,done.Result);
                        else choices.AddRange(done.Result.Where(m=>m.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0));
                    }
                    DisplayMentions();
                    if(pending.Count!=0&&mentionList.Items.Count==0)mentionHeading.Text=L.T("正在查找…","Searching…");
                }
            }catch{if(CurrentMention(version,seat,folder))mentionHeading.Text=L.T("无法读取候选项，按 Esc 关闭","Couldn’t load suggestions. Press Esc to close.");}
        }
        private void DisplayMentions()
        {
            var selected=mentionList.SelectedItem as ListBoxItem;
            var keep=selected==null?null:selected.Tag;
            mentionList.Items.Clear();
            foreach(var b in categories)b.Background=Paint((string)b.Content==mentionFilter?"#FFFFFF":"#D7D8D5");
            foreach(var choice in choices.Where(c=>mentionFilter==L.T("全部","All")||(mentionFilter==L.T("文件","Files")?c.Local:c.Category==mentionFilter)).Take(180)){
                var row=new DockPanel();
                var label=Text(choice.Category,11,choice.Local?"#886122":"#096759");
                label.Width=40;row.Children.Add(label);
                var name=Text(choice.Name,13,"#101A45");name.MaxWidth=225;name.Margin=new Thickness(0,0,8,0);row.Children.Add(name);
                row.Children.Add(Text(choice.Local?choice.Path:choice.Slug,11,"#626579"));
                var item=new ListBoxItem{Content=row,Tag=choice,ToolTip=choice.Path,Padding=new Thickness(6,5,5,5),
                    Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                item.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;PickMention(mentionList.Items.IndexOf(item));};
                mentionList.Items.Add(item);
                if(keep==choice)mentionList.SelectedItem=item;
            }
            if(mentionList.SelectedIndex<0&&mentionList.Items.Count>0)mentionList.SelectedIndex=0;
            if(mentionList.SelectedItem!=null)mentionList.ScrollIntoView(mentionList.SelectedItem);
            mentionHeading.Text=mentionList.Items.Count==0?L.T("没有匹配项   ·   Esc 关闭","No matches   ·   Esc to close"):L.T("@  引用     ↑ ↓ 选择     Enter 插入     Esc 关闭","@  Mention     ↑ ↓ Select     Enter Insert     Esc Close");
        }
        private void PickMention(int index)
        {
            if(index<0||index>=mentionList.Items.Count||active==null||Draft.IsReadOnly)return;
            int caret=Draft.CaretIndex,start=TriggerAt(Draft.Text,caret);
            if(start<0||start!=mentionStart)return;
            var item=(MentionChoice)((ListBoxItem)mentionList.Items[index]).Tag;
            CloseMentions();
            string token=InsertToken(active,item);
            Draft.Select(start,caret-start);Draft.SelectedText=token+" ";Draft.Select(start+token.Length+1,0);Draft.Focus();CloseMentions();
        }
        private static string InsertToken(Chat t,MentionChoice c)
        {
            if(c.Local)return "@\""+c.Path+"\"";
            var token="@["+c.Name+"]";
            MentionChoice old;
            for(int n=2;t.Mentions.TryGetValue(token,out old)&&old.Path!=c.Path;n++)token="@["+c.Name+" "+n+"]";
            t.Mentions[token]=c;return token;
        }
        private static Map WithMentions(Chat t,string text,string model="")
        {
            var extra=new List<object>();
            foreach(var item in t.Mentions){
                if(!text.Contains(item.Key))continue;
                var c=item.Value;
                text=text.Replace(item.Key,c.Path==ChromePlugin?"@Chrome":"$"+c.Slug);
                extra.Add(new {type=c.Kind=="skill"?"skill":"mention",name=c.Name,path=c.Path});
            }
            // Local documents use the same quoted path convention as the @ picker.
            // Add them after resolving tool tokens so file names cannot invoke mentions.
            var refs=t.Files.Where(f=>!f.Image).Select(f=>"@\""+f.Path+"\"").ToArray();
            if(refs.Length>0)text+=(text.Length==0?"":"\n\n")+String.Join("\n",refs);
            var args=Api.Turn(t.Id,text,t.Files.Where(f=>f.Image).Select(f=>f.Path),model);
            if(extra.Count>0)args["input"]=((object[])args["input"]).Concat(extra).ToArray();
            return args;
        }
    }
}
