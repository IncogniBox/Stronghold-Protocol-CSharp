// tools/dump-gamescreenbits.mjs
//
// screens/game/ 三个小组件的对拍：
//   early.js       — KeepEarly / AudioEarly（带状态的事件 + 换形态的 fx）；
//   standInTags.js — StandInPieces / DiyPieces（哪些自己的棋子要挂「替补」「自选」小标签）；
//   marks.js       — HUD 刷新间隔与两组高亮样式。
// standInTags.js 本身 import vendor hooks，Node 里起不来，所以这两个收集函数按源码抄一份；
// 它们调用的 ownStandIn / standInLabel / standInTip / ownDiyRecord 从真 gameLogic.js import。
// 用法：node tools/dump-gamescreenbits.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { ownStandIn, standInLabel, standInTip, ownDiyRecord } from '../reference/app/public/js/ui/gameLogic.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/gamescreenbits.dump.json');

// ---- early.js ------------------------------------------------------------------------------------------------------
// （fxForm 来自 shared/protocol.js；这里按它的判据写一份，事件形状与线上一致）
const fxForm = (e) => {
  if (!Array.isArray(e) || e.length < 5 || e[0] !== 'fx') return undefined;
  const x = e[4];
  if (!x || typeof x !== 'object' || x.id === undefined || !Object.hasOwn(x, 'form')) return undefined;
  return x.form;
};
const STATE_EV = new Set(['spawn', 'die', 'deploy', 'status', 'skill']);
const keepEarly = (e) => Array.isArray(e) && (STATE_EV.has(e[0]) || fxForm(e) !== undefined);
const audioEarly = (early) => (Array.isArray(early) ? early.filter((e) => Array.isArray(e) && e[0] === 'spawn') : []);

// ---- standInTags.js ------------------------------------------------------------------------------------------------
const standInPieces = (priv, getChess, backups) => {
  const out = [];
  if (!priv || !Array.isArray(priv.standIns) || !priv.standIns.length) return out;
  const add = (p, area) => {
    if (!p || p.kind !== 'chess' || !Number.isInteger(p.uid)) return;
    const c = getChess(p.id);
    const si = ownStandIn(c, priv, backups);
    if (si) out.push({ uid: p.uid, label: standInLabel(si), name: si.name, area, tip: standInTip(si, c.name) });
  };
  for (const p of Array.isArray(priv.hand) ? priv.hand : []) add(p, 'hand');
  for (const p of Array.isArray(priv.temp) ? priv.temp : []) add(p, 'temp');
  for (const p of Array.isArray(priv.board) ? priv.board : []) add(p, 'board');
  return out;
};

const diyPieces = (priv, getChess, data) => {
  const out = [];
  if (!priv || !priv.diy || typeof priv.diy !== 'object' || !Object.keys(priv.diy).length) return out;
  const add = (p, area) => {
    if (!p || p.kind !== 'chess' || !Number.isInteger(p.uid)) return;
    const rec = ownDiyRecord(getChess(p.id), priv, data);
    if (rec) out.push({ uid: p.uid, label: '自选', name: rec.name, area, diy: true });
  };
  for (const p of Array.isArray(priv.hand) ? priv.hand : []) add(p, 'hand');
  for (const p of Array.isArray(priv.temp) ? priv.temp : []) add(p, 'temp');
  for (const p of Array.isArray(priv.board) ? priv.board : []) add(p, 'board');
  return out;
};

// ---- marks.js ------------------------------------------------------------------------------------------------------
const HUD_HZ_MS = 200;
const SEL_RANGE = { group: 'selRange', color: 0xff9c33, fill: 0.3, line: 0.95 };
const MERGE_HL = { group: 'mergeTile', color: 0xffd45a, fill: 0.34, line: 1 };

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const EVENTS = [
  ['spawn', 1], ['die'], ['deploy'], ['status'], ['skill'], ['atk', 1], ['dmg', 2], ['heal'], ['cast'], ['layer'],
  ['fx', 1, 2, 3, { id: 'e1', form: 'f1' }], ['fx', 1, 2, 3, { id: 'e1' }], ['fx', 1, 2, 3, { form: 'f' }],
  ['fx', 1, 2, 3], ['fx', 1], [], 'spawn', null, 5,
];

const CHESS = {
  chess_a: { chessId: 'chess_a', baseId: 'chess_a', name: '原型', standInFor: 'chess_a' },
  chess_b: { chessId: 'chess_b', baseId: 'chess_b', name: '乙' },
  slot_1: { chessId: 'slot_1', baseId: 'slot_1', name: '自选干员', isDiy: true, diyFor: 'slot_1' },
};
const getChess = (id) => (typeof id === 'string' && Object.hasOwn(CHESS, id) ? CHESS[id] : null);
const BACKUPS = {};

const STAND_INS = [
  null,
  {},
  { standIns: [] },
  { standIns: ['chess_a'] },
  {
    standIns: ['chess_a'],
    hand: [{ kind: 'chess', uid: 1, id: 'chess_a' }, { kind: 'chess', uid: 2, id: 'chess_b' },
      { kind: 'item', uid: 3, id: 'chess_a' }, { kind: 'chess', uid: 1.5, id: 'chess_a' }, null],
    temp: [{ kind: 'chess', uid: 4, id: 'chess_a' }],
    board: [{ kind: 'chess', uid: 5, id: 'nope' }],
  },
  { standIns: ['chess_b'], hand: [{ kind: 'chess', uid: 9, id: 'chess_b' }] },
];

const DIY = [
  null,
  {},
  { diy: {} },
  { diy: { slot_1: { charId: 'char_x' } },
    hand: [{ kind: 'chess', uid: 7, id: 'slot_1' }, { kind: 'chess', uid: 8, id: 'chess_a' }],
    board: [{ kind: 'chess', uid: 9, id: 'slot_1' }] },
  { diy: { slot_1: {} }, hand: [{ kind: 'chess', uid: 10, id: 'slot_1' }] },
];
const DIY_DATA = { chess: CHESS, backups: BACKUPS };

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

const out = {
  keepEarly: EVENTS.map(keepEarly),
  audioEarly: audioEarly(EVENTS),
  standIns: STAND_INS.map((p) => standInPieces(p, getChess, BACKUPS)),
  diy: DIY.map((p) => diyPieces(p, getChess, DIY_DATA)),
  marks: { HUD_HZ_MS, SEL_RANGE, MERGE_HL },
};

const spec = { events: EVENTS, standIns: STAND_INS, diy: DIY, chess: CHESS };
const checks = [{ name: 'gamescreenbits', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
