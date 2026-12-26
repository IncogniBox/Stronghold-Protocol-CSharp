// tools/smoke-pack-data.mjs — 工坊内容层（`shared/workshop.js applyWorkshop` 的内容文件那一半）的对拍。
//
//   dotnet run --project src\Stronghold.Server -- --app <Forge 发行包> --port 3000
//   node tools/smoke-pack-data.mjs --port 3000 --app <Forge 发行包>
//
// 断言：包碰过的 `/data/<文件>.json` 与 JS `loadData(dir, { workshopDir })` 的合并结果**逐条相等**（本层不含
// art / voices / skins / operators 等后半段合并，所以 `backups` 只比 `units` 子树）；`/workshop-conflicts.json`
// 等于 JS 的 `data.workshopConflicts ?? null`；合并体带 ETag 且 `If-None-Match` 回 304。
import { readFileSync, readdirSync } from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || process.env.SP_PORT || '3000';
const appDir = argOf('--app') || process.env.SP_APP_DIR;
if (!appDir) {
  console.error('需要 --app <Forge 发行包目录>（用原 JS 的 loadData 算期望值）');
  process.exit(2);
}
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};

/** 语义相等：对象键排序后的 JSON（不与实现的对象键顺序耦合）。 */
const canon = (value) => {
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  if (Array.isArray(value)) return `[${value.map(canon).join(',')}]`;
  return `{${Object.keys(value).sort().map((k) => `${JSON.stringify(k)}:${canon(value[k])}`).join(',')}}`;
};
const deepEqual = (a, b) => canon(a) === canon(b);

/**
 * 去掉美术 URL 里的内容哈希段（`/assets/~0123456789abcdef/x.png` → `/assets/x.png`）。
 * `/data/assets.json` 现在由 `assetViews` 服务（每个 URL 带文件内容哈希），而这一份脚本比的是**合并数据本身**；
 * 哈希本身的正确性由 `tools/smoke-asset-index.mjs` 对拍。
 */
const unhashUrl = (u) => (typeof u === 'string' ? u.replace(/^\/(assets|fonts|media)\/~[0-9a-f]{16}\//, '/$1/') : u);
const unhash = (v) => {
  if (typeof v === 'string') return unhashUrl(v);
  if (Array.isArray(v)) return v.map(unhash);
  if (v && typeof v === 'object') {
    const out = {};
    for (const [k, x] of Object.entries(v)) out[k] = unhash(x);
    return out;
  }
  return v;
};

// ---- ① 期望值（原 JS 的 loadData + 工坊 overlay）----
const { loadData } = await import(pathToFileURL(path.join(appDir, 'server', 'data.js')).href);
const quiet = { warn() {}, error() {}, info() {} };
const expected = loadData(path.join(appDir, 'data'), { workshopDir: path.join(appDir, 'workshop'), log: quiet });

// 包碰过的文件（内容层：units 落到 backups）＋ 后半段合并会改的三份（config 的战场链、support 的助战池、backups 的
// 自选池）。`assets` 等美术合并还没移植，所以不在这一份里比。
const touched = new Set(['config', 'support', 'backups']);
for (const dir of readdirSync(path.join(appDir, 'workshop'))) {
  try {
    const manifest = JSON.parse(readFileSync(path.join(appDir, 'workshop', dir, 'pack.json'), 'utf8'));
    for (const file of Array.isArray(manifest.content) ? manifest.content : []) {
      if (file === 'variants') continue;
      touched.add(file === 'units' ? 'backups' : file);
    }
  } catch { /* 没有 pack.json 的目录不是包 */ }
}
check('工坊包碰过的数据文件非空', touched.size > 0, [...touched]);

// ---- ② 逐文件对拍 ----
for (const name of [...touched].sort()) {
  const res = await fetch(`${base}/data/${name}.json`, { cache: 'no-store' });
  check(`GET /data/${name}.json 200`, res.status === 200, res.status);
  const actual = await res.json();
  const want = expected[name];
  check(`/data/${name}.json 与 JS 合并结果一致`, deepEqual(actual, want), {
    actualKeys: actual && typeof actual === 'object' ? Object.keys(actual).length : typeof actual,
    wantKeys: want && typeof want === 'object' ? Object.keys(want).length : typeof want,
  });
  if (name === touched.values().next().value) {
    // ETag / 304 在第一个文件上验一次就够
    const etag = res.headers.get('etag');
    check('合并体带 ETag（"ws-…"）', !!etag && /^"ws-[0-9a-f]{20}"$/.test(etag), etag);
    const again = await fetch(`${base}/data/${name}.json`, { headers: { 'If-None-Match': etag } });
    check('If-None-Match 命中回 304', again.status === 304, again.status);
  }
}

// ---- ③ 素材表（assets.json 的合并点）----
// 服务出去的 `assets.json` 是 `assetViews` 的视图：先在合并对象上并进本地干员素材（`mergeLocalChars`），
// 再把每个美术 URL 换成带内容哈希的形式。这里把哈希段去掉、并把 `local-assets.json` 按同一条规则并进来 ——
// 哈希本身的正确性由 `tools/smoke-asset-index.mjs` 对拍。
{
  const { mergeLocalChars } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'artReferences.js')).href);
  let localDoc = null;
  try { localDoc = JSON.parse(readFileSync(path.join(appDir, 'data', 'local-assets.json'), 'utf8')); } catch { /* 没有本地素材 */ }
  const res = await fetch(`${base}/data/assets.json`, { cache: 'no-store' });
  check('GET /data/assets.json 200', res.status === 200, res.status);
  const actual = unhash(await res.json());
  const want = mergeLocalChars(expected.assets, localDoc);
  const leaves = [
    ['audio.voice', actual?.audio?.voice, want?.audio?.voice],
    ['audio.voiceLangs', actual?.audio?.voiceLangs, want?.audio?.voiceLangs],
    ['audio.sfx.units', actual?.audio?.sfx?.units, want?.audio?.sfx?.units],
    ['bonds', actual?.bonds, want?.bonds],
    ['bands', actual?.bands, want?.bands],
    ['items', actual?.items, want?.items],
    ['chars', actual?.chars, want?.chars],
    ['enemies', actual?.enemies, want?.enemies],
    ['tokens', actual?.tokens, want?.tokens],
    ['skills', actual?.skills, want?.skills],
    ['prof.sub', actual?.prof?.sub, want?.prof?.sub],
    ['skins', actual?.skins, want?.skins],
    ['modForms', actual?.modForms, want?.modForms],
    ['silentPhases', actual?.silentPhases, want?.silentPhases],
  ];
  for (const [name, a, w] of leaves) check(`assets.${name} 与 JS 合并结果一致`, deepEqual(a ?? null, w ?? null), {
    actual: a && typeof a === 'object' ? Object.keys(a).length : typeof a,
    want: w && typeof w === 'object' ? Object.keys(w).length : typeof w,
  });
  check('assets.json 整份与 JS 合并结果一致', deepEqual(actual, want));
}

// ---- ④ i18n 合并体 ----
{
  const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
  const { buildWorkshopI18nFiles } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'workshop.js')).href);
  const loaded = loadWorkshop(path.join(appDir, 'workshop'), { log: null });
  const expectedI18n = buildWorkshopI18nFiles(loaded, { log: null });
  check('工坊 i18n 语种非空', expectedI18n.size > 0, [...expectedI18n.keys()]);
  for (const [lang, buf] of expectedI18n) {
    const res = await fetch(`${base}/i18n/${lang}.json`, { cache: 'no-store' });
    check(`GET /i18n/${lang}.json 200`, res.status === 200, res.status);
    const actual = await res.json();
    check(`/i18n/${lang}.json 与 JS 合并体一致`, deepEqual(actual, JSON.parse(buf.toString('utf8'))));
  }
}

// ---- ⑤ 公告合并体（/data/notices.json 的包那一半）----
{
  const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
  const { workshopNotices } = await import(pathToFileURL(path.join(appDir, 'server', 'notices.js')).href);
  const loaded = loadWorkshop(path.join(appDir, 'workshop'), { log: null });
  const expectedNotices = workshopNotices(loaded, { changelogPath: path.join(appDir, 'CHANGELOG.md'), log: null }).body;
  const res = await fetch(`${base}/data/notices.json`, { cache: 'no-store' });
  check('GET /data/notices.json 200', res.status === 200, res.status);
  const actual = await res.json();
  check('公告合并体（引擎 + 各包）与 JS 一致', deepEqual(actual, expectedNotices), {
    actual: { announcements: actual?.announcements?.length, credits: actual?.credits?.length },
    want: { announcements: expectedNotices.announcements.length, credits: expectedNotices.credits.length },
  });
}

// ---- ⑥ /healthz（build 指纹 + content + 计数器）----
{
  const { computeBuildTag } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'buildTag.js')).href);
  const health = await (await fetch(`${base}/healthz`, { cache: 'no-store' })).json();
  check('/healthz 带 build 且与 JS computeBuildTag 一致', health.build === computeBuildTag(appDir),
    { cs: health.build, js: computeBuildTag(appDir) });
  check('/healthz.content.vanilla 是 64 位内容集身份、sets=0', /^[0-9a-f]{64}$/.test(health.content?.vanilla || '')
    && health.content?.sets === 0, health.content);
  check('/healthz 计数器齐全（sockets/sessions/rooms/matches/humans/bots/spectators）',
    ['sockets', 'sessions', 'rooms', 'matches', 'humans', 'bots', 'spectators']
      .every((k) => typeof health[k] === 'number'), health);
}

// ---- ⑦ 冲突索引 ----
const conflictRes = await fetch(`${base}/workshop-conflicts.json`, { cache: 'no-store' });
const conflictBody = await conflictRes.json();
check('/workshop-conflicts.json 与 JS 的 data.workshopConflicts 一致',
  deepEqual(conflictBody, expected.workshopConflicts ?? null),
  { actual: conflictBody == null ? null : Object.keys(conflictBody), want: expected.workshopConflicts == null ? null : Object.keys(expected.workshopConflicts) });

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
