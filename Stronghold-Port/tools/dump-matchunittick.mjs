// tools/dump-matchunittick.mjs
//
// server/match/match/unitePhase.js 的 `_uniteTick` / `_uniteTickMany` 对拍（第 593 批）。
// 用法：node tools/dump-matchunittick.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchunittick.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const U = await import('../reference/app/server/match/match/unitePhase.js');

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
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

// `uniteLeft(battle)` 读 finished + result().perPlayer / unspawned
const mkBattle = (result) => ({ finished: true, result: () => result });

const mkHost = (opts = {}) => {
  const log = [];
  const m = Object.assign(Object.create(U.MatchUnite.prototype), {
    unitePlans: opts.plans ?? undefined,
    _uniteLeftKey: opts.key ?? null,
    markPublic() { log.push(['markPublic']); },
  });
  return { m, log };
};

const mkRunner = (ticks, battles) => ({ ticks, fields: battles.map((b) => ({ battle: b })) });

// ---- 单场地：首次发布 / 同键不重发 --------------------------------------------------------------------------------
{
  const battle = mkBattle({
    perPlayer: { p0: { leaked: [{ counted: true, sourcePlayerId: 'p0', enemyKey: 'e1' }] } },
    unspawned: [{ sourcePlayerId: 'p0' }],
  });
  const { m, log } = mkHost();
  const runner = mkRunner(30, [battle]);
  m._uniteTick(runner);
  const first = { log: log.slice(), key: m._uniteLeftKey };
  m._uniteTick(runner);
  put('tick.single', { first, second: { log, key: m._uniteLeftKey } });
  probes.push({ name: 'tick.single' });
}

// ---- 单场地：不到 30 拍 / 没有战斗 ---------------------------------------------------------------------------------
{
  const battle = mkBattle({ perPlayer: { p0: { leaked: [] } } });
  const { m, log } = mkHost();
  m._uniteTick(mkRunner(29, [battle]));
  m._uniteTick(mkRunner(30, [null]));
  put('tick.guards', { log, key: m._uniteLeftKey });
  probes.push({ name: 'tick.guards' });
}

// ---- 变体：多块场地合并 --------------------------------------------------------------------------------------------
{
  const a = mkBattle({ perPlayer: { p0: { leaked: [{ counted: true, sourcePlayerId: 'p0' }] } } });
  const b = mkBattle({
    perPlayer: { p1: { leaked: [{ counted: true, sourcePlayerId: 'p1' }] } },
    unspawned: [{ sourcePlayerId: 'p1' }, { sourcePlayerId: 'p0' }],
  });
  const { m, log } = mkHost({ plans: [{ squad: 0 }, { squad: 1 }], key: null });
  const runner = mkRunner(30, [a, b, null]);
  m._uniteTick(runner);
  const first = { log: log.slice(), key: m._uniteLeftKey };
  m._uniteTick(runner);
  put('tick.many', { first, second: { log, key: m._uniteLeftKey } });
  probes.push({ name: 'tick.many' });
}

// ---- 变体：不到 30 拍 ----------------------------------------------------------------------------------------------
{
  const a = mkBattle({ perPlayer: { p0: { leaked: [] } } });
  const { m, log } = mkHost({ plans: [{ squad: 0 }, { squad: 1 }] });
  m._uniteTick(mkRunner(5, [a]));
  put('tick.manyGuard', { log, key: m._uniteLeftKey });
  probes.push({ name: 'tick.manyGuard' });
}

// ---- 变体：计数变化后重新发布 --------------------------------------------------------------------------------------
{
  const a = mkBattle({ perPlayer: { p0: { leaked: [{ counted: true, sourcePlayerId: 'p0' }] } } });
  const { m, log } = mkHost({ plans: [{ squad: 0 }, { squad: 1 }], key: '{"p0":9}' });
  m._uniteTick(mkRunner(30, [a]));
  put('tick.changed', { log, key: m._uniteLeftKey });
  probes.push({ name: 'tick.changed' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchunittick: ' + items.length + ' items -> ' + OUT);
