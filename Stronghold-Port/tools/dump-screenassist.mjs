// tools/dump-screenassist.mjs
//
// 四个屏级小助手的纯逻辑对拍：
//   * ui/rewardOverlay.js 的延后选择胶囊（offerHeader 用真模块）
//   * ui/shopUpFigure.js 的画布适配几何
//   * ui/clipboard.js 的临时域样式 / 宿主选择 / 选中核对
//   * ui/turnBanner.js + ui/turnPopup.js 的时长、贴图清单与「全部加载」三态门
// 用法：node tools/dump-screenassist.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { offerHeader } from '../reference/app/public/js/ui/gameLogic/shop.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/screenassist.dump.json');

// ---- rewardOverlay ----
const pill = (priv, minimized) => {
  const offer = priv?.shop?.rewardOffer;
  if (!offer || !Array.isArray(offer.slots) || !offer.slots.length || !minimized) return null;
  const head = offerHeader(offer);
  const showTier = Number.isInteger(offer.tier);
  return {
    icon: head.icon, pill: head.pill, showTier, tier: showTier ? offer.tier : null,
    queued: head.queued, more: head.more, showQueued: !!head.queued,
  };
};

const PRIVS = [
  null, {}, { shop: null }, { shop: {} }, { shop: { rewardOffer: null } }, { shop: { rewardOffer: {} } },
  { shop: { rewardOffer: { slots: [] } } }, { shop: { rewardOffer: { slots: null } } },
  { shop: { rewardOffer: { slots: [{}] } } },
  { shop: { rewardOffer: { slots: [{ kind: 'item' }], label: 'L', queued: 2, tier: 0 } } },
  { shop: { rewardOffer: { slots: [{}], queued: '2', tier: 2.5 } } },
  { shop: { rewardOffer: { slots: [{}], queued: 1, tier: 2 } } },
  { shop: { rewardOffer: { slots: [{}], source: 'merge' } } },
  { shop: { rewardOffer: { slots: [{}], source: 'event', label: 'X' } } },
];
const MINIMIZED = [true, false];

// ---- shopUpFigure ----
const BOX_W = 162, ORIGIN = { x: 123, y: 229 }, SCALE = 0.43;
const fit = (w0, h0, dpr) => {
  const r = { width: w0, height: h0 };
  const w = Math.max(1, Math.round(r.width * dpr));
  const h = Math.max(1, Math.round(r.height * dpr));
  const k = w / BOX_W;
  return { w, h, scaleX: -SCALE * k, scaleY: SCALE * k, x: ORIGIN.x * k, y: ORIGIN.y * k };
};
const WIDTHS = [0, -5, 100, 162.4, 640];
const HEIGHTS = [0, 90, 100.6];
const DPRS = [0, 1, 2, 1.5];

// ---- clipboard ----
const TEMP_STYLE = 'position:fixed;left:-9999px;top:0;opacity:0;font-size:16px';
const hostIsPrev = (prevPresent, prevClosestDialog) => !!(prevPresent && prevClosestDialog);
const selectionOk = (activeIsTextarea, start, end, len) => activeIsTextarea && start === 0 && end === len;
const HOSTS = [[false, false], [false, true], [true, false], [true, true]];
const SELECTIONS = [[false, 0, 5, 5], [true, 0, 5, 5], [true, 0, 4, 5], [true, 1, 5, 5], [true, 0, 0, 0]];

// ---- turnBanner / turnPopup ----
const TURN_BANNER_MS = 1700;
const TURN_POPUP_MS = 1200;
const BANNER_KEYS = ['battleReady/bg_terrain', 'battleReady/rhodes_outline', 'settle/common_logo', 'battleReady/bg_ring', 'roundStartDialog/round_emoji_head'];
const POPUP_KEYS = ['effectChoose/bg_circle', 'effectChoose/square_1', 'effectChoose/square_2', 'effectChoose/plus', 'effectChoose/bottom'];

const runGate = (ops) => {
  const g = { state: null, left: 0 };
  const steps = [];
  const begin = (allUrls, count) => {
    if (g.state !== null) return false;
    g.state = false;
    if (!allUrls) return false;
    g.left = count;
    return true;
  };
  const onLoad = () => { g.left -= 1; if (g.left === 0) g.state = true; };
  const onError = () => { g.left = -1; };
  for (const [op, a, b] of ops) {
    let ret = null;
    if (op === 'begin') ret = begin(a, b);
    else if (op === 'load') onLoad();
    else onError();
    steps.push({ ret, state: g.state, left: g.left });
  }
  return steps;
};
const GATES = [
  [['begin', true, 5], ['load'], ['load'], ['load'], ['load'], ['load']],
  [['begin', true, 5], ['load'], ['load'], ['error'], ['load'], ['load'], ['load']],
  [['begin', false, 5], ['load']],
  [['begin', true, 5], ['begin', true, 5], ['load']],
  [['begin', true, 0]],
  [['begin', true, 1], ['load']],
  [['load'], ['begin', true, 2], ['load'], ['load']],
];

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
  pills: PRIVS.map((p) => MINIMIZED.map((m) => pill(p, m))),
  fits: WIDTHS.map((w) => HEIGHTS.map((h) => DPRS.map((d) => fit(w, h, d)))),
  style: TEMP_STYLE,
  hosts: HOSTS.map(([a, b]) => hostIsPrev(a, b)),
  selections: SELECTIONS.map(([a, s, e, l]) => selectionOk(a, s, e, l)),
  consts: { bannerMs: TURN_BANNER_MS, popupMs: TURN_POPUP_MS, bannerKeys: BANNER_KEYS, popupKeys: POPUP_KEYS },
  gates: GATES.map(runGate),
};

const spec = { privs: PRIVS, minimized: MINIMIZED, widths: WIDTHS, heights: HEIGHTS, dprs: DPRS,
  hosts: HOSTS, selections: SELECTIONS, gates: GATES };
const checks = [{ name: 'screenassist', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
