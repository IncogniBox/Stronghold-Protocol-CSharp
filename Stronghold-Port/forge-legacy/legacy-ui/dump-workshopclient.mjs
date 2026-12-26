// tools/dump-workshopclient.mjs
//
// shared/workshop.js 的 `parseClientDecl`（经真实的 normalizePackManifest 取结果）。
// 用法：node tools/dump-workshopclient.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopclient.dump.json');
const W = await import('../reference/app/shared/workshop.js');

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
const clone = (v) => JSON.parse(JSON.stringify(v));

const normClient = (client) => {
  const raw = { id: 'p', content: ['chess'], client };
  const r = W.normalizePackManifest(raw, '', {});
  return r.ok ? { ok: true, decl: r.pack.client } : { ok: false, error: r.error, detail: r.detail };
};

const PANEL = { id: 'p1', slot: 'root.overlays', module: 'ui/p.js' };
const SCREEN = { id: 's1', route: 'lobby', module: 'screens/s.js' };
const WRAP = { component: 'game.shopCard', mode: 'wrap' };

const CASES = [
  { panels: [PANEL] },
  { panels: [{ ...PANEL, id: 'p2' }, { ...PANEL, id: 'p1' }] },
  {
    panels: [{
      ...PANEL, order: 2, gate: 'session.preloadRequired',
      styles: ['ui/b.css', 'ui/a.css'], data: ['notices', 'chess'], messages: ['hello', 'bye'],
      scope: 'lobby', wraps: [WRAP, { component: 'loadout.detail', mode: 'replace' }],
    }],
  },
  { panels: [{ ...PANEL, scope: 'room' }] },
  { panels: [PANEL], screens: [SCREEN] },
  { panels: [PANEL], screens: [SCREEN, { id: 's2', route: 'game', module: 'screens/g.js', order: 1, styles: ['s/b.css', 's/a.css'], data: ['items'], messages: ['m1'] }] },
  { panels: 'x' },
  { panels: [] },
  { requires: ['webCrypto'] },
  { theme: { vars: { '--sp-accent': '#c33', '--z': 5 } } },
  { theme: { vars: { '--x': 'a;b' } } },
  { theme: { vars: {} } },
  { theme: { extra: 1, vars: { '--x': 'y' } } },
  { theme: null },
  { panels: [PANEL], extra: 1 },
  { panels: [{ ...PANEL, id: 'bad id' }] },
  { panels: [PANEL, { ...PANEL }] },
  { panels: [{ ...PANEL, slot: 'nope' }] },
  { panels: [{ ...PANEL, module: 'ui/p.html' }] },
  { panels: [{ ...PANEL, module: '.hidden/p.js' }] },
  { panels: [{ ...PANEL, module: 'https://x/p.js' }] },
  { panels: [{ ...PANEL, order: 1.5 }] },
  { panels: [{ ...PANEL, gate: '' }] },
  { panels: [{ ...PANEL, styles: [] }] },
  { panels: [{ ...PANEL, styles: Array.from({ length: 9 }, (_, i) => `u/${i}.css`) }] },
  { panels: [{ ...PANEL, styles: ['u/x.txt'] }] },
  { panels: [{ ...PANEL, styles: ['u/a.css', 'u/a.css'] }] },
  { panels: [{ ...PANEL, data: [] }] },
  { panels: [{ ...PANEL, data: ['nope'] }] },
  { panels: [{ ...PANEL, data: ['chess', 'chess'] }] },
  { panels: [{ ...PANEL, data: ['chess', 'bonds', 'items', 'bands', 'enemies', 'bosses', 'stages', 'tokens', 'choices', 'config', 'assets', 'backups', 'local', 'notices'] }] },
  { panels: [{ ...PANEL, messages: [] }] },
  { panels: [{ ...PANEL, messages: ['Bad'] }] },
  { panels: [{ ...PANEL, messages: ['a', 'a'] }] },
  { panels: [{ ...PANEL, messages: Array.from({ length: 9 }, (_, i) => `c${i}`) }] },
  { panels: [{ ...PANEL, scope: 'server' }] },
  { panels: [{ ...PANEL, wraps: [] }] },
  { panels: [{ ...PANEL, wraps: [{ component: 'nope', mode: 'wrap' }] }] },
  { panels: [{ ...PANEL, wraps: [{ component: 'game.shopCard', mode: 'nope' }] }] },
  { panels: [{ ...PANEL, wraps: [WRAP, WRAP] }] },
  { panels: [{ ...PANEL, wraps: [{ component: 'game.shopCard', mode: 'wrap', extra: 1 }] }] },
  { panels: [PANEL], screens: 'x' },
  { panels: [PANEL], screens: [] },
  { panels: [PANEL], screens: [{ ...SCREEN, extra: 1 }] },
  { panels: [PANEL], screens: [{ ...SCREEN, id: 'p1' }] },
  { panels: [PANEL], screens: [SCREEN, { ...SCREEN, id: 's2' }] },
  { panels: [PANEL], screens: [{ ...SCREEN, module: 'screens/s.html' }] },
  { panels: [PANEL], screens: [{ ...SCREEN, order: 0.5 }] },
  { panels: [PANEL], screens: [{ ...SCREEN, styles: [] }] },
  { panels: [PANEL], screens: [{ ...SCREEN, styles: ['a.css', 'a.css'] }] },
  { panels: [PANEL], screens: [{ ...SCREEN, data: [] }] },
  { panels: [PANEL], screens: [{ ...SCREEN, data: ['nope'] }] },
  { panels: [PANEL], screens: [{ ...SCREEN, messages: [] }] },
  { panels: [PANEL], screens: [{ ...SCREEN, messages: ['BAD'] }] },
  { panels: [PANEL], requires: 'x' },
  { panels: [PANEL], requires: ['nope'] },
  { panels: [PANEL], requires: ['webCrypto', 'serviceWorker', 'cacheStorage'] },
  { panels: [PANEL], theme: { vars: { 'bad': 'x' } } },
  { panels: [PANEL], theme: { vars: { '--x': '   ' } } },
  { panels: [PANEL], theme: { vars: { '--x': 5.5 } } },
  { panels: [PANEL], theme: { vars: { '--x': 'y'.repeat(401) } } },
  { panels: [PANEL], theme: { vars: Object.fromEntries(Array.from({ length: 201 }, (_, i) => [`--v${i}`, 'x'])) } },
];

const cases = CASES.map((c) => ({ client: clone(c), out: normClient(clone(c)) }));

const spec = { cases };
const outs = { cases: canon(cases) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopclient', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
