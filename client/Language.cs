using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DeskRewind
{
    // One process, one UI language. The choice never touches Codex settings or model input.
    internal static class L
    {
        internal static volatile bool English;
        internal static string Preference="auto";
        internal static CultureInfo Culture {get{return CultureInfo.GetCultureInfo(English?"en-US":"zh-CN");}}
        internal static string T(string zh,string en){return English?en:zh;}
        internal static string Count(int count,string zh,string en,string plural=null)
        {
            return count+(English?" "+(count==1?en:plural??en+"s"):zh);
        }
        internal static string JoinActions(List<string> items)
        {
            return items.Count<3?String.Join(" and ",items):String.Join(", ",items.Take(items.Count-1))+", and "+items.Last();
        }
        internal static bool UseEnglish(string selection,CultureInfo system)
        {
            if(selection=="zh-CN")return false;
            if(selection=="en")return true;
            return system.TwoLetterISOLanguageName!="zh";
        }
        internal static string ReadPreference(string file)
        {
            try{
                if(new FileInfo(file).Length>32)return "auto";
                string s=File.ReadAllText(file).Trim();
                if(s=="zh-CN"||s=="en")return s;
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            return "auto";
        }
        internal static bool SavePreference(string file,string selection)
        {
            if(selection!="en"&&selection!="zh-CN"&&selection!="auto")return false;
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(temp,selection,new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(temp,file,null);
                else File.Move(temp,file);
                return true;
            }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}catch(System.Security.SecurityException){return false;}
            finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}}
        }
        internal static string PreferencePath {get{return Path.Combine(ViewState.Root,"ui-language.txt");}}
        internal static void Initialize()
        {
            Preference=ReadPreference(PreferencePath);
            English=UseEnglish(Preference,CultureInfo.CurrentUICulture);
        }

        // Only constant, app-owned status captions are cached. Never register user or model text.
        private static readonly Dictionary<string,Tuple<string,string>> labels=new Dictionary<string,Tuple<string,string>>(StringComparer.Ordinal);
        internal static string State(string zh,string en)
        {
            lock(labels){
                if(!labels.ContainsKey(zh))labels[zh]=labels[en]=Tuple.Create(zh,en);
            }
            return T(zh,en);
        }
        internal static string Relabel(string value)
        {
            Tuple<string,string> pair;
            lock(labels)return value!=null&&labels.TryGetValue(value,out pair)?T(pair.Item1,pair.Item2):value;
        }
    }
}
