// tools/dump-sweep.mjs
//
// screens/sweep.js 的纯逻辑对拍：enemyGrade / codexEnemies / bossEnemyKeys。
// 用法：node tools/dump-sweep.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sweep.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/screens/sweep.js'), 'utf8');
// 0.4 的评级改由 factions.json 的 handbookLevels 驱动（0.3.1 的 CUTS / GRADES 常量已删）。
const FACTIONS = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/factions.json'), 'utf8'));
const LEVELS = FACTIONS.handbookLevels;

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
const API = new Function('data', [
  grab('enemyGrade'), grab('codexEnemies'), grab('bossEnemyKeys'),
  'return { enemyGrade, codexEnemies, bossEnemyKeys };',
].join('\n'))({ get: (k) => (k === 'factions' ? FACTIONS : null) });

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const GRADE_CASES = [
  // 真实 handbookLevels（10 档 E…SS）的边界
  { key: 'maxHp', v: 0 }, { key: 'maxHp', v: 999 }, { key: 'maxHp', v: 1000 }, { key: 'maxHp', v: 3500 },
  { key: 'interval', v: 6.9 }, { key: 'interval', v: 5 }, { key: 'interval', v: 0.8 },
  { key: 'res', v: '50' }, { key: 'res', v: 'x' }, { key: 'res', v: null }, { key: 'res', v: true },
  { key: 'moveSpeed', v: 2 }, { key: null, v: 1 }, { key: 'elementRes', v: 3 }, { key: 'min', v: 1 },
  // 显式 levels：上边界开区间 / 末档 null 上界 / 缺 level 名 / 坏 band
  { key: 'atk', v: 99, levels: [{ level: 'X', atk: [0, 100] }, { level: 'Y', atk: [100, null] }] },
  { key: 'atk', v: 100, levels: [{ level: 'X', atk: [0, 100] }, { level: 'Y', atk: [100, null] }] },
  { key: 'atk', v: 5, levels: [{ atk: [0, 10] }] },
  { key: 'atk', v: 5, levels: [{ level: 'Z', atk: 'bad' }, { level: 'W', atk: [0, 10] }] },
];
const LIST_CASES = [
  { list: null },
  { list: [{ key: 'enemy_10', name: 'A' }, { key: 'enemy_2', name: 'B' }, { key: 'enemy_2_b', name: 'B2' }, { key: 'x', name: 'X' }] },
  {
    list: [{ key: 'enemy_1', handbookIndex: 5, name: 'N' }, { key: 'enemy_1_alt', handbookIndex: 5, name: 'N' },
      { key: 'enemy_1_hidden', handbookIndex: 5, name: 'N2' }, { key: 'enemy_3', handbookIndex: 5, name: 'N' }],
  },
  { list: [{ key: 'enemy_1', tokenOnly: true }, { key: 'enemy_2' }] },
  { list: [null, 'x', { name: 'no key' }, { key: 5 }] },
];
const BOSS_CASES = [
  null, {}, { enemyKey: 'a' },
  { enemyKey: 'a', escortsByTemplate: { t1: [{ key: 'b' }, { key: 'a' }], t2: [{ key: '' }, { key: 5 }] } },
  { enemyKey: 5 },
];

const gradeOut = GRADE_CASES.map((c) => API.enemyGrade(c.key, c.v, c.levels));
const listOut = LIST_CASES.map((c) => API.codexEnemies(c.list).map((e) => e.key));
const bossOut = BOSS_CASES.map((b) => API.bossEnemyKeys(b));

const checks = [
  { name: 'grade', out: canon(gradeOut), spec: { cases: GRADE_CASES, levels: LEVELS } },
  { name: 'codex', out: canon(listOut), spec: { cases: LIST_CASES } },
  { name: 'bosskeys', out: canon(bossOut), spec: { cases: BOSS_CASES } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
