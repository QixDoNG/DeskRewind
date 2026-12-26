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
        internal string Id,Status;
        internal long Elapsed;
        private readonly Dictionary<string,Func<string>> tools=new Dictionary<string,Func<string>>();
        internal Func<string> Caption(string key)
        {
            Func<string> label;tools.TryGetValue(key,out label);return label;
        }
        internal void RecordTools(string key,List<string> actions)
        {
            int count=actions.Count;
            var grouped=actions.GroupBy(a=>a).Select(g=>new{Kind=g.Key,Count=g.Count()}).ToArray();
            Func<string> caption=()=>ToolSummary(count)+"   ·   "+String.Join("   ",grouped.Select(g=>
                (g.Kind=="commandExecution"?L.T("命令","Command"):g.Kind=="fileChange"?L.T("文件","File"):
                 g.Kind=="webSearch"?L.T("搜索","Search"):g.Kind=="mcpToolCall"?"MCP":L.T("工具","Tool"))+" × "+g.Count));
            tools[key]=caption;
            Items.Add(Tuple.Create(key,"tool",caption()));
        }
        internal static string ToolSummary(int count)
        {
            return L.T("已记录 ","")+L.Count(count," 项工具操作","tool call");
        }
        internal readonly List<Line> Items=new List<Line>();

        internal static long Seconds(Map turn)
        {
            long ms;
            if(!Int64.TryParse(turn.S("durationMs"),NumberStyles.Integer,CultureInfo.InvariantCulture,out ms)||ms<=0)return 0;
            return Math.Max(1,ms/1000);
        }
        internal static string Duration(long seconds)
        {
            if(seconds<=0)return "";
            if(seconds<60)return seconds+L.T(" 秒","s");
            if(seconds<3600)return seconds/60+L.T(" 分","m")+(seconds%60>0?" "+seconds%60+L.T(" 秒","s"):"");
            return seconds/3600+L.T(" 小时 ","h ")+seconds/60%60+L.T(" 分","m");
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
                    p.S("type")=="image"||p.S("type")=="localImage"?L.T("[ 附图 ]","[ Image ]"):p.S("name")));
            }
            else if(kind=="agentMessage"||kind=="plan")
            {
                role=kind=="plan"?"plan":AgentRole(item.S("phase"));
                body=DisplayText(item.S("text"),streaming);
                if(String.IsNullOrWhiteSpace(body))return null;
                if(kind=="plan")body=L.T("**计划**\n","**Plan**\n")+body;
            }
            else if(kind=="imageGeneration")
            {
                role="tool";body=L.T("图像生成  ·  ","Generated image  ·  ")+Short(item.S("savedPath"),180);
            }
            if(String.IsNullOrWhiteSpace(body))return null;
            if(body.Length>64000)body=body.Substring(0,64000)+L.T("\n\n[ 此消息过长，预览已截断 ]","\n\n[ Message preview truncated ]");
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
                var page=new DisplayTurn{Id=turn.S("id"),Status=turn.S("status"),Elapsed=DisplayTurn.Seconds(turn)};
                turns.Add(page);
                int n=0;
                var actions=new List<string>();
                foreach(var item in turn.Rows("items")){
                    if(ActionItem(item.S("type")))actions.Add(item.S("type"));
                    var line=Message(item,page.Id+"-"+(++n));
                    if(line==null)continue;
                    if(actions.Count>0){
                        page.RecordTools(page.Id+"-tools-"+n,actions);
                        actions.Clear();
                    }
                    page.Items.Add(line);
                }
                if(actions.Count>0)page.RecordTools(page.Id+"-tools",actions);
            }
            return turns;
        }
    }
}
