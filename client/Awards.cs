using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media.Imaging;

namespace DeskRewind
{
    // A wall entry is a user-confirmed snapshot. It never points at a live
    // progress note and can outlast the project's presence on the dashboard.
    public sealed class Award
    {
        public string Id="",Key="",Project="",Title="",Detail="",Day="",File="",Thumb="";
        public bool Cover;
        internal Award Copy(){return (Award)MemberwiseClone();}
        internal bool Valid()
        {
            return !String.IsNullOrWhiteSpace(Id)&&!String.IsNullOrWhiteSpace(Key)&&!String.IsNullOrWhiteSpace(Project)&&
                !String.IsNullOrWhiteSpace(Title)&&Detail!=null&&File!=null&&Thumb!=null&&FocusNote.Date(Day).HasValue;
        }
        internal static string Preview(BitmapSource source)
        {
            var encoder=new JpegBitmapEncoder{QualityLevel=88};
            encoder.Frames.Add(BitmapFrame.Create(source));
            using(var output=new MemoryStream()){
                encoder.Save(output);return Convert.ToBase64String(output.ToArray());
            }
        }
        internal static string ReadImage(string path)
        {
            string thumb="";
            if(!FileReferences.CanOpen(path))throw new IOException();
            string ext=Path.GetExtension(path).ToLowerInvariant();
            bool image=new[]{".jpg",".jpeg",".png",".bmp",".gif",".tif",".tiff"}.Contains(ext);
            LocalDisk.Access(path,false,image,(handle,length)=>{
                if(!image)return;
                if(length<1||length>48*1024*1024)throw new IOException();
                using(var input=new FileStream(handle,FileAccess.Read)){
                    var frame=BitmapFrame.Create(input,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                    if(frame.PixelWidth<1||frame.PixelHeight<1||(long)frame.PixelWidth*frame.PixelHeight>64000000)throw new IOException();
                    int w=frame.PixelWidth,h=frame.PixelHeight;
                    input.Position=0;
                    var picture=new BitmapImage();picture.BeginInit();picture.CacheOption=BitmapCacheOption.OnLoad;
                    picture.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                    if(w>=h)picture.DecodePixelWidth=Math.Min(w,600);else picture.DecodePixelHeight=Math.Min(h,600);
                    picture.StreamSource=input;picture.EndInit();picture.Freeze();
                    thumb=Preview(picture);
                }
            });
            return thumb;
        }
        internal BitmapSource Picture()
        {
            if(Thumb=="")return null;
            try{
                using(var input=new MemoryStream(Convert.FromBase64String(Thumb))){
                    var picture=new BitmapImage();picture.BeginInit();picture.CacheOption=BitmapCacheOption.OnLoad;
                    picture.StreamSource=input;picture.EndInit();picture.Freeze();return picture;
                }
            }catch{return null;}
        }
    }

    internal sealed partial class Studio
    {
        private List<Award> awards;
        private string wallPath;
        private bool wallLocked;
        private int wallLimit=18;
        private const int WallBytes=32*1024*1024;
        private void ResetWall(string account)
        {
            wallPath=account==null?null:account+".wall";
            awards=null;wallLocked=false;wallLimit=18;
        }
        private void ReadWall()
        {
            if(awards!=null)return;
            awards=new List<Award>();
            if(wallPath==null||!File.Exists(wallPath))return;
            try{
                var source=ViewState.ReadPrivate<List<Award>>(wallPath,WallBytes);
                if(source==null||source.Any(x=>x==null||!x.Valid()||!Trackable(x.Key))||
                    source.Select(x=>x.Id).Distinct().Count()!=source.Count)throw new InvalidDataException();
                awards=source;
            }catch{wallLocked=true;}
        }
        private bool CanWriteWall{get{return !wallLocked&&(preview||wallPath!=null);}}
        private bool StoreAward(Award item,bool remove)
        {
            ReadWall();
            if(!CanWriteWall||item==null||!item.Valid()||!Trackable(item.Key))return false;
            var copy=new List<Award>();
            if(!remove)copy.Add(item);
            foreach(var prior in awards){
                if(prior.Id==item.Id)continue;
                if(!remove&&item.Cover&&prior.Cover&&item.Day==prior.Day){
                    var other=prior.Copy();other.Cover=false;copy.Add(other);
                }else copy.Add(prior);
            }
            try{
                if(wallPath!=null)ViewState.WritePrivate(wallPath,copy,WallBytes);
            }catch{return false;}
            awards=copy;return true;
        }
        private IEnumerable<Award> WallOrder()
        {
            return awards.OrderByDescending(a=>a.Day,StringComparer.Ordinal).ThenByDescending(a=>a.Cover);
        }
        private static string HtmlText(string raw)
        {
            return System.Net.WebUtility.HtmlEncode(raw);
        }
        // A standalone local page. Only confirmed text and cached thumbnails
        // are included. Never export file paths, live chat data or remote URLs.
        private string DayPage(string day)
        {
            var entries=WallOrder().Where(a=>a.Day==day).ToArray();
            if(entries.Length==0||!FocusNote.Date(day).HasValue)throw new InvalidDataException();
            var html=new StringBuilder("<!doctype html><html lang='"+L.Culture.Name+"'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>");
            html.Append(L.T("<meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; img-src data:; style-src 'unsafe-inline'\"><title>创作手记 · ","<meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; img-src data:; style-src 'unsafe-inline'\"><title>Daily journal · ")+day+"</title>");
            html.Append(@"<style>*{box-sizing:border-box}body{background:#e4e7ed;color:#182e52;margin:0;font:16px/1.7 'Microsoft YaHei UI',sans-serif}
main{max-width:860px;margin:24px auto;background:#fffdf6;padding:5%}header{border-bottom:4px double #143978;margin-bottom:25px}
time,b{color:#155f73;font-weight:700}h1{margin:4px 0 18px;font-size:36px}h2{font-size:20px;margin:6px 0}small{float:right;letter-spacing:2px}
section{display:grid;grid-template-columns:1fr 1fr;gap:22px}article{border-top:4px solid #de9e3c;padding-top:10px;min-width:0;break-inside:avoid;overflow-wrap:anywhere}
article:first-child{grid-column:1/-1;border:none;padding:0}article:first-child h2{font-size:26px}
img{display:block;max-height:245px;max-width:100%;margin:0 auto 14px}article:first-child img{max-height:330px}
p{white-space:pre-wrap;margin:0;color:#344660}footer{margin-top:30px;padding-top:12px;border-top:1px solid #99a8bd;font:14px monospace}
@media(max-width:540px){section{display:block}article{margin:16px 0}}@media print{body,main{background:white;margin:0;padding:0;font-size:11pt}img{max-height:135px}article:first-child img{max-height:220px}}</style>");
            html.Append("<main><header><small>DESKREWIND</small><time>"+day+L.T("</time><h1>创作手记</h1></header><section>","</time><h1>Daily journal</h1></header><section>"));
            foreach(var a in entries){
                html.Append("<article>");
                if(a.Thumb!="")html.Append("<img alt='' src='data:image/jpeg;base64,"+HtmlText(a.Thumb)+"'>");
                html.Append("<b>"+HtmlText(a.Project)+"</b><h2>"+HtmlText(a.Title)+"</h2><p>"+HtmlText(a.Detail)+"</p></article>");
            }
            return html.Append("</section><footer>DESKREWIND  /  "+day+"  /  "+L.Count(entries.Length," 项成就","entry","entries")+"</footer></main></html>").ToString();
        }
    }
}
