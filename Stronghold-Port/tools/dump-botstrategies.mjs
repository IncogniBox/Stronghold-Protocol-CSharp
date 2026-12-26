// tools/dump-botstrategies.mjs
//
// 上游 0.4 `server/match/botStrategies.js` 的策略选择对拍：getBotStrategy / getBotStrategySeats。
// 用法：node tools/dump-botstrategies.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/botstrategies.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const S = await import(pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2',
  'server/match/botStrategies.js')).href);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'number') return JSON.stringify(v);
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const tryOut = (fn) => {
  try { return { ok: fn() }; } catch (e) { return { error: e.message }; }
};

const CHECKS = [];
const add = (name, out) => CHECKS.push({ name, out: canon(out) });

add('ids', ['legacy', 'ioleta', 'adaptive', 'ioleta-adaptive', 'external', '', undefined].map((sel) =>
  tryOut(() => S.getBotStrategy(sel).id)));
add('unknown', tryOut(() => S.getBotStrategy('nope')));
add('seats', [
  tryOut(() => Object.fromEntries(Object.entries(S.getBotStrategySeats('0:ioleta,3:adaptive')).map(([k, v]) => [k, v.id]))),
  tryOut(() => Object.fromEntries(Object.entries(S.getBotStrategySeats({ 1: 'adaptive' })).map(([k, v]) => [k, v.id]))),
  tryOut(() => S.getBotStrategySeats(undefined)),
  tryOut(() => S.getBotStrategySeats('')),
  tryOut(() => S.getBotStrategySeats('4:legacy')),
  tryOut(() => S.getBotStrategySeats('0:')),
  tryOut(() => S.getBotStrategySeats('0:legacy,0:ioleta')),
  tryOut(() => S.getBotStrategySeats('0:legacy,1:legacy,2:legacy,3:legacy,0:legacy')),
  tryOut(() => S.getBotStrategySeats('0:nope')),
]);

writeFileSync(OUT, JSON.stringify({ checks: CHECKS }, null, 1));
console.log('wrote', OUT, 'checks', CHECKS.length);
