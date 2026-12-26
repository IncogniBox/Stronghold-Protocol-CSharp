// tools/dump-operatorTraits.mjs
//
// public/js/battle/operatorTraits.js 的对拍：声明式特质运行时里**可判定的那部分**。
// 这个模块顶层没有依赖（Battle / vocab / support 都是 install 时动态 import），所以 dump 里用
// `installOperatorTraits(raw, base)` 把 base 指向一组桩模块，再通过假 Battle 的 `_setupUnit` 驱动真代码。
// 产出：表过滤 / 三道安装门 / charId+elite 匹配 / 条件拆分 / selfActive 展开 / layers 预算 getter /
// 层路由键与 addLayers 改写 / elementBurst 的冷却与 deploySeq 重置。
// 用法：node tools/dump-operatorTraits.mjs
import { writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { tmpdir } from 'node:os';
import { installOperatorTraits } from '../reference/app/public/js/battle/operatorTraits.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'operatortraits.dump.json');
const STUBS = join(tmpdir(), 'sp-optraits-stubs');

rmSync(STUBS, { recursive: true, force: true });
mkdirSync(join(STUBS, 'content', 'dsl'), { recursive: true });
mkdirSync(join(STUBS, 'content', 'support'), { recursive: true });

writeFileSync(join(STUBS, 'Battle.js'), `
export class Battle {
  constructor(contentMode = 'full') {
    this.contentMode = contentMode; this.time = 0; this._addCalls = []; this._events = [];
    this._players = { p1: { bonds: { bA: { active: true }, bB: { active: false } } } };
  }
  _setupUnit(unit) { return { kit: 'base' }; }
  addLayers(playerId, id, n, reason, opts = {}) {
    this._addCalls.push({ playerId, id, n, reason, source: opts.source === undefined ? null : 'src' });
  }
  on(evt, fn, opts) { this._events.push({ evt, fn, opts }); }
  getPlayer(id) { return this._players[id] ?? null; }
}
globalThis.__Battle = Battle;
`);

writeFileSync(join(STUBS, 'content', 'dsl', 'vocab.js'), `
globalThis.__vocabLog = [];
globalThis.__runCount = 0;
export const DEFAULT_BUDGET = 'BUDGET';
export const makeRuntime = (battle, unit, env, ctx) => ({ env, ctx });
export const resolveValue = (v) => (typeof v === 'number' ? v : 0);
export const evalCond = () => true;
export const runActions = () => { globalThis.__runCount += 1; return true; };
export const installTrigger = (entry, battle, unit, env) => {
  globalThis.__vocabLog.push({
    entry,
    env: {
      bb: env.bb,
      budget: env.budget,
      pluginId: env.pluginId,
      chessIsRaw: env.chess === unit.def.raw,
      defIsUnitDef: env.def === unit.def,
      specWhen: env.spec?.talents?.length ?? null,
    },
  });
};
`);

writeFileSync(join(STUBS, 'content', 'support', 'index.js'), `
export const unitBonds = (unit) => unit.bonds ?? [];
`);

const BASE = pathToFileURL(STUBS + '/').href;
const { Battle } = await import(pathToFileURL(join(STUBS, 'Battle.js')).href);

// ---- 夹具 -------------------------------------------------------------------------------------------
const UNIT = (charId, golden, extra = {}) => ({
  kind: 'op', side: 'ally', deployed: true, alive: true, hidden: false, removed: false,
  ownerId: 'p1', deploySeq: 1, mem: {}, bonds: ['bA', 'bB'],
  def: { charId, raw: { isGolden: golden }, skill: { bb: { atk: 3 } } },
  ...extra,
});

const G1 = {
  id: 'g1', operatorTrait: {
    charId: 'c1', elite: false, pluginId: 'pl1', spec: {
      talents: [{
        when: 'always', cooldown: 0, if: { extra: 1 },
        do: [
          { key: 'self', layers: { bond: 'selfActive' } },
          { key: 'budget', layers: { amount: 5, maxPerBattle: 7, activeOnly: true, bond: 'bA' } },
        ],
      }],
    },
  },
};

const G2 = {
  id: 'g2', operatorTrait: {
    charId: 'c2', elite: true, pluginId: 'pl2',
    spec: {
      budget: 'B2',
      talents: [{
        when: 'elementBurst', cooldown: 2,
        if: { element: 'fire', targetOnField: true, selfOnField: true, extra: 1 },
        do: [{ key: 'burst', layers: { amount: 5, maxPerBattle: 3, activeOnly: false, bond: 'bB' } }],
      }],
    },
  },
};

const RAW_EMPTY = { garrisons: { g0: { id: 'g0' } } };
const RAW_ONE = { garrisons: { g0: { id: 'g0' }, g1: G1 } };
const RAW_TWO = { garrisons: { g0: { id: 'g0' }, g1: G1, g2: G2 } };

// ---- 观测 -------------------------------------------------------------------------------------------
const out = [];
const rec = (name, v) => out.push({ name, ...v });
const hold = () => { globalThis.__vocabLog = []; globalThis.__runCount = 0; };
const layersView = (layers) => (layers ? {
  keys: Object.keys(layers).sort(),
  hasMax: 'maxPerBattle' in layers,
  hasActiveOnly: 'activeOnly' in layers,
  bond: layers.bond ?? null,
  amountIsGetter: typeof Object.getOwnPropertyDescriptor(layers, 'amount')?.get === 'function',
} : null);

const drive = async (raw, battle, unit) => {
  await installOperatorTraits(raw, BASE);
  hold();
  const kit = battle._setupUnit(unit);
  return { kit, log: globalThis.__vocabLog, events: battle._events };
};

// 1. 空表：整段恢复原函数，不装任何东西。
{
  const r = await drive(RAW_EMPTY, new Battle(), UNIT('c1', false));
  rec('empty-table', { kit: r.kit, logLen: r.log.length, events: r.events.length });
}

// 2. 有表 → 再装空表：表被清掉，恢复原函数。
{
  const b = new Battle();
  await installOperatorTraits(RAW_ONE, BASE);
  await installOperatorTraits(RAW_EMPTY, BASE);
  hold();
  const kit = b._setupUnit(UNIT('c1', false));
  rec('table-then-empty', { kit, logLen: globalThis.__vocabLog.length });
}

// 3. 三道门：contentMode / kind / mem 标记。
{
  const b1 = new Battle('sim');
  rec('gate-content-mode', { logLen: (await drive(RAW_ONE, b1, UNIT('c1', false))).log.length });

  const b2 = new Battle();
  rec('gate-kind', { logLen: (await drive(RAW_ONE, b2, UNIT('c1', false, { kind: 'token' }))).log.length });

  const b3 = new Battle();
  const u3 = UNIT('c1', false);
  u3.mem.operatorTraitsInstalled = true;
  rec('gate-mem', { logLen: (await drive(RAW_ONE, b3, u3)).log.length, flag: u3.mem.operatorTraitsInstalled });
}

// 4. charId + elite（=== !!isGolden）匹配。
{
  const mk = async (charId, golden) => {
    const r = await drive(RAW_TWO, new Battle(), UNIT(charId, golden));
    return { log: r.log.length, events: r.events.filter((x) => x.evt === 'elementBurst').length };
  };
  rec('match', {
    hit: await mk('c1', false),
    eliteOnGolden: await mk('c2', true),
    eliteOnPlain: await mk('c2', false),
    plainOnGolden: await mk('c1', true),
    otherChar: await mk('c3', false),
  });
}

// 5. 条件拆分 + env（bb 回退 / budget 默认 / spec）。
{
  const r = await drive(RAW_ONE, new Battle(), UNIT('c1', false));
  const e = r.log[0];
  rec('install-shape', {
    logLen: r.log.length,
    when: e.entry.when,
    ifKeys: Object.keys(e.entry.if).sort(),
    ifExtra: e.entry.if.extra,
    env: e.env,
    doLen: e.entry.do.length,
  });
}

// 6. selfActive 展开 + 预算层视图。
{
  const r = await drive(RAW_ONE, new Battle(), UNIT('c1', false));
  const doNode = r.log[0].entry.do;
  rec('lower-shape', {
    len: doNode.length,
    keys: doNode.map((x) => Object.keys(x).sort()),
    bonds: doNode.map((x) => layersView(x.layers).bond),
    views: doNode.map((x) => layersView(x.layers)),
  });
}

// 7. 预算 getter：activeOnly / cap / used 累积。
{
  const b = new Battle();
  const r = await drive(RAW_ONE, b, UNIT('c1', false));
  const doNode = r.log[0].entry.do;
  const A = doNode[2].layers;
  const first = [A.amount, A.amount, A.amount, A.amount];
  b._players.p1.bonds.bA.active = false;
  const off = [A.amount, A.amount];
  b._players.p1.bonds.bA.active = true;
  const back = [A.amount];
  rec('layers-budget', { first, off, back });
}

// 8. 层路由键 + addLayers 改写。
{
  const b = new Battle();
  const u = UNIT('c1', false);
  const r = await drive(RAW_ONE, b, u);
  const key = r.log[0].entry.do[0].layers.bond;
  const other = UNIT('c1', false);
  b.addLayers('p1', key, 4, 'plugin:pl1', { source: u });
  b.addLayers('p1', key, 5, 'plugin:pl1', { source: other });
  b.addLayers('p1', key, 6, 'plugin:other', { source: u });
  b.addLayers('p1', 'plain', 7, 'plugin:pl1', { source: u });
  rec('route', { key, calls: b._addCalls });
}

// 9. elementBurst：条件 / 冷却 / deploySeq 重置。
{
  const b = new Battle();
  const u = UNIT('c2', true);
  b.contentMode = 'full';
  const r = await drive(RAW_TWO, b, u);
  const ev = r.events.find((x) => x.evt === 'elementBurst');
  const fire = (t, ctx) => { b.time = t; globalThis.__runCount = 0; ev.fn(ctx); return globalThis.__runCount; };
  const ok = { element: 'fire', target: { alive: true, side: 'enemy' } };
  const wrongEl = { element: 'water', target: { alive: true, side: 'enemy' } };
  const deadTarget = { element: 'fire', target: { alive: false, side: 'enemy' } };
  rec('element-burst', {
    hasEvent: !!ev,
    ownerIsUnit: ev?.opts.owner === u,
    wrongEl: fire(1, wrongEl),
    deadTarget: fire(1, deadTarget),
    first: fire(1, ok),
    tooSoon: fire(2.5, ok),
    epsilon: fire(2.9999999, ok),
    later: fire(3.2, ok),
    redeploy: (() => { u.deploySeq = 2; return fire(3.3, ok); })(),
    afterRedeploy: fire(3.4, ok),
  });
}

// ---- 写成 dump --------------------------------------------------------------------------------------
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

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{
    name: 'operatortraits',
    spec: { rawEmpty: RAW_EMPTY, rawOne: RAW_ONE, rawTwo: RAW_TWO },
    out: canon({ cases: out }),
  }],
}, null, 1));
console.log('wrote', OUT);
