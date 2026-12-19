using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskRewind
{
    // Scripted UI demonstration, not a latency measurement. Uses the real
    // tab click handlers and sprite frames, with no service or visible window.
    internal sealed partial class Studio
    {
        internal void RenderSwitch(string folder)
        {
            Check(preview&&pipe==null&&!Directory.Exists(folder),"Pass a fresh directory for the offline demo");
            Directory.CreateDirectory(folder);
            Sample();
            const int w=1200,h=776;
            var design=tabs[0];var motion=tabs[2];var code=tabs[3];
            tabs[1].Notice="";tabs[4].Draft="";
            design.View=new Transcript();
            design.View.Append("ask","user","城堡要有黄昏的暖意，缩成封面时也能看清轮廓。");
            design.View.Append("colors","assistant","**保留暖色的天空，让城墙冷一点。**\n\n- 天空　#FFD9AD　浅杏色，一直铺到地平线。\n- 城墙　#494369　深紫色，压住塔楼的轮廓。\n- 窗灯　#FF9955　只点亮三扇窗。");
            design.View.Append("detail","user","哪几扇窗先亮？");
            design.View.Append("answer","assistant","先亮塔顶，再亮桥边的两扇。让视线从高处慢慢落到桥面。");
            motion.View=new Transcript();
            motion.View.Append("motion","user","试试不同的亮灯节奏，哪一版更适合片头？");
            motion.View.Record("working","progress","我正在对比两版预览。第一版同时亮灯，第二版错开半秒，先从塔顶开始。");
            motion.View.Record("render","tool","已记录 2 项工具操作");
            code.View=new Transcript();
            code.View.Append("build","user","小镇场景里，桥上的路灯做好了吗？");
            code.View.Append("result","assistant","**夜景预览已完成。**\n\n桥面加了三盏路灯，水面倒影也会跟着亮起来。\n\n- 白天和夜晚可以切换。\n- 窗灯和街灯能分开调整。\n- 缩小到封面尺寸后，桥的轮廓仍然清楚。");
            Select(design);Layout(w,h);Layout(w,h);
            const string draft="保留塔顶那盏灯，桥边的两盏";
            Draft.Text=draft;Layout(w,h);
            var anchor=design.View.Anchor();
            var row=Ui<UniformGrid>("Tabs");
            var route=new[]{0,2,3,0};
            int number=0;
            foreach(int target in route){
                ((Button)row.Children[target]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Layout(w,h);
                Check(active==tabs[target]&&active.Ready&&pipe==null,"offline seat switch");
                if(target==0)Check(active==design&&Draft.Text==draft&&design.View.Anchor()==anchor,"demo lost position or draft");
                else Check(Draft.Text=="","demo draft crossed seats");
                Message("离线演示    ·    Ctrl + "+(target+1)+"    "+active.Title);
                for(int i=0;i<8;i++){
                    if(number==27)Draft.Text=draft+"晚半秒再亮。";
                    AdvanceOffice();Root.UpdateLayout();
                    var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(Root);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    string file=Path.Combine(folder,number.ToString("D2",CultureInfo.InvariantCulture)+".png");
                    using(var stream=File.Open(file,FileMode.CreateNew,FileAccess.Write))png.Save(stream);
                    number++;
                }
            }
            Check(number==32&&active==design&&motion.Live&&Draft.Text.EndsWith("再亮。"),"demo sequence");
            Console.WriteLine("PASS 32 scripted frames, actual seat clicks, retained anchor and draft, no live connection.");
        }
    }
}
