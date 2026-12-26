// tools/dump-skinpicker.mjs
//
// ui/skinPicker.js 的纯判定对拍：全局可见门 / 每行瓦片的 art 与 face / 预览取图 / 选中态与点击动作。
// skins.js 的目录与选择用真模块（observe-stub-loader 提供 data / store 替身）；组件表达式按源码抄出。
// 用法：node --experimental-loader ./tools/observe-stub-loader.mjs tools/dump-skinpicker.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { data } from './stub-data.mjs';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/skinpicker.dump.json');
const S = await import('../reference/app/public/js/ui/skins.js');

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
const M_ART_ONLY = { chars: { c1: { portrait: 'p1.png', skins: { a: { portrait: 'pa.png' } } } } };
const M_NO_SKIN = { chars: { c2: { avatar: 'a2.png' } } };
data.assets = M;

const withAssets = (m, fn) => { data.assets = m; try { return fn(); } finally { data.assets = M; } };

const section = (m, charId, stored, ready, preview) => withAssets(m, () => {
  const id = typeof charId === 'string' && charId ? charId : null;
  if (!id || !ready) return null;
  if (!S.hasAnySkinChoices()) return null;
  const rows = S.availableSkins(id).filter((x) => x.own || x.playable);
  if (!rows.length) return null;
  const chosen = S.chosenSkin(id, stored);
  const shown = rows.map((row) => ({ ...row, art: row.portrait || row.avatar || null, face: row.avatar || null }));
  const previewRow = preview ? rows.find((x) => !x.own && x.id === preview) || null : null;
  const previewArt = previewRow ? (previewRow.illust || previewRow.portrait || previewRow.avatar) : null;
  return { rows: shown, chosen, count: shown.length - 1, previewOpen: !!previewRow, previewId: previewRow ? previewRow.id : null, previewArt };
});

const tiles = (m, charId, chosen) => withAssets(m, () => {
  const rows = S.availableSkins(charId).filter((x) => x.own || x.playable);
  return rows.map((row) => {
    const tileChosen = row.own ? !chosen : chosen === row.id;
    const action = tileChosen && !row.own ? 'preview' : row.own ? 'clear' : 'pick';
    return { id: row.id, own: row.own, tileChosen, action };
  });
});

const MANIFESTS = [M, M_ART_ONLY, M_NO_SKIN, {}, null];
const CHARS = ['c1', 'c2', 'c4', 'nope'];
const READY = [true, false];
const STORED = [null, { c1: 'sk_full' }, { c1: 'sk_model' }];
const PREVIEWS = [null, 'sk_full', 'sk_model', 'sk_art', 'nope', ''];
const CHOSEN = [null, 'sk_full', 'sk_model', 'nope'];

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

const sections = [];
for (let mi = 0; mi < MANIFESTS.length; mi++) {
  for (const charId of CHARS) for (const ready of READY) for (const stored of STORED) {
    sections.push(section(MANIFESTS[mi], charId, stored, ready, null));
  }
}
const previews = PREVIEWS.map((p) => section(M, 'c1', {}, true, p));
const tileRows = CHOSEN.map((c) => tiles(M, 'c1', c));

const spec = { manifests: MANIFESTS, chars: CHARS, ready: READY,
  stored: STORED, previews: PREVIEWS, chosen: CHOSEN };
const out = { sections, previews, tiles: tileRows };

const checks = [{ name: 'skinpicker', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
