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
        private string[] examples={L.T("城堡的黄昏配色","Castle at dusk"),L.T("夜空色彩调研","Night palettes"),L.T("动效节奏研究","Light timing"),L.T("像素场景开发","Bridge lights"),L.T("小镇故事草稿","Story draft"),L.T("光影材质样本","Light studies"),L.T("星图插画排版","Star charts"),L.T("云层的颜色","Cloud colors")};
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
            Txt("QuotaStamp").Text=L.State("示例数据","Sample data");
            string[] project={L.T("城堡手记","Castle Studies"),L.T("城堡手记","Castle Studies"),L.T("城堡手记","Castle Studies"),L.T("小镇日记","Town Stories"),L.T("小镇日记","Town Stories"),L.T("材质库","Materials"),L.T("夜航","Night Flight"),L.T("色彩笔记","Color Notes")};
            var local=new Map();
            foreach(string name in project.Distinct())local[name]=new Map{{"name",name},{"id",name},{"rootPaths",new[]{L.T(@"D:\示例\","D:\\Examples\\")+name}}};
            projects=ProjectCatalog.Parse(new Map{{"local-projects",local}});
            foreach(var demo in projects.Items)demo.ServerId="demo-"+demo.Id;
            var demoRoles=new[]{"art","research","media","code","writing"};
            for(int i=0;i<examples.Length;i++){
                var t=new Chat("demo-"+i,examples[i]){Ready=true,View=new Transcript(),Folder=L.T(@"D:\示例\","D:\\Examples\\")+project[i]};
                prefs.Colors[t.Id]=i%6;catalog[t.Id]=t;recent.Add(t);
                if(i<5){tabs.Add(t);warm.Add(t);prefs.Roles[t.Id]=demoRoles[i];}
                t.View.Append("hello","user",L.T("我们继续完善这次的设计。","Let’s refine this scene."));
            }
            var first=tabs[0];first.View=new Transcript();first.Detail=L.State("已恢复阅读位置","Reading position restored");
            first.View.Append("question","user",L.T("保留黄昏的暖意，怎样让城堡的轮廓更清楚？","How do I keep the warmth of dusk without losing the castle’s silhouette?"));
            first.View.Record("notes","progress",L.T("我会对比天空和城墙的明度，再检查窗灯在缩略图里的辨识度。","I’ll check the contrast between the sky and the walls, then see how the windows read at thumbnail size."));
            first.View.RecordCaption("swatches","tool",()=>DisplayTurn.ToolSummary(3));
            first.View.FinishWork(new Map{{"id","sample"},{"status","completed"},{"durationMs",82000}});
            first.View.Append("answer","assistant",L.T("先把天空和城墙的明度拉开，暖光只留在塔尖和窗户。这样即使缩小画面，也能一眼看清城堡的剪影。\n\n**下一稿可以先试这三种颜色**\n\n- 天空  \u2002\u2002`#FFD9AD`  浅杏色，靠近地平线时再提亮。\n- 城墙  \u2002\u2002`#494369`  偏蓝的深紫色，保留石材的层次。\n- 窗灯  \u2002\u2002`#FF9955`  只用在少量窗格，引导视线。\n\n:codex-file-citation{path=\"D:/示例/城堡手记/黄昏配色手记.pdf\" purpose=\"output\"}","Keep the sky warm and the stone cool. A few lit windows will draw the eye to the towers, even at thumbnail size.\n\n**Try these three colors**\n\n- Sky  #FFD9AD  A pale apricot glow along the horizon.\n- Walls  #494369  Deep violet to bring out the stonework.\n- Windows  #FF9955  A few points of amber.\n\n:codex-file-citation{path=\"D:/Examples/Castle Studies/Dusk.pdf\" purpose=\"output\"}"));
            recent[1].Notice=L.State("等你回复","Needs reply");recent[2].Live=true;recent[3].Completed=true;FollowProject(recent[3]);recent[4].Draft=L.State("草稿","Draft");
            Txt("Account").Text=L.T("DeskRewind  ·  示例","DeskRewind  ·  Demo");Txt("Health").Text=L.T("虚构对话    ·    离线预览","Offline demo    ·    Sample chats");
            Ui<System.Windows.Shapes.Ellipse>("LED").Fill=Paint("#AD8AE0");
            Select(first);
            Message(L.T("示例工作台    ·    此预览没有连接真实对话","Offline demo    ·    Sample chats only"));
        }
        internal void Layout(int width,int height)
        {
            Root.Measure(new Size(width,height));Root.Arrange(new Rect(0,0,width,height));Root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            Root.UpdateLayout();
        }
        internal void Render(string file)
        {
            recent.Add(new Chat("solo-1",L.T("挑选绘图板","Choosing a pen tablet")){Folder=@"D:\Chats\2026-01-02\new-chat"});
            recent.Add(new Chat("solo-2",L.T("桌面壁纸尺寸","Wallpaper dimensions")){Folder=@"D:\Chats\2026-01-01\wallpaper-dimensions"});
            for(int i=1;i<=13;i++)recent.Add(new Chat("design-"+i,L.T("研究草稿 ","Sketch ")+i){Folder=active.Folder});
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
            L.Initialize();
            // A user-scheduled check never opens Studio or competes for its UI mutex.
            if(args.Length==1&&(args[0]=="--compat-daily"||args[0]=="--compat-refresh"))
                return Compatibility.Run(args[0]=="--compat-refresh");
            if(args.Length==2&&(args[0]=="--render-demo"||args[0]=="--render-demo-en"))
            {
                L.English=args[0]=="--render-demo-en";
                try{var studio=new Studio(true);studio.Sample();studio.Render(args[1]);return 0;}
                catch{return 2;}
            }
            if(args.Length!=0)return 2;
            bool fresh;
            using(var gate=new Mutex(true,@"Local\DeskRewind_Studio_v2",out fresh)){
                if(!fresh){MessageBox.Show(L.T("已有 Studio 窗口，本次未启动新窗口。\n\n若要升级，请等原窗口任务结束，复制好草稿，退出旧版后再打开 0.6.2。","DeskRewind is already open.\n\nTo update, wait for tasks to finish, save any drafts and quit the older version before starting 0.6.2."),"DeskRewind Studio 0.6.2");return 0;}
                try{
                    var app=new Application();var studio=new Studio(false);
                    return app.Run(studio.Open());
                }finally{gate.ReleaseMutex();}
            }
        }
    }
}
