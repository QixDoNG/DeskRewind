using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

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

    internal sealed partial class Studio
    {
        private void ChooseLanguage()
        {
            var menu=new ContextMenu{Placement=PlacementMode.Bottom,PlacementTarget=B("LanguageChoice")};
            foreach(var choice in new[]{"en","zh-CN","auto"}){
                string value=choice;
                var item=new MenuItem{Header=value=="en"?"English":value=="zh-CN"?"简体中文":L.T("跟随 Windows","Use Windows language"),
                    IsChecked=L.Preference==choice};
                item.Click+=delegate{SwitchLanguage(value);};
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        }

        // Change only the chrome and derived captions. Keep the active editor, transcript,
        // request IDs, in-flight turns and pending messages in the same objects.
        private void SwitchLanguage(string value)
        {
            bool saved=preview||L.SavePreference(L.PreferencePath,value);
            L.Preference=value;
            bool english=L.UseEnglish(value,CultureInfo.CurrentUICulture);
            if(english!=L.English){
                CloseMentions();
                L.English=english;
                ApplyShellLanguage();
                var names=MentionCategories();
                for(int i=0;i<categories.Count;i++)categories[i].Content=names[i];
                mentionFilter=names[0];
                foreach(Chat t in catalog.Values.Concat(tabs).Concat(warm).Concat(recent).Distinct()){
                    t.Notice=L.Relabel(t.Notice);
                    t.Detail=L.Relabel(t.Detail);
                    t.ReadIssue=L.Relabel(t.ReadIssue);
                    if(t.View!=null)t.View.LanguageChanged();
                }
                progressMessage=L.Relabel(progressMessage);
                rows.Clear();treeRows.Clear();treeHeads.Clear();teamButtons.Clear();listToggles.Clear();
                moreProjects=nextPage=null;roomSignature="";
                Ui<UniformGrid>("Tabs").Children.Clear();
                if(active==null)Welcome();
                RefreshConnectionLanguage();
                UpdateFocusBadge();
                Repaint();
                if(progressOpen){
                    if(showActivity){
                        Txt("ProgressTitle").Text=L.T("/   对话状态","/   Activity");
                        B("ProgressMode").Content=L.T("返回项目","Projects");
                        B("WallButton").Content=L.T("★ 成就墙","★ Gallery");
                        DrawProgress();
                    }else{FocusCaptions(pickingFocus,showWall);DrawFocus();}
                }
            }
            Message(saved?L.T("已切换为简体中文。对话和草稿保持原样。","English is on. Your chats and drafts are unchanged."):
                L.T("本次已切换语言，但未能保存偏好。","Language changed for this session only. Couldn’t save your preference."));
        }
        private void RefreshConnectionLanguage()
        {
            if(displayedQuota!=null){
                ApplyQuota(displayedQuota,displayedQuotaTime);
                if(preview)Txt("QuotaStamp").Text=L.State("示例数据","Sample data");
            }else Txt("QuotaStamp").Text=L.Relabel(Txt("QuotaStamp").Text);
            if(preview){
                Txt("Account").Text=L.T("DeskRewind  ·  示例","DeskRewind  ·  Demo");
                Txt("Health").Text=L.T("虚构对话    ·    离线预览","Offline demo    ·    Sample chats");
                ShowCompatibility(L.State("本机通过 · 有新版","Update available"),0,L.State("示例结果","Sample report"));
            }else{
                if(connected){Txt("Account").Text=accountLabel();Health();}
                else if(!starting){Txt("Account").Text=L.T("未连接","Offline");Txt("Health").Text=L.T("请检查官方 Codex CLI","Check your Codex CLI installation");}
                B("CompatibilityDetails").ToolTip=L.T("查看最近一次检查和对 DR 的影响","View the latest compatibility report");
                compatibilityDetails=L.Relabel(compatibilityDetails);
                if(checkingCompatibility)ShowCompatibility(L.State("检查中…","Checking…"),-1,L.State("正在后台检查，可继续工作。","Checking in the background. You can keep working."));
                else LoadCompatibility();
            }
        }
    }
}
