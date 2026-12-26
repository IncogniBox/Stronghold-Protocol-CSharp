// tools/dump-gameactions.mjs
//
// ui/gameActions.js 的纯逻辑对拍：意图 payload 造型 / 成功音效 / 失败自愈（2s 节流）/ 商店刷新单飞 /
// 「卸下装备」两档开关。原模块顶层 import 了 net.js / audio.js（只读副本里没有），所以按源码原样抄出表达式，
// 网络 / 音效 / 提示全用本地替身。
// 用法：node tools/dump-gameactions.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/gameactions.dump.json');

const SUCCESS_SFX = {
  'g.buy': 'buy', 'g.sell': 'sell', 'g.refresh': 'refresh', 'g.freeze': 'freeze', 'g.levelUp': 'levelup',
  'g.move': 'drop', 'g.equip': 'equip', 'g.art': 'artPlace', 'g.reward': 'pick', 'g.choice': 'pick',
  'g.band': 'confirm', 'g.bandSkip': 'back', 'g.infoReady': 'ready', 'g.emote': 'emote', 'g.destroy': 'back',
  'g.unequip': 'back',
};
const PLACEMENT_INTENTS = new Set(['g.move', 'g.equip', 'g.art']);
const PUBLIC_FULL_ASK_MS = 2000;

// ---- act 的替身（与源码同一段控制流） ----
const makeAct = (state) => async (t, fields = {}, opts = {}) => {
  state.inflight += 1;
  try {
    await state.request(t, fields);
    const s = opts.sfx === undefined ? SUCCESS_SFX[t] : opts.sfx;
    if (s) state.sfx.push(s);
    return true;
  } catch (err) {
    if (PLACEMENT_INTENTS.has(t) && (err?.code === 'BAD_TILE' || err?.code === 'BAD_TARGET')) state.ask(state.now());
    if (!opts.quiet) {
      state.toast.push(err?.code === undefined ? null : err.code);
      state.sfx.push(['error', 0.6]);
    }
    return false;
  } finally {
    state.inflight = Math.max(0, state.inflight - 1);
  }
};

const makeAsk = (state) => {
  let askedAt = 0;
  return (now) => {
    if (now - askedAt < PUBLIC_FULL_ASK_MS) return;
    askedAt = now;
    state.asks.push(now);
  };
};

// ---- actions.* 的字段构造（按源码原样） ----
const moveFields = (uid, to, dir) => (dir ? { uid, to, dir } : { uid, to });
const equipFields = (itemUid, targetUid, replaceUid) => (Number.isInteger(replaceUid)
  ? { itemUid, targetUid, replaceUid } : { itemUid, targetUid });
const artFields = (itemUid, row, col, dir) => (dir ? { itemUid, row, col, dir } : { itemUid, row, col });
const choiceFields = (idx, choiceId) => (choiceId === undefined ? { idx } : { idx, choiceId });
const watchFields = (fieldId, playerId = null) => (typeof playerId === 'string' && playerId ? { fieldId, playerId } : { fieldId });
const offerType = (refresh) => (refresh ? 'g.offerRefresh' : 'g.offer');
const offerFields = (offer, idx, cardId) => ({ offerId: offer.id, pluginId: offer.pluginId, seq: offer.seq, idx, cardId });
const pauseFields = (on) => ({ on: !!on });

// ---- 用例 ----
const MOVES = [
  { uid: 3, to: 4, dir: undefined }, { uid: 3, to: 4, dir: null }, { uid: 3, to: 4, dir: '' },
  { uid: 3, to: 4, dir: 0 }, { uid: 3, to: 4, dir: false }, { uid: 3, to: 4, dir: 'UP' },
  { uid: 3, to: 4, dir: 'LEFT' }, { uid: 3, to: 4, dir: 1 }, { uid: 3, to: 4, dir: 'x' },
  { uid: 0, to: null, dir: 'UP' }, { uid: -1, to: 'b', dir: '' },
];
const EQUIPS = [
  { itemUid: 7, targetUid: 8, replaceUid: undefined }, { itemUid: 7, targetUid: 8, replaceUid: null },
  { itemUid: 7, targetUid: 8, replaceUid: 0 }, { itemUid: 7, targetUid: 8, replaceUid: 3 },
  { itemUid: 7, targetUid: 8, replaceUid: -2 }, { itemUid: 7, targetUid: 8, replaceUid: 3.5 },
  { itemUid: 7, targetUid: 8, replaceUid: '3' }, { itemUid: 7, targetUid: 8, replaceUid: NaN },
];
const ARTS = [
  { itemUid: 9, row: 2, col: 5, dir: undefined }, { itemUid: 9, row: 2, col: 5, dir: '' },
  { itemUid: 9, row: 2, col: 5, dir: 'DOWN' }, { itemUid: 9, row: 2, col: 5, dir: 0 },
  { itemUid: 9, row: 0, col: 0, dir: false },
];
const CHOICES = [
  { idx: 0, choiceId: undefined }, { idx: 1, choiceId: null }, { idx: 2, choiceId: 0 },
  { idx: 3, choiceId: '' }, { idx: 4, choiceId: 'c1' },
];
const WATCHES = [
  { fieldId: 'f1', playerId: undefined }, { fieldId: 'f1', playerId: null }, { fieldId: 'f1', playerId: '' },
  { fieldId: 'f1', playerId: 'p1' }, { fieldId: 'f1', playerId: 5 }, { fieldId: 'f1', playerId: false },
];
const OFFERS = [
  { id: 'o1', pluginId: 'p1', seq: 2 },
  { id: 'o2', pluginId: undefined, seq: null },
  { id: null, seq: NaN },
  { id: 'o3', pluginId: 'p3', seq: 0 },
];
const PAUSES = [true, false, undefined, null, 0, 1, '', 'x'];
const CARD_IDS = [{ has: false }, { has: true, cardId: null }, { has: true, cardId: 'c9' }, { has: true, cardId: 7 }];
const SFX_CASES = [
  { t: 'g.buy' }, { t: 'g.buy', sfx: undefined }, { t: 'g.buy', sfx: false }, { t: 'g.buy', sfx: null },
  { t: 'g.buy', sfx: 'click' }, { t: 'g.unknown' }, { t: 'g.unknown', sfx: '' }, { t: 'g.unknown', sfx: 'x' },
  { t: 'g.ready', sfx: 0 }, { t: 'g.ready', sfx: '' }, { t: 'g.emote' }, { t: 'g.destroy', sfx: false },
];
const ERR_CASES = [
  { t: 'g.move', code: 'BAD_TILE', quiet: false, clocks: [1000, 1500] },
  { t: 'g.move', code: 'BAD_TARGET', quiet: true, clocks: [1000, 3000] },
  { t: 'g.equip', code: 'BAD_TILE', quiet: false, clocks: [5000, 5000] },
  { t: 'g.art', code: 'OTHER', quiet: false, clocks: [0, 1] },
  { t: 'g.refresh', code: 'BAD_TILE', quiet: false, clocks: [100, 2200] },
  { t: 'g.sell', code: 'BAD_TARGET', quiet: true, clocks: [0, 2000] },
  { t: 'g.move', code: undefined, quiet: false, clocks: [0, 2001] },
  { t: 'g.sell', code: null, quiet: false, clocks: [10, 20] },
];
const REFRESH_STEPS = ['begin', 'begin', 'end', 'begin', 'end', 'end', 'begin'];
const UNEQUIP_CASES = [[false, false], [true, false], [false, true], [true, true], [false, 5], [1, false], ['x', 'y']];

const runSfx = async (row) => {
  const state = { inflight: 0, sfx: [], toast: [], asks: [], now: () => 0, request: async () => undefined };
  state.ask = makeAsk(state);
  const act = makeAct(state);
  const opts = Object.hasOwn(row, 'sfx') ? { sfx: row.sfx } : {};
  const ok = await act(row.t, {}, opts);
  return { ok, sfx: state.sfx };
};

const runErr = async (row) => {
  const state = { inflight: 0, sfx: [], toast: [], asks: [], now: () => 0 };
  state.request = async () => { const e = new Error('x'); e.code = row.code; throw e; };
  state.ask = makeAsk(state);
  const act = makeAct(state);
  const results = [];
  for (const now of row.clocks) {
    state.now = () => now;
    const ok = await act(row.t, {}, { quiet: row.quiet });
    results.push({ ok, inflight: state.inflight });
  }
  return { results, sfx: state.sfx, toast: state.toast, asks: state.asks };
};

const runRefresh = () => {
  let pending = false;
  const out = [];
  for (const op of REFRESH_STEPS) {
    if (op === 'begin') {
      if (pending) { out.push({ op, ok: false, pending }); continue; }
      pending = true;
      out.push({ op, ok: true, pending });
    } else {
      pending = false;
      out.push({ op, ok: null, pending });
    }
  }
  return out;
};

const runUnequip = (roomOn, selfOn) => {
  let unequipOn = false;
  let unequipSelf = false;
  const setRoom = (on) => { unequipOn = on === true; };
  const setSelf = (on) => { unequipSelf = on === true; };
  const allowed = () => unequipOn || unequipSelf;
  setRoom(roomOn);
  const roomOnly = allowed();
  setSelf(selfOn);
  return [roomOnly, allowed()];
};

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

const outputs = async () => {
  const intents = [];
  for (const row of MOVES) intents.push({ kind: 'move', type: 'g.move', json: JSON.stringify(moveFields(row.uid, row.to, row.dir)) });
  for (const row of EQUIPS) intents.push({ kind: 'equip', type: 'g.equip', json: JSON.stringify(equipFields(row.itemUid, row.targetUid, row.replaceUid)) });
  for (const row of ARTS) intents.push({ kind: 'art', type: 'g.art', json: JSON.stringify(artFields(row.itemUid, row.row, row.col, row.dir)) });
  for (const row of CHOICES) intents.push({ kind: 'choice', type: 'g.choice', json: JSON.stringify(choiceFields(row.idx, row.choiceId)) });
  for (const row of WATCHES) intents.push({ kind: 'watch', type: 'g.watch', json: JSON.stringify(watchFields(row.fieldId, row.playerId)) });
  for (const offer of OFFERS) {
    for (const refresh of [false, true]) {
      for (const row of CARD_IDS) {
        intents.push({ kind: 'offer', type: offerType(refresh), json: JSON.stringify(offerFields(offer, 'idx', row.has ? row.cardId : undefined)) });
      }
    }
  }
  for (const on of PAUSES) intents.push({ kind: 'pause', type: 'g.pause', json: JSON.stringify(pauseFields(on)) });

  const sfx = [];
  for (const row of SFX_CASES) sfx.push(await runSfx(row));

  const errors = [];
  for (const row of ERR_CASES) errors.push(await runErr(row));

  return {
    intents,
    sfx,
    errors,
    refresh: runRefresh(),
    unequip: UNEQUIP_CASES.map(([a, b]) => runUnequip(a, b)),
  };
};

const spec = {
  moves: MOVES, equips: EQUIPS, arts: ARTS, choices: CHOICES, watches: WATCHES, offers: OFFERS,
  cardIds: CARD_IDS, pauses: PAUSES, sfxCases: SFX_CASES, errCases: ERR_CASES,
  refreshSteps: REFRESH_STEPS, unequipCases: UNEQUIP_CASES,
};

const checks = [{ name: 'gameactions', spec, out: canon(await outputs()) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
