using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private static IEnumerable<T> Elements<T>(DependencyObject root) where T:DependencyObject
        {
            if(root is T)yield return (T)root;
            if(root is RichTextBox)yield break;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                foreach(var element in Elements<T>(VisualTreeHelper.GetChild(root,i)))yield return element;
        }

        private static void Settle(Transcript view,int height=1000)
        {
            for(int i=0;i<3;i++){
                view.Measure(new Size(600,height));view.Arrange(new Rect(0,0,600,height));view.UpdateLayout();
                view.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            }
        }
        private static string VisibleText(Transcript view)
        {
            Settle(view);
            return String.Join("\n",Elements<RichTextBox>(view).Select(r=>new TextRange(r.Document.ContentStart,r.Document.ContentEnd).Text)
                .Concat(Elements<TextBox>(view).Select(t=>t.Text)).Concat(Elements<TextBlock>(view).Select(t=>t.Text)));
        }
        private static Button[] Disclosures(Transcript view)
        {
            return Elements<Button>(view).Where(b=>System.Windows.Automation.AutomationProperties.GetName(b).Contains("工作过程")).ToArray();
        }
        private static void Toggle(Transcript view,int index=0)
        {
            Disclosures(view)[index].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(view);
        }

        private void CheckWorkLog()
        {
            const string hidden="::browser-complete{title=\"Closed browser preview\"}";
            for(int i=1;i<=hidden.Length;i++){
                string chunk=hidden.Substring(0,i);
                Check(Json.DisplayText(chunk,true)=="","partial control rendered");
                Check(Json.DisplayText("before\n"+chunk,true)=="before","mixed control rendered");
            }
            string code="~~~\n"+hidden+"\n~~~";
            Check(Json.DisplayText(code,false)==code&&Json.DisplayText("ok\r\n  "+hidden+"\r\nanswer",false)=="ok\nanswer"&&
                Json.DisplayText("example "+hidden,false)=="example "+hidden,"control boundaries");
            var sample=new Chat("work-log-test","fixture"){Live=true,Turn="working",Attached=true,Ready=true,View=new Transcript()};
            var v=sample.View;
            catalog.Add(sample.Id,sample);
            try{
                Action<string,string,string> delta=(id,key,s)=>ProcessEvent(Packet(new{method="item/agentMessage/delta",
                    @params=new{threadId=sample.Id,turnId=id,itemId=key,delta=s}}));
                Action<string,object> item=(method,entry)=>ProcessEvent(Packet(new{method=method,
                    @params=new{threadId=sample.Id,turnId=sample.Turn,item=entry}}));
                item("item/completed",new{type="userMessage",id="q",content=new[]{new{type="text",text="Question"}}});
                item("item/started",new{type="agentMessage",id="p",phase="commentary",text=""});
                delta(sample.Turn,"p","Checking the example");
                item("item/completed",new{type="agentMessage",id="p",text="Checking the example"});
                item("item/started",new{type="agentMessage",id="control",phase="commentary",text="::bro"});
                Check(!v.ContainsKey("control"),"incomplete start packet");
                foreach(char c in hidden)delta(sample.Turn,"control",c.ToString());
                item("item/completed",new{type="agentMessage",id="control",phase="commentary",text=hidden});
                item("item/completed",new{type="mcpToolCall",id="tool",server="cua_repl",tool="js",status="completed"});
                Check(VisibleText(v).Contains("Checking the example")&&!v.ContainsKey("control")&&Disclosures(v).Length==0,"live work");
                delta(sample.Turn,"a","The answer");
                var answer=new{type="agentMessage",id="a",phase="final_answer",text="The answer"};
                ProcessEvent(Packet(new{method="turn/completed",@params=new{threadId=sample.Id,
                    turn=new{id=sample.Turn,status="completed",durationMs=82000,items=new[]{answer}}}}));
                string text=VisibleText(v);
                Check(text.Contains("The answer")&&text.Contains("Question")&&text.Contains("1 分 22 秒")&&
                    !text.Contains("Checking")&&!text.Contains("browser-complete")&&!text.Contains("浏览器操作")&&
                    Disclosures(v).Length==1&&Elements<TextBlock>(v).Count(b=>b.Text=="Codex")==1,"one visible reply");
                Toggle(v);
                text=VisibleText(v);
                Check(text.Contains("Checking")&&text.Contains("浏览器操作")&&text.Contains("The answer")&&
                    !text.Contains("browser-complete")&&text.Contains("收起"),"open the live group");
                Toggle(v);
                Check(!VisibleText(v).Contains("Checking"),"close the live group");
                v.Restore("v1|11|p");Settle(v);
                Check(Transcript.AnchorKey(v.Anchor())=="work|working|0","folded anchor");
            }finally{catalog.Remove(sample.Id);}

            var earlier=new{id="older",status="completed",items=new object[]{
                new{type="userMessage",id="user",content=new[]{new{type="text",text=hidden}}},
                new{type="agentMessage",id="old",text="Earlier progress"},
                new{type="agentMessage",id="gone",text=hidden},
                new{type="commandExecution",id="cmd"},
                new{type="agentMessage",id="legacy",text="Legacy answer"}}};
            var newer=new{id="recent",status="completed",items=new object[]{
                new{type="plan",id="pl",text="Outline"},
                new{type="userMessage",id="extra",content=new[]{new{type="text",text="Interjection"}}},
                new{type="agentMessage",id="pr",phase="commentary",text="Checking again"},
                new{type="agentMessage",id="result",phase="final_answer",text="Final reply"},
                new{type="agentMessage",id="hide",phase="commentary",text=hidden}}};
            var history=Json.Turns(Packet(new{data=new object[]{newer,earlier}}));
            v=new Transcript();v.PrependTurns(history);v.PrependTurns(history);
            string shown=VisibleText(v);
            Check(Disclosures(v).Length==3&&shown.Contains("Legacy answer")&&shown.Contains("Final reply")&&shown.Contains("Interjection")
                &&shown.Contains(hidden)&&!shown.Contains("Earlier progress")&&!shown.Contains("Outline")&&!v.ContainsKey("hide")&&!v.ContainsKey("gone"),"history, steering and duplicate page");
            Toggle(v,0);shown=VisibleText(v);
            Check(shown.Contains("Earlier progress")&&!shown.Contains("Checking again")&&shown.Contains("1 项工具操作"),"independent history group");
            foreach(string status in new[]{"inProgress","interrupted","failed"}){
                var open=new Transcript();
                open.PrependTurns(Json.Turns(Packet(new{data=new[]{new{id="open",status,items=newer.items}}})));
                Check(VisibleText(open).Contains("Checking again")&&!Disclosures(open).Any(),"unfinished history");
            }
            var shortReply=new Transcript();
            shortReply.Record("a","final","Only answer");
            shortReply.FinishWork(Packet(new{id="short",status="completed"}));
            Check(VisibleText(shortReply).Contains("Only answer")&&!Disclosures(shortReply).Any(),"no empty disclosure");
            var longLog=new Transcript();
            for(int i=0;i<400;i++)longLog.Record("part-"+i,"progress","Part "+i);
            longLog.Record("result","final","Last answer");
            longLog.FinishWork(Packet(new{id="many",status="completed"}));
            Settle(longLog,320);
            Check(Elements<RichTextBox>(longLog).Count()==1,"hidden work has no controls");
            Toggle(longLog);Settle(longLog,320);
            Check(Elements<RichTextBox>(longLog).Count()<65&&Disclosures(longLog).Length==1,"virtualized expansion anchor");
            Toggle(longLog);
            Check(VisibleText(longLog).Contains("Last answer")&&Elements<RichTextBox>(longLog).Count()==1,"release expanded controls");
            Console.WriteLine("PASS live work, hidden split directives, terminal answer, independent disclosures, steering, history, failed turns and virtualized expansion.");
        }
    }
}
