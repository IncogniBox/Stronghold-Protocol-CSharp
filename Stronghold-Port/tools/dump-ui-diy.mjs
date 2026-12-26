// tools/dump-ui-diy.mjs
//
// public/js/ui/gameLogic/diy.js 的纯逻辑对拍（自选槽位的 pick 选择 / 合成记录 / getter / 封禁列表）。
// 用法：node tools/dump-ui-diy.mjs
import { writeFileSync, mkdirSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uidiy.dump.json');
const U = await import('../reference/app/public/js/ui/gameLogic/diy.js');
const { diyRecordOf } = await import('../reference/app/shared/diy.js');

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

const CHESS_PATH = 'reference/app/data/chess.json';
const BACKUPS_PATH = 'reference/app/data/backups.json';
const chessData = JSON.parse(readFileSync(resolve(ROOT, CHESS_PATH), 'utf8'));
const backups = JSON.parse(readFileSync(resolve(ROOT, BACKUPS_PATH), 'utf8'));
const data = { chess: chessData, backups };

const slotIds = Object.entries(chessData).filter(([, c]) => c.isDiy && !c.isGolden).map(([id]) => id);
const slotId = slotIds[0];
const slot = chessData[slotId];
const goldenSlotId = slot.goldenId ?? slotIds[1];

let pick = null;
const charIds = Object.keys(backups.diy?.operators || backups.units || {});
outer:
for (const cid of charIds) {
  for (const si of [0, 1, 2, 3]) {
    for (const mod of [null, ...(backups.diy?.operators?.[cid]?.modules || [])]) {
      const p = { charId: cid, skillIndex: si, uniEquipId: mod };
      let rec = null;
      try { rec = diyRecordOf(slot, p, data, { potential: null }); } catch { rec = null; }
      if (rec) { pick = p; break outer; }
    }
  }
}
if (!pick) throw new Error('no valid diy pick found');
const pickWithPot = { ...pick, potential: 4 };

const getChess = (id) => chessData[id] ?? null;
const PRIVS = {
  base: { diy: { [slotId]: pick } },
  pot: { diy: { [slotId]: pick }, ops: { [pick.charId]: { potential: 3 } } },
  potHigh: { diy: { [slotId]: pick }, ops: { [pick.charId]: { potential: 6 } } },
  noDiy: {},
  banned: { diyBanned: [slotId, 'x', 5], diy: { [slotId]: pick } },
};

const composed = U.diyRecordFor(slot, pick, data);
if (!composed) throw new Error('compose failed');
const composedPot = U.diyRecordFor(slot, pickWithPot, data);

const ownPickCases = [
  ['base', slotId], ['pot', slotId], ['potHigh', slotId], ['noDiy', slotId], ['base', 'not_diy'],
];
const ownPickOut = ownPickCases.map(([p, id]) => U.ownDiyPick(PRIVS[p], getChess(id)));

const recordCases = [
  { id: slotId, pick, data: true },
  { id: slotId, pick: pickWithPot, data: true },
  { id: goldenSlotId, pick, data: true },
  { id: slotId, pick: { charId: 'nope', skillIndex: 0 }, data: true },
  { id: slotId, pick, data: false },
  { id: 'not_diy', pick, data: true },
];
const recordOut = recordCases.map((c) => U.diyRecordFor(getChess(c.id), c.pick, c.data ? data : null));
const idempotent = U.diyRecordFor(composed, pick, data) === composed;

const ownRecordOut = ownPickCases.map(([p, id]) => U.ownDiyRecord(getChess(id), PRIVS[p], data));

const cardCases = [
  { id: slotId, priv: 'base', unit: null },
  { id: slotId, priv: null, unit: { diy: pick, potential: 2 } },
  { id: slotId, priv: null, unit: { diy: pick } },
  { id: slotId, priv: null, unit: {} },
  { id: 'not_diy', priv: null, unit: { diy: pick } },
];
const cardOut = cardCases.map((c) => U.cardDiy(getChess(c.id), { priv: c.priv ? PRIVS[c.priv] : null, unit: c.unit, data }));

const unitPickOut = [{ diy: pick, potential: 2 }, { diy: pick }, {}, null].map((u) => U.unitPick(u));

const diyGet = U.diyGetter(getChess, PRIVS.base, data);
const pickGet = U.pickGetter(getChess, pick, data);
const getterOut = [slotId, 'not_diy', 'missing'].map((id) => diyGet(id));
const pickGetterOut = [slotId, 'not_diy', 'missing'].map((id) => pickGet(id));

const isRecOut = [composed, slot, null, {}].map((r) => U.isDiyRecord(r));
const bannedOut = [
  U.diyBannedPieces(PRIVS.banned, getChess, data),
  U.diyBannedPieces(PRIVS.base, getChess, data),
];
const idempotentOut = idempotent;

const outs = {
  slotId, pick, goldenSlotId,
  ownPick: ownPickOut,
  record: recordOut,
  composedSame: idempotentOut,
  composedPotential: composedPot,
  ownRecord: ownRecordOut,
  card: cardOut,
  unitPick: unitPickOut,
  getter: getterOut,
  pickGetter: pickGetterOut,
  isRecord: isRecOut,
  banned: bannedOut,
};

const checks = [{
  name: 'uidiy', out: canon(outs),
  spec: {
    chessPath: CHESS_PATH, backupsPath: BACKUPS_PATH, slotId, goldenSlotId, pick, pickWithPot,
    privs: PRIVS, ownPickCases, recordCases, cardCases, unitPickCases: [{ diy: pick, potential: 2 }, { diy: pick }, {}, null],
    getterIds: [slotId, 'not_diy', 'missing'], bannedPrivs: ['banned', 'base'],
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'pick', JSON.stringify(pick), 'outlen', canon(outs).length);
