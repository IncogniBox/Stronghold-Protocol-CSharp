// tools/dump-pluginframehost.mjs
//
// ui/pluginFrame.js 的宿主纯助手对拍：可喂判定 / 槽位 / 排序 / 存储条目 / welcome 偏好 / 限速 / 挂载清单 / 挂载计划。
// shared/plugins/ui.js 用真模块（UI_SLOTS / isIntentType / namespacedStorageKey / frameLoadDecision / framePageUrl）。
// 用法：node tools/dump-pluginframehost.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import {
  UI_SLOTS, isIntentType, namespacedStorageKey, frameLoadDecision, framePageUrl,
} from '../reference/app/shared/plugins/ui.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pluginframehost.dump.json');

const feeding = (closed, current, ready, loads) => !closed && current && ready && frameLoadDecision(loads) === 'entry';
const allowed = (declared) => declared.filter((s) => UI_SLOTS.includes(s));
const preferredSlot = (declared, has) => allowed(declared).find((s) => has(s)) || null;
const autoGrant = (declared, has, held) => {
  const list = allowed(declared);
  const withEl = list.find((s) => has(s) && !held(s));
  return withEl || list.find((s) => !held(s)) || null;
};
const compare = (an, bn, aid, bid) => {
  an = an || aid; bn = bn || bid;
  return an.localeCompare(bn) || (aid < bid ? -1 : aid > bid ? 1 : 0);
};
const loadEntries = (id, pairs) => {
  const entries = {};
  const prefix = `sp.plugin.${id}.`;
  for (const [full, raw] of pairs) {
    if (!full || !full.startsWith(prefix)) continue;
    const key = full.slice(prefix.length);
    if (!namespacedStorageKey(id, key)) continue;
    if (raw != null) entries[key] = raw;
  }
  return entries;
};
const scalar = (text) => {
  let v;
  try { v = JSON.parse(text); } catch { return null; }
  if (typeof v === 'string') { if (v.length > 4096) return null; return v; }
  if (typeof v === 'number' && Number.isFinite(v)) return v;
  if (typeof v === 'boolean') return v;
  return null;
};
const welcomePrefs = (entries) => {
  const prefs = {};
  let n = 0;
  for (const key of Object.keys(entries || {})) {
    if (n >= 32) break;
    if (isIntentType(key)) continue;
    const value = scalar(entries[key]);
    if (value === null) continue;
    prefs[key] = value;
    n += 1;
  }
  return prefs;
};
const limitElapsed = (now, last) => !(now - last < 2000);
const syncWant = (ids, blocked, entryIds) => {
  const want = [];
  for (const id of ids) {
    if (want.length >= 8) break;
    if (blocked.includes(id)) continue;
    if (entryIds.some((e) => e === id)) want.push(id);
  }
  return want;
};
const mountPlan = (entry, mounted, already) => {
  if (!entry || already || mounted >= 8) return null;
  const rel = typeof entry.entry === 'string' ? entry.entry : null;
  const sha = rel && entry.frameFiles && typeof entry.frameFiles[rel] === 'string' ? entry.frameFiles[rel] : null;
  const src = rel && sha ? framePageUrl(entry.id, rel, sha) : null;
  if (!src) return null;
  const declared = Array.isArray(entry.slots) ? entry.slots.filter((s) => typeof s === 'string') : [];
  return { id: entry.id, rel, sha, src, declared };
};

const BOOLS = [false, true];
const LOADS = [0, 1, 2];
const DECLARED = [[], ['hud.right'], ['battleHud', 'hud.right'], ['hud.right', 'result.tab'], ['bogus', 'stats.tab'],
  ['room.panel', 'room.panel'], [1, null, 'hud.right']];
const HAS = [[], ['hud.right'], ['result.tab', 'stats.tab'], UI_SLOTS];
const HELD = [[], ['hud.right'], UI_SLOTS];
const COMPARES = [['a', 'b', 'a', 'b'], ['b', 'a', 'b', 'a'], ['a', 'a', 'b', 'a'], ['', '', 'p2', 'p1'],
  [null, 'b', 'p1', 'p2'], ['aa', 'ab', 'x', 'y'], ['a', 'a', 'a', 'a']];
const LOAD_PAIRS = [
  ['sp.plugin.p1.a', '1'], ['sp.plugin.p1.b', '"x"'], ['sp.plugin.p1.__proto__', '1'],
  ['sp.plugin.p1...', '1'], ['sp.plugin.p1.a.b', '2'], ['sp.plugin.p2.a', '3'], ['', '4'], [null, '5'],
  ['sp.plugin.p1.c', null], ['sp.plugin.p1.d', 'null'], ['sp.plugin.p1.e', ''],
];
const WELCOME_ENTRIES = {
  a: '1', b: '"x"', c: 'true', d: 'null', e: '[1]', f: '{"x":1}', g: '1e3', h: '"' + 'y'.repeat(4100) + '"',
  'g.buy': '1', 'room.x': '2', hello: '3', bad: 'not json', neg: '-2.5', empty: '""',
};
const BIG_PREFS = {};
for (let i = 0; i < 40; i++) BIG_PREFS['k' + i] = String(i);
const LIMITS = [[0, 0], [1000, 0], [2000, 0], [1999, 0], [500, 1000], [3000, 1000]];
const IDS = [['p1', 'p2', 'p3'], ['p1', 'p2', 'p3', 'p4', 'p5', 'p6', 'p7', 'p8', 'p9'], [], ['p2'], [1, 'p1']];
const BLOCKED = [[], ['p2'], ['p1', 'p3']];
const ENTRY_IDS = [['p1', 'p2', 'p3'], ['p3'], []];
const ENTRIES = [
  null, {}, { id: 'p1' },
  { id: 'p1', entry: 'index.html', frameFiles: { 'index.html': 'abc' } },
  { id: 'p1', entry: 'index.html', frameFiles: { 'index.html': 5 } },
  { id: 'p1', entry: 'index.html', frameFiles: {}, slots: ['hud.right', 5, null] },
  { id: 5, entry: 'i.html', frameFiles: { 'i.html': 's' }, slots: 'hud.right' },
];
const MOUNTED = [0, 7, 8];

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
  feeding: BOOLS.map((closed) => BOOLS.map((current) => BOOLS.map((ready) => LOADS.map((l) => feeding(closed, current, ready, l))))),
  preferred: DECLARED.map((d) => HAS.map((h) => preferredSlot(d, (s) => h.includes(s)))),
  auto: DECLARED.map((d) => HAS.map((h) => HELD.map((hd) => autoGrant(d, (s) => h.includes(s), (s) => hd.includes(s))))),
  compares: COMPARES.map(([an, bn, aid, bid]) => compare(an, bn, aid, bid)),
  loaded: LOAD_PAIRS.map(([full, raw]) => loadEntries('p1', [[full, raw]])),
  welcome: [WELCOME_ENTRIES, BIG_PREFS, null, {}].map(welcomePrefs),
  limits: LIMITS.map(([a, b]) => limitElapsed(a, b)),
  syncs: IDS.map((ids) => BLOCKED.map((bl) => ENTRY_IDS.map((en) => syncWant(ids, bl, en)))),
  mounts: ENTRIES.map((e) => BOOLS.map((already) => MOUNTED.map((m) => mountPlan(e, m, already)))),
};

const spec = { bools: BOOLS, loads: LOADS, declared: DECLARED, has: HAS, held: HELD, compares: COMPARES,
  loadPairs: LOAD_PAIRS, welcome: [WELCOME_ENTRIES, BIG_PREFS, null, {}], limits: LIMITS, ids: IDS,
  blocked: BLOCKED, entryIds: ENTRY_IDS, entries: ENTRIES, mounted: MOUNTED };
const checks = [{ name: 'pluginframehost', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
