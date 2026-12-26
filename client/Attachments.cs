using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void SelectFiles()
        {
            var t=active;
            if(!CanAttach(t))return;
            var dialog=new Microsoft.Win32.OpenFileDialog{
                Title=L.T("添加本机文件","Attach files"),Multiselect=true,DereferenceLinks=false,
                Filter=L.T("所有文件|*.*|图片|*.png;*.jpg;*.jpeg;*.webp","All files|*.*|Images|*.png;*.jpg;*.jpeg;*.webp")};
            if(dialog.ShowDialog(window)==true&&CanAttach(t)){AddFiles(t,dialog.FileNames);Draft.Focus();}
        }

        // Capture shell drops before a TextBox can paste a path into the draft.
        // Only advertise Copy. The source must never move or delete a file.
        private void SetupFileDrop()
        {
            var pane=Ui<DockPanel>("ConversationPane");
            pane.AllowDrop=true;
            pane.PreviewDragEnter+=DragFiles;
            pane.PreviewDragOver+=DragFiles;
            pane.PreviewDragLeave+=delegate{Display(Ui<Border>("DropHint"),false);};
            pane.PreviewDrop+=delegate(object sender,DragEventArgs e){
                Display(Ui<Border>("DropHint"),false);
                try{
                    if(!e.Data.GetDataPresent(DataFormats.FileDrop,false))return;
                    e.Handled=true;
                    var allowed=e.AllowedEffects;e.Effects=DragDropEffects.None;
                    if(!AcceptFileDrop(e.Data,allowed))return;
                    e.Effects=DragDropEffects.Copy;
                    Draft.Focus();
                }catch(Exception){
                    e.Handled=true;e.Effects=DragDropEffects.None;
                    Message(L.T("未能接收文件。请从资源管理器拖入本机文件。","Couldn’t attach the files. Drag local files from File Explorer."));
                }
            };
        }
        private bool CanDrop(DragDropEffects allowed)
        {
            return CanAttach(active)&&(allowed&DragDropEffects.Copy)!=0;
        }
        private bool AcceptFileDrop(IDataObject data,DragDropEffects allowed)
        {
            if(!CanDrop(allowed)||!data.GetDataPresent(DataFormats.FileDrop,false))return false;
            var target=active;
            var paths=data.GetData(DataFormats.FileDrop,false) as string[];
            if(paths==null||paths.Length==0||!CanAttach(target))return false;
            AddFiles(target,paths);
            return true;
        }
        private void DragFiles(object sender,DragEventArgs e)
        {
            try{
                if(!e.Data.GetDataPresent(DataFormats.FileDrop,false))return;
                e.Handled=true;
                bool accept=CanDrop(e.AllowedEffects);
                e.Effects=accept?DragDropEffects.Copy:DragDropEffects.None;
                var hint=Ui<Border>("DropHint");
                if(accept&&(hint.Visibility!=Visibility.Visible||hint.Tag!=active)){
                    hint.Tag=active;
                    Txt("DropLabel").Text=L.T("松开鼠标，添加到「"+Label(active)+"」","Drop to attach to "+Label(active));
                }
                Display(hint,accept);
            }catch(Exception){e.Handled=true;e.Effects=DragDropEffects.None;}
        }

        private void DrawFiles(Chat t,bool locked)
        {
            var tray=Ui<ScrollViewer>("FileTray");
            var row=Ui<WrapPanel>("FileChips");
            row.IsEnabled=!locked;
            Display(tray,t.Files.Count>0);
            if(row.Children.Count==t.Files.Count&&row.Children.Cast<Border>().Select(b=>b.Tag).SequenceEqual(t.Files.Cast<object>())&&
               (row.Tag as string)==(L.English?"en":"zh"))return;
            row.Tag=L.English?"en":"zh";
            row.Children.Clear();
            foreach(var file in t.Files){
                var name=Path.GetFileName(file.Path);
                var parts=new StackPanel{Orientation=Orientation.Horizontal};
                string color=file.Image?"#21534F":"#1D3982";
                string ext=Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
                var kind=Text(file.Image?L.T("图","IMG"):ext.Length>0&&ext.Length<=5?ext:L.T("文件","FILE"),10.5,"#FFFFFF");
                kind.FontWeight=FontWeights.Bold;
                parts.Children.Add(new Border{Background=Paint(color),Child=kind,Padding=new Thickness(4,2,4,2)});
                var title=Text(name,12,color);
                title.VerticalAlignment=VerticalAlignment.Center;title.MaxWidth=158;
                title.TextTrimming=TextTrimming.CharacterEllipsis;title.Margin=new Thickness(5,0,5,0);
                parts.Children.Add(title);
                var remove=ButtonFor("×",delegate{
                    if(active!=t||t.Sending||t.Steering||!t.Files.Remove(file))return;
                    ReleaseFiles(new[]{file});RenderLibrary();Header();Draft.Focus();
                });
                remove.Padding=new Thickness(5,0,5,1);remove.Foreground=Paint(color);
                remove.ToolTip=L.T("移除 ","Remove ")+name;
                System.Windows.Automation.AutomationProperties.SetName(remove,(string)remove.ToolTip);
                parts.Children.Add(remove);
                row.Children.Add(new Border{Tag=file,Child=parts,BorderThickness=new Thickness(1),BorderBrush=Paint(color),
                    Background=Paint(file.Image?"#E4F4ED":"#E6F1FC"),Margin=new Thickness(0,0,5,4),Padding=new Thickness(2),
                    ToolTip=file.Path+"\n"+(file.Image?L.T("作为图片发送","Sent as an image"):
                        L.T("按本机路径引用，Codex 按现有权限读取。","Local file reference. Codex needs permission to read this path."))});
            }
            tray.ScrollToEnd();
        }
    }
}
