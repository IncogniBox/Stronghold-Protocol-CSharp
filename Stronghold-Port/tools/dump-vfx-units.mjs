// tools/dump-vfx-units.mjs
//
// public/js/render/units.js 的纯逻辑切片：常量 / FORMS / unitDir / 模型缩放 / 死亡剪辑 / 头顶高度 /
// playedClips / impostorBox / placeOnGround / groundZ / unitDepthKey。
// 用法：node tools/dump-vfx-units.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxunits.dump.json');
const U = await import('../reference/app/public/js/render/units.js');
const { MANIFOLD } = await import('../reference/app/public/js/render/manifold.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const consts = {
  DIR_STEP: U.DIR_STEP, SPINE_RETRY_MS: U.SPINE_RETRY_MS, SPINE_STUCK_MS: U.SPINE_STUCK_MS,
  START_CLIP_FALLBACK: U.START_CLIP_FALLBACK, FLY_HOVER: U.FLY_HOVER, DISPLACE_SLIDE: U.DISPLACE_SLIDE,
  SLIDE_FRICTION: U.SLIDE_FRICTION, DIE_CLIP_MAX: U.DIE_CLIP_MAX, DOWN_STATE: U.DOWN_STATE,
  DOWN_LOOK: U.DOWN_LOOK, ALIAS_TINT: U.ALIAS_TINT, EL_BAR: U.EL_BAR, HEAD_TOP_K: U.HEAD_TOP_K,
  HEAD_TILES_CAP: U.HEAD_TILES_CAP, HEAD_TILES_CAP_BOSS: U.HEAD_TILES_CAP_BOSS,
  AMMO_BAR: U.AMMO_BAR, WOLF_PIPS: U.WOLF_PIPS, STEALTH_FORMS: U.STEALTH_FORMS, IMP_BOX: U.IMP_BOX,
  ENEMY_MODEL_FACES_LEFT: U.ENEMY_MODEL_FACES_LEFT,
};

const DIR_CASES = [
  { info: { dir: 'up' } }, { info: { dir: 'Left' } }, { info: { dir: 'x' } }, { info: { facing: -1 } },
  { info: { facing: 1 } }, { info: {} }, { info: null }, { info: { dir: 'RIGHT', facing: -1 } },
];

const SCALE_CASES = [
  { rec: { modelScale: 0.16 } }, { rec: { modelScale: 0.05 } }, { rec: { modelScale: 0.051 } },
  { rec: { modelScale: 20 } }, { rec: { modelScale: 19.9 } }, { rec: { modelScale: '0.5' } },
  { rec: { modelScale: null } }, { rec: {} }, { rec: null },
];
const SCALEY_CASES = [
  { rec: { modelScaleY: 1.263 } }, { rec: { modelScaleY: 0.2 } }, { rec: { modelScaleY: 0.21 } },
  { rec: { modelScaleY: 5 } }, { rec: { modelScaleY: 4.99 } }, { rec: {} }, { rec: null },
];

const DIE_CASES = [
  { entry: { animations: { Die: 2, die: 3 }, anims: { die: 'die' } } },
  { entry: { animations: { Die: 2 } } },
  { entry: { animations: { Die: 0 } } },
  { entry: { animations: {} } },
  { entry: { animations: null } },
  { entry: null },
  { entry: { animations: { Die: '1.5' } } },
];

const HEAD_CASES = [
  { o: { isEnemy: false, isBoss: false, spineShown: true, bounds: { y: 1, height: 100 }, modelK: 1, modelKY: 1 } },
  { o: { isEnemy: true, isBoss: false, spineShown: true, bounds: { y: -3.7, height: 100 }, modelK: 1, modelKY: 1 } },
  { o: { isEnemy: true, isBoss: false, spineShown: true, bounds: { y: -404.7, height: 722.6 }, modelK: 1, modelKY: 1 } },
  { o: { isEnemy: true, isBoss: true, spineShown: true, bounds: { height: 10 }, modelK: 1, modelKY: 1 } },
  { o: { isEnemy: true, isBoss: true, spineShown: false, modelK: 1, modelKY: 1 } },
  { o: { isEnemy: true, isBoss: false, spineShown: true, bounds: null, modelK: 1.263, modelKY: 1.1 } },
  { o: { isEnemy: true, isBoss: false, spineShown: false, modelK: 2, modelKY: 1 } },
  { o: { isEnemy: true, isBoss: false, spineShown: true, bounds: { y: 5, height: 900 }, modelK: 1, modelKY: 1 } },
];

const CLIP_CASES = [
  { label: 'anims-basic', anims: { idle: 'I', deploy: 'D', die: 'R', move: { begin: 'MB', loop: 'ML', end: 'ME' }, run: { loop: 'RL', begin: 'RB' }, stun: { loop: 'S' }, attack: { idle: 'AI', loop: 'AL' } } },
  { label: 'skills', anims: { idle: 'I', skills: { s1: { idle: 'SI', loop: 'SL', begin: 'SB', end: 'SE' }, s2: { loop: 'S2L' } } } },
  { label: 'ghost2', anims: { idle: 'I' }, formsKey: 'char_1023_ghost2' },
  { label: 'mcmstr', anims: { idle: 'I' }, formsKey: 'enemy_1512_mcmstr' },
  { label: 'manifold', anims: { idle: 'I' }, formsKey: MANIFOLD },
  { label: 'vofsd', anims: {}, formsKey: 'enemy_1119_vofsd' },
  { label: 'empty' },
];

const BOX_CASES = [
  { label: 'idle-only', idle: [0, 0, 10, 10], clips: [] },
  { label: 'grow', idle: [0, 0, 10, 10], clips: [['a', [1, 1, 12, 12], false], ['b', [-5, 0, 10, 10], true]] },
  { label: 'false-rect', idle: [0, 0, 10, 10], clips: [['bad', false, false], ['big', [0, 0, 100, 100], false]] },
  { label: 'no-idle', idle: null, clips: [['l', [0, 0, 4, 4], false], ['m', [2, 2, 6, 6], true]] },
  { label: 'none', idle: null, clips: [] },
  { label: 'sort-tie', idle: [0, 0, 2, 2], clips: [['b', [0, 0, 3, 3], false], ['a', [0, 0, 3, 3], false]] },
  { label: 'bad-idle', idle: [0, 0], clips: [['a', [0, 0, 2, 2], false]] },
];

const GROUND_CASES = [
  { y: 2.4, z: 0.3 }, { y: 2.4, z: 0.12 }, { y: 1.6, z: 0.2 }, { y: 0.2, z: 0.5 },
];

const outs = {
  consts,
  forms: U.FORMS,
  dirs: DIR_CASES.map((c) => U.unitDir(c.info)),
  scales: SCALE_CASES.map((c) => U.enemyModelScale(c.rec)),
  scaleYs: SCALEY_CASES.map((c) => U.enemyModelScaleY(c.rec)),
  dieDurs: DIE_CASES.map((c) => U.dieClipDur(c.entry)),
  heads: HEAD_CASES.map((c) => U.headTilesForUnit(c.o)),
  clips: CLIP_CASES.map((c) => {
    const m = U.playedClips(c.anims ?? {}, c.formsKey ? U.FORMS[c.formsKey] : null);
    return { label: c.label, entries: [...m.entries()] };
  }),
  boxes: BOX_CASES.map((c) => {
    const b = U.impostorBox(c.idle, c.clips ?? []);
    return { label: c.label, box: b ? { x0: b.x0, y0: b.y0, w: b.w, h: b.h, over: [...b.over] } : null };
  }),
  grounds: GROUND_CASES.map((c) => {
    const calls = [];
    const mkLayer = (id) => ({ id, addChild(o) { o.parent = id; } });
    const fallback = mkLayer('fallback');
    const ctx = {
      surfaceLayer: (row) => { calls.push(row); return row === 2 ? mkLayer('L2') : null; },
    };
    const obj = { parent: 'fallback', addChild(layer) { this.parent = layer.id; } };
    U.placeOnGround(ctx, obj, fallback, c.y, c.z);
    return { y: c.y, z: c.z, calls, parent: obj.parent, ground: U.groundZ({ heightAt: (r, col) => (r === 2 && col === 3 ? 0.4 : -1) }, 3, 2) };
  }),
  depths: [
    U.unitDepthKey({ depthOf: (x, y, z) => y * 0.5 }, 2, 4, 0),
    U.unitDepthKey({ depthOf: (x, y, z) => y * 0.5 }, 2, 4, 1),
    U.unitDepthKey({ depthOf: (x, y, z) => 0 }, 2.5, 1, 0),
  ],
};

const checks = [{
  name: 'vxunits', out: canon(outs),
  spec: {
    dir: DIR_CASES, scales: SCALE_CASES, scaleYs: SCALEY_CASES, die: DIE_CASES, head: HEAD_CASES,
    clips: CLIP_CASES, boxes: BOX_CASES, grounds: GROUND_CASES,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
