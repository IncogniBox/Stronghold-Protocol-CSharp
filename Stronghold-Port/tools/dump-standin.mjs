// shared/standIn.js 的对拍基线：真实 chess.json + backups.json。
// 用法：node tools/dump-standin.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/shared/standIn.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/standin.dump.json');
const chess = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/chess.json'), 'utf8'));
const backups = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/backups.json'), 'utf8'));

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

const ids = Object.keys(chess).sort();
const statuses = [undefined, null, {}, { phase: 0, level: 1, skillLevel: 1, equipLevel: 0 }, { phase: 2, level: 60, skillLevel: 7, equipLevel: 3 }];

const dump = {
  statusKeys: statuses.map((s) => ({ s: s ?? null, out: S.statusKey(s) })),
  isDroppable: ids.map((id) => ({ id, out: S.isDroppableChess(chess[id]) })),
  standIn: [],
  compose: [],
  unitForms: [],
};

for (const id of ids) {
  const rec = chess[id];
  const b = rec.backup;
  if (!b || !b.charId) continue;
  const out = S.standInRecord(rec, backups);
  dump.standIn.push({ id, out: canon(out) });
  const f = S.unitForm(backups, b.charId, rec.status);
  dump.unitForms.push({ id, out: f ? canon(f) : 'null' });
}

// composeUnitRecord：挑几条 NORMAL 棋子，换技能 / 模组 / 空的 bonds
for (const id of ids.filter((x) => chess[x].backup && chess[x].chessType === 'NORMAL').slice(0, 4)) {
  const rec = chess[id];
  const b = rec.backup;
  const unit = backups.units?.[b.charId];
  const form = S.unitForm(backups, b.charId, rec.status);
  if (!unit || !form) continue;
  const sels = [
    { skillIndex: b.skillIndex, moduleId: b.uniEquipId ?? null, standInFor: rec.charId },
    { skillIndex: undefined, moduleId: null, standInFor: null },
    { skillIndex: form.skills?.[0]?.index, moduleId: form.modules?.[0]?.uniEquipId ?? null, bonds: [], standInFor: 'x' },
  ];
  for (const sel of sels) {
    dump.compose.push({ id, sel, out: canon(S.composeUnitRecord(rec, unit, form, sel)) });
  }
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'standIn', dump.standIn.length, 'compose', dump.compose.length);
