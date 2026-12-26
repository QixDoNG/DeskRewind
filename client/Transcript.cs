using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskRewind
{
    // View state is an item ID plus an offset in WPF device-independent pixels.
    // Only rows close to the viewport own controls. Heights can be estimates
    // elsewhere; resolving one never shifts the anchored row on screen.
    internal sealed partial class Transcript : Border
    {
        private sealed class Row
        {
            internal string Key, Role, Text;
            internal Func<string> Caption;
            internal double Height, Top;
            internal int Limit = 16000;
            internal FrameworkElement View;
            internal Row Group;
            internal List<Row> Details;
            internal bool Expanded;
            internal string DeferredTurn,Cursor;
            internal bool Loading,Retry;
            internal List<HistoryReader.Picture> Pictures;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly Dictionary<string,Row> byKey = new Dictionary<string,Row>(StringComparer.Ordinal);
        private readonly List<Row> visible = new List<Row>();
        private readonly Canvas page = new Canvas { ClipToBounds=true, Background=Brushes.Transparent };
        private readonly Canvas track = new Canvas { Width=14, Background=Brushes.Transparent, HorizontalAlignment=HorizontalAlignment.Right };
        private readonly Thumb knob = new Thumb { Width=5, Cursor=Cursors.Hand };
        private Row first;
        private string waiting;
        private bool follow=true, queued;
        private double inset, offset, extent, width, drag;
        private static readonly FontFamily ChineseBody=new FontFamily("Microsoft YaHei UI, Segoe UI");
        private static readonly FontFamily EnglishBody=new FontFamily("Segoe UI, Microsoft YaHei UI");
        private static FontFamily Body {get{return L.English?EnglishBody:ChineseBody;}}
        private static readonly FontFamily Code = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI");
        private static readonly Brush Ink = Paint(42,43,58), Muted = Paint(113,115,134);
        private static readonly Brush Purple = Paint(26,55,134), Tint = Paint(226,239,253);
        private static readonly Brush PanelColor = Paint(244,245,249);
        private static Brush Paint(byte r,byte g,byte b)
        {
            var b1=new SolidColorBrush(Color.FromRgb(r,g,b)); b1.Freeze(); return b1;
        }
        public Transcript()
        {
            Focusable=true;
            ClipToBounds=true;
            Background=Brushes.White;
            var host=new Grid();
            host.Children.Add(page);
            host.Children.Add(track);
            Child=host;
            var tip=new FrameworkElementFactory(typeof(Border));
            tip.SetValue(Border.BackgroundProperty,Paint(197,196,211));
            tip.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));
            knob.Template=new ControlTemplate(typeof(Thumb)){VisualTree=tip};
            track.Children.Add(knob);
            Canvas.SetLeft(knob,4);
            track.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(knob.IsMouseOver) return;
                Move(e.GetPosition(track).Y < Canvas.GetTop(knob) ? -PageStep : PageStep);
                e.Handled=true;
            };
            knob.DragStarted+=delegate{drag=Canvas.GetTop(knob);};
            knob.DragDelta+=delegate(object sender,DragDeltaEventArgs e){
                var travel=Math.Max(1,page.ActualHeight-knob.Height);
                drag=Math.Max(0,Math.Min(travel,drag+e.VerticalChange));
                ScrollTo(drag/travel*Maximum);
            };
            page.SizeChanged+=delegate{ Draw(); };
            Loaded+=delegate{ Draw(); };
            PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                int lines=SystemParameters.WheelScrollLines;
                Move(-e.Delta/120.0*(lines<0 ? PageStep : lines*26));
                e.Handled=true;
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(Keyboard.Modifiers!=ModifierKeys.None) return;
                switch(e.Key){
                    case Key.PageDown: Move(PageStep); break;
                    case Key.PageUp: Move(-PageStep); break;
                    case Key.Home: ScrollTo(0); break;
                    case Key.End: Bottom(); break;
                    default:return;
                }
                e.Handled=true;
            };
            page.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){if(e.OriginalSource==page)Focus();};
        }
        private double Maximum { get { return Math.Max(0,extent-page.ActualHeight); } }
        private double PageStep { get { return Math.Max(40,page.ActualHeight-40); } }
        public bool AtBottom { get { return follow; } }
        public bool ContainsKey(string key){return key!=null && byKey.ContainsKey(key);}
        private Row Create(string key,string role,string text)
        {
            if(String.IsNullOrEmpty(key)||ContainsKey(key))return null;
            var row=new Row {Key=key,Role=role??"assistant",Text=text??""};
            int lines=Math.Max(1,Math.Min(row.Limit,row.Text.Length)/46);
            row.Height=row.Role=="tool"?34:54+lines*26;
            byKey.Add(key,row);
            return row;
        }
        internal void AppendCaption(string key,string role,Func<string> caption)
        {
            var row=Create(key,role,caption());
            if(row==null)return;
            row.Caption=caption;
            rows.Add(row);Queue();
        }
        public void Append(string key,string role,string text)
        {
            var row=Create(key,role,text);
            if(row==null)return;
            rows.Add(row);
            Queue();
        }
        public void SetText(string key,string text)
        {
            Row r;
            if(String.IsNullOrEmpty(key))return;
            if(!byKey.TryGetValue(key,out r)){Append(key,"assistant",text);return;}
            if(r.Text==text)return;
            r.Text=text??"";
            Forget(r);
            Queue();
        }
        public void Prepend(List<Tuple<string,string,string>> lines)
        {
            if(lines==null||lines.Count==0)return;
            var older=new List<Row>();
            foreach(var entry in lines)
            {
                if(entry==null)continue;
                var row=Create(entry.Item1,entry.Item2,entry.Item3);
                if(row!=null)older.Add(row);
            }
            rows.InsertRange(0,older);
            Queue();
        }
        public string Anchor()
        {
            if(waiting!=null)return waiting;
            if(follow||first==null)return "end";
            return "v1|"+inset.ToString("R",CultureInfo.InvariantCulture)+"|"+first.Key;
        }
        public static string AnchorKey(string anchor)
        {
            if(String.IsNullOrEmpty(anchor)||!anchor.StartsWith("v1|",StringComparison.Ordinal))return null;
            int i=anchor.IndexOf('|',3);
            return i>3&&i+1<anchor.Length?anchor.Substring(i+1):null;
        }
        public void Restore(string anchor)
        {
            string key=AnchorKey(anchor);
            double delta;
            if(key==null||!Double.TryParse(anchor.Substring(3,anchor.IndexOf('|',3)-3),
                NumberStyles.Float,CultureInfo.InvariantCulture,out delta)||Double.IsInfinity(delta)||Double.IsNaN(delta))
            { Bottom();return; }
            if(!byKey.TryGetValue(key,out first)){waiting=anchor;follow=true;Queue();return;}
            if(first.Group!=null&&!first.Group.Expanded){first=first.Group;delta=0;}
            waiting=null;follow=false;inset=Math.Max(0,delta);
            Queue();
        }
        public void Bottom(){Interact();follow=true;first=null;inset=0;Queue();}
        private void Move(double delta){if(queued) Draw();ScrollTo(offset+delta);}
        private void ScrollTo(double position)
        {
            Interact();
            if(rows.Count==0)return;
            offset=Math.Max(0,Math.Min(position,Maximum));
            follow=Maximum-offset<0.5;
            first=follow?null:rows[RowAt(offset)];
            inset=follow?0:offset-first.Top;
            Draw();
        }
        private int RowAt(double y)
        {
            int l=0,r=rows.Count-1;
            while(l<r){int m=(l+r+1)/2;if(rows[m].Top<=y)l=m;else r=m-1;}
            return l;
        }
        internal void LanguageChanged()
        {
            // Captions are formatted when a row enters the viewport. Even a long
            // transcript only has to rebuild the handful of rows on screen.
            foreach(var row in visible.ToArray())Forget(row);
            Queue();
        }
        private void Forget(Row row)
        {
            if(row.View==null)return;
            page.Children.Remove(row.View);visible.Remove(row);row.View=null;
        }
        private void Queue()
        {
            if(queued)return;
            queued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(delegate{if(queued)Draw();}));
        }
        private void MeasureRows()
        {
            double y=0;
            foreach(var r in rows){r.Top=y;y+=r.Height;}
            extent=y;
            offset=follow||first==null?Maximum:Math.Min(Maximum,first.Top+Math.Min(inset,first.Height-1));
        }
        private void Draw()
        {
            queued=false;
            if(page.ActualWidth<60||page.ActualHeight<1)return;
            if(waiting!=null && ContainsKey(AnchorKey(waiting))) Restore(waiting);
            double w=Math.Min(826,Math.Max(32,page.ActualWidth-(page.ActualWidth>585?66:38)));
            if(Math.Abs(width-w)>0.01)
            {
                width=w;
                while(visible.Count!=0) Forget(visible[visible.Count-1]);
            }
            bool changed;
            do {
                MeasureRows();
                changed=false;
                if(rows.Count==0)break;
                for(int i=RowAt(offset-180);i<rows.Count&&rows[i].Top<offset+page.ActualHeight+180;i++)
                {
                    Row r=rows[i];
                    if(r.View!=null)continue;
                    r.View=Build(r);
                    r.View.Width=width;
                    r.View.Measure(new Size(width,Double.PositiveInfinity));
                    r.Height=Math.Max(24,Math.Ceiling(r.View.DesiredSize.Height));
                    visible.Add(r);
                    page.Children.Add(r.View);
                    changed=true;
                }
            }while(changed);
            for(int i=visible.Count-1;i>=0;i--)
            {
                Row r=visible[i];
                if(r.Top+r.Height<offset-240||r.Top>offset+page.ActualHeight+240){Forget(r);continue;}
                Canvas.SetLeft(r.View,Math.Floor((page.ActualWidth-width)/2));
                Canvas.SetTop(r.View,r.Top-offset);
            }
            double h=page.ActualHeight;
            knob.Height=extent<=0?h:Math.Min(h,Math.Max(32,h*h/extent));
            Canvas.SetTop(knob,Maximum==0?0:offset/Maximum*(h-knob.Height));
            track.Visibility=Maximum>0?Visibility.Visible:Visibility.Collapsed;
        }

        // Only assistant replies render file controls. No file I/O until a click.
        private static TextBox Plain(string text,double size, Brush color)
        {
            return new TextBox { Text=text, FontFamily=Body, FontSize=size, IsReadOnly=true,
                IsUndoEnabled=false, TextWrapping=TextWrapping.Wrap, Padding=new Thickness(0),
                BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=color,
                VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        }
        private FrameworkElement Build(Row r)
        {
            if(r.Role=="work")return WorkButton(r);
            string contentText=r.Caption!=null?r.Caption():r.Text;
            string text=contentText.Length<=r.Limit?contentText:contentText.Substring(0,r.Limit);
            var root=new StackPanel();
            var body=new StackPanel();
            root.Children.Add(body);
            if(r.Role=="user")
            {
                body.Margin=new Thickness(0,17,0,12);
                body.HorizontalAlignment=HorizontalAlignment.Right;
                var user=Plain(text,15,Ink);
                TextBlock.SetLineHeight(user,25);
                var bubble=new Border { CornerRadius=new CornerRadius(1), BorderThickness=new Thickness(3,0,0,0), BorderBrush=Purple, Background=Tint,
                    Padding=new Thickness(15,10,15,10),MaxWidth=Math.Max(35,width*0.86),Child=user };
                body.Children.Add(bubble);
                if(r.Pictures!=null&&History!=null)
                    foreach(var picture in r.Pictures)AddPicture(body,picture);
            }
            else if(r.Role=="assistant"||r.Role=="agent"||r.Role=="final")
            {
                body.Margin=new Thickness(0,13,0,12);
                var title=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
                var badge=new Border{CornerRadius=new CornerRadius(1),Background=Purple,Width=23,Height=23,
                    Child=new TextBlock{Text="▣",FontFamily=new FontFamily("Segoe UI Symbol"),FontSize=15,
                        Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
                title.Children.Add(badge);
                title.Children.Add(new TextBlock{Text="Codex",FontFamily=Body,FontSize=14,FontWeight=FontWeights.SemiBold,
                    Foreground=Ink, Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center});
                body.Children.Add(title);
                body.Children.Add(Rich(text));
            }
            else if(r.Role=="progress"||r.Role=="pending"||r.Role=="partial"||r.Role=="plan")
            {
                var content=Rich(text);
                content.Document.FontSize=13.5;
                content.Document.LineHeight=22;
                content.Document.Foreground=Paint(80,87,108);
                body.Children.Add(new Border{BorderBrush=Paint(200,208,223),BorderThickness=new Thickness(2,0,0,0),
                    Padding=new Thickness(11,2,0,2),Margin=new Thickness(8,5,0,5),Child=content});
            }
            else
            {
                bool tool=r.Role=="tool";
                body.Margin=new Thickness(0,3,0,3);
                var notice=Plain(tool?"›   "+text.Replace('\n',' ').Replace('\r',' '):text,13,Muted);
                if(tool)notice.TextWrapping=TextWrapping.NoWrap;
                body.Children.Add(new Border{Background=tool?PanelColor:Brushes.Transparent,Padding=new Thickness(9,5,9,5),
                    CornerRadius=new CornerRadius(1),Child=notice});
            }
            if(r.Role!="system"&&r.Role!="tool")
                LocalImagePreview.AddButtons(body,text,Purple,Tint,Body);
            if(contentText.Length>r.Limit)
            {
                var more=new Button{Content=L.T("继续展开  ·  余下 ","Show more  ·  ")+(contentText.Length-r.Limit)+L.T(" 字"," characters left"),
                    FontFamily=Body,FontSize=13,Background=Tint,Foreground=Purple,
                    HorizontalAlignment=HorizontalAlignment.Center,BorderThickness=new Thickness(0),
                    Padding=new Thickness(15,5,15,5),Cursor=Cursors.Hand,Margin=new Thickness(0,3,0,10)};
                more.Click+=delegate{
                    Interact();
                    if(follow){first=rows[RowAt(offset)];inset=offset-first.Top;follow=false;}
                    r.Limit+=16000;Forget(r);Queue();
                };
                root.Children.Add(more);
            }
            return root;
        }
        private RichTextBox Rich(string text)
        {
            var doc=new FlowDocument{FontFamily=Body,FontSize=15,Foreground=Ink,
                PagePadding=new Thickness(0),TextAlignment=TextAlignment.Left,LineHeight=26};
            string[] parts=text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            string fence=null;
            var code=new StringBuilder();
            int blank=0;
            for(int line=0;line<parts.Length;line++)
            {
                string raw=parts[line];
                string s=raw.TrimStart();
                if(fence!=null)
                {
                    if(s.StartsWith(fence,StringComparison.Ordinal)&&s.TrimEnd().Trim(fence[0]).Length==0){
                        CodeBlock(doc,code);code.Clear();fence=null;
                    }else code.AppendLine(raw);
                    continue;
                }
                if(s.StartsWith("```",StringComparison.Ordinal)||s.StartsWith("~~~",StringComparison.Ordinal)){
                    int count=3;
                    while(count<s.Length&&s[count]==s[0])count++;
                    fence=s.Substring(0,count);continue;
                }
                if(s.Length==0){blank=7;continue;}
                s=FileReferences.JoinAttributes(s,parts,ref line);
                var p=new Paragraph{Margin=new Thickness(0,blank,0,1)};
                blank=0;
                int level=0;
                while(level<s.Length && s[level]=='#')level++;
                if(level>0&&level<=6&&level<s.Length&&s[level]==' ')
                {
                    p.FontWeight=FontWeights.Bold;p.FontSize=level==1?21:level==2?18:16;
                    p.LineHeight=p.FontSize+10;p.Margin=new Thickness(0,doc.Blocks.Count==0?0:12,0,5);
                    s=s.Substring(level+1);
                }
                else if(s.StartsWith("- ",StringComparison.Ordinal)||s.StartsWith("* ",StringComparison.Ordinal))
                {
                    p.Margin=new Thickness(17,2,0,2);p.TextIndent=-16;
                    p.Inlines.Add(new Run("•  "){Foreground=Purple,FontWeight=FontWeights.Bold});
                    s=s.Substring(2);
                }
                else if(s.StartsWith("> ",StringComparison.Ordinal))
                {
                    p.BorderBrush=Tint;p.BorderThickness=new Thickness(3,0,0,0);
                    p.Padding=new Thickness(10,0,0,0);p.Foreground=Muted;s=s.Substring(2);
                }
                InlineText(p.Inlines,s,true);
                doc.Blocks.Add(p);
            }
            if(code.Length>0)CodeBlock(doc,code);
            return new RichTextBox(doc){IsReadOnly=true,IsDocumentEnabled=true,IsUndoEnabled=false,
                Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),
                VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        }
        private static void CodeBlock(FlowDocument doc,StringBuilder code)
        {
            var para=new Paragraph(new Run(code.ToString().TrimEnd('\r','\n'))){
                Margin=new Thickness(0,7,0,7),Padding=new Thickness(12,9,12,9),FontFamily=Code,
                FontSize=13.5,LineHeight=22,Foreground=Ink,Background=PanelColor};
            doc.Blocks.Add(para);
        }
        private void InlineText(InlineCollection target,string text,bool boldAllowed)
        {
            int start=0,count=0;
            for(int i=0;i<text.Length&&count<128;i++)
            {
                if(text[i]==':'||text[i]=='['){
                    int after;string label;
                    string path=FileReferences.At(text,i,out after,out label);
                    if(path!=null){
                        if(start<i)target.Add(new Run(text.Substring(start,i-start)));
                        target.Add(FileButton(path,label));
                        start=after;i=after-1;count++;continue;
                    }
                }
                bool mono=text[i]=='`';
                if(!mono&&(!boldAllowed||text[i]!='*'||i+1>=text.Length||text[i+1]!='*'))continue;
                string token=mono?"`":"**";
                if(mono&&i+1<text.Length&&text[i+1]=='`'){
                    int length=2;
                    while(i+length<text.Length&&text[i+length]=='`')length++;
                    token=text.Substring(i,length);
                }
                int end=text.IndexOf(token,i+token.Length,StringComparison.Ordinal);
                if(end<=i+token.Length){i+=token.Length-1;continue;}
                if(start<i)target.Add(new Run(text.Substring(start,i-start)));
                var span=new Run(text.Substring(i+token.Length,end-i-token.Length));
                if(mono){
                    span.FontFamily=Code;span.FontSize=14;span.Foreground=Purple;span.Background=Tint;
                    int rgb;
                    if(span.Text.Length==7&&span.Text[0]=='#'&&Int32.TryParse(span.Text.Substring(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb)){
                        var chip=new Border{Background=Paint((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb),Width=18,Height=16,
                            CornerRadius=new CornerRadius(4),BorderThickness=new Thickness(.6),BorderBrush=Paint(188,186,205),Margin=new Thickness(0,0,5,0)};
                        target.Add(new InlineUIContainer(chip){BaselineAlignment=BaselineAlignment.Center});
                    }
                    target.Add(span);
                }else{
                    var bold=new Bold();
                    InlineText(bold.Inlines,span.Text,false);
                    target.Add(bold);
                }
                start=end+token.Length;i=start-1;count++;
            }
            if(start<text.Length)target.Add(new Run(text.Substring(start)));
        }
    }

    // Local image references are inert until the preview button is clicked.
    // Keep the original source text selectable. Never resolve a URL or shell verb.
    internal static class LocalImagePreview
    {
        private const int LimitBytes = 12 * 1024 * 1024;
        private static readonly Regex ImageLink = new Regex(
            @"!\[[^\]\r\n]{0,256}\]\((?<path>[^\r\n]{1,255}?\.(?:png|jpe?g))\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        internal static string LocalPath(string source)
        {
            string s=LocalDisk.LocalPath(source);
            if(s==null||s.Length<7||s.Length>250)return null;
            return s.EndsWith(".png",StringComparison.OrdinalIgnoreCase) ||
                   s.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase) ||
                   s.EndsWith(".jpeg",StringComparison.OrdinalIgnoreCase)?s:null;
        }

        internal static void AddButtons(StackPanel parent,string text,Brush ink,Brush back,FontFamily font)
        {
            var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool fenced=false;
            foreach(string raw in text.Split('\n'))
            {
                string line=raw.Trim();
                if(line.StartsWith("~~~",StringComparison.Ordinal)||line.StartsWith("```",StringComparison.Ordinal))
                {fenced=!fenced;continue;}
                if(fenced)continue;
                var candidates=new List<string>();
                if(line.IndexOf("![",StringComparison.Ordinal)>=0)
                    foreach(Match match in ImageLink.Matches(line))candidates.Add(match.Groups["path"].Value);
                else if(line.IndexOf(':')>=0)candidates.Add(line);
                foreach(string candidate in candidates)
                {
                    string path=LocalPath(candidate);
                    if(path==null||!known.Add(path))continue;
                    string name=Path.GetFileName(path);
                    if(name.Length>38)name=name.Substring(0,19)+"…"+name.Substring(name.Length-16);
                    var button=new Button {
                        Content=new TextBlock{Text=L.T("预览图片    ","Image preview    ")+name,TextTrimming=TextTrimming.CharacterEllipsis},
                        ToolTip=path,FontFamily=font,FontSize=13,Background=back,Foreground=ink,
                        HorizontalAlignment=HorizontalAlignment.Left,BorderThickness=new Thickness(0),
                        Padding=new Thickness(14,7,14,7),Margin=new Thickness(0,6,0,2),Cursor=Cursors.Hand
                    };
                    button.Click+=async delegate {
                        Window owner=Window.GetWindow(button);
                        if(owner==null||!owner.IsVisible)return;
                        button.IsEnabled=false;
                        try {
                            BitmapSource image=await Task.Run(()=>ReadImage(path));
                            if(owner.IsVisible&&Window.GetWindow(button)==owner&&button.IsVisible)
                                Show(owner,image,Path.GetFileName(path));
                        }
                        catch(Exception) {
                            if(owner.IsVisible&&Window.GetWindow(button)==owner)
                                MessageBox.Show(owner,L.T("无法预览。请检查本机固定磁盘中的 PNG 或 JPG 文件，限 12 MiB、1200 万像素、单边 8192 像素。链接和云端占位文件不可用。","Can’t preview this image. Choose a PNG or JPG on a local fixed drive, up to 12 MiB and 12 megapixels, with no side over 8,192 pixels. Links and cloud placeholders aren’t supported."),
                                    "DeskRewind",MessageBoxButton.OK,MessageBoxImage.Information);
                        }
                        finally {button.IsEnabled=true;}
                    };
                    parent.Children.Add(button);
                    if(known.Count>=8)return;
                }
            }
        }

        private static BitmapSource ReadImage(string path)
        {
            if(path!=LocalPath(path)||String.IsNullOrEmpty(path))throw new IOException();
            byte[] bytes=null;
            LocalDisk.Access(path,false,true,(h,size)=>{
                if(size>LimitBytes||size<24)throw new IOException();
                using(var stream=new FileStream(h,FileAccess.Read))
                using(var reader=new BinaryReader(stream)){
                    bytes=reader.ReadBytes((int)size);
                    if(bytes.Length!=size)throw new IOException();
                }
            });
            return Decode(bytes,path.EndsWith(".png",StringComparison.OrdinalIgnoreCase));
        }

        private static int U16(byte[] b,int i){return (b[i]<<8)|b[i+1];}
        private static int I32(byte[] b,int i){return (U16(b,i)<<16)|U16(b,i+2);}
        private static int Tag(byte[] b,int i){return I32(b,i);}
        // Gate raster size before WIC allocates the decoded bitmap. Select the
        // specific native PNG/JPEG decoder, never an arbitrary registered codec.
        internal static BitmapSource Decode(byte[] b,bool png)
        {
            if(b==null||b.Length<24||b.Length>LimitBytes)throw new InvalidDataException();
            int w=0,h=0;
            if(png)
            {
                if((uint)I32(b,0)!=0x89504E47u || I32(b,4)!=0x0D0A1A0A ||
                    I32(b,8)!=13 || Tag(b,12)!=0x49484452)throw new InvalidDataException();
                w=I32(b,16);h=I32(b,20);
                for(int p=8;p<=b.Length-12;)
                {
                    int length=I32(b,p);
                    if(length<0||length>b.Length-p-12||Tag(b,p+4)==0x6163544C)throw new InvalidDataException();
                    p+=length+12;
                }
            }
            else
            {
                if(U16(b,0)!=0xFFD8)throw new InvalidDataException();
                for(int p=2;p<=b.Length-4;)
                {
                    if(b[p++]!=255)throw new InvalidDataException();
                    while(p<b.Length && b[p]==255)p++;
                    if(p>b.Length-3)throw new InvalidDataException();
                    int marker=b[p++],length=U16(b,p);
                    if(length<2||length>b.Length-p)throw new InvalidDataException();
                    if(marker==0xC0||marker==0xC2)
                    {
                        if(length<8)throw new InvalidDataException();
                        h=U16(b,p+3);w=U16(b,p+5);break;
                    }
                    if(marker==0xDA||marker==0xD9)break;
                    p+=length;
                }
            }
            if(w<1||h<1||w>8192||h>8192||w*h>12000000)throw new InvalidDataException();
            using(var stream=new MemoryStream(b,false))
            {
                var flags=BitmapCreateOptions.IgnoreColorProfile;
                BitmapDecoder decoder=png?(BitmapDecoder)new PngBitmapDecoder(stream,flags,BitmapCacheOption.OnLoad):
                    new JpegBitmapDecoder(stream,flags,BitmapCacheOption.OnLoad);
                if(decoder.Frames.Count!=1)throw new InvalidDataException();
                var image=decoder.Frames[0];
                if(image.PixelWidth!=w||image.PixelHeight!=h)throw new InvalidDataException();
                image.Freeze();
                return image;
            }
        }

        internal static void Show(Window owner,BitmapSource source,string name)
        {
            var win=new Window {Owner=owner,Title=name+"  ·  DeskRewind",
                WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=Math.Min(1024,SystemParameters.WorkArea.Width*0.86),
                Height=Math.Min(768,SystemParameters.WorkArea.Height*0.86),
                Background=new SolidColorBrush(Color.FromRgb(36,36,49)),ShowInTaskbar=false};
            var root=new DockPanel();
            var tools=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(12)};
            DockPanel.SetDock(tools,Dock.Top);
            root.Children.Add(tools);
            var photo=new Image{Source=source,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center};
            var scroller=new ScrollViewer{Content=photo,Margin=new Thickness(12,0,12,12)};
            root.Children.Add(scroller);
            Action<int> scale=delegate(int zoom) {
                scroller.HorizontalScrollBarVisibility=scroller.VerticalScrollBarVisibility=
                    zoom==0?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
                photo.Width=zoom==0?Double.NaN:source.PixelWidth*zoom;
                photo.Height=zoom==0?Double.NaN:source.PixelHeight*zoom;
            };
            foreach(int z in new[]{0,1,2})
            {
                int zoom=z;
                var toggle=new Button{Content=zoom==0?L.T("适应窗口","Fit to window"):zoom+"00%",Margin=new Thickness(0,0,7,0),
                    Padding=new Thickness(13,6,13,6),Cursor=Cursors.Hand,BorderThickness=new Thickness(0)};
                toggle.Click+=delegate{scale(zoom);};
                tools.Children.Add(toggle);
            }
            tools.Children.Add(new TextBlock{Text=source.PixelWidth+" × "+source.PixelHeight,
                Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)});
            scale(0);
            win.Content=root;
            win.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape)win.Close();};
            win.Closed+=delegate{photo.Source=null;};
            win.Show();
        }
    }
}
