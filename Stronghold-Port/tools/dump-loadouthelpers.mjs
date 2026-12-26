// tools/dump-loadouthelpers.mjs
//
// screens/loadout.js（0.4）的纯助手对拍：missingGameData / importRefusal / loadoutOpsImportRefusal /
// shouldAutoClose / badgeCount。依赖用 grab + 注入（t / changedCount / potentialEditable / PHASE）。
// 0.3.1 的 codexItems / notSold 在 0.4 已删，不再对拍。
// 用法：SP_UPSTREAM_040=D:/Stronghold-Protocol/上游/v0.4.2 node tools/dump-loadouthelpers.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/loadouthelpers.dump.json');
const UP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const up = (rel) => join(UP, rel);

const SRC = readFileSync(up('public/js/screens/loadout.js'), 'utf8');
const { t } = await import(pathToFileURL(up('shared/i18n.js')).href);
const { PHASE } = await import(pathToFileURL(up('shared/constants.js')).href);
const { changedCount } = await import(pathToFileURL(up('public/js/ui/loadoutModel.js')).href);

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};

const make = () => new Function('t', 'changedCount', 'potentialEditable', 'PHASE', [
  'const data = { status: () => "ready" };',
  grab(SRC, 'missingGameData'),
  grab(SRC, 'importRefusal'),
  grab(SRC, 'loadoutOpsImportRefusal'),
  grab(SRC, 'shouldAutoClose'),
  grab(SRC, 'badgeCount'),
  'return { missingGameData, importRefusal, loadoutOpsImportRefusal, shouldAutoClose, badgeCount };',
].join('\n'))(t, changedCount, () => true, PHASE);

const STATUS_CASES = [
  { tab: 'diy', status: {} },
  { tab: 'diy', status: { chess: 'missing' } },
  { tab: 'diy', status: { chess: 'ready', backups: 'missing' } },
  { tab: 'chess', status: { backups: 'missing' } },
  { tab: 'chess', status: { chess: 'missing' } },
  { tab: 'ops', status: { chess: 'missing', backups: 'missing' } },
];
const REFUSALS = [
  { kind: 'diy', ready: false, status: {} },
  { kind: 'diy', ready: true, status: {} },
  { kind: 'diy', ready: true, status: { chess: 'missing' } },
  { kind: 'chess', ready: true, status: { backups: 'missing' } },
  { kind: 'chess', ready: true, status: { chess: 'missing' } },
];
const OPS_REFUSALS = [
  { ops: null, ready: true, status: {} },
  { ops: {}, ready: false, status: {} },
  { ops: {}, ready: true, status: {} },
  { ops: { a: 1 }, ready: true, status: { chess: 'missing' } },
  { ops: { a: 1 }, ready: true, status: { backups: 'missing' } },
];

const AUTOCLOSE = [
  { st: null, phase: 'PREP', inMatch: false, wasInMatch: false },
  { st: {}, phase: 'PREP', inMatch: false, wasInMatch: false },
  { st: { open: false, from: 'briefing' }, phase: 'PREP', inMatch: false, wasInMatch: false },
  { st: { open: true, from: 'briefing' }, phase: 'INFO_CHECK', inMatch: true, wasInMatch: true },
  { st: { open: true, from: 'briefing' }, phase: 'PREP', inMatch: true, wasInMatch: true },
  { st: { open: true, from: 'briefing' }, phase: null, inMatch: true, wasInMatch: true },
  { st: { open: true, from: 'prep' }, phase: 'PREP', inMatch: true, wasInMatch: true },
  { st: { open: true, from: 'prep' }, phase: 'PREP', inMatch: true, wasInMatch: true, ready: true },
  { st: { open: true, from: 'prep' }, phase: 'COMBAT', inMatch: true, wasInMatch: true },
  { st: { open: true, from: 'lobby' }, phase: 'PREP', inMatch: true, wasInMatch: false },
  { st: { open: true, from: 'lobby' }, phase: 'PREP', inMatch: true, wasInMatch: true },
];

const BADGES = [
  { entries: null, getChess: false, ops: null },
  { entries: {}, getChess: false, ops: null },
  { entries: { a: 1, b: 2 }, getChess: false, ops: { x: 1 } },
  { entries: { a: 1 }, getChess: false, ops: null },
  { entries: {}, getChess: true, ops: {} },
  { entries: { a: 1 }, getChess: true, ops: null },
];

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

const statusOf = (map) => (name) => map[name] || 'ready';
const LH = make();

const OUTS = {
  missing: STATUS_CASES.map((c) => LH.missingGameData(c.tab, statusOf(c.status))),
  refusal: REFUSALS.map((c) => LH.importRefusal(c.kind, c.ready, statusOf(c.status))),
  opsRefusal: OPS_REFUSALS.map((c) => LH.loadoutOpsImportRefusal(c.ops, c.ready, statusOf(c.status))),
  autoClose: AUTOCLOSE.map((c) => LH.shouldAutoClose(c.st, c.phase, c.inMatch, c.wasInMatch, !!c.ready)),
  badge: BADGES.map((c) => LH.badgeCount(
    c.entries,
    c.getChess ? ((id) => (id === 'a' ? { chessId: 'a' } : null)) : null,
    c.ops, c.entries && c.getChess ? [{ charId: 'a', chessId: 'a' }] : null)),
};

const checks = [{
  name: 'loadouthelpers',
  spec: { statusCases: STATUS_CASES, refusals: REFUSALS, opsRefusals: OPS_REFUSALS, autoClose: AUTOCLOSE, badges: BADGES },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
