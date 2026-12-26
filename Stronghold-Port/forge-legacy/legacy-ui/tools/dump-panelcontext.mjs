// tools/dump-panelcontext.mjs
//
// ui/extensions.js `panelContext(rec, host, hostKey, extra)` 的**装配**对拍：哪些格存在、以什么次序、extra 怎么展开。
// extensions.js 不能 import，装配段按源码逐字抄一份；各门面用字符串标记代替（它们各自已有对拍）。
// 用法：node tools/dump-panelcontext.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelcontext.dump.json');

// ---- 抄自 extensions.js 的装配段 ----------------------------------------------------------------------------------

function panelContext(rec, host, hostKey, extra, parts) {
  return Object.freeze({
    id: rec.id, pack: rec.pack, slot: rec.slot, order: rec.order, gate: rec.gate,
    host, hostKey, session: parts.session, net: parts.net, data: parts.data, log: parts.log,
    ...(rec.kind === 'screen' ? { screen: parts.screen, actions: parts.actions, ui: parts.ui } : { battle: parts.battle }),
    me: parts.me,
    cloud: parts.cloud,
    ...(extra || {}),
  });
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const PARTS = {
  session: 'SESSION', net: 'NET', data: 'DATA', log: 'LOG', me: 'ME', cloud: 'CLOUD',
  battle: 'BATTLE', screen: 'SCREEN', actions: 'ACTIONS', ui: 'UI',
};

const PANEL = { id: 'p/a', pack: 'p', slot: 'screen.game.hud', order: 2, gate: 'session.preloadReady' };
const SCREEN = { id: 's/a', pack: 'p', slot: null, order: 1, gate: null, kind: 'screen' };

const CASES = [
  { name: 'panel', rec: PANEL, host: 'HOST', hostKey: null, extra: null },
  { name: 'panel-repeatable', rec: { ...PANEL, slot: 'screen.game.shopCard' }, host: 'HOST', hostKey: 'c1', extra: null },
  { name: 'screen', rec: SCREEN, host: 'HOST', hostKey: null, extra: null },
  { name: 'wrap-extra', rec: PANEL, host: null, hostKey: null, extra: { component: 'hud', props: 'PROPS' } },
  { name: 'extra-overrides', rec: PANEL, host: 'HOST', hostKey: null, extra: { session: 'OVERRIDE', extraKey: 'X' } },
  { name: 'screen-extra-battle', rec: SCREEN, host: 'HOST', hostKey: null, extra: { battle: 'SMUGGLED' } },
  { name: 'no-kind', rec: { id: 'p/b', pack: 'q', slot: 'root.overlays', order: 0, gate: null }, host: null, hostKey: null, extra: null },
  { name: 'null-gate', rec: { ...PANEL, gate: null }, host: 'HOST', hostKey: null, extra: {} },
];

const out = CASES.map((c) => Object.entries(panelContext(c.rec, c.host, c.hostKey, c.extra, PARTS)));

// ---- 输出 ---------------------------------------------------------------------------------------------------------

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

const checks = [{ name: 'panelcontext', spec: { cases: CASES, parts: PARTS }, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
