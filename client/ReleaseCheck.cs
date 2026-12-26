using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace DeskRewind
{
    internal static class ReleaseCheck
    {
        internal const string Changelog="https://learn.chatgpt.com/docs/changelog";
        private const string GitHub="https://api.github.com/repos/openai/codex/releases/latest";
        private const string Source="https://raw.githubusercontent.com/openai/codex/rust-v";
        private const string Bundle="/codex-rs/app-server-protocol/schema/json/codex_app_server_protocol.schemas.json";
        private static string Download(string url,int limit)
        {
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.UserAgent="DeskRewind-Compatibility/1.0";
            req.AutomaticDecompression=DecompressionMethods.Deflate|DecompressionMethods.GZip;
            req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;req.KeepAlive=false;
            req.Timeout=12000;req.ReadWriteTimeout=10000;
            using(var response=(HttpWebResponse)req.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new IOException();
                using(var input=response.GetResponseStream())
                using(var output=new MemoryStream()){
                    byte[] buf=new byte[16384];int n;
                    while((n=input.Read(buf,0,buf.Length))>0){
                        if(output.Length+n>limit)throw new IOException();
                        output.Write(buf,0,n);
                    }
                    return new UTF8Encoding(false,true).GetString(output.ToArray()).TrimStart('\uFEFF');
                }
            }
        }
        internal static string Tag(string raw)
        {
            return Regex.Match(raw??"",@"\A(?:rust-v)?(\d{1,6}\.\d{1,6}\.\d{1,6})\z",RegexOptions.CultureInvariant).Groups[1].Value;
        }
        internal static string PreviewTag(string json)
        {
            // No user-configured hosts or release assets. Constrain the tag before
            // looking up a plain JSON contract under the official source tree.
            var data=ProtocolCheck.Parse("{\"releases\":"+json+"}");
            foreach(var release in data.Rows("releases")){
                if(!object.Equals(release.Get("prerelease"),true)||!object.Equals(release.Get("draft"),false))continue;
                var tag=Regex.Match(release.S("tag_name"),@"\Arust-v(\d{1,6}\.\d{1,6}\.\d{1,6}-(?:alpha|beta|rc)\.\d{1,6})\z",RegexOptions.CultureInvariant);
                if(tag.Success)return tag.Groups[1].Value;
            }
            return "";
        }
        private static void ComparePreview(CompatibilityReport r,CompatibilityReport prior)
        {
            try{
                r.Preview=PreviewTag(Download("https://api.github.com/repos/openai/codex/releases?per_page=8",5000000));
                if(r.Preview=="")return;
                if(prior!=null&&prior.Fingerprint==r.Fingerprint&&prior.Studio==r.Studio&&
                    prior.Preview==r.Preview&&prior.PreviewCompared&&prior.PreviewIssues!=null){
                    r.PreviewIssues=prior.PreviewIssues;r.PreviewCompared=true;return;
                }
                var schema=Download(Source+r.Preview+Bundle,ProtocolCheck.MaxBytes);
                r.PreviewIssues=ProtocolCheck.Inspect(schema,false);
                r.PreviewCompared=true;
            }catch(Exception){ /* Preview news never changes the local compatibility lamp. */ }
        }
        internal static bool Newer(string candidate,string installed)
        {
            if(String.IsNullOrEmpty(installed))return false;
            Version release,current;
            if(!Version.TryParse(Tag(candidate),out release)||!Version.TryParse(Tag(installed.Split('-')[0]),out current))return false;
            return release>current||(release==current&&installed.Contains("-"));
        }
        internal static void Feed(string xml,CompatibilityReport report)
        {
            var opts=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=12000000};
            using(var reader=XmlReader.Create(new StringReader(xml),opts)){
                bool cli=false,app=false;int limit=120;
                while(limit-->0&&reader.ReadToFollowing("item")){
                    var item=new XmlDocument{XmlResolver=null};
                    using(var sub=reader.ReadSubtree())item.Load(sub);
                    var title=item.DocumentElement["title"];var when=item.DocumentElement["pubDate"];
                    if(title==null||when==null)continue;
                    DateTimeOffset published;
                    if(!DateTimeOffset.TryParse(when.InnerText,CultureInfo.InvariantCulture,DateTimeStyles.None,out published))continue;
                    string name=title.InnerText.Trim();
                    var match=Regex.Match(name,@"\ACodex CLI Release:\s*(\d+\.\d+\.\d+)\z",RegexOptions.IgnoreCase);
                    string release=Tag(match.Groups[1].Value);
                    if(release!=""){
                        cli=true;
                        if(report.Latest==""||Newer(release,report.Latest))report.Latest=release;
                    }
                    if(!app&&Regex.IsMatch(name,@"\b(Codex app|Codex for Windows|ChatGPT for Windows|ChatGPT desktop app)\b",RegexOptions.IgnoreCase)&&
                        !Regex.IsMatch(name,@"\b(Mac|macOS|iOS|Android|Linux)\b",RegexOptions.IgnoreCase)){
                        report.AppEntry=published.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"  "+Json.Short(name,84);
                        app=true;
                    }
                    if(app&&cli)break;
                }
                report.FeedOk=app&&cli;
            }
        }
        internal static void Run(CompatibilityReport r,CompatibilityReport previous)
        {
            // Run in the headless worker only. Never fetch or execute an update binary.
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            try{
                var data=ProtocolCheck.Parse(Download(GitHub,1600000));
                if(data.Get("draft") is bool&&!(bool)data.Get("draft")&&data.Get("prerelease") is bool&&!(bool)data.Get("prerelease"))
                    r.Latest=Tag(data.S("tag_name"));
                r.ReleaseOk=r.Latest!="";
            }catch(Exception){}
            try{Feed(Download(Changelog+"/rss.xml",12000000),r);}catch(Exception){}
            ComparePreview(r,previous);
            if(Tag(r.Latest)=="")return;
            if(previous!=null&&previous.Studio==r.Studio&&previous.Fingerprint==r.Fingerprint&&
                r.Latest==previous.Latest&&previous.PublicCompared&&previous.PublicIssues!=null){
                r.PublicIssues=previous.PublicIssues;r.PublicCompared=true;return;
            }
            try{
                string json=Download(Source+r.Latest+Bundle,ProtocolCheck.MaxBytes);
                r.PublicIssues=ProtocolCheck.Inspect(json,false);
                r.PublicCompared=true;
            }catch(Exception){}
        }
    }
}
