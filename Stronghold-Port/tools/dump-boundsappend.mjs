// tools/dump-boundsappend.mjs
//
// shared/plugins/officialBounds.js 的写入面对拍：appendOfficialBounds / officialBbRange。
// 数据 = reference/app/data 的原版表；用例通过「变异指令」在两侧构造同样的 data。
// 用法：node tools/dump-boundsappend.mjs
import { writeFileSync, mkdirSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'boundsappend.dump.json');
const OB = await import('../reference/app/shared/plugins/officialBounds.js');

const TABLES = ['chess', 'backups', 'enemies', 'bands', 'bonds', 'effects', 'items', 'waves', 'choices', 'garrisons', 'tokens', 'factions', 'config'];
const read = (t) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', t + '.json'), 'utf8'));
const vanilla = Object.fromEntries(TABLES.map((t) => [t, read(t)]));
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

const run = (muts) => {
  const data = clone(vanilla);
  for (const m of muts) setPath(data, m.path, m.value);
  const bad = [];
  OB.appendOfficialBounds(data, vanilla, (path, message, code) => bad.push([path, message, code ?? null]));
  return bad;
};

const cases = [
  { name: 'clean', muts: [] },
  { name: 'bb atk huge', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'bb', 'atk'], value: 1e9 }] },
  { name: 'bb atk negative', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'bb', 'atk'], value: -1e9 }] },
  { name: 'bb interval tiny', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'bb', 'interval'], value: 0.0001 }] },
  { name: 'bb interval official', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'bb', 'interval'], value: 0.03 }] },
  { name: 'bb unknown 65', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'bb', 'zzz_unknown'], value: 65 }] },
  { name: 'bb unknown 64', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'bb', 'zzz_unknown'], value: 64 }] },
  { name: 'field spCost', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'spCost'], value: 1e9 }] },
  { name: 'enemy sp maxSp', muts: [{ path: ['enemies', 'enemy_1045_hammer', 'sp', 'maxSp'], value: 1e9 }] },
  { name: 'skill bb array', muts: [{ path: ['chess', 'chess_char_1_01_a', 'skill', 'bb', 'z1'], value: 1e9 }] },
  { name: 'offer count 7', muts: [{ path: ['config', 'economy', 'rewardOffer', 'count'], value: 7 }] },
  { name: 'offer count 0', muts: [{ path: ['config', 'economy', 'rewardOffer', 'count'], value: 0 }] },
  { name: 'offer count 6', muts: [{ path: ['config', 'economy', 'rewardOffer', 'count'], value: 6 }] },
  { name: 'offer count fraction', muts: [{ path: ['config', 'economy', 'rewardOffer', 'count'], value: 1.5 }] },
  { name: 'offer count null', muts: [{ path: ['config', 'economy', 'rewardOffer', 'count'], value: null }] },
  { name: 'faction replaced 51', muts: [{ path: ['factions', 'generation', 'maxReplacedEnemyCount'], value: 51 }] },
  { name: 'faction replaced 50', muts: [{ path: ['factions', 'generation', 'maxReplacedEnemyCount'], value: 50 }] },
  { name: 'faction replaced huge', muts: [{ path: ['factions', 'generation', 'maxReplacedEnemyCount'], value: 1e9 }] },
  { name: 'faction specialEnemyNum huge', muts: [{ path: ['factions', 'generation', 'specialEnemyNum'], value: 1e9 }] },
  { name: 'faction typeSlots', muts: [{ path: ['factions', 'generation', 'typeSlots', 'FLY'], value: 1e9 }] },
  { name: 'faction type count', muts: [{ path: ['factions', 'types', 'SPECIAL', 'count'], value: 1e9 }] },
  { name: 'faction type weight', muts: [{ path: ['factions', 'types', 'SPECIAL', 'weight'], value: 1e9 }] },
  { name: 'faction entry weight', muts: [{ path: ['factions', 'entries', 'enemy_1005_yokai_3', 'weight'], value: 1e9 }] },
  { name: 'faction entry weight string', muts: [{ path: ['factions', 'entries', 'enemy_1005_yokai_3', 'weight'], value: '9' }] },
  { name: 'no tables', drop: true, muts: [] },
];

const outCases = cases.map((c) => {
  if (c.drop) {
    const bad = [];
    OB.appendOfficialBounds({}, vanilla, (path, message, code) => bad.push([path, message, code ?? null]));
    return { name: c.name, muts: [], drop: true, out: canon(bad) };
  }
  return { name: c.name, muts: c.muts, drop: false, out: canon(run(c.muts)) };
});

const rangeKeys = ['atk', 'interval', 'cost', 'coin_cnt', 'period', 'none_key'];
const ranges = rangeKeys.map((key) => ({ key, out: canon(OB.officialBbRange(key)) }));

const out = { cases: outCases, ranges };
const checks = [{ name: 'boundsappend', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
