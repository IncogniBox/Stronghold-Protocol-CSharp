// tools/smoke-graph.mjs — 装载期依赖 / 冲突裁决（`shared/workshop.js adjudicatePackGraph`）与操作者登记册
// （`server/modRegistry.js`）的对拍。
//
// 合成 app（`artifacts/graph-app`，由 `tools/make-graph-app.mjs` 生成）里五个包：
//   * alpha   —— 与 beta 互斥（id 小 ⇒ 保留）；
//   * beta    —— 互斥判负 ⇒ 拒绝；
//   * gamma   —— 依赖不存在的包 ⇒ 拒绝；
//   * delta   —— 操作者登记册里被禁用 ⇒ 不装载；
//   * epsilon —— 依赖 delta ⇒ 因「缺失依赖」级联拒绝。
//
// 期望值来自原 JS 的装配顺序：`loadWorkshop` → `applyModRegistry` → `adjudicatePackGraph`，再把
// `excludePacks`（禁用 + 拒绝）交给 `loadData`。断言：
//   ① JS 裁决与理由点名；
//   ② `/data/stages.json` 与 JS（excludePacks）逐条相等：只有 alpha 的关卡进了合并体；
//   ③ `welcome.mods.packs` / `/mods/catalog.json` / `/healthz.modPacks` 都只认 kept；
//   ④ 被禁用 / 被拒包的音乐与 `/workshop-assets/` 一律不可见，保留包的照常 200。
//
//   dotnet run --project src\Stronghold.Server -- --app artifacts\graph-app --state artifacts\graph-app\state --port 3110
//   node tools/smoke-graph.mjs --port 3110 --app artifacts\graph-app
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || '3110';
const appDir = argOf('--app') || path.join('artifacts', 'graph-app');
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};

const canon = (value) => {
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  if (Array.isArray(value)) return `[${value.map(canon).join(',')}]`;
  return `{${Object.keys(value).sort().map((k) => `${JSON.stringify(k)}:${canon(value[k])}`).join(',')}}`;
};
const deepEqual = (a, b) => canon(a) === canon(b);

const workshopDir = path.join(appDir, 'workshop');
const { loadData } = await import(pathToFileURL(path.join(appDir, 'server', 'data.js')).href);
const { loadWorkshop, adjudicatePackGraph } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
const { readModRegistry, applyModRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'modRegistry.js')).href);
const quiet = { warn() {}, error() {}, info() {} };
const stateRoot = path.join(appDir, 'state');

// JS 的装配顺序：loadWorkshop → applyModRegistry → adjudicatePackGraph → loadData(excludePacks)。
const loaded = loadWorkshop(workshopDir, { log: quiet });
const registry = readModRegistry(stateRoot, { log: quiet });
const applied = applyModRegistry(loaded.packs, registry);
const disabled = applied.disabled.map((d) => d.id).sort();
const verdict = adjudicatePackGraph(applied.packs);
const kept = verdict.kept.map((p) => p.id).sort();
const refused = verdict.refused.map((r) => r.id).sort();
check('JS 登记册：delta 被禁用', deepEqual(disabled, ['delta']), disabled);
check('JS 裁决：kept = alpha', deepEqual(kept, ['alpha']), kept);
check('JS 裁决：refused = beta / epsilon / gamma', deepEqual(refused, ['beta', 'epsilon', 'gamma']), refused);
check('拒绝理由点名（beta 互斥 / gamma 缺依赖 / epsilon 依赖被禁用的 delta）',
  verdict.refused.find((r) => r.id === 'beta')?.reason?.includes('conflicts with "alpha"')
  && verdict.refused.find((r) => r.id === 'gamma')?.reason?.includes('missing dependency "missing"')
  && verdict.refused.find((r) => r.id === 'epsilon')?.reason?.includes('missing dependency "delta"'),
  verdict.refused);

const expected = loadData(path.join(appDir, 'data'), {
  workshopDir,
  excludePacks: new Set([...disabled, ...refused]),
  log: quiet,
});

// ① 内容层：只有 alpha 的关卡进了合并体。
{
  const res = await fetch(`${base}/data/stages.json`, { cache: 'no-store' });
  check('GET /data/stages.json 200', res.status === 200, res.status);
  const actual = await res.json();
  check('/data/stages.json 与 JS（excludePacks）逐条相等', deepEqual(actual, expected.stages));
  check('alpha 的关卡在（graph_alpha_stage）', !!actual.graph_alpha_stage, Object.keys(actual).filter((k) => k.startsWith('graph_')));
  check('beta / gamma / delta / epsilon 的关卡都不在',
    !actual.graph_beta_stage && !actual.graph_gamma_stage && !actual.graph_delta_stage && !actual.graph_epsilon_stage,
    Object.keys(actual).filter((k) => k.startsWith('graph_')));
}

// ② 身份面：welcome / catalog / healthz 只认 kept。
const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
const buffered = [];
const waiters = new Map();
const waitFor = (type, ms = 10000) => {
  const hit = buffered.findIndex((m) => m.t === type);
  if (hit >= 0) return Promise.resolve(buffered.splice(hit, 1)[0]);
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => { waiters.delete(type); reject(new Error('等不到 ' + type)); }, ms);
    waiters.set(type, (m) => { clearTimeout(timer); waiters.delete(type); resolve(m); });
  });
};
ws.onmessage = (ev) => {
  const m = JSON.parse(String(ev.data));
  const waiter = waiters.get(m.t);
  if (waiter) waiter(m); else buffered.push(m);
};
await new Promise((resolve, reject) => {
  const timer = setTimeout(() => reject(new Error('连接超时（服务器没起？）')), 8000);
  ws.onopen = () => { clearTimeout(timer); resolve(); };
  ws.onerror = () => reject(new Error('连接失败'));
});
ws.send(JSON.stringify({ t: 'hello', name: '图裁决对拍' }));

{
  const welcome = await waitFor('welcome');
  const ids = (welcome.mods?.packs || []).map((p) => p.id).sort();
  check('welcome.mods.packs = kept', deepEqual(ids, ['alpha']), ids);
}
{
  const catalog = await (await fetch(`${base}/mods/catalog.json`, { cache: 'no-store' })).json();
  const ids = (catalog.packs || []).map((p) => p.id).sort();
  check('/mods/catalog.json packs = kept', deepEqual(ids, ['alpha']), ids);
}
{
  const health = await (await fetch(`${base}/healthz`, { cache: 'no-store' })).json();
  check('/healthz.modPacks = 1（只剩 alpha）', health.modPacks === 1, health.modPacks);
}

// ③ 音乐与素材：被拒绝的包不可见，保留的照常。
{
  const music = await (await fetch(`${base}/api/music`, { cache: 'no-store' })).json();
  const packs = [...new Set((music.tracks || []).map((t) => t.pack).filter(Boolean))].sort();
  check('/api/music 的工坊曲目只来自 kept', deepEqual(packs, ['alpha']), packs);
  const alpha = await fetch(`${base}/workshop-assets/alpha/bgm/alpha.mp3`);
  check('kept 包的 /workshop-assets/ 200', alpha.status === 200, alpha.status);
  const beta = await fetch(`${base}/workshop-assets/beta/bgm/beta.mp3`);
  check('互斥判负包的 /workshop-assets/ 404', beta.status === 404, beta.status);
  const delta = await fetch(`${base}/workshop-assets/delta/bgm/delta.mp3`);
  check('被登记册禁用包的 /workshop-assets/ 404', delta.status === 404, delta.status);
}
ws.close();

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
