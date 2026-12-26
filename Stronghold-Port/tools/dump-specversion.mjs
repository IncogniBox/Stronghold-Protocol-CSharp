// tools/dump-specversion.mjs
//
// 上游 0.4 `server/sim/spec.js` 的 `createBattleFromSpec` 版本守卫对拍：
//   spec.version 未登记、或与载入数据不是同一版本 ⇒ 抛错；匹配时正常建场。
// 用法：node tools/dump-specversion.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/specversion.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const { createBattleFromSpec } = await import(U('server/sim/spec.js'));
const { DataSource } = await import(U('server/sim/simdata.js'));

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), choices: read('choices.json'), items: read('items.json'),
  bonds: read('bonds.json'), garrisons: read('garrisons.json'), bands: read('bands.json'),
  config: read('config.json'),
};
const ds = new DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

const run = (version) => {
  const spec = { version, kind: 'normal', seed: 1, stageId, players: [], spawns: [], routes: [], timeLimit: 45 };
  try {
    const battle = createBattleFromSpec(spec, ds);
    return { ok: true, stageId: battle.stageId };
  } catch (e) {
    return { ok: false, error: e.message };
  }
};
put('unknown', run('nope'));
put('mismatch', run('act1autochess'));
put('match', run('act2autochess'));

writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('specversion: ' + items.length + ' items -> ' + OUT);
