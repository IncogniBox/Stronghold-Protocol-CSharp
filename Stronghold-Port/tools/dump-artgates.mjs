// tools/dump-artgates.mjs
//
// 三处「美术到齐才算就绪」的门：ui/bossPlates.js（主美术 + 全尺寸纹章）、ui/downedPlate.js（地图）、
// ui/protocolBoot.js（开战前）。grab 源码 + 注入 Image / data / uiUrl / localAsset / holdBlob。
// 用法：node tools/dump-artgates.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { uiUrl } from '../reference/app/public/js/ui/assetUrls.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/artgates.dump.json');
const BOSS = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/bossPlates.js'), 'utf8');
const DOWNED = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/downedPlate.js'), 'utf8');
const BOOT = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/protocolBoot.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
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
const line = (src, prefix) => src.split('\n').find((l) => l.startsWith(prefix));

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

const makeBoss = (assets, hdMap) => new Function('Image', 'data', 'uiUrl', 'localAsset', [
  'let plateArt = null;',
  'let hdArt = null;',
  grabConst(BOSS, 'ART'),
  grabConst(BOSS, 'HD'),
  grab(BOSS, 'preloadHdCrests'),
  grab(BOSS, 'preloadBossPlateArt'),
  grabConst(BOSS, 'bossPlateArtReady'),
  'return { preloadBossPlateArt, bossPlateArtReady, hdReady: () => hdArt === true };',
].join('\n'))((globalThis.Image), { get: (k) => (k === 'assets' ? assets : k === 'local' ? { ok: true } : null) },
  uiUrl, (dir, n) => (hdMap && n in hdMap ? hdMap[n] : null));

const makeDowned = (assets) => new Function('Image', 'data', 'uiUrl', 'holdBlob', [
  'let mapArt = null;',
  grabConst(DOWNED, 'MAP'),
  // 0.4 的 downedPlate 只有一张地图（`MAP`），0.3.1 的 ART 列表随整包退场。
  grab(DOWNED, 'preloadDownedArt'),
  grabConst(DOWNED, 'downedArtReady'),
  'return { preloadDownedArt, downedArtReady };',
].join('\n'))((globalThis.Image), { get: (k) => (k === 'assets' ? assets : null) }, uiUrl, () => {});

const makeBoot = (assets) => new Function('Image', 'data', 'uiUrl', [
  'let bootArt = null;',
  'const waiting = new Set();',   // 0.4 的 onBootArt 回调表
  grabConst(BOOT, 'ART'),
  grab(BOOT, 'preloadBootArt'),
  grabConst(BOOT, 'bootArtReady'),
  'return { preloadBootArt, bootArtReady };',
].join('\n'))((globalThis.Image), { get: (k) => (k === 'assets' ? assets : null) }, uiUrl);

const BOSS_ART = new Function(grabConst(BOSS, 'ART') + '\nreturn ART;')();
const BOOT_ART = new Function(grabConst(BOOT, 'ART') + '\nreturn ART;')();
const MAP_KEY = new Function(grabConst(DOWNED, 'MAP') + '\nreturn MAP;')();
const HD = new Function(grabConst(BOSS, 'HD') + '\nreturn HD;')();

const FULL = (keys) => ({ ui: Object.fromEntries(keys.map((k, i) => [k, `/u/${i}.png`])) });
const MISSING = (keys) => { const a = FULL(keys); delete a.ui[keys[keys.length - 1]]; return a; };
const BOSS_FULL = FULL(BOSS_ART);
const BOSS_MISSING = MISSING(BOSS_ART);
const BOOT_FULL = FULL(BOOT_ART);
const BOOT_MISSING = MISSING(BOOT_ART);
const DOWNED_FULL = FULL([MAP_KEY]);
const DOWNED_NONE = { ui: {} };
const HD_FULL = Object.fromEntries([HD.leader, HD.core].map((n, i) => [n, `/h/${i}.png`]));
const HD_MISSING = Object.fromEntries([[HD.leader, '/h/0.png']]);

const L = (n, ev) => Array.from({ length: n }, () => ev);
const PASSES = [
  { hasImage: true, events: L(7, 'load') },
  { hasImage: true, events: [...L(6, 'load'), 'error', 'load'] },
  { hasImage: true, events: [] },
  { hasImage: false, events: [] },
];

const runGate = (make, preload, ready, assets, passes, extra) => {
  const out = [];
  for (const p of passes) {
    globalThis.Image = p.hasImage ? FakeImage : undefined;
    pending = [];
    const api = make(assets, extra);
    preload(api, p);
    out.push(ready(api));
    for (const ev of p.events) {
      const img = pending.shift();
      if (!img) break;
      if (ev === 'load') { if (typeof img.onload === 'function') img.onload(); }
      else if (typeof img.onerror === 'function') img.onerror();
      out.push(ready(api));
    }
  }
  return out;
};

const BOSS_PASSES = PASSES;
const DOWNED_PASSES = [
  { hasImage: true, events: ['load'] },
  { hasImage: true, events: ['error'] },
  { hasImage: true, events: [] },
  { hasImage: false, events: [] },
];
const BOOT_PASSES = [
  { hasImage: true, events: L(8, 'load') },
  { hasImage: true, events: [...L(5, 'load'), 'error', 'load', 'load'] },
  { hasImage: true, events: [] },
  { hasImage: false, events: [] },
];

const bossOut = BOSS_PASSES.map((p) => runGate(makeBoss, (api) => api.preloadBossPlateArt(), (api) => api.bossPlateArtReady(),
  BOSS_FULL, [p], null));
const bossMissing = runGate(makeBoss, (api) => api.preloadBossPlateArt(), (api) => api.bossPlateArtReady(), BOSS_MISSING, PASSES, null);

// HD 纹章：bossPlateArtReady() 每次都会顺手试一次（本地清单在时）
const hdOut = [];
{
  globalThis.Image = FakeImage;
  const api = makeBoss(BOSS_FULL, HD_FULL);
  pending = [];
  const seq = [api.bossPlateArtReady()];
  api.bossPlateArtReady();
  for (const ev of ['load', 'load']) {
    const img = pending.shift();
    if (img) { if (ev === 'load') img.onload(); else img.onerror(); }
    seq.push(api.hdReady());
  }
  hdOut.push(seq);
}
{
  globalThis.Image = FakeImage;
  const api = makeBoss(BOSS_FULL, HD_MISSING);
  pending = [];
  const seq = [api.bossPlateArtReady()];
  seq.push(api.hdReady());
  hdOut.push(seq);
}

const downedOut = DOWNED_PASSES.map((p) => runGate(makeDowned, (api) => api.preloadDownedArt(), (api) => api.downedArtReady(),
  DOWNED_FULL, [p], null));
const downedMissing = runGate(makeDowned, (api) => api.preloadDownedArt(), (api) => api.downedArtReady(), DOWNED_NONE, [DOWNED_PASSES[2]], null);

const bootOut = BOOT_PASSES.map((p) => {
  globalThis.Image = p.hasImage ? FakeImage : undefined;
  pending = [];
  const api = makeBoot(BOOT_FULL);
  const out = [];
  api.preloadBootArt();
  out.push(api.bootArtReady());
  for (const ev of p.events) {
    const img = pending.shift();
    if (!img) break;
    if (ev === 'load') { if (typeof img.onload === 'function') img.onload(); }
    else if (typeof img.onerror === 'function') img.onerror();
    out.push(api.bootArtReady());
  }
  return out;
});
const bootMissing = (() => {
  const api = makeBoot(BOOT_MISSING);
  globalThis.Image = FakeImage;
  pending = [];
  api.preloadBootArt();
  return [api.bootArtReady()];
})();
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

const OUTS = {
  bossArt: BOSS_ART, bootArt: BOOT_ART, mapKey: MAP_KEY, hdCrests: HD,
  boss: bossOut, bossMissing, hd: hdOut, downed: downedOut, downedMissing, boot: bootOut, bootMissing,
};

const checks = [{
  name: 'artgates',
  spec: {
    bossAssets: BOSS_FULL, bossMissingAssets: BOSS_MISSING,
    bootAssets: BOOT_FULL, bootMissingAssets: BOOT_MISSING,
    downedAssets: DOWNED_FULL, downedNoneAssets: DOWNED_NONE,
    hdFull: HD_FULL, hdMissing: HD_MISSING,
    bossPasses: BOSS_PASSES, downedPasses: DOWNED_PASSES, bootPasses: BOOT_PASSES,
  },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
