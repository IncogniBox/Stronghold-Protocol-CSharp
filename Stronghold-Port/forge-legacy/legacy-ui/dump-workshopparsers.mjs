// tools/dump-workshopparsers.mjs
//
// shared/workshop.js 的形状解析器：routes / i18n / notices / dependencies+conflicts / matchKinds / forms / fx /
// art（spine + 条目）/ operators 的字符串列表 / callBudget。经真实的 normalizePackManifest 取结果。
// 用法：node tools/dump-workshopparsers.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopparsers.dump.json');
const W = await import('../reference/app/shared/workshop.js');
const FN = await import('../reference/app/shared/formNames.js');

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

const norm = (raw, key, opts) => {
  const r = W.normalizePackManifest(raw, '', opts || {});
  return r.ok ? { ok: true, decl: r.pack[key] } : { ok: false, error: r.error, detail: r.detail };
};
const mk = (key, value, extra) => ({ id: 'p', content: ['chess'], ...(extra || {}), [key]: value });

const groups = {};
const add = (name, key, values, extra, opts) => {
  groups[name] = values.map((v) => {
    const input = clone(v);
    return { input, out: norm(mk(key, input, extra), key, opts) };
  });
};

add('routes', 'routes', [
  [{ path: '/data/r.json', file: 'r.json' }],
  [{ path: '/data/r.json', file: 'r.json', cache: 'public' }],
  [],
  'x',
  [5],
  [{ path: '/data/r.json', file: 'r.json', extra: 1 }],
  [{ path: 'data/r.json', file: 'r.json' }],
  [{ path: '/', file: 'r.json' }],
  [{ path: '/a/../b', file: 'r.json' }],
  [{ path: '/a\\b', file: 'r.json' }],
  [{ path: '/a', file: 'r.json' }, { path: '/a', file: 'q.json' }],
  [{ path: '/a', file: '/r.json' }],
  [{ path: '/a', file: 'r.js' }],
  [{ path: '/a', file: 'r.json', cache: 'never' }],
]);

add('i18n', 'i18n', [
  { en: 'i/en.json', 'zh-TW': 'i/tw.json' },
  { EN: 'i/en.json' },
  { zh: 'i/zh.json' },
  { en: '/i/en.json' },
  { en: 'i/en.txt' },
  {},
  'x',
  { en: 'i/en.json', extra: 5 },
]);

add('notices', 'notices', [
  { announcement: 'notice/a.json' },
  { credits: 'notice/c.json' },
  { announcement: 'notice/a.json', credits: 'notice/c.json' },
  {},
  { extra: 'x.json' },
  { announcement: '/a.json' },
  { announcement: 'a.txt' },
  { announcement: '.json' },
  'x',
]);

add('deps', 'dependencies', [
  [{ id: 'a' }],
  [{ id: 'a', range: '>=1.0.0' }, { id: 'b' }],
  [{ id: 'a' }, { id: 'a' }],
  [{ id: 'a', range: '>=1' }, { id: 'a', range: '<2' }],
  [{ id: '../x' }],
  [{ id: 'a', range: 'nope' }],
  'x',
  [5],
  [{ id: 'a', extra: 1 }],
  [{ id: 'b' }, { id: 'a' }],
]);

add('conflicts', 'conflicts', [
  [{ id: 'b' }],
  [{ id: 'b', range: '<2.0.0' }],
  [{ id: 'b' }, { id: 'b', range: '<2' }],
  [{ id: 'bad id' }],
]);

// 第一方形态名的真实样本（用于 FORMS_FIRST_PARTY_OVERLAP）
let official = null;
{
  const probe = [];
  for (const table of ['chars', 'enemies', 'tokens']) {
    probe.push(table);
  }
  const ids = ['char_002_amiya', 'char_003_kalts', 'enemy_1000_gilded', 'token_10000_silent_healrb'];
  for (const id of ids) {
    const names = FN.firstPartyFormNames(id);
    if (names && names.size) { official = { id, kind: [...names][0] }; break; }
  }
}
if (!official) official = { id: 'char_002_amiya', kind: 'default' };

add('matchKinds', 'matchKinds', [
  [{ id: 'duel' }],
  [{ id: 'duel', seats: { min: 1, max: 12 }, label: 'Duel' }],
  [],
  'x',
  [{ id: 'duel', extra: 1 }],
  [{ id: 'Bad' }],
  [{ id: 'duel' }, { id: 'duel' }],
  [{ id: 'duel', seats: { min: 0, max: 5 } }],
  [{ id: 'duel', seats: { min: 5, max: 1 } }],
  [{ id: 'duel', seats: { min: 1.5, max: 5 } }],
  [{ id: 'duel', seats: { lo: 1 } }],
  [{ id: 'duel', label: '' }],
  [{ id: 'duel', label: 'x'.repeat(61) }],
  Array.from({ length: 5 }, (_, i) => ({ id: `k${i}` })),
], { combat: true, server: { modules: [{ id: 'm', entry: 's/m.mjs', uses: ['matchClass'] }] } });

const FORM = { id: 'c1', slot: 'root.overlays', module: 'ui/p.js' };
add('forms', 'forms', [
  { chars: { my_spine: { shift: { roles: { idle: 'Idle' } } } } },
  { chars: { my_spine: { shift: { change: 'Change', end: null, roles: { attack: { begin: 'a', loop: 'b', end: 'c' } } } } } },
  {},
  'x',
  { nope: {} },
  { chars: 'x' },
  { chars: { 'bad id': {} } },
  { chars: { sp: 'x' } },
  { chars: { sp: { '1bad': { roles: { idle: 'x' } } } } },
  { chars: { sp: { ok: { roles: { idle: 'x' }, extra: 1 } } } },
  { chars: { sp: { ok: { change: 5, roles: { idle: 'x' } } } } },
  { chars: { sp: { ok: { next: '1bad', roles: { idle: 'x' } } } } },
  { chars: { sp: { ok: {} } } },
  { chars: { sp: { ok: { roles: { nope: 'x' } } } } },
  { chars: { [official.id]: { [official.kind]: { roles: { idle: 'x' } } } } },
]);

add('fx', 'fx', [
  { silentPhases: ['b', 'a'] },
  { silentPhases: [] },
  { manifest: 'fx/m.json' },
  { silentPhases: ['a'], manifest: 'fx/m.json' },
  {},
  'x',
  { extra: 1 },
  { silentPhases: 'x' },
  { silentPhases: [5] },
  { silentPhases: ['a', 'a'] },
  { manifest: 5 },
  { manifest: '/fx/m.json' },
  { manifest: 'fx/m.txt' },
]);

const CHARS_OK = { avatar: 'a/av.png', spine: { front: { skel: 'a/f.skel', atlas: 'a/f.atlas' } } };
add('art', 'art', [
  { chars: { c1: CHARS_OK } },
  { enemies: { e1: { icon: 'i/e.png', spine: { skel: 'e.skel', atlas: 'e.atlas', textures: ['t.png'], pma: true, anims: { a: 1 }, events: ['x'] } } } },
  { tokens: { t1: { avatar: 't/a.png', owner: 'o', spineVariant: 'v' } } },
  { skills: { s1: 'k/s.png' } },
  { profSub: { p1: 'p/p.png' } },
  { bonds: { b1: 'b/b.png' } },
  { bands: { d1: 'd/d.png' } },
  {
    sfxUnits: {
      u1: {
        attack: 'a.mp3', hit: 'h.mp3', skill: 's.mp3', die: 'd.mp3', born: 'b.mp3',
        skills: { '0': 'sk0.mp3' }, attacks: { '1': 'at1.mp3' }, hits: { '2': 'hi2.mp3' },
        mix: { p: 1 }, attackMix: { p: 0.5 }, hitMix: { v: 1 },
      },
    },
  },
  {},
  'x',
  { nope: {} },
  { chars: 'x' },
  { chars: { 'bad id': CHARS_OK } },
  { chars: { c1: 'x' } },
  { chars: { c1: { avatar: '/abs.png' } } },
  { chars: { c1: { unknown: 'x' } } },
  { enemies: { e1: { spineAliasOf: '' } } },
  { chars: { c1: { spine: { front: { skel: 'f.skel' } } } } },
  { chars: { c1: { spine: { middle: { skel: 'f.skel', atlas: 'f.atlas' } } } } },
  { enemies: { e1: { spine: { skel: 'e.skel', atlas: 'e.atlas', textures: [] } } } },
  { enemies: { e1: { spine: { skel: 'e.skel', atlas: 'e.atlas', pma: 'x' } } } },
  { enemies: { e1: { spine: { skel: 'e.skel', atlas: 'e.atlas', events: {} } } } },
  { sfxUnits: { u1: { skills: { S1: 'x.mp3' } } } },
  { sfxUnits: { u1: { skills: { '0': '/x.mp3' } } } },
  { sfxUnits: { u1: { skills: {} } } },
  { sfxUnits: { u1: { mix: 'x' } } },
  { skills: { s1: 5 } },
  { skills: { 'bad id': 'k.png' } },
], { license: 'CC0-1.0' }, { hasAssets: true });

add('callBudget', 'callBudget', [
  {},
  { max: 5 },
  { max: 8000 },
  { max: 8001 },
  { max: 0 },
  { max: 2.5 },
  { max: '5' },
  { max: null },
  null,
  [],
  true,
  { max: 5, extra: 1 },
]);

add('operators', 'operators', [
  { c1: { powers: ['b', 'a'], bonds: ['x'] } },
  { c1: { bonds: ['x'] } },
  { c1: { powers: 'x', bonds: [] } },
  { c1: { powers: [''], bonds: [] } },
  { c1: { powers: ['a', 'a'], bonds: [] } },
  { 'bad id': {} },
  { c1: 'x' },
  { c1: { powers: [], bonds: [], extra: 1 } },
  { 'b': {}, 'a': {} },
]);

const spec = { groups };
const outs = {};
for (const [k, v] of Object.entries(groups)) outs[k] = canon(v);
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopparsers', spec, outs, expected: groups }] }, null, 1));
console.log('wrote', OUT, 'groups', Object.keys(groups).join(','), 'outlen', canon(spec).length);
