using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeskRewind
{
    // A single drawing surface keeps the strip light, including on uncapped monitors.
    internal sealed class Ribbon : Control
    {
        internal readonly Workspace Model;
        internal const int Menu=-1, Pairs=-2, Office=-3, Grip=-4, None=-5, HideBar=-6;
        internal int Active=-1;
        internal string Message="";
        internal float ScaleFactor=1;
        internal event Action<int,MouseButtons> Clicked;
        internal event Action<Point> Dragged;
        internal event Action Dropped;
        private int hover=None,pressed=None;
        private Point down;
        private bool dragging;
        private readonly ToolTip tip=new ToolTip {InitialDelay=420,ReshowDelay=100,AutoPopDelay=9500};
        private static readonly Color Paper=Color.FromArgb(29,32,43);
        private static readonly Color Quiet=Color.FromArgb(185,192,209);
        private static readonly Color Ink=Color.FromArgb(244,246,251);
        private static readonly Color Hot=Color.FromArgb(56,60,76);
        internal Ribbon(Workspace state)
        {
            Model=state;Dock=DockStyle.Fill;
            DoubleBuffered=true;BackColor=Paper;TabStop=true;
            SetStyle(ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
            AccessibleName="DeskRewind";
        }
        protected override void Dispose(bool disposing){if(disposing)tip.Dispose();base.Dispose(disposing);}
        private string T(string zh,string en){return Model.T(zh,en);}
        internal int U(double x){return (int)Math.Round(x*ScaleFactor);}
        internal int SlotWidth { get {return Width/Model.Desks.Count;} }
        internal int TopLine { get {return U(35);} }
        internal int Foot { get {return Message!="" || Model.Desks.TrueForAll(d=>d.Target==null)?U(28):0;} }
        internal int ArtHeight { get {return Model.Office?U(121):0;} }
        internal int IdealHeight { get {return TopLine+Foot+ArtHeight+U(61);} }
        internal int IdealWidth { get {return U(Math.Max(440,Model.Desks.Count*151));} }
        internal Rectangle Segment(int i)
        {
            int x=i*Width/Model.Desks.Count;
            return new Rectangle(x,TopLine,(i+1)*Width/Model.Desks.Count-x,U(61)+ArtHeight);
        }
        private Rectangle Tool(int part)
        {
            int start=part==HideBar?35:part==Menu?74:part==Pairs?151:240;
            int w=part==HideBar?31:part==Menu?38:part==Pairs?76:88;
            return new Rectangle(Width-U(start),U(4),U(w),U(27));
        }
        internal int Hit(Point pt)
        {
            if(!ClientRectangle.Contains(pt))return None;
            if(pt.Y<TopLine)
            {
                foreach(int k in new[]{HideBar,Menu,Pairs,Office})if(Tool(k).Contains(pt))return k;
                return Grip;
            }
            for(int i=0;i<Model.Desks.Count;i++)if(Segment(i).Contains(pt))return i;
            return Grip;
        }
        private static Color Mix(Color a,Color b,float f)
        {
            return Color.FromArgb((int)(a.R+(b.R-a.R)*f),(int)(a.G+(b.G-a.G)*f),(int)(a.B+(b.B-a.B)*f));
        }
        private static void Fill(Graphics g,Color c,Rectangle box)
        {using(var brush=new SolidBrush(c))g.FillRectangle(brush,box);}
        private void Round(Graphics g, Color c, Rectangle box, int rad)
        {
            int d=Math.Max(2,Math.Min(U(rad*2),Math.Min(box.Width,box.Height)));
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(c))
            {
                path.AddArc(box.Left,box.Top,d,d,180,90);path.AddArc(box.Right-d,box.Top,d,d,270,90);
                path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);path.AddArc(box.Left,box.Bottom-d,d,d,90,90);
                path.CloseFigure(); g.FillPath(brush,path);
            }
        }
        private void Print(Graphics g,string text,Rectangle rect,Color color,int size,bool bold,bool center)
        {
            if(rect.Width<6)return;
            using(var f=new Font("Microsoft YaHei UI",size*ScaleFactor,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,text,f,rect,color,TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
                    TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|
                    (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Paper);g.SmoothingMode=SmoothingMode.AntiAlias;
            int count=Model.Desks.Count;
            if(Model.Office)
            {
                var cols=new Color[count];var connected=new bool[count];
                for(int i=0;i<count;i++){cols[i]=Workspace.Palette[Model.Desks[i].ColorId];connected[i]=Model.Desks[i].Target!=null;}
                GraphicsState state=g.Save();
                var frame=new Rectangle(0,TopLine,Width,ArtHeight);
                g.SetClip(frame);
                StudioArt.Draw(g,frame,cols,hover>=0?hover:Active,connected);
                g.Restore(state);
            }
            for(int i=0;i<3;i++)for(int j=0;j<2;j++)
                Fill(g,Quiet,new Rectangle(U(11+j*4),U(12+i*5),U(2),U(2)));
            if(FindForm()!=null&&FindForm().Icon!=null)g.DrawIcon(FindForm().Icon,new Rectangle(U(25),U(7),U(21),U(21)));
            Print(g,"DeskRewind",new Rectangle(U(53),0,Tool(Office).Left-U(56),TopLine),Ink,14,true,false);
            foreach(int id in new[]{Office,Pairs,Menu,HideBar})
            {
                Rectangle box=Tool(id);
                bool selected=(id==Office&&Model.Office);
                if(hover==id||selected)Round(g,hover==id?Hot:Color.FromArgb(72,65,102),box,6);
                string name=id==Office?T("像素办公室","Pixel office"):id==Pairs?T("窗组  ▾","Pairs  ▾"):id==Menu?"•••":"—";
                Print(g,name,box,selected||hover==id?Ink:Quiet,id==HideBar||id==Menu?15:12,false,true);
            }
            for(int i=0;i<count;i++)
            {
                Desk d=Model.Desks[i];var b=Segment(i);
                Color accent=Workspace.Palette[d.ColorId];
                bool focus=i==Active;
                b.Y+=ArtHeight;b.Height-=ArtHeight;
                Fill(g,Mix(Paper,accent,i==hover?.23f:focus?.19f:.045f),b);
                Fill(g,accent,new Rectangle(b.Left,b.Top,b.Width,U(focus?5:3)));
                if(i>0)Fill(g,Paper,new Rectangle(b.Left,b.Top,1,b.Height));
                bool tight=b.Width<U(117);
                int x=b.Left+U(tight?6:11);
                int y=b.Top+U(13);
                var num=new Rectangle(x,y,U(22),U(22));
                Round(g,focus?accent:Mix(Paper,accent,.19f),num,6);
                Print(g,(i+1).ToString(),num,focus?Paper:accent,13,true,true);
                int side=num.Right+U(6);
                string title=d.Name!=""?d.Name:d.Target==null?T("绑定窗口","Bind"):Model.Label(i);
                Print(g,title,new Rectangle(side,y,b.Right-side-U(6),U(22)),Ink,14,true,false);
                int yy=b.Top+U(39);
                int xx=tight?x:side;
                var dot=new Rectangle(xx,yy+U(5),U(7),U(7));
                if(d.Target!=null)using(var brush=new SolidBrush(accent))g.FillEllipse(brush,dot);
                else using(var pen=new Pen(accent,Math.Max(1,ScaleFactor)))g.DrawEllipse(pen,dot);
                string status=Model.Role(i)+(d.Expired?T(" · 已失效"," · lost"):d.Target==null?T(" · 未绑定"," · free"):d.Bookmark!=""?T(" · 书签"," · note"):focus?T(" · 当前"," · active"):"");
                if(d.Pending!=null)
                {
                    status=d.Pending.Caption(Model);
                    Round(g,accent,new Rectangle(b.Right-U(14),b.Top+U(8),U(8),U(8)),4);
                }
                else if(d.ThreadId!=Guid.Empty)status=Model.Role(i)+T(" · 提醒"," · alerts");
                Print(g,status,new Rectangle(xx+U(12),yy,b.Right-xx-U(17),U(17)),Quiet,11,false,false);
            }
            if(Foot>0)
            {
                string m=Message!=""?Message:Model.Shortcuts?
                   T("在目标窗口按 Ctrl + Alt + Shift + 数字绑定，按 Ctrl + Alt + 数字切换。右键编辑。","Bind with Ctrl+Alt+Shift+number. Switch with Ctrl+Alt+number. Right-click a slot to edit."):
                   T("点空位绑定窗口，右键编辑短名和颜色。","Click a slot to bind. Right-click to edit.");
                Print(g,m,new Rectangle(U(9),Height-Foot,Width-U(18),Foot),Message!=""?Color.FromArgb(255,215,152):Quiet,12,false,true);
            }
            using(var stroke=new Pen(Color.FromArgb(70,73,88)))g.DrawRectangle(stroke,0,0,Width-1,Height-1);
        }

        internal string Hint(int i)
        {
            if(i==Office)return T("展开或收起工位","Show or hide the studio");
            if(i==HideBar)return T("隐藏到系统托盘","Hide to tray");
            if(i==Menu)return T("设置与退出","Settings and quit");
            if(i==Pairs)return T("保存或并排打开两个窗口","Save or tile two windows");
            if(i<0)return Message!=""?Message:T("拖动任务条","Drag to reposition");
            var d=Model.Desks[i];
            return (i+1)+"   "+Model.Label(i)+"   /   "+Model.Role(i)
                +(d.Target!=null?"   #"+d.Target.Handle.ToInt64().ToString("X"):"")
                +(d.Bookmark.Length>0?Environment.NewLine+d.Bookmark:"")
                +Environment.NewLine+T("右键编辑","Right-click to edit")+
                (Model.Shortcuts?"    Ctrl+Alt+"+(i+1):"");
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(pressed==Grip&&e.Button==MouseButtons.Left)
            {
                if(Math.Abs(e.X-down.X)+Math.Abs(e.Y-down.Y)>U(3))dragging=true;
                if(dragging&&Dragged!=null)Dragged(new Point(e.X-down.X,e.Y-down.Y));
                return;
            }
            int h=Hit(e.Location);if(h==hover)return;
            hover=h; Cursor=h==Grip?Cursors.SizeAll:Cursors.Hand;
            tip.SetToolTip(this,Hint(h));Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=None;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressed=Hit(e.Location);down=e.Location;dragging=false;tip.Hide(this);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int id=pressed;pressed=None;
            if(dragging){dragging=false;if(Dropped!=null)Dropped();return;}
            if(id!=None&&id==Hit(e.Location)&&Clicked!=null)Clicked(id,e.Button);
        }
    }
}
