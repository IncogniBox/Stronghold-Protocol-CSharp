// tools/dump-loadoutwrites.mjs
//
// ui/loadoutSync.js 的写入口对拍：导入 / 编辑之后写进 store 的 patch、落盘的 pref、以及返回的计数。
// 清洗器全部来自真模型模块（loadoutModel / ownershipModel / diyModel），数据用仓库里的真 chess.json。
// loadoutSync.js 本身 import net / store，Node 里起不来，所以这几个 reducer 按源码逐字抄一份。
// 用法：node tools/dump-loadoutwrites.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { loadoutOptions } from '../reference/app/shared/protocol.js';
import { sanitizeEntries, toStored, toStoredV1, sanitizeOps } from '../reference/app/public/js/ui/loadoutModel.js';
import { cleanIds, toStoredOwnershipV1, sanitizeNotOwned } from '../reference/app/public/js/ui/ownershipModel.js';
import { cleanPicks, toStoredDiy, sanitizeDiyPicks } from '../reference/app/public/js/ui/diyModel.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/loadoutwrites.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));

const chess = read('chess.json');
const backups = read('backups.json');
const getChess = (id) => (typeof id === 'string' && Object.hasOwn(chess, id) ? chess[id] : null);

const PREF = { loadout: 'loadout', ownership: 'ownership', diy: 'diy' };

// ---- 抄自 loadoutSync.js 的写入口 -----------------------------------------------------------------------------------

// 0.4：store 已按干员（byChar）时写 v2；这些 state 没有 byChar，即「等待迁移的 v1 存档」→ toStoredV1。
const storedLoadout = (state, entries, ops) => (state?.byChar ? toStored(state.byChar, ops) : toStoredV1(entries, ops));
const setEntries = (state, entries) => {
  const next = entries && typeof entries === 'object' ? entries : {};
  return { patch: { entries: next }, pref: { key: PREF.loadout, value: storedLoadout(state, next, state?.ops) } };
};
const setOpsMap = (state, ops) => {
  const next = ops && typeof ops === 'object' ? ops : {};
  return { patch: { ops: next }, pref: { key: PREF.loadout, value: storedLoadout(state, state?.entries, next) } };
};
const applyLoadoutEntries = (state, entries, { ops = null, isOperator = null } = {}) => {
  const cur = { ...(state || {}) };
  const asked = Object.keys(entries || {}).length;
  const clean = sanitizeEntries(entries, getChess);
  const applied = Object.keys(clean).length;
  const cleanOps = ops && isOperator ? sanitizeOps(ops, isOperator) : null;
  const nOps = cleanOps ? Object.keys(cleanOps).length : 0;
  const askedOps = ops ? Object.keys(ops).length : 0;
  const out = { result: { applied, dropped: Math.max(0, asked - applied) + Math.max(0, askedOps - nOps) } };
  if (cleanOps) out.result.ops = nOps;
  if (applied || nOps) {
    const patch = {};
    if (cleanOps) { patch.ops = cleanOps; cur.ops = cleanOps; }
    const nextEntries = applied ? clean : cur.entries;
    patch.entries = nextEntries;
    out.patch = patch;
    out.pref = { key: PREF.loadout, value: storedLoadout(cur, nextEntries, cur.ops) };
  }
  return out;
};
const setNotOwned = (list) => {
  const next = cleanIds(list);
  return { patch: { notOwned: next }, pref: { key: PREF.ownership, value: toStoredOwnershipV1(next) } };
};
const applyOwnershipImport = (list) => {
  const asked = cleanIds(list).length;
  const clean = sanitizeNotOwned(list, getChess);
  const w = setNotOwned(clean);
  return { result: { applied: clean.length, dropped: Math.max(0, asked - clean.length) }, patch: w.patch, pref: w.pref };
};
const setDiyPicks = (picks) => {
  const next = cleanPicks(picks);
  return { patch: { diy: next }, pref: { key: PREF.diy, value: toStoredDiy(next) } };
};
const applyDiyImport = (picks, kitted) => {
  const asked = Object.keys(cleanPicks(picks)).length;
  const clean = sanitizeDiyPicks(picks, { chess, backups }, kitted);
  const w = setDiyPicks(clean);
  const applied = Object.keys(clean).length;
  return { result: { applied, dropped: Math.max(0, asked - applied) }, patch: w.patch, pref: w.pref };
};

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const baseIds = Object.keys(chess).filter((id) => {
  const c = chess[id];
  return c && !c.isGolden && c.visible !== false && !c.isHidden && !c.isDiy && (!c.baseId || c.baseId === id)
    && Array.isArray(c.skills) && c.skills.length;
});
let pickId = baseIds[0] || null;
let pickSkill = 1;
for (const id of baseIds) {
  const c = chess[id];
  const opt = loadoutOptions(c, c.goldenId ? getChess(c.goldenId) : null);
  const alt = opt.skills.find((s) => s !== opt.defaultSkill);
  if (alt !== undefined) { pickId = id; pickSkill = alt; break; }
}
const operatorIds = new Set(baseIds);
const isOperator = (id) => operatorIds.has(id);

const ENTRY_CASES = [
  null,
  {},
  { unknown_id: { skill: 1 } },
  pickId ? { [pickId]: { skill: pickSkill } } : {},
  pickId ? { [pickId]: { skill: -99 } } : {},
  pickId ? { [pickId]: {} } : {},
];
const OPS_CASES = [null, {}, { unknown_id: { potential: 3 } }, pickId ? { [pickId]: { potential: 3 } } : {},
  pickId ? { [pickId]: { potential: 6 } } : {}];
const STATES = [
  { entries: {}, ops: {} },
  { entries: pickId ? { [pickId]: { skill: pickSkill } } : {}, ops: pickId ? { [pickId]: { potential: 3 } } : {} },
  { entries: { unknown_id: { skill: 2 } }, ops: { unknown_id: { potential: 2 } } },
];

const NOT_OWNED_CASES = [null, [], ['unknown_id'], baseIds.slice(0, 3)];
const DIY_CASES = [null, {}, { slot_x: { charId: 'char_x' } }, { 'recon_a': { charId: 'char_x' } }];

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
  setEntries: STATES.map((s) => ENTRY_CASES.map((e) => setEntries(s, e))),
  setOpsMap: STATES.map((s) => OPS_CASES.map((o) => setOpsMap(s, o))),
  applyLoadout: STATES.map((s) => ENTRY_CASES.map((e) => OPS_CASES.map((o) => {
    const o1 = pickId ? applyLoadoutEntries(s, e, { ops: o, isOperator }) : applyLoadoutEntries(s, e, {});
    const o2 = pickId ? applyLoadoutEntries(s, e, { ops: o }) : applyLoadoutEntries(s, e, {});
    return [o1, o2];
  }))),
  setNotOwned: NOT_OWNED_CASES.map(setNotOwned),
  applyOwnership: NOT_OWNED_CASES.map(applyOwnershipImport),
  setDiy: DIY_CASES.map(setDiyPicks),
  applyDiy: DIY_CASES.map((p) => [applyDiyImport(p, null), applyDiyImport(p, operatorIds)]),
};

const spec = { states: STATES, entryCases: ENTRY_CASES, opsCases: OPS_CASES, notOwned: NOT_OWNED_CASES,
  diy: DIY_CASES, pickId, pickSkill, operatorIds: baseIds };
const checks = [{ name: 'loadoutwrites', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length, 'pick', pickId, pickSkill);
