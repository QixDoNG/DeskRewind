using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private static void CheckEnglish(DependencyObject pane,string section)
        {
            var captions=Elements<TextBlock>(pane).Select(x=>x.Text).Concat(Elements<TextBox>(pane).Select(x=>x.Text));
            var mixed=captions.FirstOrDefault(s=>s!="中 / EN"&&Regex.IsMatch(s,@"[\u4e00-\u9fff]"));
            Check(mixed==null,section+" has a Chinese label: "+mixed);
        }

        private void EnglishFixtures()
        {
            Sample();Layout(1290,843);
            CheckEnglish(Root,"Main");
            Select(tabs[2]);Layout(900,620);
            Check(B("Submit").Content.ToString().Contains("Steer"),"live action");
            CheckEnglish(Root,"Live");
            ToggleProgress();SeedFocus();Layout(1290,843);
            CheckEnglish(Root,"Overview");
            SeedWall();Layout(1290,843);
            CheckEnglish(Root,"Gallery");
            ShowActivity("","");Layout(1290,843);
            CheckEnglish(Root,"Activity");
            var review=new ExitReview(this,ExitSeats(),delegate{});
            ArrangeExit(review,624,354);CheckEnglish(review.Panel,"Exit");
        }

        internal void CheckLanguages()
        {
            string file=Path.Combine(Path.GetTempPath(),"dr-language-"+Guid.NewGuid().ToString("N")+".txt");
            try{
                var en=CultureInfo.GetCultureInfo("en-AU");
                var zh=CultureInfo.GetCultureInfo("zh-TW");
                Check(!L.UseEnglish("auto",zh)&&L.UseEnglish("auto",en)&&L.UseEnglish("en",zh)&&!L.UseEnglish("zh-CN",en),"Windows language and overrides");
                Check(L.ReadPreference(file)=="auto"&&!L.SavePreference(file,"invalid"),"safe language default");
                foreach(var pref in new[]{"en","zh-CN","auto"}){
                    Check(L.SavePreference(file,pref)&&L.ReadPreference(file)==pref,"persist "+pref);
                }
                File.WriteAllText(file,"unknown");
                Check(L.ReadPreference(file)=="auto","invalid language file");
                Sample();Layout(1290,843);
                var folded=active.View;var a=tabs[3];var b=tabs[2];var t=a.View=new Transcript();
                for(int i=0;i<250;i++)t.Append("msg"+i,"assistant","原文  "+i);
                Select(a);t.Restore("v1|11.5|msg140");Layout(1290,843);
                string anchor=t.Anchor(),folder=a.Folder,key=TeamKey(a);
                string source="发送   ↑  Draft  画廊\r\nOffline";
                a.Title="新对话";Draft.Text=source;Draft.Select(2,3);
                var queued=new QueuedMessage{Text="草稿"};
                b.Outbox.Add(queued);b.Turn="stable";
                var prompt=Packet(new{method="item/tool/requestUserInput"});
                b.Prompts.Add(prompt);
                string effort=TurnInput(a,"abc").S("effort");
                SwitchLanguage("en");Layout(1290,843);
                Check(Txt("CompatibilityLabel").Text=="Compatible","English compatibility preview");
                Check(L.English&&B("New").Content.ToString().Contains("New chat")&&B("Submit").Content.ToString().Contains("Send")&&
                    Txt("QuotaStamp").Text=="Sample data"&&Txt("EffortTitle").Text=="Effort","English shell");
                Check(L.Count(1," 项","entry","entries")=="1 entry"&&L.Count(2," 项","entry","entries")=="2 entries","English plurals");
                Check(VisibleText(folded).Contains("Work log")&&VisibleText(folded).Contains("1m 22s"),"localized work duration: "+VisibleText(folded));
                Check(Label(a)=="新对话"&&a.Folder==folder&&TeamKey(a)==key&&active==a&&a.View==t,"preserve project and title");
                Check(Draft.Text==source&&a.Draft==source&&Draft.SelectionStart==2&&Draft.SelectionLength==3,"draft and selection");
                Check(t.Anchor()==anchor&&anchor!="end","language switch moved reading anchor");
                Check(Badge(tabs[1])=="Needs reply"&&b.Live&&b.Turn=="stable"&&b.Outbox.Single()==queued&&queued.Text=="草稿"&&b.Prompts.Single()==prompt,"keep task, prompt and queue");
                Check(TurnInput(a,"abc").S("effort")==effort,"preserve effort");
                ToggleProgress();ShowFocus(false,true);
                SwitchLanguage("zh-CN");Layout(1290,843);
                Check(Txt("CompatibilityLabel").Text=="兼容正常","Chinese compatibility preview");
                Check(VisibleText(folded).Contains("1 分 22 秒"),"Chinese duration round trip");
                Check(!L.English&&B("New").Content.ToString().Contains("新建对话")&&Txt("ProgressTitle").Text.Contains("成就墙")&&
                    Badge(tabs[1])=="等你回复"&&a.Draft==source&&b.Outbox.Single()==queued,"Chinese round trip");
                ShowActivity("","");SwitchLanguage("en");Layout(1290,843);
                Check(showActivity&&Txt("ProgressTitle").Text.Contains("Activity"),"keep activity view");
                new Studio(true).EnglishFixtures();
                Console.WriteLine("PASS English UI, Windows defaults, preferences, live language changes, reading position, drafts, queue, prompts, effort, projects, gallery, activity and exit.");
            }finally{
                L.English=false;L.Preference="auto";
                if(File.Exists(file))File.Delete(file);
            }
        }
    }
}
