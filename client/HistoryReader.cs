using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    // Bound to one connection and one conversation. Never consult the selected tab
    // when a delayed image or a history disclosure finishes loading.
    internal sealed class HistoryReader
    {
        internal sealed class Picture
        {
            internal string Turn,Item,Source,Cursor,Local;
            internal int Index,Width,Height;
        }
        internal sealed class Page
        {
            internal Map Raw;
            internal string Cursor;
            internal List<DisplayTurn> Turns;
            internal readonly Dictionary<string,List<Picture>> Images=new Dictionary<string,List<Picture>>();
            internal readonly HashSet<string> Summaries=new HashSet<string>();
        }
        private readonly string thread;
        private readonly Func<string,object,Task<Map>> request;
        private bool fullOnly;
        internal HistoryReader(string id,Func<string,object,Task<Map>> call){thread=id;request=call;}

        private async Task<Map> Fetch(string cursor,bool summary)
        {
            var args=new Map{{"threadId",thread},{"limit",5},{"sortDirection","desc"},{"itemsView",summary?"summary":"full"}};
            if(!String.IsNullOrEmpty(cursor))args["cursor"]=cursor;
            if(summary)args["deferImages"]=true;
            return await request("thread/turns/list",args).ConfigureAwait(false);
        }
        internal async Task<Page> Read(string cursor)
        {
            if(!fullOnly){
                try{
                    var raw=await Fetch(cursor,true).ConfigureAwait(false);
                    return await Task.Run(()=>Parse(raw,cursor,true)).ConfigureAwait(false);
                }catch(RpcFault fault){
                    if(fault.Code!=-32600&&fault.Code!=-32601&&fault.Code!=-32602)throw;
                    fullOnly=true;
                }catch(InvalidDataException){ /* A partial or incompatible summary needs a full page. */ }
            }
            var full=await Fetch(cursor,false).ConfigureAwait(false);
            return await Task.Run(()=>Parse(full,cursor,false)).ConfigureAwait(false);
        }
        private static Page Parse(Map raw,string cursor,bool summary)
        {
            if(!(raw.Get("data") is System.Collections.IList))throw new InvalidDataException();
            var page=new Page{Raw=raw,Cursor=cursor,Turns=Json.Turns(raw)};
            foreach(var turn in raw.Rows("data")){
                string id=turn.S("id");
                if(id==""||turn.S("itemsView")=="notLoaded")throw new InvalidDataException();
                if(summary&&turn.S("itemsView")=="summary"){
                    // Preserve failures, running work and older replies without a
                    // reliable summary. A summary can omit the entire work log.
                    if(turn.S("status")!="completed"||!turn.Rows("items").Any(i=>i.S("type")=="agentMessage"&&
                        i.S("phase")!="commentary"&&!String.IsNullOrWhiteSpace(Json.DisplayText(i.S("text"),false))))
                        throw new InvalidDataException();
                    page.Summaries.Add(id);
                }
                foreach(var item in turn.Rows("items")){
                    string key=item.S("id");
                    if(key==""||item.S("type")!="userMessage")continue;
                    int n=-1;
                    foreach(var input in item.Rows("content")){
                        n++;
                        string local=input.S("type")=="localImage"?LocalImagePreview.LocalPath(input.S("path")):null;
                        if(local==null&&input.S("type")!="image")continue;
                        var image=input.M("imageRef");
                        if(local==null&&image==null&&!input.S("url").StartsWith("data:image/",StringComparison.OrdinalIgnoreCase))continue;
                        int index,w,h;
                        if(image!=null&&(image.S("turnId")!=id||image.S("itemId")!=key||
                            !Int32.TryParse(image.S("index"),out index)||index!=n))throw new InvalidDataException();
                        Int32.TryParse(image.S("width"),out w);Int32.TryParse(image.S("height"),out h);
                        List<Picture> list;
                        if(!page.Images.TryGetValue(key,out list))page.Images[key]=list=new List<Picture>();
                        list.Add(new Picture{Turn=id,Item=key,Index=n,Width=w,Height=h,Source=image.S("sourceKey"),Cursor=cursor,Local=local});
                    }
                }
            }
            return page;
        }

        // Retrieve work only when opened. Omit raw command/MCP output, which
        // can be very large and is neither a reply nor a safe progress label.
        internal async Task<DisplayTurn> Details(string turn,string cursor)
        {
            var items=new List<Map>();
            string next=null;
            var seen=new HashSet<string>();
            try{
                do{
                    var args=new Map{{"threadId",thread},{"turnId",turn},{"limit",100},{"sortDirection","asc"},
                        {"deferImages",true},{"deferOutput",new{commandExecution=true,mcpToolCall=true}}};
                    if(next!=null)args["cursor"]=next;
                    var result=await request("thread/items/list",args).ConfigureAwait(false);
                    foreach(var entry in result.Rows("data")){
                        if(entry.S("turnId")!=turn||entry.M("item")==null)throw new InvalidDataException();
                        items.Add(entry.M("item"));
                    }
                    next=result.S("nextCursor");
                    if(next!=""&&(!seen.Add(next)||seen.Count>=32))throw new InvalidDataException();
                }while(next!="");
                if(items.Count==0)throw new InvalidDataException();
                return Json.Turns(new Map{{"data",new[]{new Map{{"id",turn},{"items",items}}}}}).Single();
            }catch(RpcFault){ }
             catch(InvalidDataException){ }
            var full=await Fetch(cursor,false).ConfigureAwait(false);
            return Json.Turns(full).Single(t=>t.Id==turn);
        }

        internal async Task<BitmapSource> PictureData(Picture pic)
        {
            try{
                var args=new Map{{"threadId",thread},{"turnId",pic.Turn},{"itemId",pic.Item},{"index",pic.Index}};
                if(!String.IsNullOrEmpty(pic.Source))args["sourceKey"]=pic.Source;
                var result=await request("thread/images/read",args).ConfigureAwait(false);
                return await Task.Run(()=>Decode(result.S("url"))).ConfigureAwait(false);
            }catch(RpcFault fault){
                // Never retry a failed identity/source check against a new source.
                if(fault.Code!=-32601&&fault.Code!=-32602)throw;
            }catch(InvalidDataException){ }
            var full=await Fetch(pic.Cursor,false).ConfigureAwait(false);
            var turn=full.Rows("data").Single(t=>t.S("id")==pic.Turn);
            var message=turn.Rows("items").Single(t=>t.S("type")=="userMessage"&&t.S("id")==pic.Item);
            var contents=message.Rows("content").ToArray();
            if(!String.IsNullOrEmpty(pic.Source)){
                string client=message.S("clientId");
                int position=contents.Take(pic.Index).Count(c=>c.S("type")=="image"||c.S("type")=="localImage");
                if(client==""||pic.Source!=client+":"+position)throw new InvalidDataException();
            }
            if(pic.Index>=contents.Length||contents[pic.Index].S("type")!="image")throw new InvalidDataException();
            return await Task.Run(()=>Decode(contents[pic.Index].S("url"))).ConfigureAwait(false);
        }
        private static BitmapSource Decode(string url)
        {
            const string png="data:image/png;base64,",jpg="data:image/jpeg;base64,";
            bool isPng=url.StartsWith(png,StringComparison.OrdinalIgnoreCase);
            if(url.Length>17*1024*1024||(!isPng&&!url.StartsWith(jpg,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException();
            try{return LocalImagePreview.Decode(Convert.FromBase64String(url.Substring(isPng?png.Length:jpg.Length)),isPng);}
            catch(FormatException){throw new InvalidDataException();}
        }
    }
}
