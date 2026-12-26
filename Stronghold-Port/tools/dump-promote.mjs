// tools/dump-promote.mjs
//
// public/js/render/promote.js 的基线：精锐晋升（合成）时新精英 uid → 被吞掉的普通复制体。
// 用法：node tools/dump-promote.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/promote.dump.json');

const origError = console.error;
console.error = () => {};
const P = await import('../reference/app/public/js/render/promote.js');
console.error = origError;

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// 棋子记录：baseId / isGolden
const chess = {
  opA: { baseId: 'opA', isGolden: false },
  opA2: { baseId: 'opA', isGolden: false },
  opAE: { baseId: 'opA', isGolden: true },
  opB: { baseId: 'opB', isGolden: false },
  opBE: { baseId: 'opB', isGolden: true },
  opC: { baseId: 'opC', isGolden: false },
};
const chessOf = (id) => chess[id];

const entry = (uid, area, kind, id, golden) => ({ uid, area, piece: { kind, id, golden } });
const slim = (e) => [e.uid, e.area, e.piece.kind, e.piece.id, !!e.piece.golden];
const outJson = (m) => [...m.entries()]
  .map(([uid, copies]) => [uid, copies.map(slim)])
  .sort((a, b) => a[0] - b[0]);

const cases = [];
const run = (name, prev, next) => {
  const m = P.promotionsOf(prev, next, chessOf);
  cases.push({ name, out: outJson(m), prev: prev.map((e) => [e.uid, e.area, e.piece.kind, e.piece.id, !!e.piece.golden]), next: next.map((e) => [e.uid, e.area, e.piece.kind, e.piece.id, !!e.piece.golden]) });
};

run('simple', [entry(1, 'hand', 'chess', 'opA', false)], [entry(2, 'hand', 'chess', 'opAE', false)]);
run('twoBases', [
  entry(1, 'hand', 'chess', 'opA', false),
  entry(2, 'board', 'chess', 'opA2', false),
  entry(3, 'hand', 'chess', 'opB', false),
], [
  entry(10, 'hand', 'chess', 'opAE', false),
  entry(11, 'board', 'chess', 'opBE', false),
]);
run('noCopies', [entry(1, 'hand', 'chess', 'opA', false)], [entry(2, 'hand', 'chess', 'opBE', false)]);
run('alreadyThere', [
  entry(1, 'hand', 'chess', 'opA', false),
  entry(2, 'hand', 'chess', 'opAE', false),
], [entry(2, 'hand', 'chess', 'opAE', false), entry(3, 'hand', 'chess', 'opA2', false)]);
run('itemIgnored', [
  entry(1, 'hand', 'item', 'opA', false),
  entry(2, 'hand', 'chess', 'opA2', false),
], [entry(3, 'hand', 'chess', 'opAE', false)]);
run('goldenPiece', [
  entry(1, 'hand', 'chess', 'opA', false),
  entry(2, 'hand', 'chess', 'opC', true),
], [entry(3, 'hand', 'chess', 'opAE', false)]);
run('emptyPrev', [], [entry(1, 'hand', 'chess', 'opAE', false)]);
run('notEliteNext', [entry(1, 'hand', 'chess', 'opA', false)], [entry(2, 'hand', 'chess', 'opA2', false)]);

add('promote.of', { cases: cases.map((c) => ({ name: c.name, out: c.out })) }, { chess, cases });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
