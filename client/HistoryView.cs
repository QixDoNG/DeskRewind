using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskRewind
{
    internal sealed partial class Transcript
    {
        internal HistoryReader History;
        internal int Navigation {get;private set;}
        private void Interact(){waiting=null;Navigation++;}
        internal sealed class Fragment
        {
            internal string Anchor;
            internal readonly List<Tuple<string,string,string>> Lines=new List<Tuple<string,string,string>>();
            internal Transcript Preview()
            {
                var view=new Transcript();
                view.Prepend(Lines);view.Restore(Anchor);
                return view;
            }
        }
        // Keep text only. Do not hold decoded bitmaps, WPF elements, live
        // closures or raw tool payloads after evicting a warm transcript.
        internal Fragment Excerpt()
        {
            if(rows.Count==0||waiting!=null)return null;
            int start=follow?Math.Max(0,rows.Count-14):Math.Max(0,rows.IndexOf(first)-2);
            var saved=new Fragment{Anchor=Anchor()};
            for(int i=start;i<rows.Count&&saved.Lines.Count<18;i++){
                Row row=rows[i];
                string text=row.Caption==null?row.Text:row.Caption();
                if(text.Length>4000)text=text.Substring(0,4000)+"…";
                saved.Lines.Add(Tuple.Create(row.Key,row.Role=="work"?"tool":row.Role,text));
            }
            return saved;
        }

        private async void OpenDetails(Row group)
        {
            if(group.Loading)return;
            Interact();
            group.Loading=true;group.Retry=false;Forget(group);Queue();
            try{
                var detail=await History.Details(group.DeferredTurn,group.Cursor);
                var loaded=new List<Row>();
                foreach(var line in detail.Items){
                    // The answer and steering messages that are already on screen
                    // must not reappear in the expanded work log.
                    if(ContainsKey(line.Item1)||line.Item2=="final"||line.Item2=="user")continue;
                    string role=line.Item2=="assistant"?"progress":line.Item2;
                    var part=Create(line.Item1,role,line.Item3);
                    if(part==null)continue;
                    part.Group=group;
                    part.Caption=detail.Caption(line.Item1);
                    loaded.Add(part);
                }
                if(loaded.Count==0){
                    var empty=Create(group.Key+"|empty","tool","");
                    empty.Caption=()=>L.T("没有其他工作记录","No additional activity");
                    empty.Group=group;loaded.Add(empty);
                }
                group.Details=loaded;group.DeferredTurn=null;
                ToggleWork(group);
            }catch{group.Retry=true;}
            finally{group.Loading=false;Forget(group);Queue();}
        }

        private void AddPicture(StackPanel body,HistoryReader.Picture pic)
        {
            if(pic.Local!=null){
                LocalImagePreview.AddButtons(body,pic.Local,Purple,Tint,Body);
                return;
            }
            bool sized=pic.Width>0&&pic.Height>0;
            string hint=L.T("点击查看原图","Load image");
            string title=sized?pic.Width+" × "+pic.Height:L.T("附图","Image");
            double w=Math.Min(216,Math.Max(48,width*0.65));
            double h=sized?Math.Max(48,Math.Min(152,w*pic.Height/pic.Width)):58;
            var show=new Button{Content=hint+"\n"+title,Width=w,Height=h,FontFamily=Body,
                BorderThickness=new Thickness(1),Background=PanelColor,Foreground=Purple,
                HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,4,0,0),
                Cursor=Cursors.Hand,ToolTip=hint};
            System.Windows.Automation.AutomationProperties.SetName(show,hint+" "+title);
            BitmapSource loaded=null;
            show.Click+=async delegate{
                Interact();
                if(loaded==null){
                    show.IsEnabled=false;
                    show.Content=L.T("正在载入图片…","Loading image…");
                    try{
                        loaded=await History.PictureData(pic);
                        show.Content=new Image{Source=loaded,Stretch=Stretch.Uniform,MaxHeight=h-4,MaxWidth=w-4};
                        show.ToolTip=L.T("放大查看","View full size");
                    }catch{
                        show.Content=L.T("图片暂不可用，点此重试","Couldn’t load. Retry");
                        show.ToolTip=L.T("支持 PNG 和 JPEG，最大 12 MiB。","PNG and JPEG up to 12 MiB.");
                        return;
                    }finally{show.IsEnabled=true;}
                }
                var owner=Window.GetWindow(show);
                if(owner!=null&&owner.IsActive&&show.IsVisible&&(show.IsMouseOver||show.IsKeyboardFocused))
                    LocalImagePreview.Show(owner,loaded,title);
            };
            body.Children.Add(show);
        }
    }
}
