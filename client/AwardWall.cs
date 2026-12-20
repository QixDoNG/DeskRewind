using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void DrawWall(StackPanel list)
        {
            ReadWall();
            B("ChooseProject").IsEnabled=CanWriteWall&&ProjectNotes().Any(p=>!p.Value.Paused);
            Txt("FocusHeading").Text=L.Count(awards.Count," 项成就","entry","entries")+"    ·    "+L.Count(awards.Select(a=>a.Key).Distinct().Count()," 个项目","project");
            Txt("FocusFoot").Text=wallLocked?L.T("无法读取成就墙，原文件已保留，写入已停用。","The gallery couldn’t open. We kept the original file and disabled saving to protect it."):
                !CanWriteWall?L.T("登录可识别的 Codex 账户后可保存成就。","Sign in to Codex with a recognized account to save entries."):
                L.T("仅收录你亲自添加的成果。点 ☆ 选择当天主图，导出的手记包含当天全部记录。","Choose what goes in the gallery. Star an entry to put it on the cover of that day’s journal.");
            if(awards.Count==0){
                var empty=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(15,58,15,30)};
                empty.Children.Add(AwardArt(null,130));
                var title=FocusText(L.T("把值得记住的成果贴在这里","Save work you want to remember"),20,"#142E5A",true);
                title.Margin=new Thickness(0,16,0,5);empty.Children.Add(title);
                empty.Children.Add(FocusText(L.T("在项目旁点「＋ 成就」，或从右上角添加。","Choose “+ Entry” next to a project or add one here."),14,"#53647E",false));
                if(!B("ChooseProject").IsEnabled)empty.Children.Add(FocusText(L.T("请先在项目总览里保留至少一个项目。","Add a project to Overview first."),13,"#83510C",false));
                list.Children.Add(empty);return;
            }
            foreach(var group in WallOrder().Take(wallLimit).GroupBy(a=>a.Day)){
                var day=group.Key;var date=FocusNote.Date(day).Value;
                var head=new DockPanel{Margin=new Thickness(13,11,13,4)};
                var export=FocusAction(L.T("导出当天手记  ↗","Export journal  ↗"),()=>ExportPage(day),false);
                export.Padding=new Thickness(11,5,11,5);DockPanel.SetDock(export,Dock.Right);head.Children.Add(export);
                var stamp=Text(date.ToString(L.T("yyyy 年 M 月 d 日    dddd","dddd, MMMM d, yyyy"),L.Culture),15,"#193E72");
                stamp.FontWeight=FontWeights.Bold;head.Children.Add(stamp);list.Children.Add(head);
                var tiles=new UniformGrid{Columns=3,Margin=new Thickness(6,0,6,4)};
                tiles.SizeChanged+=delegate{tiles.Columns=tiles.ActualWidth<760?2:tiles.ActualWidth<1240?3:4;};
                foreach(var item in group)tiles.Children.Add(AwardTile(item));
                list.Children.Add(tiles);
            }
            if(awards.Count>wallLimit)list.Children.Add(FocusAction(L.T("更多成就  ↓","More entries  ↓"),delegate{wallLimit+=18;DrawFocus();},false));
        }
        private static BitmapSource Trophy()
        {
            string[] map={"..WWWWWWWWW..","..WYYYYYYYO..","WWWYYYYYYYOOO","W.YYWWYYYYO.O","W.YYWYYYYYO.O","WY.YYYYYYO.OO",".WY.YYYYO.OO.","..WW.YYO.OO..","....WYYYO....",".....WYO.....",".....WYO.....","....WYYYO....","...WWYYYOO...","..BBBBBBBBB..","..BWWWWWWWB..",".BBBBBBBBBBB."};
            var colors=new[]{0,0xFFF8CF,0xFFC34D,0xDD7729,0x462F4D};
            const int w=88,h=36;var data=new int[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int c=y<26?0x24356D+y*0x010304:0x213061;
                if((x*53+y*23)%127==1&&y<26)c=0xFFE99B;
                int dx=x-38,dy=y-9;
                if(dx>=0&&dx<13&&dy>=0&&dy<16&&map[dy][dx]!='.')c=colors[".WYOB".IndexOf(map[dy][dx])];
                if(y==25&&x>35&&x<53)c=0x181E38;
                if((x==27||x==60)&&y>=12&&y<=16||(y==14&&(Math.Abs(x-27)<2||Math.Abs(x-60)<2)))c=0xFFE587;
                data[y*w+x]=c;
            }
            var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,data,w*4);image.Freeze();return image;
        }
        private static Border AwardArt(BitmapSource src,int height)
        {
            var image=new Image{Source=src??Trophy(),Stretch=src==null?Stretch.UniformToFill:Stretch.Uniform};
            if(src==null)RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
            return new Border{Child=image,Height=height,Background=Paint("#1A2546"),ClipToBounds=true};
        }
        private Border AwardTile(Award a)
        {
            var card=new DockPanel{LastChildFill=true};
            var art=AwardArt(a.Picture(),128);DockPanel.SetDock(art,Dock.Top);card.Children.Add(art);
            var bar=new DockPanel{Margin=new Thickness(10,4,10,7),LastChildFill=false};
            var edit=ProgressLink(L.T("编辑","Edit"),()=>EditAward(a.Key,a));
            edit.Padding=new Thickness(6,5,3,5);DockPanel.SetDock(edit,Dock.Right);bar.Children.Add(edit);
            if(a.File!=""){
                var file=ProgressLink(L.T("打开作品","Open file"),()=>OpenArtwork(a));
                file.Padding=new Thickness(5);file.ToolTip=a.File;DockPanel.SetDock(file,Dock.Right);bar.Children.Add(file);
            }
            var star=ProgressLink(a.Cover?L.T("★ 当天主图","★ Cover"):L.T("☆ 设为主图","☆ Set cover"),delegate{
                var copy=a.Copy();copy.Cover=!a.Cover;
                if(StoreAward(copy,false))DrawFocus();else Txt("FocusFoot").Text=L.T("未能保存主图选择。","Couldn’t save your cover choice.");
            });
            star.Padding=new Thickness(2,5,2,5);star.Foreground=Paint(a.Cover?"#935200":"#53647E");bar.Children.Add(star);
            DockPanel.SetDock(bar,Dock.Bottom);card.Children.Add(bar);
            var panel=new StackPanel{Margin=new Thickness(12,9,12,3)};
            var project=Text(a.Project,12,"#136971");project.FontWeight=FontWeights.Bold;project.ToolTip=a.Project;panel.Children.Add(project);
            var title=FocusText(a.Title,16,"#153368",true);title.Margin=new Thickness(0,4,0,1);title.MaxHeight=52;title.ToolTip=a.Title;
            panel.Children.Add(title);
            var body=FocusText(a.Detail,13,"#44536A",false);body.MaxHeight=42;body.ToolTip=a.Detail;
            panel.Children.Add(body);card.Children.Add(panel);
            return new Border{Child=card,Tag=a.Id,Background=Paint(a.Cover?"#FFF7D9":"#FFFFFF"),
                BorderThickness=new Thickness(a.Cover?2:1),BorderBrush=Paint(a.Cover?"#BE8214":"#A1AEBD"),Margin=new Thickness(6)};
        }
        private async void OpenArtwork(Award item)
        {
            if(preview)return;
            try{
                await Task.Run(()=>FileReferences.Open(item.File,false,request=>{using(Process.Start(request)){};}));
            }catch{
                if(showWall&&!shutting)Txt("FocusFoot").Text=L.T("未能打开作品。若文件已移动，点「编辑」重新选择，记录仍保留。","Can’t open this file. If it moved, choose Edit to link it again. Your entry is still here.");
            }
        }
        private void ExportPage(string day)
        {
            if(preview)return;
            var save=new Microsoft.Win32.SaveFileDialog{Title=L.T("保存创作手记","Save daily journal"),DefaultExt=".html",AddExtension=true,
                Filter=L.T("网页 (*.html)|*.html","Web page (*.html)|*.html"),FileName=L.T("创作手记-","Daily journal - ")+day+".html",OverwritePrompt=true};
            if(save.ShowDialog(window)!=true)return;
            try{
                if(!String.Equals(Path.GetExtension(save.FileName),".html",StringComparison.OrdinalIgnoreCase))throw new IOException();
                File.WriteAllText(save.FileName,DayPage(day),new UTF8Encoding(false));
                Txt("FocusFoot").Text=L.T("已导出创作手记    ","Journal saved to    ")+save.FileName;
            }catch{Txt("FocusFoot").Text=L.T("手记保存失败，请选择可写的 HTML 文件。","Couldn’t save the journal. Choose an HTML file in a folder you can write to.");}
        }
    }
}
