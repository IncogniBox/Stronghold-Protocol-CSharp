// tools/dump-turnprompts.mjs
//
// ui/turnBanner.js（TURN_BANNER_MS）、ui/turnPopup.js（TURN_POPUP_MS / ART / 美术就绪门）与
// ui/transitions.js（LEAVE_MS 与两个 hooks 的默认时长）的纯逻辑对拍。
// turnPopup 顶层依赖 vendor/preact、components、data，用 turnstub-loader.mjs 兜住。
// 用法：node --experimental-loader ./tools/turnstub-loader.mjs tools/dump-turnprompts.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/turnprompts.dump.json');
const UP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const TB = readFileSync(join(UP, 'public/js/ui/turnBanner.js'), 'utf8');
const TP = readFileSync(join(UP, 'public/js/ui/turnPopup.js'), 'utf8');
const STUB = await import('./stub-turn.mjs');

const grabConst = (src, name) => {
  const at = src.indexOf('const ' + name + ' =');
  if (at < 0) throw new Error('missing ' + name);
  let i = at + ('const ' + name + ' =').length, depth = 0;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return src.slice(at, i + 1);
};
const pick = (src, name) => new Function(grabConst(src, name) + '\nreturn ' + name + ';')();

const TURN_BANNER_MS = pick(TB, 'TURN_BANNER_MS');
const TURN_POPUP_MS = pick(TP, 'TURN_POPUP_MS');
const ART = pick(TP, 'ART');

const ASSETS_ALL = { ui: Object.fromEntries(ART.map((k, i) => [k, '/assets/ui/effectChoose/' + i + '.png'])) };
const ASSETS_MISSING = { ui: { ...ASSETS_ALL.ui } };
delete ASSETS_MISSING.ui['effectChoose/plus'];
const ASSETS_EMPTY = { ui: { ...ASSETS_ALL.ui, 'effectChoose/square_2': '' } };

const CASES = [
  { name: 'all', assets: ASSETS_ALL, passes: [{ hasImage: true, events: ['load', 'load', 'load', 'load', 'load'] }] },
  { name: 'partialThenNoop', assets: ASSETS_ALL, passes: [{ hasImage: true, events: ['load', 'load', 'load', 'load'] }, { hasImage: true, events: [] }] },
  { name: 'missingOne', assets: ASSETS_MISSING, passes: [{ hasImage: true, events: [] }] },
  { name: 'errorFirst', assets: ASSETS_ALL, passes: [{ hasImage: true, events: ['error', 'load', 'load', 'load', 'load'] }] },
  { name: 'noImageThenLoad', assets: ASSETS_ALL, passes: [{ hasImage: false, events: [] }, { hasImage: true, events: ['load', 'load', 'load', 'load', 'load'] }] },
  { name: 'noAssets', assets: null, passes: [{ hasImage: true, events: [] }] },
  { name: 'emptyUrl', assets: ASSETS_EMPTY, passes: [{ hasImage: true, events: [] }] },
];

let pending = [];
class FakeImage {
  constructor() {
    this.onload = null;
    this.onerror = null;
    this._src = '';
    pending.push(this);
  }
  set src(v) { this._src = v; }
  get src() { return this._src; }
}

let seq = 0;
async function runCase(c) {
  const mod = await import(pathToFileURL(join(UP, 'public/js/ui/turnPopup.js')).href + '?case=' + (seq++));
  STUB.setTables({ assets: c.assets });
  const out = [];
  for (const pass of c.passes) {
    if (pass.hasImage) globalThis.Image = FakeImage;
    else delete globalThis.Image;
    pending = [];
    mod.preloadTurnPopupArt();
    out.push(mod.turnPopupArtReady());
    for (const ev of pass.events) {
      const img = pending.shift();
      if (!img) throw new Error(c.name + ': no image for ' + ev);
      if (ev === 'load') img.onload();
      else img.onerror();
      out.push(mod.turnPopupArtReady());
    }
  }
  return out;
}

const RESULTS = [];
for (const c of CASES) RESULTS.push(await runCase(c));
delete globalThis.Image;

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

const checks = [{
  name: 'turnprompts',
  spec: {
    turnBannerMs: TURN_BANNER_MS, turnPopupMs: TURN_POPUP_MS, art: ART,
    cases: CASES,
  },
  out: canon(RESULTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(RESULTS).length);
