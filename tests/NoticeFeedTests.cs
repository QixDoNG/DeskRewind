using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace DeskRewind
{
    internal static class NoticeFeedTests
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private const string Prefix = " info [electron-message-handler] [desktop-notifications] show notification ";

        private static string Line(string fields)
        {
            return DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)
                + Prefix + fields + " rendererWebContentsId=1\r\n";
        }

        private static void Check(bool test, string failure)
        {
            if (!test) throw new InvalidOperationException("NoticeFeed: " + failure);
        }

        public static void Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "DeskRewind-notices-" + Guid.NewGuid().ToString("N"));
            string day = Path.Combine(root, DateTime.UtcNow.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture));
            string log = Path.Combine(day, "codex-desktop-synthetic.log");
            string rotated = Path.Combine(day, "codex-desktop-synthetic-older.log");
            string other = Path.Combine(day, "unrelated.log");
            string first = "00000001-0000-0000-0000-000000000001";
            string second = "00000002-0000-0000-0000-000000000002";
            string third = "00000003-0000-0000-0000-000000000003";
            string old = "00000004-0000-0000-0000-000000000004";
            int caller = Thread.CurrentThread.ManagedThreadId;
            var seen = new List<string>();
            bool sameThread = false;
            var feed = new NoticeFeed(root, delegate(Guid id, string kind, DateTime stamp)
            {
                if(stamp.Kind!=DateTimeKind.Utc || stamp>DateTime.UtcNow) return;
                lock (seen)
                {
                    if (Thread.CurrentThread.ManagedThreadId == caller) sameThread = true;
                    seen.Add(id.ToString("D") + " " + kind);
                    Monitor.PulseAll(seen);
                }
            });
            Directory.CreateDirectory(day);
            try
            {
                string history = Line("conversationId=" + old + " kind=question");
                File.WriteAllText(log, history, Utf8);
                Check(!feed.Available, "enabled before Start");
                feed.Start();
                feed.Start();
                Check(feed.Available, "readable synthetic log missed");
                string question = Line("conversationId=" + first + " kind=question");
                string completion = Line("kind=turn-complete conversationId=" + second);
                string invalidId = Line("conversationId=not-a-guid kind=question");
                string noise = Line("conversationId=" + third + " kind=question");
                File.WriteAllText(other, noise, Utf8);
                int cut = completion.IndexOf(second, StringComparison.Ordinal) + 12;
                File.AppendAllText(log,
                    Line("kind=question") + invalidId +
                    Line("conversationId=" + Guid.Empty.ToString() + " kind=question") +
                    Line("conversationId=" + third + " kind=unsupported") +
                    noise.Replace("[desktop-notifications]", "[different]") +
                    "unrelated payload " + noise + question + question +
                    completion.Substring(0, cut), Utf8);
                lock (seen)
                {
                    if (seen.Count == 0) Monitor.Wait(seen, 6000);
                    Check(seen.Count == 1 && seen[0] == first + " question", "initial event, history, or noise");
                }
                File.AppendAllText(log, completion.Substring(cut), Utf8);
                lock (seen)
                {
                    if (seen.Count < 2) Monitor.Wait(seen, 6000);
                    Check(seen.Count == 2 && seen[1] == second + " turn-complete", "split or duplicate event");
                }
                File.Move(log, rotated);
                File.WriteAllText(log, Line("conversationId=" + third + " kind=question"), Utf8);
                lock (seen)
                {
                    if (seen.Count < 3) Monitor.Wait(seen, 6000);
                    Check(seen.Count == 3 && seen[2] == third + " question", "rotation missed or replayed");
                    Check(!sameThread, "callback ran on caller");
                }
                feed.Dispose();
                File.AppendAllText(log, Line("conversationId=" + first + " kind=turn-complete"), Utf8);
                feed.Start();
                Thread.Sleep(1650);
                lock (seen) Check(!feed.Available && seen.Count == 3, "callback after disposal");
            }
            finally
            {
                feed.Dispose();
                File.Delete(log);
                File.Delete(rotated);
                File.Delete(other);
                Directory.Delete(day);
                Directory.Delete(Path.GetDirectoryName(day));
                Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(day)));
                Directory.Delete(root);
            }
        }
    }
}
