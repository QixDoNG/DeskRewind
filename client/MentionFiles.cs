using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        private readonly string mentionSearchToken=Guid.NewGuid().ToString("N");
        private static bool PrivateMentionName(string name)
        {
            if(name.Length==0||name.StartsWith(".",StringComparison.Ordinal)||
                name.EndsWith(" ",StringComparison.Ordinal)||name.EndsWith(".",StringComparison.Ordinal))return true;
            string n=name.ToLowerInvariant();
            switch(Path.GetExtension(n)){
                case ".key":case ".pem":case ".pfx":case ".p12":case ".kdbx":case ".ppk":case ".jks":return true;
            }
            string stem=Path.GetFileNameWithoutExtension(n);
            return stem=="auth"||stem=="id_rsa"||stem=="id_ed25519"||stem=="id_ecdsa"||stem=="id_dsa"||
                stem=="env"||stem=="cookies"||stem=="login data"||n.Contains("credential")||
                n.Contains("secret")||n.Contains("password")||n.Contains("token")||
                n.Contains("api_key")||n.Contains("api-key")||n.Contains("apikey");
        }

        // Check every component below the requested root before displaying a
        // match. A lexical prefix alone cannot reject a junction to another tree.
        private static MentionChoice MentionEntry(string root,string raw)
        {
            if(String.IsNullOrWhiteSpace(raw))return null;
            try{
                raw=raw.Replace('/','\\');
                if(raw.Split('\\').Any(x=>x==".."||x=="."))return null;
                string full=WorkspacePath(Path.IsPathRooted(raw)?raw:Path.Combine(root,raw));
                string prefix=root+@"\";
                if(full==null||!full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return null;
                string[] parts=full.Substring(prefix.Length).Split('\\');
                if(parts.Length>40)return null;
                string candidate=root;
                FileAttributes flags=0;
                foreach(string part in parts){
                    if(PrivateMentionName(part))return null;
                    candidate=Path.Combine(candidate,part);
                    flags=File.GetAttributes(candidate);
                    if((flags&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))!=0)return null;
                }
                return new MentionChoice{Kind=(flags&FileAttributes.Directory)!=0?"directory":"file",
                    Name=parts[parts.Length-1],Path=candidate};
            }catch(Exception){return null;}
        }

        // No file contents, recursive fallback, or shell expansion. The work
        // stays off the dispatcher even for an empty query on a slow disk.
        private async Task<List<MentionChoice>> SearchFiles(Pipe service,string folder,string query)
        {
            string term=(query??"").Trim();
            return await Task.Run(async delegate{
                var items=new List<MentionChoice>();
                var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string root=WorkspacePath(folder);
                if(root==null||root.Length<=3||term.Length>256)return items;
                try{
                    var drive=new DriveInfo(root.Substring(0,3)).DriveType;
                    if((drive!=DriveType.Fixed&&drive!=DriveType.Removable)||!Directory.Exists(root))return items;
                    if(service!=null&&term!=""){
                        Map response=null;
                        try{
                            response=await service.Call("fuzzyFileSearch",new{
                                query=term,roots=new[]{root},cancellationToken=mentionSearchToken
                            },3500).ConfigureAwait(false);
                        }catch(Exception){ /* Older engines can lack this method. */ }
                        if(response.Get("files")!=null){
                            var timer=Stopwatch.StartNew();
                            foreach(var row in response.Rows("files").Take(96)){
                                if(items.Count>=24||timer.ElapsedMilliseconds>350)break;
                                if(!String.Equals(root,WorkspacePath(row.S("root")),StringComparison.OrdinalIgnoreCase))continue;
                                var item=MentionEntry(root,row.S("path"));
                                if(item!=null&&seen.Add(item.Path))items.Add(item);
                            }
                            if(items.Count>0)return items;
                        }
                    }
                    var clock=Stopwatch.StartNew();
                    foreach(var path in Directory.EnumerateFileSystemEntries(root).Take(240)){
                        if(items.Count>=24||clock.ElapsedMilliseconds>300)break;
                        if(Path.GetFileName(path).IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                        var item=MentionEntry(root,path);
                        if(item!=null&&seen.Add(item.Path))items.Add(item);
                    }
                }catch(Exception){ /* Folder removed or inaccessible. */ }
                return items.OrderBy(i=>i.Kind=="directory"?0:1).ThenBy(i=>i.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            });
        }
    }
}
