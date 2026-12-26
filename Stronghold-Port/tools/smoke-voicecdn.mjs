// tools/smoke-voicecdn.mjs — **作者自备 CDN 语音**（`server/voiceCdn.js`）的装载期对拍。
//
// 这个套件自己起被测服务器（语音取回发生在**开服时**，上游必须先就绪 —— 所以不能像别的套件那样连一个已在跑的）。
//
// 合成 app（`tools/make-voicecdn-app.mjs`）：`goodcdn` / `cachedup` 的字节已预置在
// `<state>/voice-cdn/<sha256>`（缓存命中，不联网），`badcdn` 指向一个没人监听的端口（取不回来）。
// 断言：缓存只多出命中那一份；`/workshop-assets/` 把缓存字节按原 URL 送出去；失败那条台词从
// `/data/assets.json` 的语音表里摘掉且日志点名；`/healthz.modPacks` 不受影响（一条外部素材失败不拒包）。
//
//   node tools/make-voicecdn-app.mjs
//   node tools/smoke-voicecdn.mjs [--app artifacts/voicecdn-app] [--dll artifacts/.../Stronghold.Server.dll]
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = path.resolve(argOf('--app') || path.join('artifacts', 'voicecdn-app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3141);
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const AUDIO = Buffer.from('fake mp3 bytes for the voice CDN fixture\n');
const SHA = createHash('sha256').update(AUDIO).digest('hex');
const cacheDir = path.join(appDir, 'state', 'voice-cdn');

// ---- 起被测服务器（stdout / stderr 收进内存）-----------------------------------------------
const child = spawn('dotnet', [dll, '--app', appDir, '--state', path.join(appDir, 'state'), '--port', String(port)], {
  stdio: ['ignore', 'pipe', 'pipe'],
});
let out = '';
let err = '';
child.stdout.on('data', (d) => { out += String(d); });
child.stderr.on('data', (d) => { err += String(d); });
const stop = () => { try { child.kill(); } catch { /* 已经退出 */ } };
process.on('exit', stop);

let up = false;
for (let i = 0; i < 120 && !up; i++) {
  await sleep(500);
  try { up = (await fetch(`${base}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
}
check('服务器起来了（/healthz 200）', up, { out: out.slice(-400), err: err.slice(-400) });
if (!up) { stop(); process.exit(1); }

try {
  // 缓存：命中那一份没有新建第二份（预置 1 份，两个包共用同一个 sha）。
  check('缓存里只有预置的那一份（按 sha256 去重）',
    existsSync(cacheDir) && readdirSync(cacheDir).length === 1 && readdirSync(cacheDir)[0] === SHA,
    existsSync(cacheDir) ? readdirSync(cacheDir) : null);

  // `/workshop-assets/`：缓存命中时按原 URL 送出缓存字节。
  for (const [pack, file] of [['goodcdn', 'voice/a.mp3'], ['cachedup', 'voice/dup.mp3']]) {
    const res = await fetch(`${base}/workshop-assets/${pack}/${file}`);
    const body = Buffer.from(await res.arrayBuffer());
    check(`${pack} 的 CDN 台词由 /workshop-assets 送出缓存字节`, res.status === 200 && body.equals(AUDIO), res.status);
    check(`${pack} 的 Content-Type = audio/mpeg`, res.headers.get('content-type') === 'audio/mpeg', res.headers.get('content-type'));
  }
  {
    const res = await fetch(`${base}/workshop-assets/badcdn/voice/b.mp3`);
    check('取不回来的那条不进覆盖表（/workshop-assets 404）', res.status === 404, res.status);
  }

  // 语音表：成功的那几条在 `/data/assets.json` 里，失败的那条被摘掉。
  {
    const assets = await (await fetch(`${base}/data/assets.json`, { cache: 'no-store' })).json();
    const voice = assets?.audio?.voice || {};
    const urls = (charId) => JSON.stringify(voice[charId] || []);
    check('语音表保留 goodcdn 的台词',
      urls('c_good').includes('/workshop-assets/goodcdn/voice/a.mp3'), voice.c_good);
    check('语音表保留 cachedup 的台词',
      urls('c_dup').includes('/workshop-assets/cachedup/voice/dup.mp3'), voice.c_dup);
    check('语音表摘掉取不回来的 badcdn 台词', !('c_bad' in voice), voice.c_bad);
  }

  // 日志：逐条点名 + 一条汇总；包照旧装载。
  check('日志点名 VOICE_CDN_FETCH_FAILED', /\[voiceCdn\] VOICE_CDN_FETCH_FAILED badcdn voice\/b\.mp3 \(https:\/\/127\.0\.0\.1:9\/b\.mp3\):/.test(err), null);
  check('日志汇总「2 CDN voice file(s) materialised」',
    /\[voiceCdn\] 2 CDN voice file\(s\) materialised into <state>\/voice-cdn\//.test(out), null);
  {
    // 包照旧装载（一条外部素材失败不拒包）：目录清单里三个包都在。
    const catalog = await (await fetch(`${base}/mods/catalog.json`, { cache: 'no-store' })).json();
    const ids = (catalog.packs || []).map((p) => p.id).sort();
    check('/mods/catalog.json 仍有三个包（一条外部素材失败不拒包）',
      JSON.stringify(ids) === JSON.stringify(['badcdn', 'cachedup', 'goodcdn']), ids);
  }
} finally {
  stop();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
