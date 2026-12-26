// tools/dump-workshopserver.mjs
//
// shared/workshop.js 的 `parseServerDecl`（含 modules / meta / battle / room / transport / preDispatch），
// 经真实的 normalizePackManifest 取结果（`combat: true` 让包级闸门不干扰形状层）。
// 用法：node tools/dump-workshopserver.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopserver.dump.json');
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

const normServer = (server, extra) => {
  const raw = { id: 'p', content: ['chess'], combat: true, server, ...(extra || {}) };
  const r = W.normalizePackManifest(raw, '', {});
  return r.ok ? { ok: true, decl: r.pack.server } : { ok: false, error: r.error, detail: r.detail };
};
const needsClient = (c) => Array.isArray(c?.modules) && c.modules.some((m) => Array.isArray(m?.channels));
const CLIENT_FOR_CHANNELS = {
  client: { panels: [{ id: 'p1', slot: 'root.overlays', module: 'ui/p.js', messages: ['a', 'b'] }] },
};

const MOD = { id: 'm1', entry: 's/m.mjs', uses: ['boot'] };
const CASES = [
  {}, null, 'x', { unknown: 1 },
  { battle: { module: 's/b.mjs' } },
  { battle: { module: 's/b.js' } },
  { battle: { module: '/b.mjs' } },
  { battle: { module: 'b.mjs', extra: 1 } },
  { battle: {} },
  { room: { module: 's/r.mjs' } },
  { room: { module: 's/r.mjs', hold: true } },
  { room: { module: 's/r.mjs', hold: false } },
  { room: { module: 's/r.mjs', hold: 'x' } },
  { room: { module: 'r.json' } },
  { room: { module: 'r.mjs', extra: 1 } },
  { meta: { module: 's/m.mjs', registers: ['garrison:a', 'bond:b*'] } },
  { meta: { module: 's/m.mjs', registers: [] } },
  { meta: { module: 's/m.mjs', registers: ['garrison:a', 'garrison:a'] } },
  { meta: { module: 's/m.mjs', registers: ['nope:a'] } },
  { meta: { module: 's/m.mjs', registers: ['garrison:a*b'] } },
  { meta: { module: 's/m.mjs', registers: ['garrison:*'] } },
  { meta: { module: 's/m.mjs', registers: ['*'] } },
  { meta: { module: 's/m.mjs', registers: ['garrison:bad id'] } },
  { meta: { module: 'm.js', registers: ['garrison:a'] } },
  { meta: { module: 's/m.mjs', registers: 'x' } },
  { meta: { module: 's/m.mjs', registers: ['garrison:a'], extra: 1 } },
  { modules: [MOD] },
  {
    modules: [{
      id: 'm1', entry: 's/m.mjs', uses: ['matchClass', 'lane', 'boot'], write: true,
      channels: ['b', 'a'], lane: { path: '/mod-ws/p/m1', summary: 'x' },
    }],
  },
  { modules: [{ ...MOD, lane: { path: '/mod-ws/p/m1' } }] },
  { modules: [{ ...MOD, uses: ['lane'] }] },
  { modules: [{ ...MOD, uses: ['lane'], lane: { path: '' } }] },
  { modules: [{ ...MOD, uses: ['lane'], lane: { path: '/x', summary: '' } }] },
  { modules: [{ ...MOD, channels: ['a'] }] },
  { modules: [{ ...MOD, uses: ['matchClass'], channels: ['Bad'] }] },
  { modules: [{ ...MOD, uses: ['matchClass'], channels: ['a', 'a'] }] },
  { modules: Array.from({ length: 9 }, (_, i) => ({ ...MOD, id: `m${i}` })) },
  { modules: [] },
  { modules: 'x' },
  { modules: [{ ...MOD, entry: 's/m.js' }] },
  { modules: [{ ...MOD, uses: ['nope'] }] },
  { modules: [{ ...MOD, uses: ['boot', 'boot'] }] },
  { modules: [{ ...MOD, write: 'x' }] },
  { modules: [{ ...MOD, id: 'bad id' }] },
  { modules: [MOD, { ...MOD }] },
  { modules: [{ ...MOD, extra: 1 }] },
  { modules: [5] },
  { modules: [{ ...MOD, uses: ['lane'], lane: { path: '/x', extra: 1 } }] },
  { transport: { deflate: true } },
  {
    transport: {
      deflate: false, threshold: 0, level: 9, memLevel: 1, concurrencyLimit: 1000,
      serverNoContextTakeover: true, clientNoContextTakeover: false, serverMaxWindowBits: 8, clientMaxWindowBits: 15,
    },
  },
  { transport: {} },
  { transport: { deflate: 'x' } },
  { transport: { deflate: true, extra: 1 } },
  { transport: { deflate: true, threshold: 1048577 } },
  { transport: { deflate: true, level: -1 } },
  { transport: { deflate: true, memLevel: 0 } },
  { transport: { deflate: true, concurrencyLimit: 1.5 } },
  { transport: { deflate: true, serverMaxWindowBits: 16 } },
  { transport: { deflate: true, serverNoContextTakeover: 'x' } },
  { transport: null },
  { preDispatch: { module: 's/p.mjs', policy: 'p.json', intercepts: ['hello', 'ping'] } },
  { preDispatch: { module: 's/p.mjs', policy: 'p.json', intercepts: ['nope'] } },
  { preDispatch: { module: 's/p.mjs', policy: 'p.json', intercepts: [] } },
  { preDispatch: { module: 's/p.mjs', policy: 'p.txt', intercepts: ['ping'] } },
  { preDispatch: { module: 's/p.js', policy: 'p.json', intercepts: ['ping'] } },
  { preDispatch: { module: 's/p.mjs', policy: 'p.json', intercepts: ['ping'], extra: 1 } },
  { preDispatch: 'x' },
  { preDispatch: { module: 's/p.mjs', intercepts: ['ping'] } },
  { preDispatch: { module: 's/p.mjs', policy: 'p.json', intercepts: ['ping', 'ping'] } },
  { preDispatch: { module: 's/p.mjs', policy: 'p.json', intercepts: ['ping'] }, modules: [MOD] },
  { transport: null, battle: { module: 'b.mjs' } },
  { transport: { deflate: false } },
];

const cases = CASES.map((c) => ({
  server: clone(c),
  out: normServer(clone(c), needsClient(c) ? CLIENT_FOR_CHANNELS : null),
}));
const spec = { cases };
const outs = { cases: canon(cases) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopserver', spec, outs, expected: cases }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
