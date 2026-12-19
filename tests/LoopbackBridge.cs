// Run only through LocalLoopback.cjs --run --client or --project-client.
// A separate invocation per turn ensures both the bridge and its child restart.
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal static class LoopbackBridge
    {
        private const string Provider = "deskrewind-loopback";
        private static string stage = "fixture";
        private static void Check(bool condition)
        {
            if (!condition) throw new InvalidDataException();
        }

        private static Map Call(Pipe pipe, string method, object args)
        {
            stage = method;
            return pipe.Call(method, args, 15000).GetAwaiter().GetResult();
        }

        private static string Page(Pipe pipe, string id, string cursor, string prompt, string reply)
        {
            stage = "Api.History";
            var history = Api.History(pipe, id, cursor, 1).GetAwaiter().GetResult();
            Check(history.Rows("data").Single().S("status") == "completed");
            stage = "Json.Turns";
            var lines = Json.Turns(history).Single().Items;
            Check(lines.Count == 2 && lines[0].Item2 == "user" && lines[0].Item3 == prompt &&
                (lines[1].Item2 == "assistant" || lines[1].Item2 == "final") && lines[1].Item3 == reply);
            return history.S("nextCursor");
        }

        // This is reachable only with an isolated home, synthetic provider,
        // anonymous account and fixture directory (checked by Run).
        private static string ProjectFixture(Pipe pipe, string cwd, bool first, string threadId)
        {
            if (first) foreach (string name in new[]{"Fixture-A","Fixture-B"})
                Call(pipe, "project/create", new {name, idempotencyKey=name, roots=new[]{new{path=cwd}}});
            var rows = Call(pipe,"project/list",new{limit=10}).Rows("data").ToArray();
            Check(rows.Length==2);
            string a = rows.Single(p=>p.S("name")=="Fixture-A").S("id");
            string b = rows.Single(p=>p.S("name")=="Fixture-B").S("id");
            Check(a!=""&&b!=""&&a!=b);
            var catalog = ProjectCatalog.Parse(new Map{
                {"local-projects",new Map{
                    {"desk-a",new Map{{"name","Fixture-A"},{"rootPaths",new[]{cwd}}}},
                    {"desk-b",new Map{{"name","Fixture-B"},{"rootPaths",new[]{cwd}}}}}},
                {"app-server-project-id-by-legacy-project-id-by-host",new Map{
                    {"test",new Map{{"desk-a",a},{"desk-b",b}}}}}
            });
            var selected=catalog.Find("desk-a");
            Check(catalog.Match("other","",cwd)==null&&selected.ServerId==a);
            var project=Call(pipe,"project/read",new{projectId=selected.ServerId}).M("project");
            Check(ProjectCatalog.VerifiedProject(selected,project,cwd));
            Check(!ProjectCatalog.VerifiedProject(catalog.Find("desk-b"),project,cwd));
            if(!first){
                var x=Call(pipe,"thread/list",new{projectId=a,useStateDbOnly=true}).Rows("data").Single();
                Check(x.S("id")==threadId&&catalog.Match(threadId,x.S("projectId"),cwd)==selected);
                Check(!Call(pipe,"thread/list",new{projectId=b,useStateDbOnly=true}).Rows("data").Any());
            }
            return selected.ServerId;
        }
        private static void Run(string[] args)
        {
            bool checkProject=args.Length==7&&args[6]=="projects";
            Check(args.Length == 6||checkProject);
            string cwd = Directory.GetCurrentDirectory();
            string root = Directory.GetParent(cwd).FullName;
            string endpoint = Environment.GetEnvironmentVariable("HTTP_PROXY");
            Check(Regex.IsMatch(Path.GetFileName(root), @"^loopback-[\w-]{6}$") &&
                File.Exists(Path.Combine(cwd, ".synthetic-root")) &&
                Environment.GetEnvironmentVariable("CODEX_HOME") == Path.Combine(root, "home") &&
                Environment.GetEnvironmentVariable("CODEX_SQLITE_HOME") == Path.Combine(root, "home") &&
                Regex.IsMatch(endpoint, @"^http://127\.0\.0\.1:\d+$"));

            bool first = args[1] == "new";
            string id = args[1];
            int offset = first ? 2 : 4;
            string prompt = args[offset], reply = args[offset + 1];
            using (var pipe = new Pipe(args[0], cwd))
            {
                var events = new ConcurrentQueue<Map>();
                pipe.Incoming += msg => {
                    events.Enqueue(msg);
                    if (msg.Get("id") != null)
                        pipe.Reject(msg.Get("id"), "Unsupported in offline integration test");
                };

                stage = "Api.Begin";
                Api.Begin(pipe).GetAwaiter().GetResult();
                var config = Call(pipe, "config/read", new { includeLayers = false }).M("config");
                Check(config.S("model_provider") == Provider && config.S("model") == "deskrewind-test" &&
                      config.M("model_providers").M(Provider).S("base_url") == endpoint + "/v1");
                Check(Call(pipe, "account/read", new { refreshToken = false }).Get("account") == null);

                string destination=checkProject?ProjectFixture(pipe,cwd,first,id):"";
                stage = "Api.Index";
                var index = Api.Index(pipe, null, null).GetAwaiter().GetResult();
                if (first)
                {
                    Check(!index.Rows("data").Any());
                    var started=Call(pipe, "thread/start", Api.StartParams(cwd,destination));
                    Check(ProjectCatalog.MatchesThread(started,"",destination,cwd));
                    var thread = started.M("thread");
                    Check(thread.S("projectId")==destination);
                    id = thread.S("id");
                    Check(id.Length == 36 && thread.S("modelProvider") == Provider && thread.S("cwd") == cwd);
                }
                else
                {
                    Check(index.Rows("data").Single().S("id") == id);
                    var metadata = Call(pipe, "thread/read", new { threadId = id, includeTurns = false }).M("thread");
                    Check(metadata.S("id") == id && !metadata.Rows("turns").Any());
                    Page(pipe, id, null, args[2], args[3]);
                    Check(metadata.S("projectId")==destination);
                    var resumed = Call(pipe, "thread/resume", Api.ResumeParams(id));
                    Check(ProjectCatalog.MatchesThread(resumed,id,destination,cwd));
                    Check(resumed.M("thread").S("projectId")==destination&&resumed.S("cwd")==cwd);
                    Check(resumed.M("thread").S("id") == id && !resumed.M("thread").Rows("turns").Any() &&
                          resumed.S("modelProvider") == Provider);
                }

                var turn = Call(pipe, "turn/start", Api.Turn(id, prompt, null)).M("turn").S("id");
                stage = "turn/completed";
                Check(turn.Length != 0);
                // Notifications can arrive before turn/start returns. Match both IDs.
                Func<Map,bool> matching = e => e.M("params").S("threadId") == id;
                Func<Map,bool> done = e => matching(e) && e.S("method") == "turn/completed" &&
                    e.M("params").M("turn").S("id") == turn;
                Check(System.Threading.SpinWait.SpinUntil(
                    () => events.Any(done) || events.Any(e => e.Get("id") != null), 20000));
                Check(events.Single(done).M("params").M("turn").S("status") == "completed");
                stage = "Pipe.Incoming";
                var streamed = events.Where(e => matching(e) && e.M("params").S("turnId") == turn).ToArray();
                var chunks = streamed.Where(e => e.S("method") == "item/agentMessage/delta")
                    .Select(e => e.M("params").S("delta")).ToArray();
                Check(String.Concat(chunks) == reply);
                var item = streamed.Where(e => e.S("method") == "item/completed")
                    .Select(e => e.M("params").M("item")).Single(m => m.S("type") == "agentMessage");
                Check(item.S("text") == reply);

                string next = Page(pipe, id, null, prompt, reply);
                if (!first)
                {
                    Check(next.Length > 0);
                    Page(pipe, id, next, args[2], args[3]);
                    stage = "chronology";
                    var both = Api.History(pipe, id, null, 2).GetAwaiter().GetResult();
                    Check(Json.Turns(both).SelectMany(page => page.Items).Select(l => l.Item3).SequenceEqual(args.Skip(2).Take(4)));
                    if(checkProject){
                        // Only the synthetic thread just checked above, after both
                        // fixture replies. Never run this in a real Codex home.
                        using(var other=new Pipe(args[0],cwd)){
                            Api.Begin(other).GetAwaiter().GetResult();
                            Check(Call(other,"account/read",new{refreshToken=false}).Get("account")==null);
                            Check(Call(other,"config/read",new{includeLayers=false}).M("config").S("model_provider")==Provider);
                            var otherProjects=Call(other,"project/list",new{limit=10}).Rows("data").ToArray();
                            Check(otherProjects.Length==2&&otherProjects.Single(p=>p.S("name")=="Fixture-A").S("id")==destination);
                            var alt=otherProjects.Single(p=>p.S("name")=="Fixture-B");
                            Check(alt.S("id")!=""&&alt.Rows("roots").Single().S("path")==cwd);
                            var before=Call(other,"thread/read",new{threadId=id,includeTurns=false});
                            Check(ProjectCatalog.MatchesThread(before,id,destination,cwd));
                            Call(other,"thread/metadata/update",new{threadId=id,projectId=alt.S("id")});
                            var after=Call(pipe,"thread/read",new{threadId=id,includeTurns=false});
                            Check(!ProjectCatalog.MatchesThread(after,id,destination,cwd)&&
                                ProjectCatalog.MatchesThread(after,id,alt.S("id"),cwd));
                        }
                    }
                }
                Check(!events.Any(e => e.Get("id") != null));
                Console.WriteLine("OK {0} {1}", id, chunks.Length);
            }
        }

        private static int Main(string[] args)
        {
            try { Run(args); return 0; }
            catch (Exception ex)
            {
                // Emit only an internal stage name and the exception type.
                Console.WriteLine("FAIL " + stage + " " + ex.GetType().Name);
                return 1;
            }
        }
    }
}
