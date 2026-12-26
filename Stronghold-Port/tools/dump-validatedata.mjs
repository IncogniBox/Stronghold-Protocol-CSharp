// tools/dump-validatedata.mjs
//
// shared/plugins/validate.js 的运行期面对拍：checkData / validateData。
// 数据 = reference/app/data 的原版表；用例用「变异指令」在两侧构造同样的 data。
// 用法：node tools/dump-validatedata.mjs
import { writeFileSync, mkdirSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'validatedata.dump.json');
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

const chessId = 'chess_char_1_01_a';
const waveId = Object.keys(base.waves)[0];
const stageId = Object.keys(base.stages)[0];
const enemyId = Object.keys(base.enemies)[0];
const effectId = Object.keys(base.effects)[0];
const itemId = Object.keys(base.items)[0];
const garrisonId = Object.keys(base.garrisons)[0];
const modeId = Object.keys(base.config.modes)[0];
const unitId = Object.keys(base.backups.units)[0];
const spawnRow = clone(base.waves[waveId].spawns[0]);

const cases = [
  { name: 'base' },
  { name: 'base vanilla', vanilla: true },
  { name: 'drop enemies', muts: [{ path: ['enemies'], del: true }] },
  { name: 'chess key mismatch', muts: [{ path: ['chess', chessId, 'chessId'], value: 'nope' }] },
  { name: 'chess stats null', muts: [{ path: ['chess', chessId, 'stats'], value: null }] },
  { name: 'chess rangeGrid null', muts: [{ path: ['chess', chessId, 'rangeGrid'], value: null }] },
  { name: 'chess trait null', muts: [{ path: ['chess', chessId, 'trait'], value: null }] },
  { name: 'chess skills empty', muts: [{ path: ['chess', chessId, 'skills'], value: [] }] },
  {
    name: 'chess skills duplicate',
    muts: [{ path: ['chess', chessId, 'skills'], value: (() => {
      const s = clone(base.chess[chessId].skills[0]);
      return [s, clone(s)];
    })() }],
  },
  {
    name: 'chess skill type',
    muts: [{ path: ['chess', chessId, 'skills', 0, 'skillType'], value: 'NOPE' }],
  },
  {
    name: 'chess talentMods with kitRef',
    muts: [{ path: ['chess', chessId, 'talentMods'], value: {} },
      { path: ['chess', chessId, 'kitRef'], value: 'kit_x' }],
  },
  { name: 'chess dsl without validator', muts: [{ path: ['chess', chessId, 'dsl'], value: { rules: [] } }] },
  { name: 'chess pair', muts: [{ path: ['chess', chessId, 'baseId'], value: 'nope' }] },
  { name: 'backups forms null', muts: [{ path: ['backups', 'units', unitId, 'forms'], value: null }] },
  {
    name: 'waves spawns 65',
    muts: [{ path: ['waves', waveId, 'spawns'], value: Array.from({ length: 65 }, () => clone(spawnRow)) }],
  },
  {
    name: 'waves count 601',
    muts: [{ path: ['waves', waveId, 'spawns'], value: [{ ...clone(spawnRow), count: 601 }] }],
  },
  {
    name: 'waves sum 800',
    muts: [{ path: ['waves', waveId, 'spawns'], value: [{ ...clone(spawnRow), count: 400 }, { ...clone(spawnRow), count: 400 }] }],
  },
  {
    name: 'waves route',
    muts: [{ path: ['waves', waveId, 'routes'], value: (() => {
      const r = clone(base.waves[waveId].routes);
      r[0].start = [1];
      return r;
    })() }],
  },
  {
    name: 'waves branch',
    muts: [{ path: ['waves', waveId, 'branches'], value: { B1: [null] } }],
  },
  {
    name: 'stage glyph',
    muts: [{ path: ['stages', stageId, 'rows'], value: ['~'.repeat(21)].concat(new Array(18).fill(base.stages[stageId].rows[0])) }],
  },
  { name: 'config modes null', muts: [{ path: ['config', 'modes'], value: null }] },
  { name: 'mode rounds null', muts: [{ path: ['config', 'modes', modeId, 'rounds'], value: null }] },
  { name: 'enemy skills string', muts: [{ path: ['enemies', enemyId, 'skills'], value: 'x' }] },
  { name: 'enemy times 101', muts: [{ path: ['enemies', enemyId, 'talents', 'bb', 'times'], value: 101 }] },
  {
    name: 'effect gain count',
    muts: [{ path: ['effects', effectId, 'buffs'], value: [{ key: 'global_special_choice_gain_equip', bb: { count: 100 } }] }],
  },
  { name: 'item effectRef', muts: [{ path: ['items', itemId, 'effectRef'], value: 'nope' }] },
  {
    name: 'garrison effectKey', vanilla: true,
    muts: [{ path: ['garrisons', 'zzz_new'], value: { garrisonId: 'zzz_new', effectKey: 'nope' } }],
  },
  {
    name: 'effect buff key', vanilla: true,
    muts: [{ path: ['effects', 'zzz_new'], value: { effectId: 'zzz_new', buffs: [{ key: 'nope' }] } }],
  },
  {
    name: 'mode inactive enemy', 
    muts: [{ path: ['config', 'modes', modeId, 'inactiveEnemyKeys'], value: ['nope'] }],
  },
  {
    name: 'mode boss weight',
    muts: [{ path: ['config', 'modes', modeId, 'bossWeights'], value: { nope: 1 } }],
  },
  {
    name: 'bounds bb', vanilla: true,
    muts: [{ path: ['chess', chessId, 'skill', 'bb', 'atk'], value: 1e9 }],
  },
  {
    name: 'bounds offer', vanilla: true,
    muts: [{ path: ['config', 'economy', 'rewardOffer', 'count'], value: 7 }],
  },
  {
    name: 'chess bonds string',
    muts: [{ path: ['chess', chessId, 'bonds'], value: 'x' }],
  },
  {
    name: 'bond thresholds missing',
    muts: [{ path: ['bonds', Object.keys(base.bonds)[0], 'thresholds'], value: [] }],
  },
];

const run = (c) => {
  const data = clone(base);
  for (const m of c.muts || []) (m.del ? delPath : setPath)(data, m.path, m.value);
  const opts = c.vanilla ? { vanilla: base } : {};
  return V.validateData(data, opts);
};

const out = cases.map((c) => ({
  name: c.name, muts: c.muts || [], vanilla: !!c.vanilla, out: canon(run(c)),
}));

const checks = [{ name: 'validatedata', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'cases', out.length, 'outlen', canon(out).length);
