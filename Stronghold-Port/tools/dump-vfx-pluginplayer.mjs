// tools/dump-vfx-pluginplayer.mjs
//
// public/js/render/vfx/pluginPlayer.js：假 Pixi / 官方 spawn / 资源跑 ops，记录精灵与句柄调用。
// 用法：node tools/dump-vfx-pluginplayer.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxpluginplayer.dump.json');

const M = await import('../reference/app/public/js/render/vfx/pluginPlayer.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];

const FX = {
  myfx: {
    owners: ['myfx'],
    config: {
      flipbooks: {
        fb_hit: { image: 'fx/hit.png', frames: 2, cols: 2, fps: 5, anchor: [0.5, 0.25], blend: 'add', scale: 2 },
        fb_loop: { image: 'fx/loop.png', frames: 4, cols: 2, fps: 10, loop: true },
      },
      bind: {
        char_x_myfx_u1: {
          sk1: {
            skillStart: 'fb_hit', skillLoop: 'fb_loop', skillEnd: 'fb_hit',
            attack: 'fb_hit', hit: 'fb_hit', projectile: 'fb_hit',
          },
        },
      },
      silentPhases: ['zone'],
    },
    images: {
      'fx/hit.png': { url: 'hit-url', w: 64, h: 32 },
      'fx/loop.png': { url: 'loop-url', w: 64, h: 32 },
    },
  },
};

const RECS = {
  r1: { charId: 'char_x_myfx_u1', skills: [{ index: 0, skillId: 'sk1', skillType: 'MANUAL', duration: 5 }] },
};
const mkView = (id, extra = {}) => ({
  id, info: { id, kind: 'operator', spine: 'ua', recKey: 'r1', skillIndex: 0 }, x: 2, y: 2, z: 0, flags: 0, alive: true, ...extra,
});
const VIEWS = {
  u1: mkView('u1', { flags: 16 }),
  u1d: mkView('u1d', { flags: 0 }),
  e1: { id: 'e1', isEnemy: true, alive: true, x: 8, y: 8, info: { id: 'e1', kind: 'enemy' } },
};

const SPEC = {
  fx: FX, recs: RECS, views: VIEWS, enabled: true, speeds: { ranged: 8, melee: 10 },
  ops: [
    { op: 'refresh' },
    { op: 'binding', v: 'u1' },
    { op: 'play', key: 'plugin:myfx:fb_hit', at: { x: 2, y: 3, z: 0.5 } },
    { op: 'update', dt: 0.05 },
    { op: 'update', dt: 0.2 },
    { op: 'update', dt: 1 },
    { op: 'play', key: 'plugin:myfx:fb_loop', at: { x: 1, y: 1 }, loop: true },
    { op: 'update', dt: 0.1 },
    { op: 'update', dt: 0.3 },
    { op: 'skill', v: 'u1', on: true },
    { op: 'sync', views: ['u1'] },
    { op: 'sync', views: ['u1d'] },
    { op: 'attack', src: 'u1', tgt: 'e1', kind: 'ranged' },
    { op: 'update', dt: 0.1 },
    { op: 'update', dt: 0.3 },
    { op: 'update', dt: 0.8 },
    { op: 'hit', src: 'u1', tgt: 'e1' },
    { op: 'attack', src: 'u1', tgt: 'e1', kind: 'none' },
    { op: 'simFx', kind: 'phase', x: 0, y: 0, extra: { kind: 'zone' } },
    { op: 'simFx', kind: 'plugin', x: 1, y: 2, extra: { skill: 'plugin:myfx:fb_hit', dur: 2 } },
    { op: 'simFx', kind: 'phase', x: 0, y: 0, extra: { kind: 'other' } },
    { op: 'simFx', kind: 'other', x: 0, y: 0, extra: {} },
    { op: 'play', key: 'missing', at: { x: 0, y: 0 } },
    { op: 'setEnabled', value: false },
    { op: 'update', dt: 0.1 },
    { op: 'setEnabled', value: true },
    { op: 'clear' },
    { op: 'clearTextures' },
    { op: 'destroy' },
  ],
};

const mkFake = (spec) => {
  let bi = 0, ti = 0, si = 0, hi = 0;
  const bases = [];
  const w = {
    calls: [], spawns: [], notes: [],
    ofx: {
      active: true,
      lib: { notePluginUnit: (u) => w.notes.push(u ?? null) },
      spawn: (key, place, o) => {
        const h = { id: 'h' + (++hi), key, pos: [...place.pos], owner: o?.owner?.info?.id ?? o?.owner?.id ?? null, loop: !!o?.loop, killed: 0, places: [] };
        h.kill = () => { h.killed++; };
        h.place = (p) => { h.places.push([...p.pos]); };
        w.spawns.push(h);
        return h;
      },
    },
  };
  const P = {
    BaseTexture: {
      from: (url) => {
        const b = { id: 'base' + (++bi), url, valid: true, destroyed: false };
        b.destroy = () => { b.destroyed = true; w.calls.push({ op: 'destroyBase', base: b.id, url }); };
        bases.push(b);
        return b;
      },
    },
    Texture: class {
      constructor(base) {
        this.id = 'tex' + (++ti);
        this.baseTexture = base;
        this.destroyed = false;
        this._frame = null;
        Object.defineProperty(this, 'frame', {
          get: () => this._frame,
          set: (v) => { this._frame = v; w.calls.push({ op: 'frame', tex: this.id, x: v.x, y: v.y, w: v.w, h: v.h }); },
        });
      }
      destroy() { this.destroyed = true; w.calls.push({ op: 'destroyTexture', tex: this.id }); }
    },
    Sprite: class {
      constructor(texture) {
        this.id = 'spr' + (++si);
        this.texture = texture;
        this._anchor = null;
        this.anchor = { set: (x, y) => { this._anchor = [x, y]; w.calls.push({ op: 'anchor', sprite: this.id, x, y }); } };
        this._visible = true;
        Object.defineProperty(this, 'visible', {
          get: () => this._visible,
          set: (v) => { this._visible = v; w.calls.push({ op: 'visible', sprite: this.id, value: v }); },
        });
        this.blendMode = 0;
        this.position = { set: (x, y) => w.calls.push({ op: 'pos', sprite: this.id, x, y }) };
        this._w = 0; this._h = 0;
        Object.defineProperty(this, 'width', { get: () => this._w, set: (v) => { this._w = v; } });
        Object.defineProperty(this, 'height', {
          get: () => this._h,
          set: (v) => { this._h = v; w.calls.push({ op: 'size', sprite: this.id, width: this._w, height: v }); },
        });
      }
      destroy() { this.destroyed = true; w.calls.push({ op: 'destroySprite', sprite: this.id }); }
    },
    BLEND_MODES: { ADD: 2, NORMAL: 0 },
    Rectangle: class { constructor(x, y, w, h) { Object.assign(this, { x, y, w, h }); } },
  };
  const layer = {
    addChild: (s) => w.calls.push({
      op: 'add', sprite: s.id, tex: s.texture.id, base: s.texture.baseTexture.id,
      blend: s.blendMode, anchor: s._anchor,
    }),
  };
  w.P = P; w.layer = layer;
  w.assets = { manifest: { fx: spec.fx } };
  w.cam = () => ({ project: (x, y, z) => ({ x: x * 2 + 1, y: y * 2 + 2, z: z * 2, s: 300 }) });
  w.spec = spec;
  return w;
};

const w = mkFake(SPEC);
const recOpts = {
  P: w.P, layer: w.layer, assets: w.assets, cam: w.cam,
  enabled: () => SPEC.enabled,
  record: (info) => spec_rec(info),
  speed: (kind) => SPEC.speeds[kind] ?? 1,
  ofx: w.ofx,
};
function spec_rec(info) { return SPEC.recs?.[info?.recKey] ?? null; }
const p = new M.PluginFxPlayer(recOpts);

const trace = [];
let cc = 0, sc = 0, nc = 0;

const entrySum = (e) => (e ? {
  key: e.key, start: e.start, end: e.end, loop: e.loop, dead: e.dead,
  sprite: e.sprite ? e.sprite.id : null, handle: e.handle ? e.handle.id : null,
  owner: e.owner?.info?.id ?? e.owner?.id ?? null, flight: e.flight ?? null,
} : null);

const rec = (op, ret, extra = {}) => {
  trace.push({
    op: op.op, ret: ret === undefined ? null : ret,
    calls: w.calls.slice(cc), spawns: w.spawns.slice(sc), notes: w.notes.slice(nc),
    live: p.live.size, loops: p.loops.size, claims: p.hitClaims.size, time: p.time,
    bases: p.textures ? p.textures.size : 0,
    ...extra,
  });
  cc = w.calls.length; sc = w.spawns.length; nc = w.notes.length;
};

for (const op of SPEC.ops) {
  let ret = null, extra = {};
  switch (op.op) {
    case 'refresh': p.refresh(); break;
    case 'binding': ret = p.binding(SPEC.views[op.v]); break;
    case 'play': ret = entrySum(p.play(op.key, op.at, { loop: !!op.loop })); break;
    case 'phase': ret = entrySum(p.phase(SPEC.views[op.v], op.phase, op.at ? SPEC.views[op.at] : undefined, op.options || {})); break;
    case 'skill': ret = p.skill(SPEC.views[op.v], op.on); break;
    case 'sync': p.sync(op.views.map((id) => SPEC.views[id])); break;
    case 'attack': ret = p.attack(SPEC.views[op.src], SPEC.views[op.tgt], op.kind); break;
    case 'hit': ret = p.hit(SPEC.views[op.src], SPEC.views[op.tgt]); break;
    case 'simFx': ret = p.simFx(op.kind, op.x, op.y, op.extra); break;
    case 'update': p.update(op.dt); break;
    case 'setEnabled': SPEC.enabled = op.value; break;
    case 'clear': p.clear(); break;
    case 'clearTextures': p.clearTextures(); break;
    case 'destroy': p.destroy(); break;
    default: throw new Error('unknown op ' + op.op);
  }
  // 把这一帧所有活动翻页精灵的 frame/visible/size 记下来（播放器直接写属性，没有回调）
  const frames = [];
  for (const e of p.live) {
    if (!e.b || !e.sprite) continue;
    frames.push({
      sprite: e.sprite.id, visible: e.sprite.visible, width: e.sprite.width, height: e.sprite.height,
      frame: e.texture?.frame ? { x: e.texture.frame.x, y: e.texture.frame.y, w: e.texture.frame.w, h: e.texture.frame.h } : null,
    });
  }
  extra.frames = frames;
  rec(op, ret, extra);
}

checks.push({ name: 'vxpp.trace', out: canon(trace), spec: SPEC });
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'trace', trace.length, 'calls', w.calls.length, 'spawns', w.spawns.length);
