// tools/dump-fxpops.mjs
//
// public/js/render/fx/arrivals.js 的 pop 通道（屏幕弹出）基线：横向错位、上浮 40px、出生放大 / 尾段淡出、12 个上限。
// 用法：node tools/dump-fxpops.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxpops.dump.json');

const origError = console.error;
console.error = () => {};
const AR = await import('../reference/app/public/js/render/fx/arrivals.js');
const ST = await import('../reference/app/public/js/render/style.js');
console.error = origError;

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const proto = AR.FxArrivals.prototype;

const mkText = () => ({
  text: '', visible: false, alpha: 1, tint: 0,
  scale: { x: 1, y: 1, set(x, y) { this.x = x; this.y = y; } },
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, destroy() {},
});
const mkContainer = () => ({
  alpha: 1,
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 1, y: 1, set(x, y) { this.x = x; this.y = y; } },
  addChild() {}, destroy() {},
});

function mkFx(width, height, top) {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: {
      screenSize: () => ({ width, height }),
      fieldTop: top == null ? null : () => top,
      layers: { screen: { addChild() {} } },
    },
    P: { Container: function () { return mkContainer(); }, BitmapText: function (label) { return Object.assign(mkText(), { text: label }); }, Sprite: function () { return mkText(); }, BLEND_MODES: { ADD: 1 } },
    tex: { glow: {} },
    pops: [],
  });
  return fake;
}

const frames = [];
const cases = [];
{
  const fx = mkFx(1920, 1080, null);
  for (let i = 0; i < 5; i++) proto.pop.call(fx, null, 'L' + i, i === 0 ? ST.COLORS.gold : 0xffffff, i);
  for (let f = 0; f < 30; f++) {
    proto._updatePops.call(fx, 0.05);
    frames.push({
      pops: fx.pops.map((p) => ({ t: p.t, y: p.c.position.y, a: p.c.alpha, sx: p.c.scale.x, x: p.c.position.x })),
      count: fx.pops.length,
    });
  }
  cases.push({ init: true });
}
{
  const fx = mkFx(1280, 720, 150);
  for (let i = 0; i < 15; i++) proto.pop.call(fx, null, null, 0xffffff, i);
  proto._updatePops.call(fx, 0.05);
  frames.push({ capCount: fx.pops.length, firstY0: fx.pops[0].y0 });
}

add('fxpops.update', { frames }, { width: 1920, height: 1080, width2: 1280, height2: 720, top2: 150 });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
