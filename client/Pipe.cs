using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DeskRewind
{
    // Never surface server message/data or stderr. They can contain user content.
    internal sealed class RpcFault : Exception
    {
        internal readonly int Code;
        internal RpcFault(int code)
            : base("Codex RPC error " + code.ToString(CultureInfo.InvariantCulture))
        {
            Code = code;
        }
    }

    // One private app-server process, one reader and one ordered writer.
    // The caller performs initialize/initialized and marshals events onto the UI.
    internal sealed class Pipe : IDisposable
    {
        private const int MaxChars = 64 * 1024 * 1024;
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private readonly string executable, cwd;
        private readonly Action<ProcessStartInfo> prepare;
        private readonly object gate = new object();
        private readonly Dictionary<int, Pending> pending = new Dictionary<int, Pending>();
        private readonly BlockingCollection<Frame> queue = new BlockingCollection<Frame>(256);
        private Process child;
        private int nextId;
        private bool stopped;
        internal event Action<Dictionary<string, object>> Incoming;
        internal event Action Disconnected;

        private sealed class Pending
        {
            internal readonly TaskCompletionSource<Dictionary<string, object>> Promise =
                new TaskCompletionSource<Dictionary<string, object>>(TaskCreationOptions.RunContinuationsAsynchronously);
            internal Timer Deadline;
        }

        private sealed class Frame
        {
            internal int Id;
            internal string Line;
        }

        internal Pipe(string executable, string cwd,Action<ProcessStartInfo> prepare=null)
        {
            if (!Absolute(executable) || !File.Exists(executable)) throw new FileNotFoundException("Codex CLI unavailable.");
            if (!Absolute(cwd) || !Directory.Exists(cwd)) throw new DirectoryNotFoundException("Working directory unavailable.");
            this.executable = Path.GetFullPath(executable);
            this.cwd = Path.GetFullPath(cwd);
            this.prepare = prepare;
        }

        private static bool Absolute(string path)
        {
            return !String.IsNullOrEmpty(path) && path.Length >= 3 && Char.IsLetter(path[0])
                && path[1] == ':' && (path[2] == '\\' || path[2] == '/');
        }

        internal static string FindExecutable()
        {
            // Explorer need not inherit the PATH of the desktop app.
            string bundled=RegisteredDesktop()??StoreOnPath();
            if(bundled!=null)return bundled;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (Absolute(local))
            {
                string direct = Path.Combine(local, @"Programs\OpenAI\Codex\bin\codex.exe");
                if (File.Exists(direct)) return direct;
            }
            return null;
        }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        private static extern int GetPackagesByPackageFamily(string family,ref uint count,
            [Out] IntPtr[] names,ref uint length,IntPtr buffer);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        private static extern int GetPackagePathByFullName(string name,ref uint length,StringBuilder buffer);

        private static string RegisteredDesktop()
        {
            const string family="OpenAI.Codex_2p2nqsd0c76g0";
            const int insufficientBuffer=122;
            IntPtr buffer=IntPtr.Zero;
            try{
                uint count=0,size=0;
                if(GetPackagesByPackageFamily(family,ref count,null,ref size,IntPtr.Zero)!=insufficientBuffer
                    ||count==0||count>64||size==0||size>65536)return null;
                var names=new IntPtr[count];
                buffer=Marshal.AllocHGlobal((int)size*2);
                if(GetPackagesByPackageFamily(family,ref count,names,ref size,buffer)!=0)return null;
                Version best=null;
                string choice=null;
                for(int i=0;i<count;i++){
                    if(names[i]==IntPtr.Zero)continue;
                    string full=Marshal.PtrToStringUni(names[i]);
                    string[] parts=full.Split('_');
                    Version version;
                    if(parts.Length!=5||!Version.TryParse(parts[1],out version)||(best!=null&&version<=best))continue;
                    uint chars=0;
                    if(GetPackagePathByFullName(full,ref chars,null)!=insufficientBuffer||chars==0||chars>32768)continue;
                    var root=new StringBuilder((int)chars);
                    if(GetPackagePathByFullName(full,ref chars,root)!=0||!Absolute(root.ToString()))continue;
                    string file=Path.Combine(root.ToString(),@"app\resources\codex.exe");
                    if(File.Exists(file)){choice=file;best=version;}
                }
                return choice;
            }catch(EntryPointNotFoundException){return null;}
            catch(ArgumentException){return null;}
            catch(IOException){return null;}
            finally{if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);}
        }

        private static string StoreOnPath()
        {
            // Never search the working directory or execute shell shims from a project.
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!Absolute(programs)) return null;
            string store = Path.Combine(programs, "WindowsApps");
            foreach (string raw in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                string dir = raw.Trim().Trim('"');
                if (!Absolute(dir)) continue;
                try
                {
                    var resources = new DirectoryInfo(dir);
                    var app = resources.Parent;
                    var package = app == null ? null : app.Parent;
                    if (package == null || package.Parent == null ||
                        !String.Equals(package.Parent.FullName, store, StringComparison.OrdinalIgnoreCase) ||
                        !package.Name.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) ||
                        !package.Name.EndsWith("__2p2nqsd0c76g0", StringComparison.OrdinalIgnoreCase) ||
                        !String.Equals(app.Name, "app", StringComparison.OrdinalIgnoreCase) ||
                        !String.Equals(resources.Name, "resources", StringComparison.OrdinalIgnoreCase)) continue;
                    string file = Path.Combine(resources.FullName, "codex.exe");
                    if (File.Exists(file)) return file;
                }
                catch (ArgumentException) { }
                catch (IOException) { }
                catch (NotSupportedException) { }
            }
            return null;
        }

        private static void Background(ThreadStart work)
        {
            new Thread(work) { IsBackground = true }.Start();
        }

        internal void Start()
        {
            lock (gate)
            {
                if (stopped || child != null) throw new InvalidOperationException("Pipe cannot be restarted.");
                var info = new ProcessStartInfo(executable, "app-server --listen stdio://")
                {
                    WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardInput = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Utf8, StandardErrorEncoding = Utf8
                };
                if(prepare!=null)prepare(info);
                try { child = Process.Start(info); }
                catch (Win32Exception) { throw new IOException("Cannot launch Codex."); }
                if (child == null) throw new IOException("Cannot launch Codex.");
                Background(DrainErrors);
                Background(WriteFrames);
                Background(ReadFrames);
            }
        }

        private static JavaScriptSerializer Codec()
        {
            return new JavaScriptSerializer { MaxJsonLength = MaxChars, RecursionLimit = 256 };
        }

        private void Enqueue(int id, object data)
        {
            string line;
            try { line = Codec().Serialize(data); }
            catch (Exception) { throw new IOException("Cannot encode RPC message."); }
            lock (gate)
            {
                if (stopped || child == null) throw new IOException("Codex disconnected.");
                if (!queue.TryAdd(new Frame { Id = id, Line = line })) throw new IOException("Codex queue is full.");
            }
        }

        internal Task<Dictionary<string, object>> Call(string method, object parameters, int timeoutMs = 30000)
        {
            if (timeoutMs < 1) throw new ArgumentOutOfRangeException("timeoutMs");
            int id = Interlocked.Increment(ref nextId);
            var item = new Pending();
            lock (gate)
            {
                if (stopped || child == null)
                {
                    item.Promise.SetException(new IOException("Codex disconnected."));
                    return item.Promise.Task;
                }
                pending.Add(id, item);
                item.Deadline = new Timer(delegate
                {
                    Pending expired = Take(id);
                    if (expired != null) expired.Promise.TrySetException(new TimeoutException("Codex request timed out."));
                }, null, timeoutMs, Timeout.Infinite);
            }
            try { Enqueue(id, new { id = id, method = method, @params = parameters }); }
            catch (IOException e)
            {
                if (Take(id) != null) item.Promise.TrySetException(e);
            }
            return item.Promise.Task;
        }

        internal void Send(string method, object parameters)
        {
            Enqueue(0, new { method = method, @params = parameters });
        }

        internal void Reply(object id, object result)
        {
            Enqueue(0, new { id = id, result = result });
        }

        internal void Reject(object id, string reason)
        {
            Enqueue(0, new { id = id, error = new { code = -32601, message = reason ?? "Unsupported request." } });
        }

        private Pending Take(int id)
        {
            lock (gate)
            {
                Pending item;
                if (!pending.TryGetValue(id, out item)) return null;
                pending.Remove(id);
                item.Deadline.Dispose();
                return item;
            }
        }

        private void Dispatch(Dictionary<string, object> message)
        {
            object rawId;
            message.TryGetValue("id", out rawId);
            if (message.ContainsKey("method"))
            {
                // Requests initiated by the server may reuse an outstanding client ID.
                var listener = Incoming;
                if (listener != null) listener(message);
                else if (rawId != null) Reject(rawId, "No request handler.");
                return;
            }
            if (!(rawId is int)) return;
            Pending item = Take((int)rawId);
            if (item == null) return; // Already timed out or disconnected.
            object value, code;
            if (message.TryGetValue("error", out value) && value != null)
            {
                var error = value as Dictionary<string, object>;
                int number = error != null && error.TryGetValue("code", out code) && code is int ? (int)code : -32603;
                item.Promise.TrySetException(new RpcFault(number));
            }
            else if (!message.TryGetValue("result", out value) || (value != null && !(value is Dictionary<string, object>)))
                item.Promise.TrySetException(new IOException("Invalid Codex response."));
            else item.Promise.TrySetResult((Dictionary<string, object>)value ?? new Dictionary<string, object>());
        }

        private void ReadFrames()
        {
            try
            {
                var codec = Codec();
                var output = child.StandardOutput;
                string line;
                while ((line = output.ReadLine()) != null)
                {
                    if (String.IsNullOrWhiteSpace(line)) continue;
                    var message = codec.DeserializeObject(line) as Dictionary<string, object>;
                    if (message == null) break;
                    lock (gate) { if (stopped) return; }
                    Dispatch(message);
                }
            }
            catch (Exception) { /* Invalid protocol frames and broken pipes fail closed. */ }
            finally { Stop(true); }
        }

        private void DrainErrors()
        {
            try { child.StandardError.BaseStream.CopyTo(Stream.Null); }
            catch (IOException) { }
            catch (InvalidOperationException) { }
        }

        private void WriteFrames()
        {
            try
            {
                // Use raw bytes to avoid inheriting a Windows console code page.
                using (Stream input = child.StandardInput.BaseStream)
                {
                    foreach (Frame frame in queue.GetConsumingEnumerable())
                    {
                        lock (gate)
                        {
                            if (stopped) break;
                            if (frame.Id != 0 && !pending.ContainsKey(frame.Id)) continue;
                        }
                        byte[] bytes = Utf8.GetBytes(frame.Line + "\n");
                        input.Write(bytes, 0, bytes.Length);
                        input.Flush();
                    }
                }
            }
            catch (Exception) { /* Process ended or its stdin closed. */ }
            finally { Stop(true); }
        }

        private void Stop(bool failed)
        {
            lock (gate)
            {
                if (stopped) return;
                stopped = true;
                queue.CompleteAdding();
                foreach (Pending item in pending.Values)
                {
                    item.Deadline.Dispose();
                    item.Promise.TrySetException(new IOException("Codex disconnected."));
                }
                pending.Clear();
            }
            // Keep the CLR alive for this bounded cleanup if the UI thread has
            // already exited. It never touches the UI or waits on the dispatcher.
            if (child != null){
                if(prepare!=null&&!failed)Reap();
                else new Thread(Reap) { IsBackground = false }.Start();
            }
            var listener = Disconnected;
            if (failed && listener != null)
            {
                try { listener(); } catch (Exception) { /* UI already closing. */ }
            }
        }

        private void Reap()
        {
            // Completing the queue closes stdin. Only terminate this exact child if
            // it ignores EOF. Never enumerate, signal or kill other Codex processes.
            try
            {
                if (!child.WaitForExit(1800)) { child.Kill(); child.WaitForExit(1200); }
            }
            catch (Win32Exception) { }
            catch (InvalidOperationException) { }
            finally { child.Dispose(); }
        }

        public void Dispose() { Stop(false); }
    }
}
