using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DeskRewind
{
    // An opt-in, read-only tail of Codex desktop's own notification metadata.
    // This is not a Windows notification listener. There is no history import,
    // backing store, file watcher outside these date folders or message text.
    internal sealed class NoticeFeed : IDisposable
    {
        private const int IntervalMs = 1500;
        private const int BlockSize = 128 * 1024;
        private const int MaxLine = 4096;
        private const string Marker = " info [electron-message-handler] [desktop-notifications] show notification ";
        private static readonly string[] Formats = { "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", "yyyy-MM-dd'T'HH:mm:ss'Z'" };
        private readonly string root;
        private readonly Action<Guid, string, DateTime> onNotice;
        private readonly object gate = new object();
        private readonly Dictionary<string, DateTime> recent = new Dictionary<string, DateTime>();
        private Dictionary<string, Cursor> cursors = new Dictionary<string, Cursor>();
        private DateTime started;
        private Timer timer;
        private volatile bool disposed, available;

        // Save offsets only. If the writer stops partway through a line, the
        // next pass rereads that one unfinished line, not a stored text buffer.
        private sealed class Cursor
        {
            public long Offset, Seen;
            public bool Skip;
            public string FileName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileInfoNative
        {
            public uint Attributes, BirthLow, BirthHigh, AccessLow, AccessHigh, WriteLow, WriteHigh;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInfoNative info);

        public static string DefaultRoot
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Local\Codex\Logs");
            }
        }

        public bool Available { get { return !disposed && available; } }

        public NoticeFeed(string root, Action<Guid, string, DateTime> onNotice)
        {
            if (String.IsNullOrWhiteSpace(root)) throw new ArgumentException("Missing log directory.", "root");
            if (onNotice == null) throw new ArgumentNullException("onNotice");
            this.root = root;
            this.onNotice = onNotice;
        }

        public void Start()
        {
            lock (gate)
            {
                if (disposed || timer != null) return;
                DateTime now = DateTime.UtcNow;
                started = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
                // Establish the EOF boundary synchronously before Start returns.
                Scan(true);
                timer = new Timer(Poll, null, IntervalMs, IntervalMs);
            }
        }

        public void Dispose()
        {
            disposed = true;
            lock (gate)
            {
                if (timer != null) timer.Dispose();
                timer = null;
                cursors.Clear();
                recent.Clear();
            }
        }

        private void Poll(object unused)
        {
            if (disposed || !Monitor.TryEnter(gate)) return;
            try { if (!disposed) Scan(false); }
            catch (Exception) { available = false; }
            finally { Monitor.Exit(gate); }
        }

        private void Scan(bool baseline)
        {
            var next = new Dictionary<string, Cursor>();
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            DateTime utc = DateTime.UtcNow;
            foreach (DateTime date in new[] { utc, utc.ToLocalTime() })
                folders.Add(Path.Combine(root, date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)));
            foreach (string folder in folders)
            {
                if (disposed) return;
                try
                {
                    if (!Directory.Exists(folder) || IsLink(folder)) continue;
                    foreach (string path in Directory.EnumerateFiles(folder, "codex-desktop-*.log"))
                    {
                        if (disposed) return;
                        try
                        {
                            if (path.EndsWith(".log", StringComparison.OrdinalIgnoreCase) && !IsLink(path))
                                Tail(path, baseline, next);
                        }
                        catch (Exception) { } // Writer rotated, locked or removed this file.
                    }
                }
                catch (Exception) { } // Missing/inaccessible date folders are normal.
            }
            if (disposed) return;
            cursors = next;
            available = next.Count != 0;
            var expired = new List<string>();
            foreach (var pair in recent)
                if (utc - pair.Value > TimeSpan.FromSeconds(6)) expired.Add(pair.Key);
            foreach (string key in expired) recent.Remove(key);
        }

        private static bool IsLink(string path)
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }

        private void Tail(string path, bool baseline, Dictionary<string, Cursor> next)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan))
            {
                // Identity follows a log across renames. A replacement with
                // the same pathname starts with its own cursor.
                FileInfoNative info;
                if (!GetFileInformationByHandle(file.SafeFileHandle, out info)) return;
                string key = String.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}:{3}:{4}",
                    info.Volume, info.IndexHigh, info.IndexLow, info.BirthHigh, info.BirthLow);
                if (next.ContainsKey(key)) return;
                long size = file.Length;
                Cursor c;
                bool known = cursors.TryGetValue(key, out c);
                if (!known || size < c.Seen)
                {
                    c = new Cursor();
                    // If a file was already there but not readable on opt-in,
                    // resume at EOF too. NTFS can preserve an old birth time
                    // for an immediately replaced file (file system tunneling).
                    // An already tracked name with a new ID is a rotation.
                    long birth = ((long)info.BirthHigh << 32) | info.BirthLow;
                    bool wasHere = false;
                    if (!baseline && !known && birth < started.ToFileTimeUtc())
                    {
                        wasHere = true;
                        foreach (Cursor old in cursors.Values)
                            if (String.Equals(old.FileName, path, StringComparison.OrdinalIgnoreCase))
                            {
                                wasHere = false;
                                break;
                            }
                    }
                    if (baseline || wasHere) c.Offset = c.Seen = size;
                }
                if (c.FileName != path)
                    c = new Cursor { FileName = path, Offset = c.Offset, Seen = c.Seen, Skip = c.Skip };
                next[key] = c;
                if (size <= c.Seen) return;

                long start = c.Offset;
                if (size - start > BlockSize)
                {
                    // Bound a burst of unrelated logs and drop a cut line.
                    start = size - BlockSize;
                    c.Skip = true;
                }
                file.Position = start;
                byte[] data = new byte[(int)(size - start)];
                try
                {
                    int count = file.Read(data, 0, data.Length);
                    int line = 0;
                    for (int i = 0; i < count && !disposed; ++i)
                    {
                        if (data[i] != 10) continue;
                        if (!c.Skip && i - line <= MaxLine) Parse(data, line, i);
                        c.Skip = false;
                        line = i + 1;
                    }
                    c.Seen = start + count;
                    if (count - line > MaxLine) c.Skip = true;
                    c.Offset = c.Skip ? c.Seen : start + line;
                }
                finally { Array.Clear(data, 0, data.Length); }
            }
        }

        private static bool Match(byte[] data, int pos, int end, string s)
        {
            if (pos + s.Length > end) return false;
            for (int i = 0; i < s.Length; i++)
                if (data[pos + i] != s[i]) return false;
            return true;
        }

        private void Parse(byte[] data, int begin, int end)
        {
            if (end > begin && data[end - 1] == 13) --end;
            if (Match(data, begin, end, "\u00ef\u00bb\u00bf")) begin += 3;
            int pos = begin + 19;
            while (pos < end && pos - begin < 28 && data[pos] != 'Z') ++pos;
            if (pos >= end || data[pos] != 'Z' || !Match(data, pos + 1, end, Marker)) return;
            DateTime stamp;
            if (!DateTime.TryParseExact(Encoding.ASCII.GetString(data, begin, pos + 1 - begin), Formats,
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out stamp) || stamp < started) return;

            // Decode only the timestamp and the exact GUID token. Never
            // convert other log entries or arbitrary payloads into strings.
            pos += 1 + Marker.Length;
            const string idKey = "conversationId=";
            Guid id = Guid.Empty;
            string kind = null;
            while (pos < end)
            {
                while (pos < end && data[pos] == 32) ++pos;
                int from = pos;
                while (pos < end && data[pos] != 32)
                {
                    if (data[pos] == 34 || data[pos] == 39) return;
                    ++pos;
                }
                if (Match(data, from, pos, idKey))
                {
                    if (id != Guid.Empty || pos - from != idKey.Length + 36 ||
                        !Guid.TryParseExact(Encoding.ASCII.GetString(data, from + idKey.Length, 36), "D", out id)
                        || id == Guid.Empty) return;
                }
                else if (Match(data, from, pos, "kind="))
                {
                    if (kind != null) return;
                    if (pos - from == 13 && Match(data, from, pos, "kind=question")) kind = "question";
                    else if (pos - from == 18 && Match(data, from, pos, "kind=turn-complete")) kind = "turn-complete";
                    else return;
                }
                if (kind != null && id != Guid.Empty) break;
            }
            if (kind == null || id == Guid.Empty || disposed) return;
            string key = id.ToString("N") + kind;
            DateTime now = DateTime.UtcNow;
            DateTime last;
            if (recent.TryGetValue(key, out last) && (now - last).TotalMilliseconds < 3000) return;
            if (recent.Count >= 512) recent.Clear();
            recent[key] = now;
            try { onNotice(id, kind, stamp); }
            catch (Exception) { } // A UI being closed should not terminate the process.
        }
    }
}
