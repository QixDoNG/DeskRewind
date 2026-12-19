using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Map=System.Collections.Generic.Dictionary<string,object>;
using Line=System.Tuple<string,string,string>;

namespace DeskRewind
{
    internal sealed class DisplayTurn
    {
        internal string Id,Status,Elapsed;
        internal readonly List<Line> Items=new List<Line>();

        internal static string Duration(Map turn)
        {
            long ms;
            if(!Int64.TryParse(turn.S("durationMs"),NumberStyles.Integer,CultureInfo.InvariantCulture,out ms)||ms<=0)return "";
            long seconds=Math.Max(1,ms/1000);
            if(seconds<60)return seconds+" 秒";
            if(seconds<3600)return seconds/60+" 分"+(seconds%60>0?" "+seconds%60+" 秒":"");
            return seconds/3600+" 小时 "+seconds/60%60+" 分";
        }
    }

    internal static partial class Json
    {
        internal static string AgentRole(string phase)
        {
            switch(phase){
                case "commentary":return "progress";
                case "partial_answer":return "partial";
                case "final_answer":return "final";
                default:return "assistant";
            }
        }

        // Hide browser control lines only in assistant output. Hold a possible
        // prefix at the very end of a stream so it never flashes as a message.
        internal static string DisplayText(string text,bool streaming)
        {
            if(String.IsNullOrEmpty(text)||text.IndexOf(':')<0)return text;
            const string marker=":browser-";
            if(text.IndexOf(marker,StringComparison.OrdinalIgnoreCase)<0){
                if(!streaming)return text;
                int colon=text.LastIndexOf(':');
                if(text.Length-colon>marker.Length||!marker.StartsWith(text.Substring(colon),StringComparison.OrdinalIgnoreCase))return text;
            }
            var parts=text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            var keep=new StringBuilder(text.Length);
            bool first=true,changed=false;
            string fence=null;
            for(int i=0;i<parts.Length;i++){
                string s=parts[i].TrimStart();
                if(fence!=null){
                    if(s.StartsWith(fence,StringComparison.Ordinal)&&s.TrimEnd().Trim(fence[0]).Length==0)fence=null;
                }else if(s.StartsWith("~~~",StringComparison.Ordinal)||s.StartsWith("```",StringComparison.Ordinal)){
                    int n=3;while(n<s.Length&&s[n]==s[0])n++;fence=s.Substring(0,n);
                }else if(s.StartsWith(":",StringComparison.Ordinal)){
                    string command=s.StartsWith("::",StringComparison.Ordinal)?s.Substring(1):s;
                    bool last=streaming&&i==parts.Length-1;
                    if(last&&marker.StartsWith(command,StringComparison.OrdinalIgnoreCase)){changed=true;continue;}
                    if(command.StartsWith(marker,StringComparison.OrdinalIgnoreCase)){
                        int n=marker.Length;
                        while(n<command.Length&&(Char.IsLetterOrDigit(command[n])||command[n]=='-'||command[n]=='_'))n++;
                        while(n<command.Length&&Char.IsWhiteSpace(command[n]))n++;
                        if((n==command.Length&&last)||(n<command.Length&&command[n]=='{')){changed=true;continue;}
                    }
                }
                if(!first)keep.Append('\n');
                keep.Append(parts[i]);first=false;
            }
            return changed?keep.ToString():text;
        }

        internal static Line Message(Map item,string fallback,bool streaming=false)
        {
            string key=item.S("id"),kind=item.S("type"),role="",body="";
            if(key.Length==0)key=fallback;
            if(kind=="userMessage")
            {
                role="user";
                body=String.Join("\n",item.Rows("content").Select(p=>p.S("type")=="text"?p.S("text"):
                    p.S("type")=="image"||p.S("type")=="localImage"?"[ 附图 ]":p.S("name")));
            }
            else if(kind=="agentMessage"||kind=="plan")
            {
                role=kind=="plan"?"plan":AgentRole(item.S("phase"));
                body=DisplayText(item.S("text"),streaming);
                if(String.IsNullOrWhiteSpace(body))return null;
                if(kind=="plan")body="**计划**\n"+body;
            }
            else if(kind=="imageGeneration")
            {
                role="tool";body="图像生成  ·  "+Short(item.S("savedPath"),180);
            }
            if(String.IsNullOrWhiteSpace(body))return null;
            if(body.Length>64000)body=body.Substring(0,64000)+"\n\n[ 此消息过长，预览已截断 ]";
            return Tuple.Create(key,role,body);
        }
        internal static bool ActionItem(string type)
        {
            return type=="commandExecution"||type=="fileChange"||type=="mcpToolCall"||type=="dynamicToolCall"||type=="webSearch";
        }

        internal static List<DisplayTurn> Turns(Map result)
        {
            var turns=new List<DisplayTurn>();
            foreach(var turn in result.Rows("data").Reverse()){
                var page=new DisplayTurn{Id=turn.S("id"),Status=turn.S("status"),Elapsed=DisplayTurn.Duration(turn)};
                turns.Add(page);
                int n=0,actions=0;
                foreach(var item in turn.Rows("items")){
                    if(ActionItem(item.S("type")))actions++;
                    var line=Message(item,page.Id+"-"+(++n));
                    if(line==null)continue;
                    if(actions>0){
                        page.Items.Add(Tuple.Create(page.Id+"-tools-"+n,"tool","已记录 "+actions+" 项工具操作"));
                        actions=0;
                    }
                    page.Items.Add(line);
                }
                if(actions>0)page.Items.Add(Tuple.Create(page.Id+"-tools","tool","已记录 "+actions+" 项工具操作"));
            }
            return turns;
        }
    }
}
