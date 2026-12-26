// tools/dump-protocolc2s.mjs
//
// shared/protocol.js 的 C2S 表与 validateC2S 对拍：类型/字段/可选集合 + 每种消息的合法样本、缺字段、坏 rid、
// 未知字段与坏 t。
// 用法：node tools/dump-protocolc2s.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/protocolc2s.dump.json');
const UP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const P = await import(pathToFileURL(join(UP, 'shared/protocol.js')).href);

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));

const RESULT = {
  reason: 'cleared', time: 1,
  perPlayer: { p1: { killed: 0, total: 0, perfect: false, leaked: [], layerGains: {}, unitsEnd: [] } },
};
const HASH = 'a'.repeat(64);

const SAMPLES = {
  hello: { name: 'A' },
  ping: { c: 1 },
  'room.create': { mode: 'solo', difficulty: 'NORMAL' },
  'room.join': { code: 'ABCD' },
  'room.leave': {},
  'records.mine': {},
  'room.ready': { ready: true },
  'room.setDifficulty': { difficulty: 'HARD' },
  'room.setSeatCap': { code: 'AB12', seatCap: 4 },
  'room.setTeam': { team: 2 },
  'room.setAiPicksLast': { on: true },
  'room.setSoloUnlimited': { on: true },
  'room.setAiTakeover': { on: true },
  'room.aiRequest': { botId: 'b' },
  'room.aiVote': { voteId: 'v', approve: true },
  'p2p.enable': { enabled: true },
  'p2p.signal': { epoch: 'e', to: 'p', candidate: { candidate: 'c', sdpMid: null, sdpMLineIndex: null } },
  'p2p.ready': { epoch: 'e', ready: true, seq: 1 },
  'room.proposeVersion': { version: 'act2autochess' },
  'room.versionVote': { voteId: 1, agree: true },
  'room.cancelVersionVote': { voteId: 1 },
  'room.addBot': {},
  'room.removeBot': { seat: 1 },
  'room.kick': { seat: 1, playerId: 'p' },
  'room.start': {},
  'room.rerollSetup': { setupRevision: 1 },
  'room.cancelReroll': { voteId: 1 },
  'room.loadout': { entries: {} },
  'room.skins': { skins: { char_1_a: 's' } },
  'room.ownership': { notOwned: [] },
  'room.diy': { picks: {} },
  'room.card': { charId: 'char_1_a' },
  'room.spectate': { code: 'ABCD' },
  'room.removeSpectator': { playerId: 'p' },
  'room.setPlugins': { plugins: [{ id: 'abc', settings: { a: 1 } }] },
  'room.setMode': { modeId: 'm' },
  'room.consent': { cs: HASH, accept: true },
  'room.contentReady': { cs: HASH },
  'resource.challenge.request': {},
  'resource.reset': {},
  'resource.proof': { nonce: 'a'.repeat(48), version: 'a'.repeat(12), proofs: ['a'.repeat(64), 'b'.repeat(64), 'c'.repeat(64)] },
  'g.infoReady': {},
  'g.bondGroup': { idx: 0, setupRevision: 1 },
  'g.diyBring': { slots: [] },
  'g.rerollVote': { voteId: 1, agree: true },
  'g.band': { bandId: 'b' },
  'g.bandSkip': {},
  'g.bandFocus': {},
  'g.reconChoice': {},
  'g.reconContinue': {},
  'g.reconTrain': { mentor: 1, trainee: 2 },
  'g.reconTrainCancel': { trainee: 2 },
  'g.buy': { slot: 1 },
  'g.refresh': {},
  'g.freeze': {},
  'g.levelUp': {},
  'g.sell': { uid: 1 },
  'g.move': { uid: 1, to: { area: 'board', row: 0, col: 0 } },
  'g.equip': { itemUid: 1, targetUid: 2 },
  'g.art': { itemUid: 1, row: 0, col: 0 },
  'g.destroy': { uid: 1 },
  'g.unequip': { itemUid: 1 },
  'g.reward': { idx: 0 },
  'g.choice': { idx: 0 },
  'g.offer': { offerId: 'o', pluginId: 'p', seq: 0, idx: 0 },
  'g.offerRefresh': { offerId: 'o', pluginId: 'p', seq: 0, idx: 0 },
  'g.ready': { ready: true },
  'g.emote': { id: 'autochess_battle_happy' },
  'g.watch': { fieldId: 'f' },
  'g.autoplay': { on: true },
  'g.pause': { on: true },
  'g.unitStats': {},
  'g.publicFull': {},
  'g.leave': {},
  'g.test': { cmd: 'funds' },
  'g.dev': {},
  'b.progress': { battleId: 'b', gt: 0, killed: 0, total: 0 },
  'b.result': { battleId: 'b', result: RESULT },
  'b.rehearsalResult': { taskId: 't' },
  'state.resync': {},
};

const meta = Object.entries(P.C2S).map(([type, spec]) => ({
  type,
  fields: Object.keys(spec).filter((k) => !k.startsWith('$')),
  optional: spec.$optional || [],
}));

const cases = [];
for (const [type, sample] of Object.entries(SAMPLES)) {
  // 0.4 已删除的消息类型不再有基线用例
  if (!P.C2S[type]) continue;
  const msg = { t: type, ...jsonSafe(sample) };
  cases.push({ msg, out: P.validateC2S(msg) });
  for (const k of Object.keys(P.C2S[type]).filter((x) => !x.startsWith('$'))) {
    const m = { ...msg };
    delete m[k];
    cases.push({ msg: m, out: P.validateC2S(m) });
  }
  cases.push({ msg: { ...msg, rid: 1 }, out: P.validateC2S({ ...msg, rid: 1 }) });
  cases.push({ msg: { ...msg, rid: -1 }, out: P.validateC2S({ ...msg, rid: -1 }) });
  cases.push({ msg: { ...msg, rid: 2147483649 }, out: P.validateC2S({ ...msg, rid: 2147483649 }) });
  cases.push({ msg: { ...msg, rid: 1.5 }, out: P.validateC2S({ ...msg, rid: 1.5 }) });
  cases.push({ msg: { ...msg, zz: 1 }, out: P.validateC2S({ ...msg, zz: 1 }) });
}
cases.push({ msg: null, out: P.validateC2S(null) });
cases.push({ msg: 'x', out: P.validateC2S('x') });
cases.push({ msg: [], out: P.validateC2S([]) });
cases.push({ msg: {}, out: P.validateC2S({}) });
cases.push({ msg: { t: 'nope' }, out: P.validateC2S({ t: 'nope' }) });
cases.push({ msg: { t: 5 }, out: P.validateC2S({ t: 5 }) });
cases.push({ msg: { t: 'ping', c: 'x' }, out: P.validateC2S({ t: 'ping', c: 'x' }) });

const spec = {
  C2S: meta, S2C: P.S2C, EV: P.EV,
  constants: { NAME_MAX_LEN: 12, ROOM_CODE_LEN: 4, MAX_ROOM_MODS: 64, MIN_SEATS: 2, SEAT_CAP: 20, GEO: { ROWS: 19, COLS: 21, HAND_SIZE: 10, TEMP_SIZE: 5 }, BENCH_SIZE_MAX: 24 },
  cases,
};
const outs = {
  C2S: canon(meta), S2C: canon(P.S2C), EV: canon(P.EV),
  cases: canon(cases),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'protocolc2s', spec, outs }] }, null, 1));
const bad = cases.filter((c) => Object.keys(SAMPLES).some((t) => c.msg && c.msg.t === t) && c.out != null && !c.msg.zz && c.msg.rid === undefined && Object.keys(c.msg).length === Object.keys(SAMPLES[c.msg.t]).length + 1);
console.log('wrote', OUT, 'cases', cases.length, 'suspicious-valid', bad.length);
for (const c of bad.slice(0, 8)) console.log('  ', JSON.stringify(c.msg).slice(0, 120), '=>', c.out);
