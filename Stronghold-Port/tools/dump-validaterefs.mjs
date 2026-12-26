// tools/dump-validaterefs.mjs
//
// shared/plugins/validate.js 的参考面对拍：validateReferences（DATA.md §15 的引用检查）。
// 数据 = reference/app/data 的原版表；用例用「变异指令」在两侧构造同样的 data。
// 用法：node tools/dump-validaterefs.mjs
import { writeFileSync, mkdirSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'validaterefs.dump.json');
const V = await import('../reference/app/shared/plugins/validate.js');

const TABLES = ['config', 'chess', 'bonds', 'garrisons', 'items', 'bands', 'effects', 'choices', 'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups'];
const read = (t) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', t + '.json'), 'utf8'));
const base = Object.fromEntries(TABLES.map((t) => [t, read(t)]));
const clone = (v) => JSON.parse(JSON.stringify(v));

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const setPath = (obj, path, value) => {
  let cur = obj;
  for (const seg of path.slice(0, -1)) {
    if (!cur[seg] || typeof cur[seg] !== 'object' || Array.isArray(cur[seg])) cur[seg] = {};
    cur = cur[seg];
  }
  cur[path[path.length - 1]] = value;
};
const delPath = (obj, path) => {
  let cur = obj;
  for (const seg of path.slice(0, -1)) {
    if (!cur[seg] || typeof cur[seg] !== 'object') return;
    cur = cur[seg];
  }
  delete cur[path[path.length - 1]];
};

const apply = (data, muts) => {
  for (const m of muts) {
    if (m.del) delPath(data, m.path);
    else setPath(data, m.path, m.value);
  }
};

const run = (muts, opts) => {
  const data = clone(base);
  apply(data, muts);
  return V.validateReferences(data, opts ?? {});
};

// 具体 id 从真实数据里取，避免写死。
const chessId = 'chess_char_1_01_a';
const bondId = Object.keys(base.bonds)[0];
const itemId = Object.keys(base.items)[0];
const bandId = Object.keys(base.bands)[0];
const waveId = Object.keys(base.waves)[0];
const stageId = Object.keys(base.stages)[0];
const enemyId = Object.keys(base.enemies)[0];
const tokenId = Object.keys(base.tokens)[0];
const bossId = Object.keys(base.bosses)[0];
const effectId = Object.keys(base.effects)[0];
const modeId = Object.keys(base.config.modes)[0];
const factionKey = Object.keys(base.factions.entries)[0];

const cases = [
  { name: 'base', muts: [] },
  { name: 'base no owned skills', muts: [], opts: { officialOwnedSkills: false } },
  { name: 'base drop enemy', muts: [{ path: ['enemies', enemyId], del: true }] },
  { name: 'base drop bond', muts: [{ path: ['bonds', bondId], del: true }] },
  { name: 'base drop effect', muts: [{ path: ['effects', effectId], del: true }] },
  { name: 'base drop token', muts: [{ path: ['tokens', tokenId], del: true }] },
  { name: 'base drop stage', muts: [{ path: ['stages', stageId], del: true }] },
  { name: 'base drop boss', muts: [{ path: ['bosses', bossId], del: true }] },
  { name: 'chess baseId', muts: [{ path: ['chess', chessId, 'baseId'], value: 'nope' }] },
  { name: 'chess goldenId', muts: [{ path: ['chess', chessId, 'goldenId'], value: 'nope' }] },
  { name: 'chess bonds', muts: [{ path: ['chess', chessId, 'bonds'], value: ['nope'] }] },
  { name: 'chess garrisons', muts: [{ path: ['chess', chessId, 'garrisonIds'], value: ['nope'] }] },
  { name: 'chess tokens', muts: [{ path: ['chess', chessId, 'tokens'], value: ['nope'] }] },
  { name: 'chess talent token', muts: [{ path: ['chess', chessId, 'talents'], value: [{ tokenKey: 'zzz' }] }] },
  { name: 'chess no stats', muts: [{ path: ['chess', chessId, 'stats'], value: null }] },
  { name: 'chess no skill', muts: [{ path: ['chess', chessId, 'skill'], value: null }] },
  { name: 'chess no rangeGrid', muts: [{ path: ['chess', chessId, 'rangeGrid'], value: null }] },
  { name: 'chess placement', muts: [{ path: ['chess', chessId, 'placement'], value: 'MELEE' }] },
  { name: 'chess placeOnRanged false', muts: [{ path: ['chess', chessId, 'placeOnRanged'], value: false }] },
  { name: 'chess placeOnRanged ranged', muts: [{ path: ['chess', chessId, 'position'], value: 'RANGED' }, { path: ['chess', chessId, 'placeOnRanged'], value: true }] },
  { name: 'bond thresholds', muts: [{ path: ['bonds', bondId, 'thresholds'], value: [] }] },
  { name: 'bond effect', muts: [{ path: ['bonds', bondId, 'effectId'], value: 'nope' }] },
  { name: 'bond member', muts: [{ path: ['bonds', bondId, 'members'], value: ['nope'] }] },
  { name: 'item effect', muts: [{ path: ['items', itemId, 'effectId'], value: 'nope' }] },
  { name: 'item golden', muts: [{ path: ['items', itemId, 'goldenId'], value: 'nope' }] },
  { name: 'item giveBond', muts: [{ path: ['items', itemId, 'giveBondId'], value: 'nope' }] },
  { name: 'item requiresBond', muts: [{ path: ['items', itemId, 'requiresBondId'], value: 'nope' }] },
  { name: 'band effect', muts: [{ path: ['bands', bandId, 'effectId'], value: 'nope' }] },
  { name: 'band bond', muts: [{ path: ['bands', bandId, 'bondIds'], value: ['nope'] }] },
  { name: 'wave enemy', muts: [{ path: ['waves', waveId, 'spawns'], value: [{ key: 'nope', routeIndex: 0, time: 0, interval: 0, count: 1 }] }] },
  { name: 'wave route', muts: [{ path: ['waves', waveId, 'spawns'], value: [{ key: enemyId, routeIndex: 99, time: 0, interval: 0, count: 1 }] }] },
  { name: 'wave override', muts: [{ path: ['waves', waveId, 'overrides', 'nope'], value: {} }] },
  { name: 'wave branch enemy', muts: [{ path: ['waves', waveId, 'branches', 'B1'], value: [[{ key: 'nope', routeIndex: 0, time: 0, interval: 0, count: 1 }]] }] },
  { name: 'wave branch route', muts: [{ path: ['waves', waveId, 'branches', 'B1'], value: [[{ key: enemyId, routeIndex: 99, time: 0, interval: 0, count: 1 }]] }] },
  { name: 'stage rows', muts: [{ path: ['stages', stageId, 'rows'], value: ['x'] }] },
  { name: 'stage glyph', muts: [{ path: ['stages', stageId, 'rows'], value: ['?' + '?'.repeat(20)] }] },
  { name: 'mode stage', muts: [{ path: ['config', 'modes', modeId, 'stages'], value: ['nope'] }] },
  { name: 'mode bond', muts: [{ path: ['config', 'modes', modeId, 'activeBondIds'], value: ['nope'] }] },
  { name: 'mode template', muts: [{ path: ['config', 'modes', modeId, 'rounds'], value: { '1': { template: 'nope' } } }] },
  { name: 'boss enemy', muts: [{ path: ['bosses', bossId, 'enemyKey'], value: 'nope' }] },
  { name: 'faction enemy', muts: [{ path: ['factions', 'entries', factionKey, 'key'], value: 'nope' }] },
  { name: 'pool entry', muts: [{ path: ['choices', 'pools'], value: { zzz: { items: ['nope'] } } }] },
  { name: 'token stats', muts: [{ path: ['tokens', tokenId, 'stats'], value: null }] },
  { name: 'enemy stats', muts: [{ path: ['enemies', enemyId, 'stats', 'maxHp'], value: 0 }] },
  { name: 'enemy rangeRadius', muts: [{ path: ['enemies', enemyId, 'stats', 'rangeRadius'], value: -1 }] },
];

const out = cases.map((c) => ({
  name: c.name, muts: c.muts, opts: { officialOwnedSkills: c.opts ? c.opts.officialOwnedSkills !== false : true },
  out: canon(run(c.muts, c.opts)),
}));

const checks = [{ name: 'validaterefs', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'cases', out.length, 'outlen', canon(out).length);
