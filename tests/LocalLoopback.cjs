'use strict';

// Explicit opt-in integration with real app-server and a local, synthetic provider.
// node tests/LocalLoopback.cjs --run [--client|--project-client] [absolute-path-to-codex.exe]
// --client compiles and exercises the DeskRewind Pipe and Model source files.
// Node 20+, Windows. No user configuration, credentials, shell or model service.
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const readline = require('node:readline');
const assert = require('node:assert/strict');
const { spawn } = require('node:child_process');
const { once } = require('node:events');
const { setTimeout: wait } = require('node:timers/promises');

const prompts = ['第一条测试消息：绘制月光', '第二条测试消息：增加暖色'];
const replies = ['已收到月光。', '暖色已加入。'];
const provider = 'deskrewind-loopback';
const model = 'deskrewind-test';
const counters = { calls: 0, deltas: 0, messages: 0, blocked: 0 };

function serve(req, res) {
  // Refuse even loopback requests with credentials. Never echo request data.
  if (req.method !== 'POST' || req.url !== '/v1/responses' ||
      req.headers.authorization || req.headers['x-api-key'] || req.headers.cookie ||
      req.socket.remoteAddress !== '127.0.0.1') {
    counters.blocked++;
    res.writeHead(403).end();
    return;
  }
  let bytes = '';
  req.setEncoding('utf8');
  req.on('data', data => {
    bytes += data;
    if (bytes.length > 4 * 1024 * 1024) req.destroy();
  });
  req.on('end', () => {
    const i = counters.calls;
    try {
      const body = JSON.parse(bytes);
      if (body.model !== model || body.stream !== true || i > 1 ||
          !bytes.includes(prompts[i]) || (i === 1 && !bytes.includes(replies[0])))
        throw Error('unexpected mock input');
    } catch (_) {
      counters.blocked++;
      res.writeHead(400).end();
      return;
    }
    counters.calls++;
    res.writeHead(200, {'Content-Type':'text/event-stream', 'Cache-Control':'no-cache'});
    let seq = 0;
    const emit = (type, fields) => res.write('event: ' + type + '\ndata: ' +
      JSON.stringify({type, sequence_number:seq++, ...fields}) + '\n\n');
    const response = { id:'resp_fixture_' + i, object:'response', status:'in_progress', output:[] };
    const item = { type:'message', role:'assistant', id:'msg_fixture_' + i, status:'in_progress', content:[] };
    const part = { type:'output_text', text:'', annotations:[] };
    const ref = { item_id:item.id, output_index:0, content_index:0 };
    emit('response.created', {response});
    emit('response.output_item.added', {output_index:0, item});
    emit('response.content_part.added', {...ref, part});
    emit('response.output_text.delta', {...ref, delta:replies[i]});
    part.text = replies[i];
    emit('response.output_text.done', {...ref, text:part.text});
    emit('response.content_part.done', {...ref, part});
    item.content = [part];
    item.status = 'completed';
    emit('response.output_item.done', {output_index:0, item});
    response.output = [item];
    response.status = 'completed';
    response.usage = {input_tokens:10,output_tokens:3,total_tokens:13};
    emit('response.completed', {response});
    res.end();
  });
}

function isolatedEnvironment(root, home, port) {
  // Whitelist OS variables. Never spread process.env or inherit auth/proxy variables.
  const sys = process.env.SystemRoot;
  const deny = 'http://127.0.0.1:' + port;
  const tmp = path.join(root,'tmp');
  const env = {
    SystemRoot:sys, WINDIR:sys, PATH:path.join(sys, 'System32') + ';' + sys,
    TEMP:tmp, TMP:tmp, TMPDIR:tmp, USERPROFILE:root, HOME:root,
    LOCALAPPDATA:path.join(root,'local'), APPDATA:path.join(root,'roaming'),
    XDG_CONFIG_HOME:path.join(root,'xdg'), XDG_CACHE_HOME:path.join(root,'cache'),
    CODEX_HOME:home, CODEX_SQLITE_HOME:home, GIT_CONFIG_NOSYSTEM:'1',
    HTTPS_PROXY:deny, HTTP_PROXY:deny, ALL_PROXY:deny, NO_PROXY:'127.0.0.1',
    CI:'1', NO_COLOR:'1'
  };
  for (const p of [tmp, env.LOCALAPPDATA, env.APPDATA, env.XDG_CONFIG_HOME, env.XDG_CACHE_HOME])
    fs.mkdirSync(p);
  return env;
}

function spawnServer(exe, cwd, env) {
  const child = spawn(exe, ['app-server','--listen','stdio://'], {
    cwd, env, windowsHide:true, shell:false, stdio:['pipe','pipe','pipe']
  });
  const lines = readline.createInterface({input:child.stdout});
  let seq = 0, fatal = null;
  const pending = new Map(), events = [];
  const exited = new Promise(resolve => child.once('close', resolve));
  function fail(reason) {
    fatal = fatal || reason;
    for (const p of pending.values()) p.reject(fatal);
    pending.clear();
  }
  child.stderr.resume(); // Raw diagnostics can contain paths.
  child.on('error', () => fail(new Error('Unable to launch app-server')));
  child.stdin.on('error', () => fail(new Error('App-server input closed')));
  child.once('exit', code => fail(new Error('App-server exited: ' + code)));
  function send(msg) { child.stdin.write(JSON.stringify(msg)+'\n'); }
  lines.on('line', line => {
    let msg;
    try { msg = JSON.parse(line); } catch (_) { fail(new Error('Bad JSON on stdout')); return; }
    if (msg.method) {
      if ('id' in msg) {
        send({id:msg.id, error:{code:-32601, message:'Unsupported in synthetic test'}});
        fail(new Error('Unexpected tool or approval request'));
      } else {
        events.push(msg);
      }
      return;
    }
    const p = pending.get(msg.id);
    if (!p) return;
    pending.delete(msg.id);
    if (msg.error) p.reject(new Error(p.method+' RPC error '+msg.error.code));
    else p.resolve(msg.result);
  });
  async function call(method, params) {
    if (fatal) throw fatal;
    const id = ++seq;
    let timer;
    try {
      return await new Promise((resolve,reject) => {
        pending.set(id, {method,resolve,reject});
        timer = setTimeout(() => reject(new Error('Timeout: '+method)),15000);
        send({method,id,params});
      });
    } finally { clearTimeout(timer); pending.delete(id); }
  }
  async function init() {
    const hello = await call('initialize', {
      clientInfo:{name:'deskrewind_offline_test',version:'0.2.0'},
      capabilities:{explicitGatewayOauth:true}
    });
    send({method:'initialized',params:{}});
    const effective = await call('config/read',{includeLayers:false});
    assert.equal(effective.config.model_provider,provider,'Unexpected provider');
    assert.equal(effective.config.model,model,'Unexpected model');
    assert.ok(effective.config.model_providers[provider].base_url === env.HTTP_PROXY+'/v1',
      'Unexpected endpoint for the synthetic provider');
    const acct = await call('account/read',{refreshToken:false});
    assert.ok(!acct.account,'Synthetic session unexpectedly authenticated');
    const version = String(hello.userAgent).match(/\b\d+\.\d+\.\d+\b/);
    console.log('PASS initialized', version ? version[0] : '', 'with local provider and no login');
  }
  async function turn(threadId,i) {
    const {turn} = await call('turn/start',{threadId,input:[{type:'text',text:prompts[i]}]});
    const until = Date.now()+20000;
    while (Date.now() < until) {
      if (fatal) throw fatal;
      const relevant = events.filter(e => e.params && e.params.threadId === threadId);
      const done = relevant.find(e => e.method === 'turn/completed' && e.params.turn.id === turn.id);
      if (done) {
        assert.equal(done.params.turn.status,'completed','Turn did not complete');
        const deltas = relevant.filter(e => e.method === 'item/agentMessage/delta' && e.params.turnId === turn.id);
        const items = relevant.filter(e => e.method === 'item/completed' && e.params.turnId === turn.id &&
          e.params.item.type === 'agentMessage');
        counters.deltas += deltas.length;
        counters.messages += items.length;
        assert.ok(items.some(e => e.params.item.text === replies[i]),'Missing final assistant item');
        assert.ok(deltas.map(e=>e.params.delta).join('') === replies[i],'UTF-8 delta mismatch');
        console.log('PASS synthetic turn', i+1,'received delta and final message');
        return;
      }
      await wait(25);
    }
    throw new Error('Timeout: turn/completed');
  }
  async function close() {
    child.stdin.end();
    const timer = setTimeout(() => child.kill(),3000);
    try { await exited; } finally { clearTimeout(timer); lines.close(); }
  }
  return {init,call,turn,close};
}

async function page(server,threadId,i,cursor) {
  const p = await server.call('thread/turns/list',{
    threadId,itemsView:'full',limit:1,sortDirection:'desc',...(cursor ? {cursor} : {})
  });
  assert.equal(p.data.length,1,'Missing stored turn');
  const turn = p.data[0];
  assert.equal(turn.status,'completed');
  assert.ok(turn.items.some(t => t.type==='userMessage' &&
    t.content.some(c=>c.type==='text' && c.text===prompts[i])),'Missing persisted input');
  assert.ok(turn.items.some(t => t.type==='agentMessage' && t.text===replies[i]),'Missing persisted reply');
  return p.nextCursor;
}

async function clientRoundtrip(exe, cwd, env, root) {
  const compiler = ['Framework64','Framework']
    .map(dir => path.join(env.SystemRoot,'Microsoft.NET',dir,'v4.0.30319','csc.exe'))
    .find(f => fs.existsSync(f));
  if (!compiler) throw new Error('The .NET Framework compiler is required for --client');
  const bridge = path.join(root,'LoopbackBridge.exe');
  const invoke = async (file, args) => {
    const child = spawn(file,args,{cwd,env,windowsHide:true,shell:false,stdio:['ignore','pipe','ignore']});
    let result = '';
    child.stdout.on('data', chunk => { result += chunk.toString('ascii'); });
    const [code] = await once(child,'close');
    if (code !== 0) {
      const stage = /^FAIL [a-zA-Z./]+ [a-zA-Z0-9]+$/.test(result.trim()) ? result.trim() : 'build or process';
      throw new Error('C# fixture failed at ' + stage + ', exit ' + code);
    }
    return result.trim();
  };
  await invoke(compiler,[
    '/nologo','/target:exe','/langversion:5','/codepage:65001','/warnaserror+','/out:'+bridge,
    '/r:System.Web.Extensions.dll','/r:System.Security.dll',
    ...['Pipe.cs','Model.cs','TurnText.cs','ProjectCatalog.cs','Language.cs'].map(src=>path.resolve(__dirname,'..','client',src)),
    path.join(__dirname,'LoopbackBridge.cs')
  ]);
  let id = 'new';
  for (let i=0; i<2; i++) {
    const mode = process.argv[3] === '--project-client' ? ['projects'] : [];
    const output = await invoke(bridge,[exe,id,prompts[0],replies[0],prompts[1],replies[1],...mode]);
    const result = /^OK ([0-9a-f-]{36}) ([1-9]\d*)$/.exec(output);
    assert.ok(result && (i===0 || result[1]===id),'Missing or inconsistent C# thread ID');
    id = result[1];
    counters.deltas += Number(result[2]);
    counters.messages++;
    console.log('PASS C# Api.Begin / Index / History / Turn + Pipe.Incoming + Json.Turns, turn', i+1);
  }
  console.log('PASS C# restart, metadata-only resume, both pages and chronological transcript');
  if (process.argv[3] === '--project-client')
    console.log('PASS shared roots, explicit project ID, scoped list, restart/resume and stale-target rejection after a second client moves the fixture');
}

async function main() {
  if (process.argv[2] !== '--run') throw new Error('Opt in with --run and an optional absolute codex.exe path');
  if (process.platform !== 'win32') throw new Error('This fixture requires Windows');
  const client = ['--client','--project-client'].includes(process.argv[3]);
  const exe = process.argv[client ? 4 : 3] || path.join(process.env.LOCALAPPDATA,'Programs','OpenAI','Codex','bin','codex.exe');
  assert.ok(path.isAbsolute(exe) && path.basename(exe).toLowerCase() === 'codex.exe' &&
    fs.statSync(exe).isFile(),'Pass an absolute path to the official codex.exe');
  const build = path.resolve(__dirname, '..', 'build');
  fs.mkdirSync(build,{recursive:true});
  const root = fs.mkdtempSync(path.join(build,'loopback-'));
  const home = path.join(root,'home'), cwd = path.join(root,'project');
  const httpd = http.createServer(serve);
  httpd.on('connect',(_req,socket)=> { counters.blocked++; socket.destroy(); });
  let active;
  try {
    fs.mkdirSync(home);
    fs.mkdirSync(cwd);
    fs.writeFileSync(path.join(cwd,'.synthetic-root'),'');
    httpd.listen(0,'127.0.0.1');
    await once(httpd,'listening');
    const port = httpd.address().port;
    const env = isolatedEnvironment(root,home,port);
    fs.writeFileSync(path.join(home,'config.toml'),[
      'model = "'+model+'"', 'model_provider = "'+provider+'"',
      'chatgpt_base_url = "http://127.0.0.1:'+port+'/disabled"',
      'openai_base_url = "http://127.0.0.1:'+port+'/disabled"',
      'project_root_markers = [".synthetic-root"]',
      'cli_auth_credentials_store = "ephemeral"', 'mcp_oauth_credentials_store = "file"',
      'check_for_update_on_startup = false', 'web_search = "disabled"',
      'sandbox_mode = "read-only"', 'approval_policy = "never"',
      'analytics.enabled = false', 'feedback.enabled = false',
      'features.shell_tool = false', 'skills.bundled.enabled = false',
      'features.apps = false', 'features.plugins = false',
      '[model_providers.'+provider+']', 'name = "DeskRewind offline fixture"',
      'base_url = "http://127.0.0.1:'+port+'/v1"', 'wire_api = "responses"',
      'requires_openai_auth = false', 'supports_websockets = false',
      'request_max_retries = 0', 'stream_max_retries = 0', ''
    ].join('\n'));
    if (client) {
      await clientRoundtrip(exe,cwd,env,root);
      assert.equal(counters.calls,2);
      assert.equal(counters.blocked,0,'Unexpected non-fixture or malformed requests blocked');
      console.log('PASS synthetic provider calls from the C# client:',JSON.stringify(counters));
      return;
    }
    active = spawnServer(exe,cwd,env);
    await active.init();
    const {thread} = await active.call('thread/start',{cwd});
    assert.equal(thread.modelProvider,provider,'Unexpected provider for thread');
    assert.equal(path.resolve(thread.cwd),cwd);
    await active.turn(thread.id,0);
    await active.close(); active = null;

    active = spawnServer(exe,cwd,env);
    await active.init();
    const listed = await active.call('thread/list',{useStateDbOnly:true,limit:10,sortKey:'updated_at',sortDirection:'desc'});
    assert.ok(listed.data.some(t=>t.id===thread.id),'Thread not found after restart');
    const metadata = await active.call('thread/read',{threadId:thread.id,includeTurns:false});
    assert.equal(metadata.thread.id,thread.id);
    assert.equal(metadata.thread.turns.length,0);
    await page(active,thread.id,0);
    const resumed = await active.call('thread/resume',{threadId:thread.id,excludeTurns:true});
    assert.equal(resumed.thread.id,thread.id);
    assert.equal(resumed.thread.turns.length,0);
    assert.equal(resumed.modelProvider,provider,'Provider changed across restart');
    console.log('PASS restart, thread/list, thread/read, persisted history and metadata-only resume');
    await active.turn(thread.id,1);
    const next = await page(active,thread.id,1);
    assert.ok(next,'Missing nextCursor on latest page');
    await page(active,thread.id,0,next);
    await active.close(); active = null;
    assert.equal(counters.calls,2);
    assert.equal(counters.blocked,0,'Unexpected non-fixture or malformed requests blocked');
    console.log('PASS paginated history, newest first. Synthetic results:',JSON.stringify(counters));
  } finally {
    if (active) await active.close();
    httpd.closeAllConnections();
    httpd.close();
    const actual = fs.realpathSync(root);
    if (path.dirname(actual) !== fs.realpathSync(build) || !/^loopback-[\w-]{6}$/.test(path.basename(actual)))
      throw new Error('Unexpected fixture directory. Cleanup skipped');
    fs.rmSync(actual,{recursive:true,force:true,maxRetries:5,retryDelay:200});
  }
}

main().catch(error => {
  console.error('FAIL',error.message,JSON.stringify(counters));
  process.exitCode = 1;
});
