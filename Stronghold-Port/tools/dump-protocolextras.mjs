// tools/dump-protocolextras.mjs
//
// 0.4 shared/protocol.js 剩余的纯判据与派生对拍（第 711 批按 0.4 导出面重写）：
// b.result、皮肤与外观、潜能可编辑面、单位详情卡。
// 0.4 已删除：聊天 / 快捷短语（CHAT_*、isQuickId、isQuickArg、isChatMode）、包消息上限、外观头像
// （APPEARANCE_LIMITS、isAppearanceAvatar、isAppearanceMsg）、DEV_ACTIONS —— 这些不再有基线。
// 用法：node tools/dump-protocolextras.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/protocolextras.dump.json');
const P = await import('../reference/app/shared/protocol.js');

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
  if (v instanceof Set) return '{' + JSON.stringify('__set') + ':[' + [...v].sort().map(canon).join(',') + ']}';
  if (v instanceof RegExp) return '{' + JSON.stringify('__re') + ':' + canon(v.source + '/' + v.flags) + '}';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));
const run = (fn) => {
  try { return { ok: true, value: fn() }; }
  catch (e) { return { ok: false, message: e.message ?? String(e) }; }
};

const constants = {
  RESULT_LIMITS: P.RESULT_LIMITS, SKIN_LIMITS: P.SKIN_LIMITS, CHAR_ID: P.CHAR_ID,
};

const baseResult = () => ({
  reason: 'cleared', time: 12.5,
  perPlayer: {
    p1: {
      killed: 3, total: 4, perfect: false,
      leaked: [{ enemyKey: 'e1' }],
      layerGains: { b1: 2 },
      unitsEnd: [{ uid: 1, hpPct: 0.5, sp: 10, alive: true }],
      coins: 1,
    },
  },
});
const RESULTS = [
  null, 'x', [], {},
  baseResult(),
  { ...baseResult(), reason: 'timeout' },
  { ...baseResult(), reason: 'forced' },
  { ...baseResult(), reason: 'x' },
  { ...baseResult(), time: -1 },
  { ...baseResult(), killed: 1.5 },
  { ...baseResult(), perPlayer: {} },
  { ...baseResult(), perPlayer: { 'bad id': {} } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, leaked: 'x' } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, leaked: [{ enemyKey: 'e', mods: { a: 1 }, lpr: 2 }] } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, leaked: [{ enemyKey: 'e', mods: { a: {} } }] } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, unitsEnd: [{ uid: null, hpPct: 1, sp: 2, alive: false, skillActive: true, defId: 'd' }] } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, residue: 1 } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, layerGains: { a: -1 } } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, marks: { m: 'x' } } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, marks: { m: {} } } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, unitStats: [{ uid: 1, dmg: 10 }] } } },
  { ...baseResult(), perPlayer: { p1: { ...baseResult().perPlayer.p1, unitStats: [{ uid: 1, dmg: -1 }] } } },
  { ...baseResult(), unspawned: [{ enemyKey: 'e' }] },
  { ...baseResult(), unspawned: [{ enemyKey: 'bad id' }] },
  { ...baseResult(), errors: 2, bossHpLeft: 5 },
  { ...baseResult(), errors: 1e10 },
];
const results = RESULTS.map((v) => ({ v: jsonSafe(v), out: P.isBattleResult(jsonSafe(v)) }));

const skinIds = [null, '', 'a', 'char_002_amiya@winter#1', 'x+y', 'a b', 'a.b-c', '_x', 'a'.repeat(65), 5]
  .map((v) => ({ v, out: P.isSkinId(v) }));
const charIds = [null, '', 'char_498_inside', 'char_x_myOp', 'char_x_', 'chess_char_1_01_a', 'char_abc', 'char_1_a', 'a'.repeat(65)]
  .map((v) => ({ v, out: P.isCharId(v) }));
const skins = [
  null, 'x', [], {}, { char_1_a: 'sk' }, { char_1_a: 'a b' }, { 'chess_x_a': 'sk' },
  Object.fromEntries(new Array(257).fill(0).map((_, i) => ['char_' + i + '_a', 's'])),
];
const skinSel = skins.map((v) => ({ v, out: P.isSkinSelection(v) }));
const checkSkin = skins.slice(0, 8).map((v) => ({
  v, hasOperator: 'char_1_a', out: run(() => P.checkSkinSelection(v, (id) => id === 'char_1_a')),
}));

const DATA = {
  chess: {
    c1: { chessId: 'c1', charId: 'char_1_a' },
    c2: { chessId: 'c2', charId: 'char_2_b', visible: false },
    c3: { chessId: 'c3_b', charId: 'char_3_c', isGolden: true },
  },
  backups: {
    units: { char_4_d: { maxHp: 1 }, 'bad id': {} },
    diy: { ownedPool: ['char_5_e', 'bad id'], operators: { char_6_f: {}, x: {} } },
  },
};
const operatorIds = [null, DATA, { chess: 'x' }, {}, { backup: 1 }]
  .map((v) => ({ v, out: P.operatorCharIds(jsonSafe(v)) }));
const cultivation = [null, DATA, {}, { chess: { a: { charId: 'char_1_a' } } }]
  .map((v) => ({ v, out: P.cultivationCharIds(jsonSafe(v?.chess), jsonSafe(v?.backups)) }));
const potentialData = {
  chess: { a: { charId: 'char_x_1', bb: { x: 1 } }, b: { charId: 'char_x_2' } },
  backups: { units: { char_x_3: { forms: { f: { potential: {} } } }, char_x_4: {} } },
};
const potentialChanges = [
  ['char_1_a', potentialData], ['char_x_1', potentialData], ['char_x_2', potentialData],
  ['char_x_3', potentialData], ['char_x_4', potentialData], ['char_x_9', potentialData], [null, potentialData],
  ['char_x_1', null],
].map(([id, data]) => ({ id, data: jsonSafe(data), out: P.charPotentialChanges(jsonSafe(data), id) }));

const UNITS = [
  null,
  { id: 1, uid: 2, defId: 'd1', hp: 10.4, alive: true },
  { id: 1, hp: -3, alive: false, base: { maxHp: 100, atk: 10, def: 5, res: 0.25, bat: 1.2, aspd: 120, blockCnt: 1.6, moveSpeed: 1.05 } },
  { id: 1, base: { maxHp: 100 }, cultMul: { atk: 2, def: 3, hp: 4 } },
  { id: 1, side: 'enemy', liveRangeGrid: [[0, 0], [1, 2]] },
  { id: 1, side: 'ally', liveRangeGrid: [[0, 0], [1, 2], ['x', 1]] },
  { id: 1, side: 'ally', liveRangeGrid: 'x' },
  { id: 1, dir: 'UP' }, { id: 1, dir: 'X' },
  { id: 1, base: { maxHp: 10 }, flags: { silence: true } },
  { id: 1, base: { maxHp: 10, interval: 0.456, flags: { silence: 1 } } },
];
const unitStats = UNITS.map((u) => ({ u: jsonSafe(u), s: null, out: P.unitStatsEntry(jsonSafe(u)) }));
const unitStatsS = [
  { u: { id: 1, base: { maxHp: 1 } }, s: { maxHp: 50, atk: 5 } },
  { u: { id: 1 }, s: 'x' },
].map((c) => ({ u: jsonSafe(c.u), s: jsonSafe(c.s), out: P.unitStatsEntry(jsonSafe(c.u), jsonSafe(c.s)) }));

const spec = {
  constants, results, skinIds, charIds, skinSel, checkSkin,
  operatorIds, cultivation, potentialChanges, unitStats, unitStatsS,
};
const outs = {
  constants: canon(constants),
  results: canon(results), skinIds: canon(skinIds), charIds: canon(charIds), skinSel: canon(skinSel),
  checkSkin: canon(checkSkin), operatorIds: canon(operatorIds), cultivation: canon(cultivation),
  potentialChanges: canon(potentialChanges), unitStats: canon(unitStats), unitStatsS: canon(unitStatsS),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'protocolextras', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'results', results.length, 'outlen', canon(spec).length);
