// tools/smoke-largeassets.mjs — 「大型资源」核对 / 补齐状态（`server/largeAssets.js`）的对拍。
//
// 合成 app 里放了一份**假的** `tools/large-assets.mjs`：`--repair --json` 打一组 NDJSON 事件后正常退出，
// `--list --json` 回一份清单（off 那个 app 的 --list 永远失败）。断言：
//   ① `/assets-status.json` 收完整套事件后是 `phase: ok / repaired: 1 / failed: 0`，形状与 JS 相同；
//   ② `/assets-list.json` 回清单 + 同一份 status，且 5 秒内复用（假工具的调用次数只 +1）；
//   ③ `/assets-redownload.json?target=…` 真的带 `--only <target>` 起子进程、忙时第二次是 `started: false`、
//      非法 target 落回 `all`，并把清单缓存作废；
//   ④ `SP_LARGE_ASSETS=off` 的服务器：状态 off / 重下 DISABLED / 清单 503 LIST_UNAVAILABLE；
//   ⑤ 非 GET/HEAD ⇒ 405（引擎 HTTP 面只开 GET/HEAD）。
//
//   dotnet run --project src\Stronghold.Server -- --app artifacts\largeassets-app --port 3121
//   $env:SP_LARGE_ASSETS='off'; dotnet … --app artifacts\largeassets-off --port 3122
//   node tools/smoke-largeassets.mjs --port 3121 --off-port 3122
import { readFileSync, existsSync } from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || '3121';
const offPort = argOf('--off-port') || '3122';
const appDir = argOf('--app') || path.join('artifacts', 'largeassets-app');
const offAppDir = argOf('--off-app') || path.join('artifacts', 'largeassets-off');
const base = `http://127.0.0.1:${port}`;
const offBase = `http://127.0.0.1:${offPort}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const calls = (dir) => {
  const file = path.join(dir, 'tools', '.calls.log');
  return existsSync(file) ? readFileSync(file, 'utf8').split('\n').filter((l) => l.trim()) : [];
};
/** 子进程是异步起的：等它把调用行写进 `.calls.log`（最多 ms）。 */
const waitForCall = async (dir, needle, ms = 4000) => {
  const until = Date.now() + ms;
  while (Date.now() < until) {
    if (calls(dir).some((c) => c.includes(needle))) return true;
    await sleep(50);
  }
  return false;
};

// ---- ① 起服后的核对状态 -------------------------------------------------------------------
let status = null;
for (let i = 0; i < 60; i++) {
  const res = await fetch(`${base}/assets-status.json`, { cache: 'no-store' });
  status = res.status === 200 ? await res.json() : null;
  if (status && status.phase === 'ok') break;
  await sleep(250);
}
check('/assets-status.json 最终 phase = ok', status?.phase === 'ok', status?.phase);
check('状态形状：enabled / mode=check / repaired=1 / failed=0',
  status?.enabled === true && status?.mode === 'check' && status?.repaired === 1 && status?.failed === 0, status);
check('recent 收进了那条 file 事件（ok + sha）',
  (status?.recent || []).some((r) => r.rel === 'assets/local/a.bin' && r.status === 'ok' && r.sha === true), status?.recent);
check('failures 为空、note 是快照那句、running/busy 为假',
  Array.isArray(status?.failures) && status.failures.length === 0 && status.note === '2 files'
  && status.running === false && status.busy === false, status);
check('/assets-status.json 带 no-store',
  /no-store/.test((await fetch(`${base}/assets-status.json`)).headers.get('cache-control') || ''), null);
check('核对子进程只起了一次', calls(appDir).filter((c) => c.includes('--repair')).length === 1, calls(appDir));

// ---- ② 清单快照与 5 秒缓存 ----------------------------------------------------------------
{
  const res = await fetch(`${base}/assets-list.json`, { cache: 'no-store' });
  const body = await res.json();
  check('/assets-list.json 200 且是清单 + status', res.status === 200 && body.type === 'list'
    && Array.isArray(body.groups) && body.status && body.status.phase === 'ok', { status: res.status, type: body.type });
  const before = calls(appDir).filter((c) => c.includes('--list')).length;
  await fetch(`${base}/assets-list.json`, { cache: 'no-store' });
  const after = calls(appDir).filter((c) => c.includes('--list')).length;
  check('5 秒内重复请求复用缓存（--list 只跑一次）', before === 1 && after === 1, { before, after });
}

// ---- ③ 强制重下（单飞 / target 收窄 / 失效清单缓存）-------------------------------------
{
  const res = await fetch(`${base}/assets-redownload.json?target=${encodeURIComponent('local/scene')}`);
  const body = await res.json();
  check('重下：started=true、target 回声、status.mode=redownload',
    res.status === 200 && body.started === true && body.target === 'local/scene' && body.status?.mode === 'redownload', body);
  const second = await (await fetch(`${base}/assets-redownload.json?target=all`)).json();
  check('忙的时候第二次 ⇒ started:false（单飞）', second.started === false, second);
  check('真的带了 --force --only local/scene', await waitForCall(appDir, '--only local/scene'), calls(appDir));
  // 等它跑完，再问一次清单：缓存已被重下作废 ⇒ --list 再跑一次。
  for (let i = 0; i < 40; i++) {
    const st = await (await fetch(`${base}/assets-status.json`)).json();
    if (st.phase === 'ok' && st.mode === 'redownload') break;
    await sleep(250);
  }
  const before = calls(appDir).filter((c) => c.includes('--list')).length;
  await fetch(`${base}/assets-list.json`, { cache: 'no-store' });
  const after = calls(appDir).filter((c) => c.includes('--list')).length;
  check('重下后清单缓存作废（--list 再跑一次）', after === before + 1, { before, after });
  // 与 JS 同一条正则：`[A-Za-z0-9._-]` 不含斜杠，所以 `a//b` 不成立 ⇒ 落回 all；`../etc` 反而**能**过
  // （两边的字符集都含点）——那是工具自己的判据，这里只验证「不合形状的落回 all」。
  const bad = await (await fetch(`${base}/assets-redownload.json?target=${encodeURIComponent('a//b')}`)).json();
  check('不合形状的 target 落回 all（响应里 target 仍照实回声）', bad.started === true && bad.target === 'a//b'
    && await waitForCall(appDir, '--only all'), { target: bad.target, calls: calls(appDir) });
  for (let i = 0; i < 40; i++) {
    const st = await (await fetch(`${base}/assets-status.json`)).json();
    if (st.phase === 'ok') break;
    await sleep(250);
  }
}

// ---- ④ 关掉的服务器 ----------------------------------------------------------------------
{
  const st = await (await fetch(`${offBase}/assets-status.json`)).json();
  check('SP_LARGE_ASSETS=off ⇒ phase off / enabled false', st.phase === 'off' && st.enabled === false && st.running === false, st);
  const re = await (await fetch(`${offBase}/assets-redownload.json?target=all`)).json();
  check('关掉时重下 ⇒ started:false + reason DISABLED', re.started === false && re.reason === 'DISABLED', re);
  const list = await fetch(`${offBase}/assets-list.json`);
  const body = await list.json();
  check('清单工具失败 ⇒ 503 LIST_UNAVAILABLE', list.status === 503 && body.error === 'LIST_UNAVAILABLE', { status: list.status, body });
}

// ---- ⑤ 只开 GET / HEAD --------------------------------------------------------------------
{
  const res = await fetch(`${base}/assets-status.json`, { method: 'POST' });
  check('POST /assets-status.json ⇒ 405', res.status === 405, res.status);
  const head = await fetch(`${base}/assets-status.json`, { method: 'HEAD' });
  check('HEAD /assets-status.json ⇒ 200', head.status === 200, head.status);
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
