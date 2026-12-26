// tools/dump-fallbackfield.mjs
//
// public/js/ui/fallbackField.js 的纯助手对拍：fallbackTileClass / fallbackFloat。两个函数无外部依赖，按名字截出即可。
// 用法：node tools/dump-fallbackfield.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fallbackfield.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/fallbackField.js'), 'utf8');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const F = new Function([grab('fallbackTileClass'), grab('fallbackFloat')].join('\n') +
  '\nreturn { fallbackTileClass, fallbackFloat };')();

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

const TILES = {
  r: { buildable: 'MELEE' },
  S: {}, E: {},
  '-': { buildable: 'NONE' },
  '^': { height: 'HIGH', buildable: 'MELEE' },
  'v': { height: 'HIGH', buildable: 'NONE' },
  '~': { special: 'mire', buildable: 'MELEE' },
  m: { buildable: 'MELEE' },
  g: { buildable: 'MELEE' }, d: { buildable: 'MELEE' }, i: { buildable: 'MELEE' },
  f: { tileKey: 'tile_forbidden' },
};
const STAGES = [
  null, {},
  { rows: ['rS-', '^v~', 'mgd', 'ifr'], tiles: TILES },
  { rows: 'x', tiles: TILES },
  { rows: ['r'], tiles: null },
  { rows: [null, 'S'], tiles: TILES },
];
const CELLS = [[0, 0], [0, 1], [0, 2], [1, 0], [1, 1], [1, 2], [2, 0], [2, 1], [2, 2], [3, 0], [3, 1], [3, 2], [0, 9], [9, 0], [1.5, 0], ['1', 1], [null, 0]];

const EVENTS = [
  [['dmg', 3, 12, 'phys']],
  [['dmg', 3, 0, 'arts']],
  [['dmg', 3, -5, 'true']],
  [['dmg', 3, '7', 'true']],
  [['heal', 4, 6]],
  [['heal', 4, 0]],
  [['fx', 'dodge', 0, 0, { num: 'm', id: 9 }]],
  [['fx', 'dodge', 0, 0, { num: 'x', id: 9 }]],
  [['dmg', 3, 12, 'phys', 'r']],
  [['dmg', 3, 0, 'phys', 'r']],
  [['dmg', 3, 'x', 'phys', 'r']],
  [['spawn', 1]],
  ['x'],
  [null],
];
const SETTINGS = [
  {}, { damageNumbers: true }, { damageNumbers: true, officialDamageNumbers: true },
  { damageNumbers: false, officialDamageNumbers: true }, { damageNumbers: true, officialDamageNumbers: false },
  { damageNumbers: 1, officialDamageNumbers: 1 },
];

const outs = {
  tiles: STAGES.flatMap((st) => CELLS.map(([r, c]) => F.fallbackTileClass(st, r, c))),
  floats: SETTINGS.flatMap((s) => EVENTS.map(([e]) => F.fallbackFloat(e, s))),
};

const checks = [{
  name: 'fallbackfield',
  out: canon(outs),
  spec: { stages: STAGES, cells: CELLS, events: EVENTS.map(([e]) => e), settings: SETTINGS },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
