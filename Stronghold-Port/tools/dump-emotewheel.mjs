// tools/dump-emotewheel.mjs
//
// public/js/ui/emotes.js 的纯助手对拍：clampPage / swipeStep / wheelDelta / wheelStep / cooldownLeft / bubbleAge /
// themeIndex / lastThemeIndex 与常量。模块顶层导入 data / 组件 / constants，用 detailpanel-stub-loader.mjs 兜住。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-emotewheel.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/emotewheel.dump.json');
const E = await import('../reference/app/public/js/ui/emotes.js');
const C = await import('../reference/app/shared/constants.js');
const { stubData } = await import('./stub-ui-detailpanel.mjs');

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

const THEME_IDS = C.EMOTE_THEMES.map((t) => t.themeId);
const CLAMP = [0, 1, 5, 5.9, -1, '3', null, 100, true];
const SWIPES = [[-50, 40], [-40, 40], [-39, 40], [40, 40], [39, 40], [0, 40], [-50, 60], [null, 40], [30, 20]];
const DELTAS = [
  { deltaX: 10, deltaY: 3 }, { deltaX: 2, deltaY: -30 }, { deltaY: 3, deltaMode: 1 },
  { deltaX: 1, deltaMode: 2 }, { deltaX: '5', deltaY: 0 }, {}, null,
];
const GESTURES = [
  [[10, 1000], [20, 1050], [40, 1100], [10, 1200], [70, 1300]],
  [[100, 1000], [100, 1100], [100, 1300]],
  [[0, 1000], [100, 1200], [100, 1210]],
  [[-100, 500], [-100, 700]],
];
const COOLS = [[1000, 1200, 500], [1000, 1600, 500], [1000, 999, 500], [null, 100, 500], [1000, null, 500]];
const BUBBLES = [[1000, 1200, 3000], [1000, 5000, 3000], [1000, 500, 3000], [null, 100, 3000], [1000, 2000, 0]];
const THEMES = [...THEME_IDS.slice(0, 3), 'nope', null, 7];
const LASTS = [undefined, 'nope', THEME_IDS[2], 7];
const lastResults = LASTS.map((v) => {
  if (v === undefined) delete stubData.prefs.emoteTheme;
  else stubData.prefs.emoteTheme = v;
  return E.lastThemeIndex();
});

const gestures = GESTURES.map((events) => {
  const acc = { x: 0, t: 0, spent: false };
  return events.map(([d, now]) => {
    const step = E.wheelStep(acc, d, now);
    return { step, x: acc.x, t: acc.t, spent: acc.spent };
  });
});

const outs = {
  css: E.EMOTE_CSS_HREF,
  wheel: [E.WHEEL_STEP_PX, E.WHEEL_GAP_MS],
  clamp: CLAMP.map((i) => E.clampPage(i)),
  swipe: SWIPES.map(([dx, th]) => E.swipeStep(dx, th)),
  delta: DELTAS.map((e) => E.wheelDelta(e)),
  gestures,
  cool: COOLS.map(([s, n, cd]) => E.cooldownLeft(s, n, cd)),
  bubble: BUBBLES.map(([at, n, ttl]) => E.bubbleAge(at, n, ttl)),
  theme: THEMES.map((id) => E.themeIndex(id)),
  last: lastResults,
};

const checks = [{
  name: 'emotewheel',
  out: canon(outs),
  spec: {
    themeIds: THEME_IDS, cooldownMs: C.EMOTE_COOLDOWN_MS, bubbleMs: C.EMOTE_BUBBLE_MS,
    clamp: CLAMP, swipes: SWIPES, deltas: DELTAS, gesturesRaw: GESTURES, cools: COOLS, bubbles: BUBBLES,
    themes: THEMES, lasts: LASTS,
  },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
