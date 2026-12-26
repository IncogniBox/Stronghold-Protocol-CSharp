// tools/dump-ui-skins.mjs
//
// public/js/ui/skins.js 的纯逻辑对拍（外观目录 / 可穿判定 / 存档选择）。
// 用法：node --experimental-loader ./tools/observe-stub-loader.mjs tools/dump-ui-skins.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { data } from './stub-data.mjs';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiskins.dump.json');
const S = await import('../reference/app/public/js/ui/skins.js');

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

const M = {
  chars: {
    c1: {
      illust: 'i1.png', portrait: 'p1.png', avatar: 'a1.png',
      skins: {
        sk_full: { name: '全套', group: 'g1', avatar: 'sa.png', portrait: 'sp.png', illust: 'si.png', spine: { front: { skel: 'x.skel' } } },
        sk_art: { illust: 'si2.png' },
        sk_model: { spine: { front: { skel: 'm.skel' } }, name: '' },
        sk_portrait: { portrait: 'sp2.png', spine: { front: { skel: 'x' } } },
        sk_bad: 'x',
        '': {},
        sk_empty: {},
        sk_num: { name: 5, group: 7, avatar: 'sna.png' },
      },
    },
    c2: { illust: 'i2.png', portrait: 'p2.png', avatar: 'a2.png' },
    c3: { avatar: 'a3.png' },
    c4: 'not an object',
    c5: 5,
    c6: null,
  },
};
const M_NO_SKIN = { chars: { c2: { avatar: 'a2.png' } } };
data.assets = M;

const withAssets = (m, fn) => { data.assets = m; try { return fn(); } finally { data.assets = M; } };

const MODELS = [
  { spine: { front: { skel: 'x' } } }, { illust: 'x' }, { spine: { front: {} } }, { spine: { front: { skel: 5 } } },
  { spine: {} }, {}, null, 'x', { spine: { front: { skel: 'x' } }, extra: 1 },
];
const STORED = [
  null, {}, [], 'x', { c1: 's1', c2: '' }, { c1: '' }, { c1: 5 }, { '': 's' }, { c1: 's1', c2: 's2', c3: null },
  Object.fromEntries(Array.from({ length: 300 }, (_, i) => ['c' + i, 's' + i])),
];
const CHARS = ['c1', 'c2', 'c3', 'c4', 'c5', 'c6', '', null, 'nope'];

const outs = {
  pref: S.SKINS_PREF, key: S.SKINS_KEY, syncKey: S.SKINS_SYNC_KEY,
  limits: { entries: 256, idLen: 64, charIdLen: 64 },
  skinHasModel: MODELS.map((s) => S.skinHasModel(s)),
  parseStored: STORED.map((s) => S.parseStoredSkins(s)),
  available: CHARS.map((c) => S.availableSkins(c)),
  availableNoSkin: CHARS.slice(0, 2).map((c) => withAssets(M_NO_SKIN, () => S.availableSkins(c))),
  availableNull: withAssets(null, () => S.availableSkins('c1')),
  availableNoChars: withAssets({}, () => S.availableSkins('c1')),
  any: [S.hasAnySkinChoices(), withAssets(M_NO_SKIN, () => S.hasAnySkinChoices()),
    withAssets({}, () => S.hasAnySkinChoices()), withAssets(null, () => S.hasAnySkinChoices())],
  has: ['c1', 'c2', 'c3', 'c4', null].map((c) => S.hasSkinChoices(c)),
  chosen: [
    S.chosenSkin('c1', { c1: 'sk_full' }), S.chosenSkin('c1', { c1: 'sk_art' }), S.chosenSkin('c1', { c1: 'nope' }),
    S.chosenSkin('c1', null), S.chosenSkin('c2', { c2: 'x' }), S.chosenSkin(null, { c1: 'sk_full' }),
    S.chosenSkin('c1', { c1: 5 }), S.chosenSkin('c1', { c1: 'sk_model' }),
  ],
};

const checks = [{
  name: 'skins', out: canon(outs),
  spec: { m: M, mNoSkin: M_NO_SKIN, models: MODELS, stored: STORED, chars: CHARS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
