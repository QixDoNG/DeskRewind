using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace DeskRewind
{
    // Only deliberately entered metadata crosses the process boundary.
    public sealed class Desk
    {
        public string Name = "";
        public string Mode = "Codex";
        public int ColorId;
        public string Bookmark = "";
        [XmlIgnore] internal WindowRef Target;
        [XmlIgnore] internal bool Expired;
        [XmlIgnore] internal Guid ThreadId;
        [XmlIgnore] internal DateTime LinkedAt;
        [XmlIgnore] internal AlertTicket Pending;
        internal void Link(Guid id) { Pending=null; ThreadId=id; LinkedAt=DateTime.UtcNow; }
        internal void ClearRoute() { ThreadId=Guid.Empty; Pending=null; LinkedAt=DateTime.MinValue; }
    }

    public sealed class Pair
    {
        public string Name = "";
        public int Left, Right;
    }

    public sealed class Workspace
    {
        public const int Max = 9;
        public bool English;
        public bool Office;
        public bool Shortcuts = true;
        public bool HasPosition;
        public int X, Y;
        public List<Desk> Desks = new List<Desk>();
        public List<Pair> Pairs = new List<Pair>();
        public static readonly Color[] Palette = {
            Color.FromArgb(165,144,255), Color.FromArgb(255,158,92), Color.FromArgb(80,211,185),
            Color.FromArgb(246,139,183), Color.FromArgb(107,178,255), Color.FromArgb(239,207,101),
            Color.FromArgb(177,217,110), Color.FromArgb(246,112,110), Color.FromArgb(153,190,209)
        };
        public static readonly string[] Modes = { "Chat", "Codex", "Preview", "Other" };

        public string T(string zh, string en) { return English ? en : zh; }
        public string Label(int i)
        {
            return Desks[i].Name.Length > 0 ? Desks[i].Name : T("窗口 ", "Window ") + (i + 1);
        }
        public string ModeText(int idx)
        {
            return idx == 2 ? T("预览", "Preview") : idx == 3 ? T("其他", "Other") : Modes[idx];
        }
        public string Role(int i) { return ModeText(Array.IndexOf(Modes, Desks[i].Mode)); }

        public static Workspace New()
        {
            var model = new Workspace();
            for (int i = 0; i < 5; i++) model.Add();
            return model;
        }
        public void Add()
        {
            if (Desks.Count >= Max) throw new InvalidOperationException("Nine slots maximum.");
            int i = Desks.Count;
            Desks.Add(new Desk { Mode = i == 0 || i == 3 ? "Chat" : "Codex", ColorId = i });
        }
        public void Remove(int i)
        {
            if (Desks.Count == 1) throw new InvalidOperationException();
            Desks.RemoveAt(i);
            Pairs.RemoveAll(p => p.Left == i || p.Right == i);
            foreach (var p in Pairs) { if (p.Left > i) p.Left--; if (p.Right > i) p.Right--; }
        }
        public void Swap(int a, int b)
        {
            var d = Desks[a]; Desks[a] = Desks[b]; Desks[b] = d;
            foreach (var p in Pairs)
            {
                p.Left = p.Left == a ? b : p.Left == b ? a : p.Left;
                p.Right = p.Right == a ? b : p.Right == b ? a : p.Right;
            }
        }
        internal bool Refresh(Func<WindowRef,bool> alive)
        {
            bool changed = false;
            foreach (var d in Desks)
                if (d.Target != null && !alive(d.Target)) { d.Expired = true; d.Target = null; d.ClearRoute(); changed = true; }
            return changed;
        }
        public int Find(IntPtr handle)
        {
            return Desks.FindIndex(d => d.Target != null && d.Target.Handle == handle);
        }
        internal bool CanBind(int i, WindowRef target)
        {
            if (target == null) return true;
            int existing = Find(target.Handle);
            return target.Handle != IntPtr.Zero && (existing == -1 || existing == i);
        }
        internal void Bind(int i, WindowRef target)
        {
            if (!CanBind(i, target)) throw new InvalidOperationException("Window already bound");
            if (!Object.ReferenceEquals(Desks[i].Target,target)) Desks[i].ClearRoute();
            Desks[i].Target = target; Desks[i].Expired = false;
        }
        public void SavePair(int left, int right, string name)
        {
            if (left < 0 || right < 0 || left == right || left >= Desks.Count || right >= Desks.Count)
                throw new ArgumentException("Choose two different slots.");
            var pair = Pairs.Find(p => p.Left == left && p.Right == right);
            if (pair == null) { pair = new Pair { Left = left, Right = right }; Pairs.Add(pair); }
            pair.Name = name.Trim();
        }
        internal void Validate()
        {
            if (Desks == null || Desks.Count == 0 || Desks.Count > Max || Pairs == null || Pairs.Count > Max * (Max - 1))
                throw new InvalidDataException();
            foreach (var d in Desks)
                if (d == null || d.Name == null || d.Name.Length > 36 || d.Bookmark == null || d.Bookmark.Length > 240 ||
                    d.ColorId < 0 || d.ColorId >= Palette.Length || Array.IndexOf(Modes,d.Mode)<0)
                    throw new InvalidDataException();
            foreach (var p in Pairs)
                if (p == null || p.Left == p.Right || p.Left < 0 || p.Right < 0 || p.Left >= Desks.Count ||
                    p.Right >= Desks.Count || p.Name == null || p.Name.Length > 36) throw new InvalidDataException();
        }
    }

    internal static class LocalStore
    {
        internal static readonly string FileName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskRewind", "workspace.xml");
        private static readonly XmlSerializer Codec = new XmlSerializer(typeof(Workspace));

        internal static Workspace Read(string path)
        {
            if (!File.Exists(path)) return Workspace.New();
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 131072 };
            using (var input = XmlReader.Create(path,settings))
            {
                var state = (Workspace)Codec.Deserialize(input);
                state.Validate();
                return state;
            }
        }
        internal static void Write(string path, Workspace data)
        {
            data.Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var f = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    Codec.Serialize(f,data);
                    f.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
