// tools/dump-workshopnormalize.mjs
//
// shared/workshop.js 的 `normalizePackManifest` 整份对拍（真实实现，输出结构化期望）。
// 用法：node tools/dump-workshopnormalize.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopnormalize.dump.json');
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
const clone = (v) => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));

const CASES = [
  { raw: null },
  { raw: 'x' },
  { raw: [] },
  { raw: { id: 'p' } },
  { raw: { id: 'p', content: ['chess'] } },
  { raw: { id: 'p', content: ['units'] } },
  { raw: { id: 'p', content: ['chess'], extra: 1 } },
  { raw: { id: 'p', content: ['nope'] } },
  { raw: { id: 'p', content: 'chess' } },
  { raw: { id: 'p', content: ['chess', 'chess', 'items'] } },
  { raw: { id: 'p', content: ['chess'], overrides: ['chess:a', 'bad', 'chess:a', 'items:b'] } },
  { raw: {}, dirName: 'good-id' },
  { raw: { id: 'p' }, dirName: 'q' },
  { raw: { id: 'bad id' } },
  { raw: { id: 'p', content: ['chess'] }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], license: 'CC0-1.0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voices: { c1: { start: 'v/a.mp3' } } } },
  { raw: { id: 'p', content: ['chess'], voices: { c1: { start: 'v/a.mp3' } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voices: { 'bad id': { start: 'v/a.mp3' } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voices: { c1: { nope: ['a'] } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voices: { c1: { start: [] } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voices: { c1: { start: ['/abs'] } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voices: { c1: { start: [5] } }, license: 'CC0' }, opts: { hasAssets: true } },
  {
    raw: { id: 'p', content: ['chess'], voices: { c1: { start: [{ url: 'https://cdn.example.com/a.mp3', sha256: 'a'.repeat(64), file: 'v/a.mp3' }] } } },
    opts: { hasAssets: true },
  },
  {
    raw: { id: 'p', content: ['chess'], license: 'CC0', voices: { c1: { start: [{ url: 'https://cdn.example.com/a.mp3', sha256: 'a'.repeat(64), file: 'v/a.mp3' }] } } },
    opts: { hasAssets: true },
  },
  {
    raw: { id: 'p', content: ['chess'], license: 'CC0', voices: { c1: { start: [{ url: 'http://x/a.mp3', sha256: 'a'.repeat(64), file: 'v/a.mp3' }] } } },
    opts: { hasAssets: true },
  },
  {
    raw: { id: 'p', content: ['chess'], license: 'CC0', voices: { c1: { start: [{ url: 'https://x/a.mp3', sha256: 'A'.repeat(64), file: 'v/a.mp3' }] } } },
    opts: { hasAssets: true },
  },
  {
    raw: { id: 'p', content: ['chess'], license: 'CC0', voices: { c1: { start: [{ url: 'https://x/a.mp3', sha256: 'a'.repeat(64), file: 'v/a.txt' }] } } },
    opts: { hasAssets: true },
  },
  {
    raw: { id: 'p', content: ['chess'], license: 'CC0', voices: { c1: { start: ['v/b.mp3', 'v/a.mp3', 'v/a.mp3'] } } },
    opts: { hasAssets: true },
  },
  { raw: { id: 'p', content: ['chess'], voiceLangs: { en: { c1: { start: ['v/e.mp3'] } } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voiceLangs: { zz: {} }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voiceLangs: { jp: { c1: { start: ['v/j.mp3'] } } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voiceLangs: { en: {} }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], voiceLangs: 'x', license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], bondIcons: { b1: 'i/b.png' } } },
  { raw: { id: 'p', content: ['chess'], bondIcons: { b1: 'i/b.png' }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], bondIcons: { 'bad id': 'i/b.png' }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], bondIcons: { b1: '/i/b.png' }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], bondIcons: 'x' }, license: 'CC0', opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], itemIcons: { i1: 'i/i.png' }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], itemIcons: { 'bad id': 'i/i.png' }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], art: { chars: { c1: { avatar: 'a.png' } } }, license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], art: { chars: { c1: { avatar: 'a.png' } } }, license: 'CC0' } },
  { raw: { id: 'p', content: ['chess'], art: 'x', license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], art: { nope: {} }, license: 'CC0' }, opts: { hasAssets: true } },
  {
    raw: { id: 'p', content: ['chess'], bondIcons: { b1: 'i/b.png' }, art: { bonds: { b1: 'i/b2.png' } }, license: 'CC0' },
    opts: { hasAssets: true },
  },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's1', charId: 'c1', name: 'S', art: { avatar: 'a.png' } }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's1', charId: 'c1', name: 'S', art: { avatar: 'a.png' }, series: 'x', desc: 'd' }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's1', charId: 'c1', name: 'S', art: { avatar: 'a.png' }, extra: 1 }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 'bad id', charId: 'c1', name: 'S' }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'c1', name: 'S' }, { id: 's', charId: 'c2', name: 'T' }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'bad id', name: 'S' }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'c1', name: ' ' }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'c1', name: 'S', art: {} }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'c1', name: 'S', voices: { start: ['v/a.mp3'] } }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'c1', name: 'S', voices: { start: [] } }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'c1', name: 'S', sfx: {} }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: [{ id: 's', charId: 'c1', name: 'S', sfx: { attack: 'x.mp3' } }], license: 'CC0' }, opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], skins: 'x' }, license: 'CC0', opts: { hasAssets: true } },
  { raw: { id: 'p', content: ['chess'], support: ['a', 'b', 'a'] }, license: 'CC0' },
  { raw: { id: 'p', content: ['chess'], support: ['bad id'] }, license: 'CC0' },
  { raw: { id: 'p', content: ['chess'], support: 'x' }, license: 'CC0' },
  { raw: { id: 'p', content: ['chess'], operators: { c1: { powers: ['b', 'a'] } } } },
  { raw: { id: 'p', content: ['chess'], operators: { 'bad id': {} } } },
  { raw: { id: 'p', content: ['chess'], operators: 'x' } },
  { raw: { id: 'p', content: ['chess'], playtest: { directToHand: ['b', 'a', 'a'] } } },
  { raw: { id: 'p', content: ['chess'], playtest: { directToHand: 'x' } } },
  { raw: { id: 'p', content: ['chess'], playtest: { directToHand: ['bad id'] } } },
  { raw: { id: 'p', content: ['chess'], playtest: 'x' } },
  { raw: { id: 'p', content: ['chess'], stripDiyOverlaps: 'x' } },
  { raw: { id: 'p', content: ['chess'], stripDiyOverlaps: true } },
  { raw: { id: 'p', content: ['chess'], assets: { container: 'r.spresources', manifest: 'm.json' } } },
  { raw: { id: 'p', content: ['chess'], assets: { container: 'r.spresources', manifest: 'm.json', mirrors: [{ id: 'm', base: 'https://x/', sha256: 'a'.repeat(64) }] } } },
  { raw: { id: 'p', content: ['chess'], client: { panels: [{ id: 'p1', slot: 'root.overlays', module: 'ui/p.js' }] } } },
  { raw: { id: 'p', content: ['chess'], server: {} } },
  { raw: { id: 'p', content: ['chess'], routes: [{ path: '/a', file: 'a.json' }] } },
  { raw: { id: 'p', content: ['chess'], i18n: { en: 'i/en.json' } } },
  { raw: { id: 'p', content: ['chess'], notices: { announcement: 'n/a.json' } } },
  { raw: { id: 'p', content: ['chess'], dependencies: [{ id: 'a' }] } },
  { raw: { id: 'p', content: ['chess'], conflicts: [{ id: 'b' }] } },
  { raw: { id: 'p', content: ['chess'], forms: { chars: { sp: { shift: { roles: { idle: 'x' } } } } } } },
  { raw: { id: 'p', content: ['chess'], forms: { chars: { sp: { shift: { next: 'missing', roles: { idle: 'x' } } } } } } },
  { raw: { id: 'p', content: ['chess'], fx: { silentPhases: ['a'] } } },
  { raw: { id: 'p', content: ['chess'], fx: { silentPhases: [] } } },
  { raw: { id: 'p', content: ['chess'], enabled: false } },
  { raw: { id: 'p', content: ['chess'], enabled: true } },
  { raw: { id: 'p', content: ['chess'], enabled: 'x' } },
  { raw: { id: 'p', content: ['chess'], callBudget: {} } },
  { raw: { id: 'p', content: ['chess'], callBudget: { max: 5 } } },
  { raw: { id: 'p', content: ['chess'], target: 'nope' } },
  { raw: { id: 'p', content: ['chess'], target: 'stardust' } },
  { raw: { id: 'p', content: ['chess'], target: 'stardust', type: 'mod' } },
  { raw: { id: 'p', content: ['chess'], target: 'stardust', type: 'mod', capabilities: ['announcements'], announcements: [] } },
  { raw: { id: 'p', content: ['chess'], target: 'stardust', type: 'mod', capabilities: ['Bad'] } },
  { raw: { id: 'p', content: ['chess'], target: 'forge' } },
  { raw: { id: 'p', content: [], support: ['a'] } },
  { raw: { id: 'p', content: [], playtest: { directToHand: ['a'] } } },
  { raw: { id: 'p', content: ['chess'], name: 'N', version: '1.2.3', author: 'A', description: 'D', gameVersion: '0.9.0' } },
  { raw: { id: 'p', content: ['chess'], api: '>=2' } },
  { raw: { id: 'p', content: ['chess'], api: 1 } },
  { raw: { id: 'p', content: ['chess'], api: 'nope' } },
  { raw: { id: 'p', content: ['chess'], game: 'nope' } },
  { raw: { id: 'p', content: ['chess'], game: 5 } },
  { raw: { id: 'p', content: ['chess'], game: '>=0.2.0' } },
  { raw: { id: 'p', content: ['chess'], layer: 'a' } },
  { raw: { id: 'p', content: ['chess'], layer: 'z' } },
  { raw: { id: 'p', content: ['chess'], combat: 'x' } },
  { raw: { id: 'p', content: ['chess'], server: { meta: { module: 's/m.mjs', registers: ['garrison:a'] } } } },
  { raw: { id: 'p', content: ['chess'], combat: true, server: { meta: { module: 's/m.mjs', registers: ['garrison:a'] } } } },
  { raw: { id: 'p', content: ['chess'], server: { battle: { module: 's/b.mjs' } } } },
  { raw: { id: 'p', content: ['chess'], combat: true, server: { battle: { module: 's/b.mjs' } } } },
  { raw: { id: 'p', content: ['chess'], server: { room: { module: 's/r.mjs', hold: true } } } },
  { raw: { id: 'p', content: ['chess'], combat: true, server: { room: { module: 's/r.mjs', hold: true } } } },
  {
    raw: {
      id: 'p', content: ['chess'], combat: true,
      server: { modules: [{ id: 'm', entry: 's/m.mjs', uses: ['lane'], lane: { path: '/other/m' } }] },
    },
  },
  {
    raw: {
      id: 'p', content: ['chess'], combat: true,
      server: { modules: [{ id: 'm', entry: 's/m.mjs', uses: ['lane'], lane: { path: '/mod-ws/p/m' } }] },
    },
  },
  { raw: { id: 'p', content: ['chess'], matchKinds: [{ id: 'duel' }] } },
  {
    raw: {
      id: 'p', content: ['chess'], combat: true, matchKinds: [{ id: 'duel' }],
      server: { modules: [{ id: 'm', entry: 's/m.mjs', uses: ['matchClass'] }] },
    },
  },
];

const cases = CASES.map((c) => {
  const raw = clone(c.raw);
  const dirName = c.dirName || '';
  const opts = c.opts || {};
  const out = W.normalizePackManifest(raw, dirName, opts);
  return { input: c.raw === undefined ? null : c.raw, dirName, opts, out };
});

const spec = { cases };
const outs = { cases: canon(cases) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopnormalize', spec, outs, expected: cases }] }, null, 1));
console.log('wrote', OUT, 'cases', cases.length, 'outlen', canon(spec).length);
