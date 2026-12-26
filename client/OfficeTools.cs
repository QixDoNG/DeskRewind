using System;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // Match local display names only. Tool choices never enter agent requests.
        // Order doubles as the tie-breaker for titles matching several tools.
        private static readonly string[] officeRoles={"code","media","art","research","writing","general"};
        private static readonly Regex[] officeKeywords={
            OfficePattern(@"代码|编程|开发|调试|修复|重构|程序|编译|接口|脚本开发|数据库|前端|后端|仓库|部署|单元测试|软件|网页开发|(?<![a-z])(?:code|coding|codex|debug|fix|api|app|script|git|repo|python|javascript|typescript|react|node|sql|rust|html|css|c#|c\+\+)(?![a-z])"),
            OfficePattern(@"音乐|音效|音频|视频|动效|动画|镜头|分镜|剪辑|混音|录音|配音|配乐|歌曲|乐谱|钢琴|字幕|短片|(?<![a-z])(?:video|audio|sound|music|animation|animate|motion|film|youtube|podcast|midi|mix|piano)(?![a-z])"),
            OfficePattern(@"插画|绘画|画图|绘图|美术|设计|视觉|海报|平面|配色|色彩|颜色|排版|图标|图像|图片|像素|摄影|建模|材质|渲染|贴图|(?<![a-z])(?:art|artwork|design|designer|illustration|drawing|paint|pixel|palette|image|photo|figma|blender|render|logo|ui|ux|3d)(?![a-z])"),
            OfficePattern(@"调研|研究|竞品|调查|分析|资料|检索|查询|数据|科学|实验|比较|对比|评估|文献|统计|报告|(?<![a-z])(?:research|data|analysis|analyze|analytics|review|survey|science|lab|compare|study|report|experiment)(?![a-z])"),
            OfficePattern(@"文案|文字|写作|写信|写稿|脚本|文章|故事|小说|邮件|翻译|润色|文档|笔记|编辑|日记|总结|剧本|书稿|提纲|简历|(?<![a-z])(?:write|writing|copy|copywriting|book|story|draft|email|translate|translation|docs|notes|article|blog|editor|text)(?![a-z])")
        };
        private static Regex OfficePattern(string pattern)
        {
            return new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }
        private static string GuessRole(string name)
        {
            if(String.IsNullOrWhiteSpace(name))return null;
            for(int i=0;i<officeKeywords.Length;i++)
                if(officeKeywords[i].IsMatch(name))return officeRoles[i];
            return null;
        }
        private string RoleFor(Chat t)
        {
            if(t==null)return "general";
            string role;
            if(prefs.Roles.TryGetValue(t.Id,out role)&&Array.IndexOf(officeRoles,role)>=0)return role;
            string label=Label(t);
            return GuessRole(label)??(label==t.Title?null:GuessRole(t.Title))??GuessRole(t.Project)??"general";
        }
        private string StateFor(Chat t)
        {
            if(t==null)return "idle";
            if(t.Prompts.Count>0||t.Notice==L.T("等你回复","Needs reply"))return "wait";
            if(!t.Live&&(t.LastTurnStatus=="failed"||t.Detail==L.T("本轮失败","Failed")))return "failed";
            if(t.Unknown||t.Notice==L.T("需要检查","Check task")||t.QueuePaused&&t.HasQueue&&!t.Live)return "check";
            if(t.Signals.Current(t)&&t.Signals.Reviewing)return "review";
            if(t.Signals.Current(t)&&t.Signals.Waiting)return "waiting";
            if(t.Live||t.Sending)return "busy";
            return t.Completed?"done":"idle";
        }
        private string RoleName(string role)
        {
            switch(role){
                case "art":return L.T("设计 · 画架与调色板","Design · Easel and palette");
                case "code":return L.T("开发 · 代码终端","Code · Terminal");
                case "writing":return L.T("写作 · 打字机","Writing · Typewriter");
                case "research":return L.T("研究 · 显微镜","Research · Microscope");
                case "media":return L.T("影音 · 混音台","Media · Mixing desk");
                default:return L.T("通用 · 桌面电脑","General · Computer");
            }
        }
        private void AddRoleMenu(ContextMenu menu,Chat t)
        {
            string note=L.T("仅改变桌面摆设，不影响 Codex 能力或权限。","Only changes the desk art. Codex tools and permissions stay the same.");
            var tools=new MenuItem{Header=L.T("工位工具","Desk setup"),ToolTip=note};
            string assigned;
            bool manual=prefs.Roles.TryGetValue(t.Id,out assigned)&&Array.IndexOf(officeRoles,assigned)>=0;
            var auto=new MenuItem{Header=L.T("自动匹配","Auto"),IsChecked=!manual,ToolTip=L.T("根据工位短名、对话标题和工作文件夹名称选择。","Match the tab name, chat title and working folder.")};
            auto.Click+=delegate{prefs.Roles.Remove(t.Id);menu.IsOpen=false;Repaint();Persist();};
            tools.Items.Add(auto);
            tools.Items.Add(new Separator());
            foreach(string role in officeRoles){
                string choice=role;
                var item=new MenuItem{Header=RoleName(choice),IsChecked=manual&&choice==assigned};
                item.Click+=delegate{prefs.Roles[t.Id]=choice;menu.IsOpen=false;Repaint();Persist();};
                tools.Items.Add(item);
            }
            tools.Items.Add(new Separator());
            tools.Items.Add(new MenuItem{Header=note,IsEnabled=false});
            menu.Items.Add(tools);
        }

        // Keep each incumbent's portrait even if a previously closed conversation
        // comes back with the same preference or the tab order changes.
        private readonly Chat[] officeWorkers=new Chat[6];
        private void AllocateWorkers()
        {
            for(int i=0;i<officeWorkers.Length;i++){
                var owner=officeWorkers[i];
                if(owner!=null&&(!tabs.Contains(owner)||owner.Worker!=i))officeWorkers[i]=null;
            }
            foreach(var t in tabs){
                int i=t.Worker;
                if(i<0||i>=officeWorkers.Length||(officeWorkers[i]!=null&&officeWorkers[i]!=t))
                    i=Array.IndexOf(officeWorkers,null);
                if(i<0)break;
                officeWorkers[i]=t;t.Worker=i;
            }
        }
        private int WorkerFor(Chat t)
        {
            if(t==null)return 0;
            if(t.Worker<0||t.Worker>=officeWorkers.Length||officeWorkers[t.Worker]!=t)AllocateWorkers();
            return t.Worker>=0&&t.Worker<officeWorkers.Length?t.Worker:0;
        }
    }
}
