// tools/dump-matchplayeritems.mjs
//
// server/match/player/items.js 的对拍（g.equip / g.art / g.destroy / destroyItem / g.unequip）。
// 方法直接取自真实模块的 prototype，this 是一份按 PlayerState 字段装配的假状态。
// 用法：node tools/dump-matchplayeritems.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayeritems.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerItems } = await import('../reference/app/server/match/player/items.js');
const { PlayerBasics } = await import('../reference/app/server/match/player/basics.js');
const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerAcquire } = await import('../reference/app/server/match/player/acquire.js');
const { PlayerPlacement } = await import('../reference/app/server/match/player/placement.js');
const { PlayerPrep } = await import('../reference/app/server/match/player/prep.js');
const { equipmentCapacity: equipCapacityOf } = await import('../reference/app/shared/itemRules.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };

// ---- 假数据 -----------------------------------------------------------------------------------------------------------
const CHESS = { c1: { name: 'C1' }, c2: { name: 'C2' }, c3: { name: 'C3' } };
const ITEMS = {
  e1: { id: 'e1', itemType: 'EQUIP' }, e2: { id: 'e2', itemType: 'EQUIP' },
  e3: { id: 'e3', itemType: 'EQUIP' }, e4: { id: 'e4', itemType: 'EQUIP' },
  wide: { id: 'wide', itemType: 'EQUIP', params: { slot_cap: 1 } },
  morph: { id: 'morph', itemType: 'EQUIP', canGiveBond: true },
  m1: { id: 'm1', itemType: 'EQUIP', mergeable: true, upgradeNum: 2, goldenId: 'm1_b' },
  m1_b: { id: 'm1_b', itemType: 'EQUIP', isGolden: true },
  cons1: { id: 'cons1', itemType: 'EQUIP', kind: 'consume_on_equip_test' },
  a1: { id: 'a1', itemType: 'MAGIC', rangeGrid: [[0, 0], [0, 1]] },
  a2: { id: 'a2', itemType: 'MAGIC' },
};

function copyProto(target, proto, only = null) {
  for (const k of Object.getOwnPropertyNames(proto)) {
    if (k === 'constructor') continue;
    if (only && !only.includes(k)) continue;
    const d = Object.getOwnPropertyDescriptor(proto, k);
    if (d.get || d.set) Object.defineProperty(target, k, d);
    else target[k] = proto[k];
  }
}

function makeItems() {
  let uid = 0;
  const log = [];
  const registry = new Set();
  const itemPool = {
    left() { return 5; }, need() { return 1; }, canGain() { return true; },
    owe() { return 0; },
    repay(id, n) { log.push(['repay', id, n]); return n; },
  };
  const st = Object.create(PlayerItems.prototype);
  copyProto(st, PlayerBasics.prototype);
  copyProto(st, PlayerPieces.prototype);
  copyProto(st, PlayerAcquire.prototype);
  copyProto(st, PlayerPrep.prototype, ['_gate']);
  copyProto(st, PlayerPlacement.prototype, ['_returnToken', '_inField']);
  Object.assign(st, {
    m: {
      phase: 'PREP', round: 3, itemPool, registry, rules: undefined, behaviour: null,
      nextUid: () => ++uid,
      dispatch(ps, hook, ctx) { log.push(['dispatch', hook]); },
      dispatchItem(ps, item, holder, hook, ev) {
        log.push(['item', hook, item ? item.uid : null, holder ? holder.uid : null,
          ev ? ev.reason ?? null : null]);
        if (hook === 'onEquip' && st._onEquipMutate) st._onEquipMutate(ev);
      },
      toast() {},
    },
    gd: {
      config: { version: null },
      chess: (id) => CHESS[id], item: (id) => ITEMS[id], bond: () => null,
      baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
      isGolden: (id) => typeof id === 'string' && id.endsWith('_b'),
      mergeCount: () => 3, goldenIdOf: () => null, goldenCopies: 3, itemMergeCount: 2,
      isUnlimitedGiftItem: () => false, placeableTokens: () => [],
      equipPerChess: 2, isRecon: false,
      equipSlots: (id) => equipCapacityOf(ITEMS[id], 2),
      equipCapacity: (items, extra = null) => {
        const list = [...(items || [])];
        if (extra) list.push(extra);
        return equipCapacityOf(2, list, (id) => ITEMS[id]);
      },
      maxArtsPerRound: 2,
    },
    alive: true, ready: false, prepsEnded: 2, handSize: 10, tempSize: 5,
    hand: new Array(10).fill(null), temp: new Array(5).fill(null), board: new Map(), _tempDue: new Map(),
    stats: { fundsGained: 0, gold: 0, merges: 0, itemMerges: 0, gainedChess: 0, buys: 0, sells: 0, refreshes: 0, itemsEquipped: 0 },
    round: { refreshes: 0, buys: 0, sells: 0, spent: 0, gainedChess: 0, arts: 0 },
    offers: [], counters: {}, reconTraining: [], effects: [], layers: {}, bonds: {}, support: [],
    _onEquipMutate: null,
  });
  Object.defineProperty(st, 'tempEmpty', { get() { return this.temp.every((p) => !p); } });
  Object.defineProperty(st, 'deployCount', { get() { return [...this.board.values()].filter((p) => p.kind === 'chess').length; } });
  Object.defineProperty(st, 'deployCap', { get() { return 8; } });
  st.deployMap = () => new Map();
  st._deployField = 'normal';
  st.fieldRecord = (r) => r;
  st.fieldsStandIn = () => false;
  st.loadoutFor = () => ({});
  st.poolOf = () => ({ take(b, n) { return n; }, give() { return 0; }, left() { return 99; }, has() { return true; } });
  st.dirty = () => log.push(['dirty']);
  st.recompute = () => log.push(['recompute']);
  st._putTemp = function (i, piece) {
    while (this.temp.length <= i) this.temp.push(null);
    this.temp[i] = piece;
    this._tempDue.set(piece.uid, this.prepsEnded + (this.m.phase === 'PREP' && this.ready ? 1 : 0));
  };
  return { st, log, registry, itemPool };
}

const snap = (st, log) => ({
  hand: st.hand.map((p) => (p ? [p.uid, p.id, (p.items || []).map((x) => x.uid)] : null)),
  temp: st.temp.map((p) => (p ? [p.uid, p.id, (p.items || []).map((x) => x.uid)] : null)),
  board: [...st.board.entries()].map(([k, p]) => [k, p.uid, p.id, (p.items || []).map((x) => x.uid)]),
  equipped: st.stats.itemsEquipped,
  arts: st.round.arts,
  log: log.splice(0),
});

const mkChess = (st, id = 'c1') => st.newPiece('chess', id);
const mkItem = (st, id) => st.newPiece('item', id);

// ---- 装备：基本 / 第三件顶替 / 指定顶替 -------------------------------------------------------------------------------
{
  const { st, log } = makeItems();
  const t1 = mkChess(st); st.hand[0] = t1;
  const e1 = mkItem(st, 'e1'); st.hand[1] = e1;
  put('equip.first', st.equip(e1.uid, t1.uid));
  put('equip.firstState', snap(st, log));
  const e2 = mkItem(st, 'e2'); st.hand[1] = e2;
  put('equip.second', st.equip(e2.uid, t1.uid));
  put('equip.secondState', snap(st, log));
  const e3 = mkItem(st, 'e3'); st.hand[1] = e3;
  put('equip.third', st.equip(e3.uid, t1.uid));
  put('equip.thirdState', snap(st, log));
  put('equip.badReplace', st.equip(mkItem(st, 'e4').uid, t1.uid, 999));
  const e4 = mkItem(st, 'e4'); st.hand[1] = e4;
  put('equip.replaceUid', st.equip(e4.uid, t1.uid, e2.uid));
  put('equip.replaceState', snap(st, log));
}

// ---- 装备：拒绝分支 ---------------------------------------------------------------------------------------------------
{
  const { st } = makeItems();
  const t1 = mkChess(st); st.hand[0] = t1;
  const e1 = mkItem(st, 'e1'); st.hand[1] = e1;
  const chess2 = mkChess(st, 'c2'); st.hand[2] = chess2;
  put('equip.missingItem', st.equip(999, t1.uid));
  put('equip.notEquip', (() => { const a = mkItem(st, 'a1'); st.hand[3] = a; return st.equip(a.uid, t1.uid); })());
  put('equip.badTarget', st.equip(e1.uid, 999));
  put('equip.itemTarget', st.equip(e1.uid, (() => { const x = mkItem(st, 'e2'); st.hand[4] = x; return x.uid; })()));
}

// ---- 装备：格位上限（slot_cap）----------------------------------------------------------------------------------------
{
  const { st, log } = makeItems();
  const t1 = mkChess(st); st.hand[0] = t1;
  for (const id of ['e1', 'e2', 'wide', 'e3']) {
    const it = mkItem(st, id); st.hand[1] = it;
    put('capacity.' + id, st.equip(it.uid, t1.uid));
  }
  put('capacity.state', snap(st, log));
}

// ---- 装备：合成（同名普通件已成对）------------------------------------------------------------------------------------
{
  const { st, log } = makeItems();
  const t1 = mkChess(st); st.hand[0] = t1;
  const m1 = mkItem(st, 'm1'); st.hand[1] = m1;
  st.equip(m1.uid, t1.uid);
  const m2 = mkItem(st, 'm1'); st.hand[1] = m2;
  log.splice(0);
  put('equip.merge', st.equip(m2.uid, t1.uid));
  put('equip.mergeState', snap(st, log));
}

// ---- 消耗型装备 ------------------------------------------------------------------------------------------------------
{
  const { st, log, registry } = makeItems();
  registry.add('item:cons1');
  const t1 = mkChess(st); st.hand[0] = t1;
  for (const id of ['e1', 'e2']) { const it = mkItem(st, id); st.hand[1] = it; st.equip(it.uid, t1.uid); }
  const cons = mkItem(st, 'cons1'); st.hand[1] = cons;
  log.splice(0);
  put('consume.ok', st.equip(cons.uid, t1.uid));
  put('consume.state', snap(st, log));

  const { st: sr, log: lr, registry: rr } = makeItems();
  rr.add('item:cons1');
  const tr = mkChess(sr); sr.hand[0] = tr;
  for (const id of ['e1', 'e2']) { const it = mkItem(sr, id); sr.hand[1] = it; sr.equip(it.uid, tr.uid); }
  const cr = mkItem(sr, 'cons1'); sr.hand[1] = cr;
  sr._onEquipMutate = (ev) => { ev.error = 'BAD_TARGET'; };
  lr.splice(0);
  put('consume.refuse', sr.equip(cr.uid, tr.uid));
  put('consume.refuseState', snap(sr, lr));

  const { st: sk, log: lk, registry: rk } = makeItems();
  rk.add('item:cons1');
  const tk = mkChess(sk); sk.hand[0] = tk;
  for (const id of ['e1', 'e2']) { const it = mkItem(sk, id); sk.hand[1] = it; sk.equip(it.uid, tk.uid); }
  const ck = mkItem(sk, 'cons1'); sk.hand[1] = ck;
  sk._onEquipMutate = (ev) => { ev.keep = true; };
  lk.splice(0);
  put('consume.keep', sk.equip(ck.uid, tk.uid));
  put('consume.keepState', snap(sk, lk));

  const { st: sn } = makeItems();
  const tn = mkChess(sn); sn.hand[0] = tn;
  const cn = mkItem(sn, 'cons1'); sn.hand[1] = cn;
  put('consume.noEffect', sn.equip(cn.uid, tn.uid));
}

// ---- 变形同构体（plus 档）---------------------------------------------------------------------------------------------
{
  const { st, log } = makeItems();
  st.m.rules = { morphPairing: 'plus' };
  const t1 = mkChess(st); st.hand[0] = t1;
  put('plus.policy', { occupies: st._slotPolicy().occupies(ITEMS.morph) });
  for (const id of ['e1', 'e2']) { const it = mkItem(st, id); st.hand[1] = it; st.equip(it.uid, t1.uid); }
  const mo = mkItem(st, 'morph'); st.hand[1] = mo;
  put('plus.morph', st.equip(mo.uid, t1.uid));
  put('plus.state', snap(st, log));
  const mo2 = mkItem(st, 'morph'); st.hand[1] = mo2;
  put('plus.secondMorph', st.equip(mo2.uid, t1.uid));
  const e3 = mkItem(st, 'e3'); st.hand[1] = e3;
  put('plus.replaceMorph', st.equip(e3.uid, t1.uid, mo.uid));
  put('plus.third', st.equip(e3.uid, t1.uid));
  put('plus.thirdState', snap(st, log));
}

// ---- 法术 ------------------------------------------------------------------------------------------------------------
{
  const { st, log, registry } = makeItems();
  registry.add('item:a1');
  const a1 = mkItem(st, 'a1'); st.hand[0] = a1;
  st.board.set('10,5', mkChess(st, 'c1'));
  st.board.set('9,5', mkChess(st, 'c2'));
  st.board.set('11,5', mkChess(st, 'c3'));
  put('art.up', st.useArt(a1.uid, 10, 5, 'UP'));
  put('art.state', snap(st, log));

  const { st: s2, log: l2, registry: r2 } = makeItems();
  r2.add('item:a1');
  const a2 = mkItem(s2, 'a1'); s2.hand[0] = a2;
  put('art.badDir', s2.useArt(a2.uid, 10, 5, 'SIDE'));
  put('art.outOfField', s2.useArt(a2.uid, 13, 5, 'UP'));
  s2.round.arts = 2;
  put('art.limit', s2.useArt(a2.uid, 10, 5, 'UP'));
  const e = mkItem(s2, 'e1'); s2.hand[1] = e;
  put('art.notArt', s2.useArt(e.uid, 10, 5, 'UP'));
  const a3 = mkItem(s2, 'a2'); s2.hand[2] = a3;
  s2.round.arts = 0;
  put('art.noEffect', s2.useArt(a3.uid, 10, 5, 'UP'));
}

// ---- 销毁 / 内容层销毁 -----------------------------------------------------------------------------------------------
{
  const { st, log } = makeItems();
  const it = mkItem(st, 'e1'); st.hand[0] = it;
  put('destroy.hand', st.destroy(it.uid));
  put('destroy.handState', snap(st, log));
  put('destroy.missing', st.destroy(999));
  const ch = mkChess(st); st.hand[0] = ch;
  put('destroy.chess', st.destroy(ch.uid));
  const eq = mkItem(st, 'e2'); st.hand[1] = eq; st.equip(eq.uid, ch.uid);
  log.splice(0);
  put('destroy.equipped', st.destroy(eq.uid));
  put('destroy.equippedState', snap(st, log));
}

// ---- 拆卸 ------------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeItems();
  const t1 = mkChess(st); st.hand[0] = t1;
  const it = mkItem(st, 'e1'); st.hand[1] = it; st.equip(it.uid, t1.uid);
  put('unequip.locked', st.unequip(it.uid));
  st.m.rules = { unequip: 'allow' };
  log.splice(0);
  put('unequip.ok', st.unequip(it.uid));
  put('unequip.state', snap(st, log));
  put('unequip.notEquipped', st.unequip(it.uid));

  const { st: sp } = makeItems();
  const tp = mkChess(sp); sp.hand[0] = tp;
  const ip = mkItem(sp, 'e1'); sp.hand[1] = ip; sp.equip(ip.uid, tp.uid);
  sp.effects = [{ unequip: true }];
  put('unequip.player', sp.unequip(ip.uid));
}

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
