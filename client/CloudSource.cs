using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    // Neither a local thread nor a send destination. Never give a web record
    // to thread/resume, the project matcher, the local queue or the composer.
    internal sealed class CloudRow
    {
        internal string Id,Title;
        internal long Updated;
        internal static string Normalize(string id)
        {
            Guid parsed;
            return Guid.TryParseExact(id,"D",out parsed)&&parsed!=Guid.Empty?parsed.ToString("D"):"";
        }
        internal static string FromLink(string text)
        {
            const string root="https://chatgpt.com/c/";
            return text!=null&&text.StartsWith(root,StringComparison.OrdinalIgnoreCase)&&text.Length==root.Length+36?
                Normalize(text.Substring(root.Length)):"";
        }
        internal static string Link(string id)
        {
            string key=Normalize(id);
            if(key=="")throw new InvalidDataException();
            return "https://chatgpt.com/c/"+key;
        }
    }
    // The desktop's list payload can contain other metadata. Retain only fields
    // needed for routing, visibility and ordering. Do not import chat content.
    [DataContract] internal sealed class CloudListItem
    {
        [DataMember] public string id {get;set;}
        [DataMember] public string title {get;set;}
        [DataMember] public object update_time {get;set;}
        [DataMember] public bool? is_archived {get;set;}
        [DataMember] public bool? is_deleted {get;set;}
        [DataMember] public bool? is_temporary_chat {get;set;}
    }
    [DataContract] internal sealed class CloudEnvelope
    {
        [DataMember(IsRequired=true)] public int offset {get;set;}
        [DataMember(IsRequired=true)] public int limit {get;set;}
        [DataMember(IsRequired=true)] public CloudListItem[] items {get;set;}
    }
    internal sealed class CloudSnapshot
    {
        internal DateTime CachedUtc;
        internal readonly List<CloudRow> Rows=new List<CloudRow>();
        internal static string CacheDirectory
        {
            get{
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    @"AppData\Local\Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Roaming\Codex\web\Codex\Default\Cache\Cache_Data");
            }
        }
        internal static CloudSnapshot Load()
        {
            var page=CloudListReader.Read(CacheDirectory,CloudDecoder.Decode,true).FirstOrDefault();
            return page==null?null:Parse(page);
        }
        private static long Unix(object value)
        {
            double stamp;
            string s=Convert.ToString(value,CultureInfo.InvariantCulture);
            if(!Double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out stamp)){
                DateTimeOffset date;
                if(!DateTimeOffset.TryParse(s,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out date))return 0;
                stamp=date.ToUnixTimeSeconds();
            }
            if(stamp>=1000000000000)stamp/=1000;
            return stamp>=1000000000&&stamp<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()+300?(long)stamp:0;
        }
        internal static CloudSnapshot Parse(CloudListPage page)
        {
            if(!page.IsFirst||String.IsNullOrEmpty(page.Json)||page.Json.Length>8388608)throw new InvalidDataException();
            CloudEnvelope data;
            using(var input=new MemoryStream(Encoding.UTF8.GetBytes(page.Json))){
                data=(CloudEnvelope)new DataContractJsonSerializer(typeof(CloudEnvelope)).ReadObject(input);
            }
            if(data==null||data.offset!=0||data.limit<1||data.limit>200||data.items==null||data.items.Length>data.limit)
                throw new InvalidDataException();
            var snapshot=new CloudSnapshot{CachedUtc=page.CachedUtc};
            var current=new Dictionary<string,CloudRow>();
            var hidden=new HashSet<string>();
            foreach(var item in data.items){
                if(item==null)continue;
                string id=CloudRow.Normalize(item.id);
                if(id=="")continue;
                if(item.is_deleted==true||item.is_archived==true||item.is_temporary_chat==true){hidden.Add(id);continue;}
                var text=Json.Short(item.title,180);
                text=new string(text.Where(c=>!Char.IsControl(c)&&!(c>=0x202a&&c<=0x202e)&&!(c>=0x2066&&c<=0x2069)).ToArray()).Trim();
                long stamp=Unix(item.update_time);
                if(stamp==0||text.Length==0)continue;
                CloudRow old;
                if(!current.TryGetValue(id,out old)||stamp>old.Updated)
                    current[id]=new CloudRow{Id=id,Title=text,Updated=stamp};
            }
            snapshot.Rows.AddRange(current.Values.Where(r=>!hidden.Contains(r.Id)).OrderByDescending(r=>r.Updated));
            return snapshot;
        }
        internal bool SameAs(CloudSnapshot other)
        {
            return other!=null&&CachedUtc==other.CachedUtc&&Rows.Count==other.Rows.Count&&
                Rows.Zip(other.Rows,(a,b)=>a.Id==b.Id&&a.Updated==b.Updated&&a.Title==b.Title).All(x=>x);
        }
    }

    // A cache page alone is never identity proof. Require two distinct
    // previously confirmed private conversation IDs in the SAME newest page.
    // This is a conservative continuity check, not a login or access token.
    internal sealed class CloudPair
    {
        public string Scope {get;set;}
        public string[] Marks {get;set;}
        public long Stamp {get;set;}
        public bool Disabled {get;set;}
        public CloudPair(){}
        private static string Hash(string input)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(input))).Replace("-","");
        }
        internal static string Identity(Map account)
        {
            var email=account.S("email").Trim().ToLowerInvariant();
            if(account.S("type")!="chatgpt"||email=="")return "";
            string workspace=account.S("workspaceName").Trim()+"\n"+account.S("workspaceId")+"\n"+account.S("accountId")+"\n"+account.S("userId");
            return Hash("DeskRewind.cloud.v1\n"+email+"\n"+workspace+"\n"+account.S("planType"));
        }
        internal static string Record(string scope)
        {
            if(scope==null||scope.Length!=64||!scope.All(Uri.IsHexDigit))throw new InvalidDataException();
            return Path.Combine(ViewState.Root,scope+".dat.cloud");
        }
        internal static CloudPair Read(string scope)
        {
            string path=Record(scope);
            if(!File.Exists(path))return null;
            var binding=ViewState.ReadPrivate<CloudPair>(path,65536);
            if(binding==null||binding.Scope!=scope||binding.Marks==null||binding.Marks.Length>200)throw new InvalidDataException();
            return binding;
        }
        internal void Save(){Directory.CreateDirectory(ViewState.Root);ViewState.WritePrivate(Record(Scope),this);}
        internal static CloudPair Seed(string scope,IEnumerable<string> ids)
        {
            if(String.IsNullOrEmpty(scope))throw new InvalidDataException();
            var marks=ids.Select(CloudRow.Normalize).Where(x=>x!="").Distinct().Take(200).Select(x=>Hash(scope+"|"+x)).ToArray();
            if(marks.Length<2)throw new InvalidDataException();
            return new CloudPair{Scope=scope,Marks=marks};
        }
        internal bool Accept(string scope,CloudSnapshot page)
        {
            if(Disabled||String.IsNullOrEmpty(scope)||scope!=Scope||page==null||Marks==null||page.CachedUtc.Ticks<Stamp)return false;
            var set=new HashSet<string>(Marks,StringComparer.Ordinal);
            return page.Rows.Select(r=>r.Id).Distinct().Where(id=>set.Contains(Hash(scope+"|"+id))).Take(2).Count()==2;
        }
        internal CloudPair Advance(string scope,CloudSnapshot page)
        {
            if(!Accept(scope,page))throw new InvalidDataException();
            // Only the original confirmed IDs are evidence. A rolling overlap
            // could silently promote a chat from a shared project to proof.
            return new CloudPair{Scope=scope,Marks=Marks.ToArray(),Stamp=page.CachedUtc.Ticks};
        }
    }
}
