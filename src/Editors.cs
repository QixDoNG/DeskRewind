using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DeskRewind
{
    internal abstract class Editor : Form
    {
        protected readonly Workspace Model;
        protected static readonly Color Ink = Color.FromArgb(33,36,48);
        protected static readonly Color Stone = Color.FromArgb(82,89,107);
        protected string T(string cn, string en) { return Model.T(cn,en); }

        protected Editor(Workspace model, string title, int height)
        {
            Model = model;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96,96); AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI",9f);
            BackColor = Color.White; ForeColor = Ink;
            Text = "DeskRewind     /     " + title;
            ShowInTaskbar = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false; TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(466,height);
        }
        protected TControl Put<TControl>(TControl control, int x, int y, int w, int h) where TControl : Control
        {
            control.Bounds = new Rectangle(x,y,w,h);
            Controls.Add(control); return control;
        }
        protected Label Caption(string text, int x, int y, int w, int h)
        {
            return Put(new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false, ForeColor = Stone },x,y,w,h);
        }
        protected TextBox Field(string text,int x,int y,int w,int limit)
        {
            return Put(new TextBox { Text=text, MaxLength=limit, BorderStyle=BorderStyle.FixedSingle },x,y,w,28);
        }
        protected ComboBox Pick(int x,int y,int w)
        {
            return Put(new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, FlatStyle=FlatStyle.Standard,MaxDropDownItems=9 },x,y,w,29);
        }
        protected void Buttons(int y, Action confirm)
        {
            var no = Put(new Button { Text=T("取消","Cancel"), DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat, BackColor=Color.White },238,y,90,35);
            no.FlatAppearance.BorderColor = Color.Gainsboro;
            var yes = Put(new Button { Text=T("保存","Save"), BackColor=Ink,ForeColor=Color.White, FlatStyle=FlatStyle.Flat },338,y,102,35);
            AcceptButton=yes; CancelButton=no;
            yes.Click += delegate { confirm(); };
            ResumeLayout(true);
        }
        protected void Warn(string msg)
        {
            MessageBox.Show(this,msg,"DeskRewind",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }

    internal sealed class DeskEditor : Editor
    {
        private readonly int index;
        private readonly TextBox alias,mark;
        private readonly ComboBox mode,windows;
        private readonly List<WindowRef> choices = new List<WindowRef>();
        private readonly List<Button> chips = new List<Button>();
        private int color;
        public DeskEditor(Workspace model,int slot,WindowRef capture,List<WindowRef> list)
            : base(model,model.T("工位 ","Slot ") + (slot+1),445)
        {
            index=slot;
            var item=model.Desks[index];
            Caption(T("绑定已打开的窗口","Bind an open window"),24,13,415,24);
            windows=Pick(24,40,418);
            choices.Add(null); windows.Items.Add(T("暂不绑定 · 只保存标签","Unbound · keep label only"));
            int selected=0;
            var preferred=capture ?? item.Target;
            if(preferred!=null) list.Insert(0,preferred);
            var seen = new HashSet<IntPtr>();
            foreach(var w in list)
            {
                if(!seen.Add(w.Handle)) continue;
                string app=w.App??"";
                string name=(w.Title??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
                string prefix=(w==capture?T("刚刚选中","Captured"):w==item.Target?T("已绑定","Bound"):app);
                choices.Add(w);
                windows.Items.Add(prefix + "   ·   #" + w.Handle.ToInt64().ToString("X") + "   ·   " + name);
                if(w==preferred) selected=choices.Count-1;
            }
            windows.SelectedIndex=selected;
            Caption(T("窗口同名？切到目标窗口按 Ctrl + Alt + Shift + ","Same title? In the target window press Ctrl + Alt + Shift + ")+(index+1),24,68,422,26);
            Caption(T("任务条短名","Short name"),24,107,241,20);
            Caption(T("窗口类型","Window type"),311,107,130,20);
            alias=Field(item.Name,24,132,271,36);
            mode=Pick(311,131,131);
            for(int n=0;n<Workspace.Modes.Length;n++) mode.Items.Add(model.ModeText(n));
            mode.SelectedIndex=Array.IndexOf(Workspace.Modes,item.Mode);
            Caption(T("标记颜色","Label color"),24,171,390,22);
            string[] paletteNames=model.English?new[]{"Violet","Amber","Mint","Pink","Sky","Gold","Lime","Coral","Slate"}:
                new[]{"紫","橙","薄荷","粉","天蓝","金","青绿","珊瑚","灰蓝"};
            for(int i=0;i<Workspace.Palette.Length;i++)
            {
                int n=i;
                var b=Put(new Button { AccessibleName=paletteNames[n],FlatStyle=FlatStyle.Flat,
                    BackColor=Workspace.Palette[n],UseVisualStyleBackColor=false },24+i*47,198,39,30);
                chips.Add(b); b.Click+=delegate{ Choose(n); };
            }
            Choose(item.ColorId);
            Caption(T("阅读书签 · 自己写下停在哪张图或哪句话（可选）","Reading note · image, revision or text to return to (optional)"),24,245,422,21);
            mark=Put(new TextBox {Text=item.Bookmark,Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=240},24,270,418,58);
            Caption(T("短名、类型、颜色和书签仅保存在本机。窗口标题不会写入文件。","Labels and notes stay on this PC. Window titles are never saved."),24,335,419,38);
            Shown+=delegate{alias.Focus();alias.SelectAll();};
            Buttons(390,ApplySelection);
        }
        private void Choose(int n)
        {
            color=n;
            for(int i=0;i<chips.Count;i++)
            {
                chips[i].Text = i==n ? "✔" : "";
                chips[i].FlatAppearance.BorderSize=i==n?2:0;
                chips[i].FlatAppearance.BorderColor=Ink;
            }
        }
        private void ApplySelection()
        {
            WindowRef target=choices[windows.SelectedIndex];
            Model.Refresh(WindowBridge.KeepBinding);
            if(target!=null&&!WindowBridge.IsAlive(target))
            { Warn(T("窗口已经关闭。请重新选择。","This window has closed. Choose another."));return; }
            if(!Model.CanBind(index,target))
            { Warn(T("窗口已绑定到工位 ","Window already assigned to slot ")+(Model.Find(target.Handle)+1)); return; }
            var d=Model.Desks[index];
            d.Name=alias.Text.Trim(); d.Mode=Workspace.Modes[mode.SelectedIndex];
            d.ColorId=color; d.Bookmark=mark.Text.Trim();
            Model.Bind(index,target);
            DialogResult=DialogResult.OK;
        }
    }

    internal sealed class PairEditor : Editor
    {
        private readonly ComboBox left,right;
        private readonly TextBox title;
        public PairEditor(Workspace m) : base(m,m.T("保存窗组","Save a pair"),292)
        {
            Caption(T("左侧窗口","Left"),24,18,190,22);
            Caption(T("右侧窗口","Right"),244,18,190,22);
            left=Pick(24,44,199);right=Pick(244,44,199);
            for(int i=0;i<m.Desks.Count;i++)
            {
                string name=(i+1)+"  ·  "+m.Role(i)+"  /  "+m.Label(i);
                left.Items.Add(name);right.Items.Add(name);
            }
            int a=m.Desks.FindIndex(d=>d.Mode=="Chat"&&d.Target!=null);
            left.SelectedIndex=a<0?0:a;
            int b=m.Desks.FindIndex(d=>d.Mode=="Codex"&&d.Target!=null);
            right.SelectedIndex=b<0||b==left.SelectedIndex?(left.SelectedIndex==0?1:0):b;
            Caption(T("窗组名（可选）","Pair name (optional)"),24,91,300,22);
            title=Field("",24,117,419,36);
            Caption(T("选择同一对工位可更新组名。在「窗组」里点选后，两个窗口才会并排显示。","Save the same pair to rename it. Select a saved pair in Pairs to place its windows side by side."),24,158,414,57);
            Buttons(236,delegate{
                if(left.SelectedIndex==right.SelectedIndex){Warn(T("请选择不同的工位。","Select different slots."));return;}
                m.SavePair(left.SelectedIndex,right.SelectedIndex,title.Text);
                DialogResult=DialogResult.OK;
            });
        }
    }
}
