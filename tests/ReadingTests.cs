using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskRewind
{
    // Run on an STA thread. No visible window, external viewer or Codex session.
    internal static class ReadingTests
    {
        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Transcript: " + message);
        }

        private static void Layout(Transcript view, int width, int height)
        {
            var size = new Size(width, height);
            // Let deferred row creation and text measurement settle off-screen.
            for (int i = 0; i < 3; i++)
            {
                view.Measure(size);
                view.Arrange(new Rect(size));
                view.UpdateLayout();
                view.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
            }
        }

        private static TextBox FindUser(DependencyObject node, string text)
        {
            var box = node as TextBox;
            if (box != null && box.Text == text) return box;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var hit = FindUser(VisualTreeHelper.GetChild(node, i), text);
                if (hit != null) return hit;
            }
            return null;
        }

        private static void CheckPosition(Transcript view, string text, double expected)
        {
            // Check the real WPF row position, independently of the anchor string.
            FrameworkElement row = FindUser(view, text);
            Require(row != null, "the selected message was not realized");
            while (!(VisualTreeHelper.GetParent(row) is Canvas))
            {
                row = VisualTreeHelper.GetParent(row) as FrameworkElement;
                Require(row != null, "message not in viewport");
            }
            double y = row.TranslatePoint(new Point(0, 0), view).Y;
            Require(Math.Abs(y - expected) < 0.5, "message drifted after layout");
        }

        private static IEnumerable<Button> Inlines(InlineCollection nodes)
        {
            foreach (Inline inline in nodes)
            {
                var box = inline as InlineUIContainer;
                if (box != null && box.Child is Button) yield return (Button)box.Child;
                var span = inline as Span;
                if (span != null) foreach (var child in Inlines(span.Inlines)) yield return child;
            }
        }

        private static IEnumerable<Button> Documents(DependencyObject node)
        {
            var rich = node as RichTextBox;
            if (rich != null)
            {
                Require(rich.IsReadOnly && rich.IsDocumentEnabled, "buttons in a read-only reply must be interactive");
                foreach (var p in rich.Document.Blocks.OfType<Paragraph>())
                    foreach (var b in Inlines(p.Inlines)) yield return b;
                yield break;
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                foreach (var b in Documents(VisualTreeHelper.GetChild(node, i))) yield return b;
        }

        private static void ClickAndWait(Button b, bool folder)
        {
            if (folder)
                ((MenuItem)b.ContextMenu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            else
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var timer = Stopwatch.StartNew();
            while (!b.IsEnabled && timer.ElapsedMilliseconds < 5000)
            {
                b.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
                System.Threading.Thread.Sleep(4);
            }
            Require(b.IsEnabled, "document action timed out");
        }

        internal static void CheckDocument(string full)
        {
            string path = full.Replace('\\','/');
            string citation = ":codex-file-citation{path=\"" + path + "\" purpose=\"output\"}";
            var view = new Transcript();
            var launches = new List<ProcessStartInfo>();
            view.DocumentLauncher = launches.Add;
            view.Prepend(new List<Tuple<string,string,string>> { Tuple.Create("past","assistant",citation) });
            Layout(view, 660, 440);
            var b = Documents(view).Single();
            Require(b.IsEnabled && (string)b.Tag == full && b.ActualWidth > 0 &&
                ((TextBlock)b.Content).Text.Contains(Path.GetFileName(full)), "history must show a clickable real name");
            Require(launches.Count == 0 && b.ContextMenu.Items.Count == 2, "render caused a launch or lost menu");
            ClickAndWait(b, false);
            Require(launches.Count == 1 && launches[0].UseShellExecute && launches[0].Verb == "open" &&
                launches[0].FileName == full && launches[0].Arguments == "", "one direct default-app request");
            ClickAndWait(b, true);
            Require(launches.Count == 2 && launches[1].FileName == Path.GetDirectoryName(full) + "\\", "open folder");

            view.SetText("past", citation.Substring(0, citation.Length - 1));
            Layout(view, 540, 420);
            Require(!Documents(view).Any(), "incomplete streaming reference");
            view.SetText("past", "报告  " + citation.Replace(" purpose=", "\r\n  purpose=") +
                "\n**[PDF](file:///" + path.Replace(" ", "%20") + ")**  [另一份](<" + path + ">)");
            Layout(view, 540, 520);
            var docs = Documents(view).ToArray();
            Require(docs.Length == 3 && docs.All(x => (string)x.Tag == full), "wrapped citation, bold and adjacent links");
            int after;string label;
            Require(FileReferences.At("[note] [PDF](C:/a.pdf)",0,out after,out label)==null,"never swallow preceding text");
            Require(FileReferences.At("::codex-file-citation{purpose=\"output\" path=\"" + path + "\"}",0,out after,out label)==full,"alternate citation order");
            view.SetText("past", "`" + citation + "` and ``" + citation + "``\n~~~\n" + citation + "\n~~~\n```text\n" +
                citation + "\n```\n[web](https://example.org/x.pdf) [share](//server/share/a.pdf) " +
                "[bad](C:/../x.pdf) [ads](C:/file.pdf:stream) [device](C:/nul.pdf)\n" +
                ":codex-file-citation{path=\"C:/a.pdf\" path=\"C:/b.pdf\"}");
            view.Append("user", "user", citation);
            view.Append("command", "tool", citation);
            Layout(view, 740, 1100);
            Require(!Documents(view).Any() && launches.Count == 2, "code, untrusted paths and non-replies stay inert");
            var script = Path.ChangeExtension(full, ".cmd");
            view.Append("other", "agent", "[safe.pdf](" + script + ")");
            Layout(view, 740, 1100);
            b = Documents(view).Single();
            Require(((TextBlock)b.Content).Text.Contains("文件夹") && ((TextBlock)b.Content).Text.EndsWith(".cmd"), "show actual file type");
            ClickAndWait(b, false);
            Require(launches.Count == 3 && launches[2].FileName == launches[1].FileName, "script only opens parent");
            Require(!FileReferences.CanOpen("test.exe") && !FileReferences.CanOpen("test.lnk"), "active file types");
        }

        internal static void Run()
        {
            string sample = Path.Combine(Path.GetTempPath(), "DeskRewind 手记 (2) " + Guid.NewGuid().ToString("N") + ".pdf");
            using (File.Create(sample)) {}
            try { CheckDocument(sample); }
            finally { File.Delete(sample); }
            Console.WriteLine("PASS file citations, history, streamed replies, Markdown, inert paths, clicks and folder fallback. Launches intercepted.");
            var view = new Transcript();
            for (int i = 0; i < 5000; i++)
            {
                string key = "m" + i;
                if (i % 2 == 0) view.Append(key, "user", "Question " + i);
                else view.Append(key, "assistant", "## Example\n**Bold** and `inline code`.");
            }
            Layout(view, 740, 610);
            Require(view.AtBottom && view.Anchor() == "end", "initial view did not follow the end");
            Require(FindUser(view, "Question 0") == null, "distant history was not virtualized");

            const string anchor = "v1|18.25|m200";
            view.Restore(anchor);
            Layout(view, 740, 610);
            Require(!view.AtBottom && view.Anchor() == anchor, "restore failed");
            CheckPosition(view, "Question 200", -18.25);

            view.SetText("m4999", "Changed answer");
            view.Append("m5000", "user", "Question 5000");
            view.Prepend(new List<Tuple<string,string,string>> {
                Tuple.Create("older", "user", "Older question"),
                Tuple.Create("m200", "user", "Duplicate from overlapping page")
            });
            Layout(view, 550, 340);
            Require(view.Anchor() == anchor && view.ContainsKey("older"), "prepend or resize lost the anchor");
            CheckPosition(view, "Question 200", -18.25);

            const string delayed = "v1|3.5|old|key";
            view.Restore(delayed);
            Layout(view, 550, 340);
            Require(Transcript.AnchorKey(view.Anchor()) == "old|key", "pending key changed");
            view.Prepend(new List<Tuple<string,string,string>> {
                Tuple.Create("old|key", "user", "Earlier page")
            });
            Layout(view, 550, 340);
            Require(!view.AtBottom && view.Anchor() == delayed, "deferred restore failed");
            CheckPosition(view, "Earlier page", -3.5);

            view.Bottom();
            Layout(view, 550, 340);
            Require(view.AtBottom && FindUser(view, "Question 5000") != null, "last message missing");
            view.Restore("v1|NaN|broken");
            Layout(view, 550, 340);
            Require(view.Anchor() == "end", "invalid state did not safely reset");
        }
    }
}
