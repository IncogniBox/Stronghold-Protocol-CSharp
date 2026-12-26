// shared/potential.js 的对拍基线：真实 data/chess.json 记录在 6 个潜能档下的形态 + 练度 + 自持有判定。
// 用法：node tools/dump-potential.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as P from '../reference/app/shared/potential.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/potential.dump.json');
const chess = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/chess.json'), 'utf8'));
const effects = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/effects.json'), 'utf8'));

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

// 只取「在满潜以下真的有变化」的记录，覆盖 potDown 与带链天赋
const ids = Object.keys(chess).filter((id) => P.hasPotentialData(chess[id])).sort();
const pick = ids.slice(0, 10);

const atRankCases = [];
for (const id of pick) {
  for (const rank of [0, 1, 2, 3, 4]) atRankCases.push({ id, rank, out: canon(P.atRank(chess[id], rank)) });
  for (const p of [1, 2, 3, 4, 5, 6, null]) atRankCases.push({ id, potential: p, out: canon(P.atPotential(chess[id], p)) });
  atRankCases.push({ id, strip: true, out: canon(P.stripPotential(chess[id])) });
}

const talentCases = [];
for (const id of pick) {
  const lists = [chess[id].talents, chess[id].talentsBase, ...(chess[id].modules || []).map((m) => m && m.talentChanges)];
  for (const list of lists) {
    if (!Array.isArray(list)) continue;
    for (const t of list) {
      if (!t || (!('potMin' in t) && !('potBelow' in t))) continue;
      for (const rank of [0, 2, 4, 5]) talentCases.push({ t, rank, out: canon(P.talentAtRank(t, rank)) });
    }
  }
}

const cultivate = [0, 1, 2, 3, 4, -1, 1.5, null].map((c) => ({ c, out: P.cultivateMul(effects, c) }));
const cultivated = [0, 1, 2, 3].map((c) => {
  const mul = P.cultivateMul(effects, c);
  return { c, mul, out: canon(P.cultivatedStats({ atk: 100, def: 50, maxHp: 1000, extra: 'x' }, mul)) };
});

const rec = chess[pick[0]];
const opsCases = [
  null, {},
  { [rec.charId]: { potential: 1, cultivate: 0 } },
  { [rec.charId]: { potential: 6, cultivate: 3 } },
  { [rec.charId]: { potential: 2, cultivate: 9 } },
].map((ops) => ({ ops, out: P.cultivationOf(rec, ops) }));

const dump = {
  pick, atRankCases, talentCases, cultivate, cultivated, opsCases,
  constants: {
    POTENTIAL_MIN: P.POTENTIAL_MIN, POTENTIAL_MAX: P.POTENTIAL_MAX, POTENTIAL_DEFAULT: P.POTENTIAL_DEFAULT,
    FULL_RANK: P.FULL_RANK, CULTIVATE_EFFECTS: P.CULTIVATE_EFFECTS, CULTIVATE_MAX: P.CULTIVATE_MAX, CULTIVATE_DEFAULT: P.CULTIVATE_DEFAULT,
  },
  hasPotentialData: [...new Set([...Object.keys(chess).slice(0, 12), ...ids])].map((id) => ({ id, out: P.hasPotentialData(chess[id]) })),
};

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'records', pick.length, 'atRank', atRankCases.length, 'talents', talentCases.length);
