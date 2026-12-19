// Build with client/Pipe.cs as a Windows executable and pass --test.
// All subprocesses are this same fixture. No CLI discovery, Codex, or log files.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Message = System.Collections.Generic.Dictionary<string, object>;

namespace DeskRewind
{
    internal static class PipeTests
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private const string SyntheticSecret = "private-fixture-payload";
        private const string Prompt = "图形测试 \U0001F31F\r\nSecond line";

        private static void Emit(TextWriter output, object value)
        {
            output.WriteLine(Json.Serialize(value));
        }

        private static int Serve()
        {
            object held = null, late = null;
            bool notified = false, replied = false, rejected = false;
            using (var input = new StreamReader(Console.OpenStandardInput(), Utf8))
            using (var output = new StreamWriter(Console.OpenStandardOutput(), Utf8) { AutoFlush = true })
            {
                string line;
                while ((line = input.ReadLine()) != null)
                {
                    var request = (Message)Json.DeserializeObject(line);
                    object id;
                    request.TryGetValue("id", out id);
                    if (request.ContainsKey("result"))
                    {
                        replied = Object.Equals(held, id) && (bool)((Message)request["result"])["ok"];
                        continue;
                    }
                    if (request.ContainsKey("error"))
                    {
                        rejected = "server-id".Equals(id) && (int)((Message)request["error"])["code"] == -32601;
                        continue;
                    }
                    switch ((string)request["method"])
                    {
                        case "notify":
                            notified = !request.ContainsKey("id");
                            Emit(output, new { method = "ping" });
                            break;
                        case "first":
                            // A server request can have the same id as an outstanding call.
                            held = id;
                            Emit(output, new { method = "approve", id });
                            Emit(output, new { method = "unsupported", id = "server-id" });
                            break;
                        case "second":
                            // Exceed the OS pipe buffer. An unserviced stderr would hang here.
                            using (var errors = Console.OpenStandardError())
                                errors.Write(new byte[200000], 0, 200000);
                            Emit(output, new { id, result = request["params"] });
                            Emit(output, new { id = held, result = new { first = true } });
                            break;
                        case "inspect":
                            Emit(output, new { id, result = new { notified, replied, rejected } });
                            break;
                        case "fail":
                            Emit(output, new { id, error = new { code = -32601, message = SyntheticSecret } });
                            break;
                        case "defer":
                            late = id;
                            break;
                        case "echo":
                            // The parent issues echo only once defer has already timed out.
                            if (late != null)
                            {
                                Emit(output, new { id = late, result = new { stale = true } });
                                late = null;
                            }
                            Emit(output, new { id, result = request["params"] });
                            break;
                        case "close":
                            return 0;
                        case "invalid":
                            output.WriteLine("{broken");
                            break;
                        case "stall":
                            using (var self = Process.GetCurrentProcess())
                                Emit(output, new { id, result = new { pid = self.Id } });
                            Thread.Sleep(20000);
                            return 1;
                        default:
                            return 2;
                    }
                }
            }
            return 0;
        }

        private static void Check(bool condition, string check)
        {
            if (!condition) throw new InvalidOperationException(check);
        }

        private static async Task Verify(string exe)
        {
            string cwd = Path.GetDirectoryName(exe);
            bool ping = false;
            using (var disconnected = new ManualResetEventSlim())
            using (var pipe = new Pipe(exe, cwd))
            {
                pipe.Incoming += delegate(Message message)
                {
                    switch ((string)message["method"])
                    {
                        case "approve": pipe.Reply(message["id"], new { ok = true }); break;
                        case "unsupported": pipe.Reject(message["id"], "Unsupported."); break;
                        case "ping": ping = true; break;
                    }
                };
                pipe.Disconnected += delegate { disconnected.Set(); };
                pipe.Start();
                pipe.Send("notify", new { });
                var first = pipe.Call("first", new { });
                var second = await pipe.Call("second", new { text = Prompt });
                Check(ping && Prompt.Equals(second["text"]), "ordered notification and UTF-8");
                Check((bool)(await first)["first"], "out-of-order responses");
                var seen = await pipe.Call("inspect", null);
                Check((bool)seen["notified"] && (bool)seen["replied"] && (bool)seen["rejected"], "request IDs");

                try
                {
                    await pipe.Call("fail", null);
                    Check(false, "missing RPC exception");
                }
                catch (RpcFault error)
                {
                    Check(error.Code == -32601 && !error.ToString().Contains(SyntheticSecret), "RPC redaction");
                }
                try
                {
                    await pipe.Call("defer", null, 80);
                    Check(false, "missing timeout");
                }
                catch (TimeoutException) { }
                var calls = new Task<Message>[50];
                Parallel.For(0, calls.Length, i => calls[i] = pipe.Call("echo", new { index = i }));
                await Task.WhenAll(calls);
                for (int i = 0; i < calls.Length; ++i)
                    Check((int)calls[i].Result["index"] == i, "concurrent response routing");

                try
                {
                    await pipe.Call("close", null);
                    Check(false, "pending call should fail on EOF");
                }
                catch (IOException) { }
                Check(disconnected.Wait(3000), "disconnect event");
            }

            using (var pipe = new Pipe(exe, cwd))
            {
                pipe.Start();
                try
                {
                    await pipe.Call("invalid", null);
                    Check(false, "malformed response");
                }
                catch (IOException) { }
            }

            using (var pipe = new Pipe(exe, cwd))
            {
                pipe.Start();
                var result = await pipe.Call("stall", null);
                // Observe the fixture only. The transport is responsible for closing it.
                using (var child = Process.GetProcessById((int)result["pid"]))
                {
                    var watch = Stopwatch.StartNew();
                    pipe.Dispose();
                    Check(watch.ElapsedMilliseconds < 1000, "non-blocking disposal");
                    Check(child.WaitForExit(6000), "fixture ignoring EOF must exit");
                }
            }
        }

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 3 && args[0] == "app-server" && args[1] == "--listen" && args[2] == "stdio://")
                    return Serve();
                if (args.Length != 1 || args[0] != "--test") return 2;
                Verify(typeof(PipeTests).Assembly.Location).GetAwaiter().GetResult();
                Console.WriteLine("PASS synthetic stdio RPC, UTF-8, approvals, redaction, 50 concurrent calls and cleanup.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("Pipe test failed: " + error.GetType().Name + " " + error.Message);
                return 1;
            }
        }
    }
}
