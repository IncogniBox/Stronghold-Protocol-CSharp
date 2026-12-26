// tools/dump-workshopart.mjs
//
// shared/workshop.js 的 `workshopArtIndex`（外观素材索引与两个形状转换）。
// 用法：node tools/dump-workshopart.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopart.dump.json');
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
const jsonSafe = (v) => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));

const PACKS = [
  {
    id: 'b',
    art: {
      chars: {
        c1: {
          avatar: 'a/av.png',
          portrait: 'a/p #.png',
          spine: {
            front: { skel: 'f.skel', atlas: 'f.atlas', textures: ['t1.png', 't2 2.png'], anims: { idle: 1 }, pma: true, events: ['OnAttack'] },
            back: { skel: 'b.skel', atlas: 'b.atlas' },
          },
          extra: 'dropped',
        },
      },
      enemies: { e1: { icon: 'i/e.png', spineAliasOf: 'x', spine: { skel: 'e.skel', atlas: 'e.atlas' }, extra: 'drop' } },
      tokens: {
        t1: { avatar: 't/a.png', portrait: 't/p.png', owner: 'o', spineVariant: 'v', spine: { skel: 't.skel', atlas: 't.atlas' } },
      },
      skills: { s1: 'k/s1.png', s2: '' },
      profSub: { p1: 'p/p1.png' },
      bonds: { b1: 'b/b1.png' },
      bands: { d1: 'd/d1.png' },
      sfxUnits: {
        u1: {
          attack: 'au/a.mp3',
          skill: 'au/s.mp3',
          skills: { '0': 'au/sk0.mp3', '2': 'au/sk2.mp3' },
          attacks: { '1': 'au/at1.mp3' },
          mix: { p: 1 },
          attackMix: { p: 0.5, v: 2 },
          extra: 'drop',
        },
      },
    },
  },
  {
    id: 'a',
    art: {
      chars: { c1: { avatar: 'dup.png' }, c2: { avatar: 'c2.png' } },
      enemies: { e1: { icon: 'dup.png' } },
      unknown: { x: { a: 'b' } },
    },
  },
  { id: 'c', art: 'nope' },
  { id: 'd', art: { chars: { c3: 'not-an-object' }, skills: { s1: 5, s3: 'ok.png' } } },
];

const cases = [
  { packs: PACKS, opts: {}, out: W.workshopArtIndex(jsonSafe(PACKS)) },
  { packs: PACKS, opts: { prefix: '/y/' }, out: W.workshopArtIndex(jsonSafe(PACKS), { prefix: '/y/' }) },
  { packs: null, opts: {}, out: W.workshopArtIndex(null) },
  { packs: [], opts: {}, out: W.workshopArtIndex([]) },
].map((c) => ({ packs: jsonSafe(c.packs), opts: c.opts, out: c.out }));

const spec = { cases };
const outs = { cases: canon(cases) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopart', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
