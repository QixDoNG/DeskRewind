using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    // Check only the contract Studio consumes. The public stable schema omits
    // experimental project operations, so those checks are local-only.
    internal static class ProtocolCheck
    {
        internal const int MaxBytes=6000000;
        internal static Map Parse(string text)
        {
            return new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=100}.Deserialize<Map>(text);
        }
        private static IEnumerable<string> Strings(object list)
        {
            var values=list as IEnumerable;
            if(values!=null&&!(list is string))foreach(var value in values)if(value is string)yield return (string)value;
        }
        private static HashSet<string> Methods(Map definitions,string section)
        {
            var result=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in definitions.M(section).Rows("oneOf")){
                var method=row.M("properties").M("method");
                foreach(string name in Strings(method.Get("enum")))result.Add(name);
                if(method.S("const")!="")result.Add(method.S("const"));
            }
            return result;
        }
        // Request shape, required inputs always provided by Studio (prefixed
        // by +), and optional inputs that Studio also uses.
        internal static void Fields(Map table,string spec,ISet<string> issues,bool request)
        {
            var names=spec.Split(' ');
            var schema=table.M(names[0]);
            var props=schema.M("properties");
            if(props==null){issues.Add(names[0]);return;}
            var given=new HashSet<string>();
            foreach(var token in names.Skip(1)){
                string key=token.TrimStart('+');
                if(!props.ContainsKey(key))issues.Add(names[0]+"."+key);
                if(token.StartsWith("+",StringComparison.Ordinal))given.Add(key);
            }
            if(request)foreach(string key in Strings(schema.Get("required")))
                if(!given.Contains(key))issues.Add(names[0]+L.T(" 新必填项 "," new required field ")+key);
        }
        internal static string[] Inspect(string text,bool experimental)
        {
            var defs=Parse(text).M("definitions");
            var v=defs.M("v2");
            var requests=Methods(defs,"ClientRequest");
            var events=Methods(defs,"ServerNotification");
            var approvals=Methods(defs,"ServerRequest");
            if(v==null||requests.Count==0||events.Count==0||approvals.Count==0)
                throw new FormatException("Unexpected protocol schema");
            var missing=new SortedSet<string>(StringComparer.Ordinal);
            string methods="initialize thread/start thread/resume thread/list thread/read thread/turns/list turn/start turn/steer turn/interrupt model/list account/read account/rateLimits/read config/read skills/list plugin/list plugin/installed app/installed mcpServerStatus/list fuzzyFileSearch";
            if(experimental)methods+=" project/read project/list";
            foreach(string name in methods.Split(' '))if(!requests.Contains(name))missing.Add(name);
            foreach(string name in "error thread/project/updated thread/settings/updated turn/started turn/completed item/started item/completed item/agentMessage/delta serverRequest/resolved account/rateLimits/updated".Split(' '))
                if(!events.Contains(name))missing.Add(name);
            foreach(string name in "item/commandExecution/requestApproval item/fileChange/requestApproval item/tool/requestUserInput mcpServer/elicitation/request item/permissions/requestApproval".Split(' '))
                if(!approvals.Contains(name))missing.Add(name);
            Fields(defs,"InitializeParams +clientInfo +capabilities",missing,true);
            foreach(string spec in new[]{
                "ThreadStartParams +cwd"+(experimental?" projectId":""),
                "ThreadResumeParams +threadId +excludeTurns","ThreadReadParams +threadId +includeTurns",
                "ThreadListParams +limit +useStateDbOnly includedThreadIds cursor cwd sortKey sortDirection searchTerm"+(experimental?" projectId":""),
                "ThreadTurnsListParams +threadId +limit +itemsView +sortDirection cursor",
                "TurnStartParams +threadId +input effort model clientUserMessageId","TurnSteerParams +threadId +expectedTurnId +input clientUserMessageId",
                "TurnInterruptParams +threadId +turnId","ModelListParams limit cursor","GetAccountParams +refreshToken"
            })Fields(v,spec,missing,true);
            foreach(string spec in new[]{
                "Thread id cwd projectId status turns name preview","ThreadStartResponse thread cwd approvalPolicy approvalsReviewer sandbox","ThreadResumeResponse thread cwd approvalPolicy approvalsReviewer sandbox",
                "ThreadReadResponse thread","ThreadListResponse data nextCursor","ThreadTurnsListResponse data nextCursor",
                "Turn id status items","TurnStartResponse turn","TurnSteerResponse turnId",
                "ModelListResponse data","Model id model defaultReasoningEffort supportedReasoningEfforts","ReasoningEffortOption reasoningEffort",
                "GetAccountResponse account","GetAccountRateLimitsResponse rateLimits","RateLimitSnapshot primary secondary",
                "RateLimitWindow usedPercent resetsAt","ThreadProjectUpdatedNotification threadId projectId",
                "AgentMessageDeltaNotification threadId turnId itemId delta","TurnCompletedNotification threadId turn"
            })Fields(v,spec,missing,false);
            if(experimental){
                Fields(v,"ProjectReadParams +projectId",missing,true);
                Fields(v,"ProjectListParams",missing,true);
                Fields(v,"ProjectReadResponse project",missing,false);
                Fields(v,"Project id name roots",missing,false);
                Fields(v,"ProjectRoot path",missing,false);
            }
            return missing.ToArray();
        }
    }
}
