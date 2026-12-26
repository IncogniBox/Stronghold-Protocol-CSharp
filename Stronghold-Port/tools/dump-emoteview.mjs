// tools/dump-emoteview.mjs
//
// ui/emotes.js 的视图纯逻辑对拍：CSS 注入、EmoteArt 三种显示、气泡时长 / 样式 / 标签、轮盘翻页与发送门禁、
// 按键与橡皮筋拖拽、交流按钮贴图。EMOTE_CSS_HREF / clampPage / swipeStep / DRAG_SLOP_PX 由常量与已移植规则给出。
// 用法：node tools/dump-emoteview.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { t } from '../reference/app/shared/i18n.js';
import { emoteInfo, EMOTE_THEMES, EMOTE_COOLDOWN_MS } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/emoteview.dump.json');
const CSS = '/css/emotes.css';
const DRAG_SLOP_PX = 8;
const SWIPE_PX = 40;

const clampPage = (i) => Math.max(0, Math.min(EMOTE_THEMES.length - 1, Math.trunc(Number(i)) || 0));
const swipeStep = (dx, threshold = SWIPE_PX) => (dx <= -threshold ? 1 : dx >= threshold ? -1 : 0);

const ensureCss = (doc) => {
  if (!doc?.head || typeof doc.querySelector !== 'function') return { created: false, appended: null };
  if (doc.querySelector(`link[rel="stylesheet"][href$="${CSS}"]`)) return { created: false, appended: null };
  const link = { rel: '', href: '' };
  link.rel = 'stylesheet'; link.href = CSS; doc.head.appendChild(link);
  return { created: true, appended: [link.rel, link.href] };
};
const artDisplay = (src, id, pending) => (src ? 'image'
  : (emoteInfo(id) && pending) ? 'pending' : 'glyph');
const bubbleLife = (ttl) => Math.max(300, Number(ttl) || 3000);
const bubbleStyle = (life, age, bg) => [`--ebubble-ttl:${life}ms`, age && `--ebubble-age:${Math.round(age)}ms`,
  bg && `--ebubble-bg:url("${bg}")`].filter(Boolean).join(';');
const bubbleA11y = (id) => {
  const e = emoteInfo(id);
  return { label: e ? t(e.label) : t('表情'), dataEmote: e ? e.id : '' };
};
const goPage = (cur, to) => {
  const next = clampPage(to);
  if (next === cur) return { changed: false, dir: 0, page: cur };
  return { changed: true, dir: next > cur ? 1 : -1, page: next };
};
const sendGate = (swallow, cooling, disabled, cooldownLeft, hasEmote) => {
  if (swallow) return { swallow: true, send: false };
  if (!hasEmote || cooling || disabled || cooldownLeft > 0) return { swallow: false, send: false };
  return { swallow: false, send: true };
};
const wheelKey = (key, mods, inInput, page) => {
  if (mods.ctrl || mods.meta || mods.alt || inInput) return { handled: false, changed: false, page: null };
  if (key === 'ArrowLeft' || key === 'ArrowRight') {
    const go = goPage(page, page + (key === 'ArrowRight' ? 1 : -1));
    return { handled: true, changed: go.changed, page: go.page };
  }
  return { handled: false, changed: false, page: null };
};
const dragDx = (off, page) => ((off > 0 && page === 0) || (off < 0 && page === EMOTE_THEMES.length - 1) ? off / 3 : off);
const dragMoved = (off) => Math.abs(off) >= DRAG_SLOP_PX;
const endDragStep = (off, cancelled) => (cancelled ? 0 : swipeStep(off));
const buttonSprite = (disabled, cooling) => (disabled || cooling ? 'emoji_btn_disable' : 'emoji_btn');

const DOCS = [
  { hasHead: true, hasQuery: true, existing: true },
  { hasHead: true, hasQuery: true, existing: false },
  { hasHead: false, hasQuery: true, existing: false },
  { hasHead: true, hasQuery: false, existing: false },
];
const ARTS = [
  ['/a.png', 'autochess_battle_happy', true],
  ['/a.png', 'nope', true],
  [null, 'autochess_battle_happy', true],
  [null, 'autochess_battle_happy', false],
  [null, 'nope', false],
  ['', 'autochess_battle_happy', true],
];
const LIVES = [null, 0, 300, 299, 1500.5, 3000, '2500', 'x'];
const STYLES = [[3000, 0, null], [3000, 0, '/bg.png'], [1200, 450.4, ''], [3000, 1200.5, '/b.png']];
const A11Y = ['autochess_battle_happy', 'nope', null];
const GOS = [[0, 0], [0, 1], [1, 0], [5, 9], [-1, 9], [2, 2], [0, 3.9], [0, '2'], [0, null]];
const GATES = [
  [true, false, false, 0, true], [false, true, false, 0, true], [false, false, true, 0, true],
  [false, false, false, 500, true], [false, false, false, 0, true], [false, false, false, 0, false],
];
const KEYS = [
  ['ArrowRight', {}, false, 0], ['ArrowLeft', {}, false, 0], ['ArrowRight', {}, false, 5],
  ['ArrowLeft', {}, false, 9], ['a', {}, false, 0], ['ArrowRight', { ctrl: true }, false, 0],
  ['ArrowLeft', {}, true, 3],
];
const DRAGS = [[10, 0], [-10, 5], [10, 3], [-10, 3], [0, 0]];
const OFFS = [7, 8, -8, 40, -40, 39];
const SPRITES = [[false, false], [true, false], [false, true], [true, true]];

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

const outs = {
  css: DOCS.map((d) => ensureCss({
    head: d.hasHead ? { appendChild: () => {} } : null,
    querySelector: d.hasQuery ? () => (d.existing ? {} : null) : undefined,
  })),
  arts: ARTS.map(([src, id, pending]) => artDisplay(src, id, pending)),
  lives: LIVES.map(bubbleLife),
  styles: STYLES.map(([life, age, bg]) => bubbleStyle(life, age, bg)),
  a11y: A11Y.map(bubbleA11y),
  gos: GOS.map(([cur, to]) => goPage(cur, to)),
  gates: GATES.map(([sw, co, di, cd, he]) => sendGate(sw, co, di, cd, he)),
  keys: KEYS.map(([k, mods, inInput, page]) => wheelKey(k, mods, inInput, page)),
  drags: DRAGS.map(([off, page]) => dragDx(off, page)),
  moved: OFFS.map(dragMoved),
  ends: OFFS.map((off) => endDragStep(off, false)).concat(OFFS.map((off) => endDragStep(off, true))),
  sprites: SPRITES.map(([d, c]) => buttonSprite(d, c)),
};

const checks = [{
  name: 'emoteview',
  spec: { css: DOCS, arts: ARTS, lives: LIVES, styles: STYLES, a11y: A11Y, gos: GOS, gates: GATES,
    keys: KEYS, drags: DRAGS, offs: OFFS, sprites: SPRITES, cooldownMs: EMOTE_COOLDOWN_MS },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
