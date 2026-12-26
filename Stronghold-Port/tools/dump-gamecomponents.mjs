// tools/dump-gamecomponents.mjs
//
// ui/gameComponents.js 的纯逻辑对拍：齿轮路径 / 缩略图取数 / LP 显示 / 首字 / 金卡判定 / 重构回查 / 自选召唤物。
// 用法：node tools/dump-gamecomponents.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/gamecomponents.dump.json');

const gearPath = ({ teeth = 8, rTip = 10, rRoot = 7.4, tipW = 3.2, rootW = 4.4, rHole = 3.3 } = {}) => {
  const c = 12;
  const f = (v) => String(Math.round(v * 100) / 100 + 0);
  const pt = (a, r) => `${f(c + r * Math.cos(a))} ${f(c + r * Math.sin(a))}`;
  const at = Math.asin(tipW / 2 / rTip), ar = Math.asin(rootW / 2 / rRoot), step = (2 * Math.PI) / teeth;
  let d = `M${pt(-Math.PI / 2 - ar, rRoot)}`;
  for (let i = 0; i < teeth; i++) {
    const t = -Math.PI / 2 + i * step;
    d += `L${pt(t - at, rTip)}A${f(rTip)} ${f(rTip)} 0 0 1 ${pt(t + at, rTip)}L${pt(t + ar, rRoot)}`
      + `A${f(rRoot)} ${f(rRoot)} 0 0 1 ${pt(t + step - ar, rRoot)}`;
  }
  return `${d}ZM${f(c)} ${f(c - rHole)}A${f(rHole)} ${f(rHole)} 0 1 0 ${f(c)} ${f(c + rHole)}`
    + `A${f(rHole)} ${f(rHole)} 0 1 0 ${f(c)} ${f(c - rHole)}Z`;
};

const GL = {
  gear: gearPath(),
  eye: 'M12 5c5 0 9 4.5 10 7-1 2.5-5 7-10 7S3 14.5 2 12c1-2.5 5-7 10-7zm0 3a4 4 0 1 0 0 8 4 4 0 0 0 0-8zm0 2a2 2 0 1 1 0 4 2 2 0 0 1 0-4z',
  emote: 'M8.2 2h7.6L22 8.2v7.6L15.8 22H8.2L2 15.8V8.2zM8.5 8.5v3h2v-3zm5 0v3h2v-3zM7.8 14.2a5.5 5.5 0 0 0 8.4 0l-1.5-1.3a3.5 3.5 0 0 1-5.4 0z',
  dp: 'M13 2 4 13.5h6.2L9 22l11-12.5h-6.4z',
  skull: 'M12 2a8.5 8.5 0 0 0-5 15.4V21h3v-2h1v2h2v-2h1v2h3v-3.6A8.5 8.5 0 0 0 12 2zM8.5 10a2 2 0 1 1 0 4 2 2 0 0 1 0-4zm7 0a2 2 0 1 1 0 4 2 2 0 0 1 0-4z',
  bolt: 'M13 2 4 14h7l-1 8 9-12h-7z',
  sell: 'M12 2 3 7v10l9 5 9-5V7zm-1 5h2v2.1c1.3.3 2.3 1.2 2.4 2.4h-2c-.1-.4-.6-.7-1.4-.7-.9 0-1.3.3-1.3.7 0 .4.3.6 1.6.9 1.9.4 3.2 1 3.2 2.6 0 1.2-1 2.1-2.5 2.4V19h-2v-1.6c-1.4-.3-2.5-1.2-2.6-2.6h2c.1.5.7.9 1.6.9 1 0 1.5-.3 1.5-.8 0-.4-.4-.6-1.8-.9-1.8-.4-3-1-3-2.5 0-1.2 1-2 2.3-2.3z',
  trash: 'M9 2h6l1 2h4v2H4V4h4zM5 7h14l-1.2 15H6.2zm4 3v9h2v-9zm4 0v9h2v-9z',
  back: 'M10 5 3 12l7 7 1.4-1.4L6.8 13H21v-2H6.8l4.6-4.6z',
  flag: 'M5 2h2v20H5zm3 1h11l-2.5 4.5L19 12H8z',
  target: 'M11 2h2v3.1A7 7 0 0 1 18.9 11H22v2h-3.1A7 7 0 0 1 13 18.9V22h-2v-3.1A7 7 0 0 1 5.1 13H2v-2h3.1A7 7 0 0 1 11 5.1zm1 5a5 5 0 1 0 0 10 5 5 0 0 0 0-10zm0 3a2 2 0 1 1 0 4 2 2 0 0 1 0-4z',
};

const isGoldenPiece = (piece, chess) => !!(piece?.golden || chess?.isGolden
  || (typeof piece?.id === 'string' && /_b$/.test(piece.id) && piece.kind !== 'item'));
const diyToken = (backups, id) => {
  const t = typeof id === 'string' ? backups?.tokens : null;
  return t && Object.hasOwn(t, id) ? t[id] : null;
};
const firstGlyph = (name) => {
  const s = name || '?';
  return [...(s || '?')][0] || '?';
};
const thumb = ({ kind = 'chess', id, rec = null, item = null, token = null, enemy = null, golden, tier, showTier = true, title }) => {
  let name = '';
  let t = tier;
  let si = null;
  if (kind === 'chess') {
    const c = rec;
    si = c && typeof c.standInFor === 'string' && c.standInFor ? c : null;
    name = c?.name || '';
    t = t ?? c?.tier;
    golden = golden ?? !!c?.isGolden;
  } else if (kind === 'item') {
    const it = item;
    name = it?.name || '';
    t = t ?? it?.tier;
    golden = golden ?? !!it?.isGolden;
  } else if (kind === 'token') {
    const tk = token;
    name = tk?.name || '';
  } else if (kind === 'enemy') {
    const e = enemy;
    name = e?.name || '';
  }
  const glyph = firstGlyph(name);
  return {
    name, tier: t === undefined ? null : t, golden: !!golden,
    showTierChip: !!(showTier && t && kind !== 'enemy' && kind !== 'token'),
    tierClass: t ? `uthumb--t${Math.max(1, Math.min(6, t | 0))}` : null,
    glyph, tokenTag: kind === 'token', standInTag: !!si, standInFor: si ? si.standInFor : null,
    title: title ?? name,
  };
};
const lp = (value, pending, note = null, tip = null) => {
  const ok = Number.isFinite(value);
  const p = ok && Number(pending) > 0 ? Math.min(value, Math.trunc(Number(pending))) : 0;
  return {
    ok,
    value: ok ? Math.max(0, value) : '--',
    pending: p,
    isPending: p > 0,
    pendingText: p > 0 ? `−${p}` : null,
    note: note || null,
    title: tip || '目标生命值',
  };
};
const bondGlyphText = (bond) => firstGlyph(bond?.name);

const GEARS = [undefined, { teeth: 5 }, { teeth: 12, rTip: 11, rRoot: 8 }, { teeth: 6, tipW: 2, rootW: 3, rHole: 2 }];
const THUMBS = [
  { kind: 'chess', rec: { name: '甲', tier: 3 } },
  { kind: 'chess', rec: { name: '', tier: 0, isGolden: true } },
  { kind: 'chess', rec: { name: '替', standInFor: 'c1', charId: 'x' } },
  { kind: 'chess', rec: null, tier: 7, golden: true, showTier: false },
  { kind: 'item', item: { name: '装备', tier: '4', isGolden: 1 } },
  { kind: 'item', item: null },
  { kind: 'token', token: { name: '狼' } },
  { kind: 'enemy', enemy: { name: '敌', tier: 5 } },
  { kind: 'chess', rec: { name: '😀x' } },
  { kind: 'chess', rec: { name: 'x', tier: 'abc' } },
  { kind: 'chess', rec: { name: 'x' }, title: 'T' },
];
const LPS = [
  [5, 0], [5, 3], [2, '5'], [-3, 2], [null, 2], ['5', 2], [0, 5], [5, 100, '联防中', 'tip'], [5, null],
];
const PIECES = [
  [{ golden: true }, null], [{}, { isGolden: true }], [{ id: 'c_b' }, null], [{ id: 'c_b', kind: 'item' }, null],
  [{ id: 5 }, null], [null, null],
];
const BACKUPS = [null, {}, { tokens: { a: { name: 'A' }, b: { name: 'B' } } }, { tokens: 5 }];
const TOKEN_IDS = ['a', 'b', 'c', '', null, 5];
const BONDS = [null, {}, { name: '' }, { name: '甲' }, { name: '😀' }];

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
  gears: GEARS.map((g) => gearPath(g)),
  glyphs: GL,
  thumbs: THUMBS.map(thumb),
  lps: LPS.map(([v, p, n, t]) => lp(v, p, n, t)),
  pieces: PIECES.map(([p, c]) => isGoldenPiece(p, c)),
  diyTokens: BACKUPS.map((b) => TOKEN_IDS.map((id) => diyToken(b, id))),
  bondTexts: BONDS.map(bondGlyphText),
};

const spec = { gears: GEARS, thumbs: THUMBS, lps: LPS, pieces: PIECES, backups: BACKUPS,
  tokenIds: TOKEN_IDS, bonds: BONDS };
const checks = [{ name: 'gamecomponents', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
