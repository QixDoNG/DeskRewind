using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // All three requests are optional and read-only. A slow or unsupported
        // catalog must not discard entries already supplied by another one.
        private async Task<List<MentionChoice>> SearchTools(Pipe service,string folder)
        {
            if(service==null)return new List<MentionChoice>();
            var groups=await Task.WhenAll(
                ReadMentionCatalog(service,folder,"skill"),
                ReadMentionCatalog(service,folder,"app"),
                ReadMentionCatalog(service,folder,"plugin")).ConfigureAwait(false);
            return groups.SelectMany(g=>g).GroupBy(c=>c.Path,StringComparer.Ordinal)
                .Select(g=>g.First()).ToList();
        }

        private static async Task<List<MentionChoice>> ReadMentionCatalog(Pipe service,string folder,string kind)
        {
            var choices=new List<MentionChoice>();
            var args=new Map();
            string method=kind=="skill"?"skills/list":kind=="plugin"?"plugin/installed":"app/installed";
            if(kind=="app")args["forceRefresh"]=false;
            else if(!String.IsNullOrWhiteSpace(folder))args["cwds"]=new[]{folder};
            if(kind=="skill")args["forceReload"]=false;
            try{
                var response=await service.Call(method,args,6500).ConfigureAwait(false);
                ProjectMentionCatalog(response,kind,choices);
                return choices;
            }catch(RpcFault){
                if(kind!="plugin")return choices;
            }catch(Exception){return choices;}
            args["marketplaceKinds"]=new[]{"local"};
            try{ProjectMentionCatalog(await service.Call("plugin/list",args,4500).ConfigureAwait(false),kind,choices);}
            catch(Exception){ /* An older engine may lack both catalogs. */ }
            return choices;
        }

        private static void ProjectMentionCatalog(Map response,string kind,List<MentionChoice> choices)
        {
            IEnumerable<Map> entries=response.Rows("data");
            if(kind=="app")entries=response.Rows("apps");
            if(kind=="skill")entries=entries.SelectMany(row=>row.Rows("skills"));
            if(kind=="plugin")entries=response.Rows("marketplaces").SelectMany(m=>m.Rows("plugins"));
            foreach(var entry in entries){
                string name=entry.S(kind=="app"?"runtimeName":"name"),path;
                if(String.IsNullOrWhiteSpace(name)||name.Any(Char.IsControl))continue;
                if(kind=="skill"){
                    if(!object.Equals(entry.Get("enabled"),true))continue;
                    // Preserve the server's skill path verbatim, including
                    // skill:// identifiers. Do not reconstruct it from cwd.
                    path=entry.S("path");
                    if(String.IsNullOrWhiteSpace(path)||path.Any(Char.IsControl))continue;
                }else{
                    if(kind=="app"){
                        if(!object.Equals(entry.Get("callable"),true)||
                            !object.Equals(entry.Get("enabled"),true))continue;
                    }else{
                        if(!object.Equals(entry.Get("installed"),true)||!object.Equals(entry.Get("enabled"),true)||
                            entry.Get("disabledReason")!=null||entry.S("installPolicy")=="NOT_AVAILABLE"||
                            (entry.S("availability")!=""&&entry.S("availability")!="AVAILABLE"&&entry.S("availability")!="ENABLED"))continue;
                    }
                    string id=entry.S("id");
                    if(id==""||id.Any(c=>Char.IsWhiteSpace(c)||Char.IsControl(c)||"?#()".Contains(c)))continue;
                    path=kind+"://"+id;
                }
                choices.Add(new MentionChoice{Kind=kind,Name=path==ChromePlugin?"Chrome":name,Path=path});
            }
        }
    }
}
