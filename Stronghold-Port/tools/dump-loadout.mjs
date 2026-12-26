// shared/loadoutRecord.js 的对拍基线：真实记录 × 技能/模组/潜能配置。
// 用法：node tools/dump-loadout.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as L from '../reference/app/shared/loadoutRecord.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/loadout.dump.json');
const chess = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/chess.json'), 'utf8'));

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

const withMods = Object.keys(chess).filter((id) => Array.isArray(chess[id].modules) && chess[id].modules.length).sort();
const withSkills = Object.keys(chess).filter((id) => Array.isArray(chess[id].skills) && chess[id].skills.length).sort();
const pick = [...new Set([...withMods.slice(0, 5), ...withSkills.slice(0, 5)])].slice(0, 8);

const loadoutsFor = (rec) => {
  const ls = [null, {}, { potential: 1 }, { potential: 6 }];
  if (Array.isArray(rec.skills)) for (const s of rec.skills.slice(0, 3)) ls.push({ skill: s.index }, { skillIndex: s.index, potential: 2 });
  if (Array.isArray(rec.modules)) {
    ls.push({ moduleId: 'none' });
    for (const m of rec.modules.slice(0, 3)) ls.push({ moduleId: m.uniEquipId });
  }
  return ls;
};

const cases = [];
for (const id of pick) {
  const rec = chess[id];
  for (const lo0 of loadoutsFor(rec)) {
    const lo = L.resolveRecordLoadout(rec, lo0);
    const applied = L.loadoutRecord(rec, lo);
    cases.push({
      id, lo: lo0,
      resolved: canon(lo),
      applied: canon(applied),
      range: canon(L.attackRangeGrid(applied)),
      ext: L.traitRangeExtend(applied),
    });
  }
}

const grids = [
  [[0, 0], [1, 0], [-1, 0]],
  [[0, 0, 1], [2.5, 1], [1, 3], ['x', 2], [1, 2]],
  [[0, 0], [0, 0], [1, 2]],
];
const extended = [];
for (const g of grids) for (const e of [0, 1, 2, 3.7, -1, 100]) extended.push({ g, e, out: canon(L.extendedGrid(g, e)) });

const dump = { pick, cases, extended };
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'cases', cases.length);
