using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle("DeskRewind")]
[assembly: AssemblyProduct("DeskRewind")]
[assembly: AssemblyDescription("A compact window switcher and paired workspace for Windows")]
[assembly: AssemblyCopyright("Copyright 2026 DeskRewind contributors")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

namespace DeskRewind
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==2 && args[0]=="--render-demo")
            {
                try
                {
                    using(var target=new FileStream(args[1],FileMode.CreateNew,FileAccess.Write))
                        RenderDemo(target);
                    return 0;
                }catch(Exception){return 2;}
            }
            if(args.Length>0)return 2;
            bool fresh;
            using(var gate=new Mutex(true,@"Local\DeskRewind_App_v1",out fresh))
            {
                if(!fresh)
                {
                    MessageBox.Show("DeskRewind 已在运行。请点托盘图标或按 Ctrl + Alt + 0。\nAlready running. Use the tray icon or Ctrl + Alt + 0.","DeskRewind");
                    return 0;
                }
                try
                {
                    Workspace model;
                    try{model=LocalStore.Read(LocalStore.FileName);}
                    catch(Exception)
                    {
                        MessageBox.Show("未能读取设置，已保留原文件。请先检查或移走文件再启动。\nCannot read settings. Check or move this file before restarting.\n"+LocalStore.FileName,"DeskRewind",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                        return 1;
                    }
                    using(var bar=new DeskBar(model,LocalStore.FileName,false))Application.Run(bar);
                    return 0;
                }
                finally{gate.ReleaseMutex();}
            }
        }
        private static void RenderDemo(Stream output)
        {
            Workspace state=Workspace.New();
            string[] names={"城堡配色","城堡场景","深海镜头","计时构思","钢琴计时"};
            for(int i=0;i<state.Desks.Count;i++)
            {
                state.Desks[i].Name=names[i];
                state.Desks[i].Target=new WindowRef { Handle=new IntPtr(i+1),Title="Example",App="Example" };
            }
            state.Desks[2].Mode="Preview";
            state.Desks[1].Bookmark="草图 03";state.Office=true;
            using(var bar=new DeskBar(state,null,true))
            {
                bar.Strip.ScaleFactor=1.5f;bar.Strip.Active=1;bar.LayoutStrip(false);
                using(var bmp=new Bitmap(bar.Strip.Width,bar.Strip.Height))
                {
                    bar.Strip.DrawToBitmap(bmp,bar.Strip.ClientRectangle);
                    bmp.Save(output,System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
    }
}
