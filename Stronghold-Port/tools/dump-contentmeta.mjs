// tools/dump-contentmeta.mjs
//
// content 聚合入口的 registerMeta 组合基线：bonds.js（support → core → addon）→ bands.js → garrisons.js →
// items.js → choices.js，对真实 data/*.json 装配出一张完整的准备阶段注册表。
// 用法：node tools/dump-contentmeta.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/contentmeta.dump.json');
const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const DATA = {
  effects: read('effects.json'), choices: read('choices.json'), items: read('items.json'),
  bonds: read('bonds.json'), chess: read('chess.json'), enemies: read('enemies.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'), tokens: read('tokens.json'),
};

const SUPPORT = await import('../reference/app/server/sim/content/support/index.js');
SUPPORT.setGameData(DATA);
const BONDS = await import('../reference/app/server/sim/content/bonds.js');
const BANDS = await import('../reference/app/server/sim/content/bands.js');
const GARRISONS = await import('../reference/app/server/sim/content/garrisons.js');
const ITEMS = await import('../reference/app/server/sim/content/items.js');
const CHOICES = await import('../reference/app/server/sim/content/choices.js');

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

const registry = {
  globals: {}, bonds: {}, garrisons: {}, items: {}, bands: {}, choices: {},
  global(id, h) { this.globals[id] = h; }, bond(id, h) { this.bonds[id] = h; },
  garrison(id, h) { this.garrisons[id] = h; }, item(id, h) { this.items[id] = h; },
  band(id, h) { this.bands[id] = h; }, choice(id, h) { this.choices[id] = h; },
  get(key) {
    const at = key.indexOf(':');
    const kind = at > 0 ? key.slice(0, at) : null;
    const id = at > 0 ? key.slice(at + 1) : key;
    const map = { item: this.items, bond: this.bonds, garrison: this.garrisons, band: this.bands, choice: this.choices, global: this.globals }[kind];
    return map ? map[id] : undefined;
  },
};

BONDS.registerMeta(registry);
BANDS.registerMeta(registry);
GARRISONS.registerMeta(registry);
ITEMS.registerMeta(registry);
CHOICES.registerMeta(registry);

const snapMap = (m) => Object.fromEntries(Object.keys(m).sort().map((k) => [k, Object.keys(m[k]).sort()]));
add('cm.register', {
  globals: snapMap(registry.globals),
  bonds: snapMap(registry.bonds),
  garrisons: snapMap(registry.garrisons),
  items: snapMap(registry.items),
  bands: snapMap(registry.bands),
  choices: snapMap(registry.choices),
  counts: Object.fromEntries(['globals', 'bonds', 'garrisons', 'items', 'bands', 'choices']
    .map((k) => [k, Object.keys(registry[k]).length])),
}, {});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
