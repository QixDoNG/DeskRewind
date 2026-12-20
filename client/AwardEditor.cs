using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private void EditAward(string key,Award original)
        {
            if(preview||shutting||starting)return;
            ReadWall();
            if(!CanWriteWall){ShowFocus(false,true);return;}
            var choices=ProjectNotes().Where(p=>!p.Value.Paused||p.Key==key).ToDictionary(p=>p.Key,p=>p.Value.Name);
            if(original!=null)choices[original.Key]=original.Project;
            if(choices.Count==0)return;
            var entry=original==null?new Award{Id=Guid.NewGuid().ToString("N"),Day=FocusNote.Day(DateTime.Today)}:original.Copy();
            var dialog=new Window{Owner=window,Title=original==null?L.T("收录到成就墙","Add to the gallery"):L.T("编辑成就","Edit entry"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Background=Paint("#EFF1F4"),FontFamily=Txt("ProgressTitle").FontFamily,Width=Math.Min(542,SystemParameters.WorkArea.Width),
                MaxHeight=SystemParameters.WorkArea.Height,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
            var panel=new StackPanel{Margin=new Thickness(18,14,18,16)};
            dialog.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            Action<string> caption=value=>{
                var label=FocusText(value,13,"#364C67",true);label.Margin=new Thickness(0,7,0,4);panel.Children.Add(label);
            };
            caption(L.T("所属项目和成就日期","Project and date"));
            var project=new ComboBox{Height=31,FontSize=14,VerticalContentAlignment=VerticalAlignment.Center};
            foreach(var pair in choices.OrderBy(p=>p.Value)){
                string name=pair.Value;
                if(choices.Count(p=>p.Value==name)>1)name+="  ·  "+pair.Key.Substring(2);
                var option=new ComboBoxItem{Content=name,ToolTip=pair.Key.Substring(2),Tag=pair.Key};
                project.Items.Add(option);
                if(pair.Key==key)project.SelectedItem=option;
            }
            if(project.SelectedIndex<0&&active!=null){
                string selected=TeamKey(active);
                project.SelectedItem=project.Items.Cast<ComboBoxItem>().FirstOrDefault(x=>(string)x.Tag==selected);
            }
            if(project.SelectedIndex<0&&choices.Count==1)project.SelectedIndex=0;
            var day=new DatePicker{SelectedDate=FocusNote.Date(entry.Day),Width=152,Height=31,Margin=new Thickness(7,0,0,0)};
            var header=new DockPanel();DockPanel.SetDock(day,Dock.Right);header.Children.Add(day);header.Children.Add(project);panel.Children.Add(header);
            caption(L.T("成就标题","Title"));
            var title=new TextBox{Text=entry.Title,MaxLength=100,FontSize=15,Padding=new Thickness(7,6,7,6)};
            panel.Children.Add(title);
            caption(L.T("记下这次的成果  ·  可选","What did you make?  ·  Optional"));
            var detail=new TextBox{Text=entry.Detail,TextWrapping=TextWrapping.Wrap,Height=80,MaxLength=900,FontSize=14,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,AcceptsReturn=true,Padding=new Thickness(7)};
            panel.Children.Add(detail);
            var use=ButtonFor(L.T("从当前项目填入进展","Use project update"),delegate{
                var selected=project.SelectedItem as ComboBoxItem;
                if(selected==null)return;
                FocusNote note;
                if(!notes.TryGetValue((string)selected.Tag,out note)||note.Progress=="")return;
                if(detail.Text.Trim()!="")detail.AppendText("\n");
                detail.AppendText(note.Progress);
            });
            use.HorizontalAlignment=HorizontalAlignment.Left;
            use.Margin=new Thickness(0,4,0,0);use.Padding=new Thickness(7,4,7,4);
            Action allowFill=delegate{
                var selected=project.SelectedItem as ComboBoxItem;FocusNote note;
                Display(use,selected!=null&&notes.TryGetValue((string)selected.Tag,out note)&&note.Progress!="");
            };
            project.SelectionChanged+=delegate{allowFill();};allowFill();panel.Children.Add(use);
            caption(L.T("附上作品  ·  可选，本机图片会保存一份缩略图","Attach a file  ·  Optional. Images get a local thumbnail."));
            var files=new DockPanel();
            var file=Text("",12,"#395479");file.Margin=new Thickness(9,0,9,0);
            var choose=FocusAction(L.T("选择文件…","Choose file…"),delegate{},false);
            var clear=FocusAction(L.T("解除关联","Unlink"),delegate{},false);
            files.Children.Add(choose);DockPanel.SetDock(clear,Dock.Right);files.Children.Add(clear);files.Children.Add(file);
            panel.Children.Add(files);
            Action sync=delegate{file.Text=entry.File==""?L.T("没有关联文件","No file attached"):Path.GetFileName(entry.File);file.ToolTip=entry.File;clear.IsEnabled=entry.File!="";};
            sync();clear.Click+=delegate{entry.File=entry.Thumb="";sync();};
            var cover=new CheckBox{Content=L.T("设为当天主图","Use as the cover for this day"),IsChecked=entry.Cover,FontSize=13,Margin=new Thickness(0,13,0,0)};
            panel.Children.Add(cover);
            var error=FocusText("",12,"#893510",false);error.Margin=new Thickness(0,6,0,6);panel.Children.Add(error);
            bool saved=false,invalid=false;
            day.DateValidationError+=delegate(object sender,DatePickerDateValidationErrorEventArgs e){
                e.ThrowException=false;invalid=true;error.Text=L.T("日期无效，请从日历选择。","Pick a valid date from the calendar.");
            };
            day.SelectedDateChanged+=delegate{invalid=false;error.Text="";};
            var actions=new DockPanel{LastChildFill=false};panel.Children.Add(actions);
            Action<bool> commit=remove=>{
                if(!StoreAward(remove?original:entry,remove)){error.Text=L.T("无法保存，请检查目录权限或减小附件预览。","Couldn’t save this entry. Check folder permissions or try a smaller image.");return;}
                saved=true;dialog.Close();
            };
            var save=FocusAction(original==null?L.T("收录成就","Add to gallery"):L.T("保存修改","Save changes"),delegate{
                var selected=project.SelectedItem as ComboBoxItem;
                if(selected==null||invalid||!day.SelectedDate.HasValue||String.IsNullOrWhiteSpace(title.Text)){
                    error.Text=L.T("请选择所属项目和日期，填写成就标题。","Choose a project and date, then give this entry a title.");return;
                }
                entry.Key=(string)selected.Tag;entry.Project=choices[entry.Key];entry.Day=FocusNote.Day(day.SelectedDate.Value);
                entry.Title=title.Text.Trim();entry.Detail=detail.Text.Trim();entry.Cover=cover.IsChecked==true;
                commit(false);
            },true);
            var cancel=FocusAction(L.T("取消","Cancel"),()=>dialog.Close(),false);cancel.IsCancel=true;cancel.Margin=new Thickness(0,0,8,0);
            DockPanel.SetDock(save,Dock.Right);DockPanel.SetDock(cancel,Dock.Right);actions.Children.Add(save);actions.Children.Add(cancel);
            if(original!=null){
                var remove=FocusAction(L.T("移除成就","Remove entry"),delegate{
                    if(MessageBox.Show(dialog,L.T("从成就墙移除这条记录和缩略图？原作品和项目都会保留。","Remove this entry and its thumbnail from the gallery? Your file and project will stay where they are."),L.T("移除成就","Remove entry"),
                        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)commit(true);
                },false);
                actions.Children.Add(remove);
            }
            choose.Click+=async delegate{
                var pick=new Microsoft.Win32.OpenFileDialog{Title=L.T("选择本机作品","Choose a file on this PC"),CheckFileExists=true,
                    Filter=L.T("图片、文档与音视频|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.pdf;*.txt;*.md;*.docx;*.xlsx;*.pptx;*.csv;*.mp4;*.mov;*.webm;*.mkv;*.wav;*.mp3;*.m4a|所有文件|*.*","Images, documents, audio and video|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.pdf;*.txt;*.md;*.docx;*.xlsx;*.pptx;*.csv;*.mp4;*.mov;*.webm;*.mkv;*.wav;*.mp3;*.m4a|All files|*.*")};
                if(pick.ShowDialog(dialog)!=true)return;
                string path=LocalDisk.LocalPath(pick.FileName);
                if(path==null||!FileReferences.CanOpen(path)){error.Text=L.T("请选择支持的本地图片、文档或音视频。","Choose a supported image, document, audio or video file on this PC.");return;}
                choose.IsEnabled=clear.IsEnabled=save.IsEnabled=false;error.Text=L.T("正在检查本机文件…","Checking the file…");
                try{
                    string thumb=await Task.Run(()=>Award.ReadImage(path));
                    entry.File=path;entry.Thumb=thumb;error.Text=thumb==""?L.T("已关联文件，此格式不生成图片预览。","File linked. No preview for this file type."):L.T("已生成图片预览。","Preview ready.");
                    if(title.Text.Trim()=="")title.Text=Path.GetFileNameWithoutExtension(path);
                }catch{error.Text=L.T("无法读取作品。请使用本机磁盘文件，图片需在 48 MB 和 6400 万像素以内。","Can’t read this file. Choose a file on a local drive. Images must be under 48 MB and 64 megapixels.");}
                finally{choose.IsEnabled=save.IsEnabled=true;sync();}
            };
            dialog.Loaded+=delegate{title.Focus();};dialog.ShowDialog();
            if(saved){
                int position=WallOrder().ToList().FindIndex(a=>a.Id==entry.Id);
                wallLimit=Math.Max(18,position+1);ShowFocus(false,true);
            }
        }
    }
}
