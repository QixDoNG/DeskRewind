using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private static string[] examples={"城堡的黄昏配色","夜空色彩调研","动效节奏研究","像素场景开发","小镇故事草稿","光影材质样本","星图插画排版","云层的颜色"};
        internal void Sample()
        {
            connected=loggedIn=true;
            configured="demo-model";configuredEffort="xhigh";
            available.Add(new Map{{"model",configured},{"defaultReasoningEffort","medium"},
                {"supportedReasoningEfforts",new[]{"low","medium","high","xhigh","max","ultra","persistent"}
                    .Select(x=>new Map{{"reasoningEffort",x}}).ToArray()}});
            var sample=new DateTimeOffset(2026,12,19,10,15,0,TimeSpan.Zero);
            ApplyQuota(new Map{{"rateLimits",new Map{
                {"primary",new Map{{"windowDurationMins",300},{"usedPercent",24},{"resetsAt",sample.AddHours(3).ToUnixTimeSeconds()}}},
                {"secondary",new Map{{"windowDurationMins",10080},{"usedPercent",42},{"resetsAt",sample.AddDays(4).ToUnixTimeSeconds()}}}
            }}},sample);
            Txt("QuotaStamp").Text="示例数据";
            string[] project={"城堡手记","城堡手记","城堡手记","小镇日记","小镇日记","材质库","夜航","色彩笔记"};
            var local=new Map();
            foreach(string name in project.Distinct())local[name]=new Map{{"name",name},{"id",name},{"rootPaths",new[]{@"D:\示例\"+name}}};
            projects=ProjectCatalog.Parse(new Map{{"local-projects",local}});
            var demoRoles=new[]{"art","research","media","code","writing"};
            for(int i=0;i<examples.Length;i++){
                var t=new Chat("demo-"+i,examples[i]){Ready=true,View=new Transcript(),Folder=@"D:\示例\"+project[i]};
                prefs.Colors[t.Id]=i%6;catalog[t.Id]=t;recent.Add(t);
                if(i<5){tabs.Add(t);warm.Add(t);prefs.Roles[t.Id]=demoRoles[i];}
                t.View.Append("hello","user","我们继续完善这次的设计。");
            }
            var first=tabs[0];first.View=new Transcript();first.Detail="已恢复阅读位置";
            first.View.Append("question","user","保留黄昏的暖意，怎样让城堡的轮廓更清楚？");
            first.View.Record("notes","progress","我会对比天空和城墙的明度，再检查窗灯在缩略图里的辨识度。");
            first.View.Record("swatches","tool","已记录 3 项工具操作");
            first.View.FinishWork(new Map{{"id","sample"},{"status","completed"},{"durationMs",82000}});
            first.View.Append("answer","assistant","先把天空和城墙的明度拉开，暖光只留在塔尖和窗户。这样即使缩小画面，也能一眼看清城堡的剪影。\n\n**下一稿可以先试这三种颜色**\n\n- 天空  \u2002\u2002`#FFD9AD`  浅杏色，靠近地平线时再提亮。\n- 城墙  \u2002\u2002`#494369`  偏蓝的深紫色，保留石材的层次。\n- 窗灯  \u2002\u2002`#FF9955`  只用在少量窗格，引导视线。\n\n:codex-file-citation{path=\"D:/示例/城堡手记/黄昏配色手记.pdf\" purpose=\"output\"}");
            recent[1].Notice="等你回复";recent[2].Live=true;recent[3].Completed=true;FollowProject(recent[3]);recent[4].Draft="草稿";
            Txt("Account").Text="DeskRewind  ·  示例";Txt("Health").Text="虚构对话    ·    离线预览";
            Ui<System.Windows.Shapes.Ellipse>("LED").Fill=Paint("#AD8AE0");
            Select(first);
            Message("示例工作台    ·    此预览没有连接真实对话");
        }
        internal void Layout(int width,int height)
        {
            Root.Measure(new Size(width,height));Root.Arrange(new Rect(0,0,width,height));Root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            Root.UpdateLayout();
        }
        internal void Render(string file)
        {
            recent.Add(new Chat("solo-1","挑选绘图板"){Folder=@"D:\Chats\2026-01-02\new-chat"});
            recent.Add(new Chat("solo-2","桌面壁纸尺寸"){Folder=@"D:\Chats\2026-01-01\wallpaper-dimensions"});
            for(int i=1;i<=13;i++)recent.Add(new Chat("design-"+i,"研究草稿 "+i){Folder=active.Folder});
            active.Efforts[configured]="ultra";Repaint();
            const int w=1290,h=843;
            Layout(w,h);Layout(w,h);
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(Root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Open(file,FileMode.CreateNew,FileAccess.Write))png.Save(stream);
        }
    }
    internal static class Launcher
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // A user-scheduled check never opens Studio or competes for its UI mutex.
            if(args.Length==1&&(args[0]=="--compat-daily"||args[0]=="--compat-refresh"))
                return Compatibility.Run(args[0]=="--compat-refresh");
            if(args.Length==2&&args[0]=="--render-demo")
            {
                try{var studio=new Studio(true);studio.Sample();studio.Render(args[1]);return 0;}
                catch{return 2;}
            }
            if(args.Length!=0)return 2;
            bool fresh;
            using(var gate=new Mutex(true,@"Local\DeskRewind_Studio_v2",out fresh)){
                if(!fresh){MessageBox.Show("已有 Studio 窗口，本次未启动新窗口。\n\n若要升级，请等原窗口任务结束，复制好草稿，退出旧版后再打开 0.4.14。","DeskRewind Studio 0.4.14");return 0;}
                try{
                    var app=new Application();var studio=new Studio(false);
                    return app.Run(studio.Open());
                }finally{gate.ReleaseMutex();}
            }
        }
    }
}
