// tools/dump-surface.mjs
//
// shared/plugins/surface.js 的对拍：常量 / overlayNames / recordNames / buildSurface / surfaceMarkdown /
// uncoveredSdkExports。
// 用法：node tools/dump-surface.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'surface.dump.json');
const S = await import('../reference/app/shared/plugins/surface.js');
const SDK = await import('../reference/app/shared/plugins/sdk.js');
const vocab = await import('../reference/app/server/sim/content/dsl/vocab.js');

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

const constants = {
  SURFACE_SINCE: S.SURFACE_SINCE,
  SURFACE_SINCE_NEXT: S.SURFACE_SINCE_NEXT,
  SURFACE_MARKERS: S.SURFACE_MARKERS,
  SDK_EXPORTS: S.SDK_EXPORTS,
  PLUGIN_API: S.PLUGIN_API,
  SDK_ID: SDK.SDK_ID,
  SDK_MEMBERS: SDK.SDK_MEMBERS,
};

// ---- overlayNames -------------------------------------------------------------------------------------
const customContainers = [
  { path: ['x'], record: 'image' },
  { path: ['y'], record: { fields: { a: 'image', b: { each: 'audio', key: /./ } } } },
  { path: ['z'], record: { each: 'spine', key: /./ }, keys: ['k1', 'k2'] },
  { path: ['w'], record: { fields: { deep: { fields: { s: 'spine' } } } } },
  { path: ['v'], record: { fields: { e: { each: 'text', key: /./ } } }, keys: ['a'] },
];
const overlayCases = [
  { name: 'default', containers: null, out: canon(S.overlayNames()) },
  { name: 'custom', containers: customContainers, out: canon(S.overlayNames(customContainers)) },
];

// ---- recordNames --------------------------------------------------------------------------------------
const recordCases = [
  { name: 'default', schema: null, out: canon(S.recordNames()) },
  { name: 'empty', schema: {}, out: canon(S.recordNames({})) },
  { name: 'operator only', schema: { anyOf: [{ properties: { a: 1, b: 2 } }] }, out: canon(S.recordNames({ anyOf: [{ properties: { a: 1, b: 2 } }] })) },
  { name: 'generic only', schema: { anyOf: [null, { properties: { c: 1 } }] }, out: canon(S.recordNames({ anyOf: [null, { properties: { c: 1 } }] })) },
  { name: 'weird', schema: { anyOf: [5, { properties: 7 }] }, out: canon(S.recordNames({ anyOf: [5, { properties: 7 }] })) },
];

// ---- buildSurface -------------------------------------------------------------------------------------
const dsl = {
  TRIGGERS: vocab.TRIGGERS, CONDITIONS: vocab.CONDITIONS, ACTIONS: vocab.ACTIONS, TARGETS: vocab.TARGETS,
  META_TRIGGERS: vocab.META_TRIGGERS, META_ACTIONS: vocab.META_ACTIONS, VALUE_OPS: vocab.VALUE_OPS,
  SKILL_KINDS: vocab.SKILL_KINDS, STAT_NAMES: vocab.STAT_NAMES,
};
const routes = ['POST /studio/api/console/options', 'POST /studio/api/console/build', 'GET /studio/api/health'];
const surfaceCases = [
  { name: 'default', dsl: null, routes: null, out: canon(S.buildSurface()) },
  { name: 'dsl', dsl, routes: null, out: canon(S.buildSurface({ dsl })) },
  { name: 'routes', dsl: null, routes, out: canon(S.buildSurface({ studioRoutes: routes })) },
  { name: 'both', dsl, routes, out: canon(S.buildSurface({ dsl, studioRoutes: routes })) },
];

// ---- surfaceMarkdown ----------------------------------------------------------------------------------
const markdownCases = [
  { name: 'default', rows: null, out: S.surfaceMarkdown(S.buildSurface()) },
  {
    name: 'custom',
    rows: [
      { name: 'a.b', group: 'x', stability: 'stable', since: '0.3.0', anchor: 'a.js#A' },
      { name: 'c', group: 'y', stability: 'experimental', since: '0.3.1', anchor: 'b.js#B' },
    ],
    out: S.surfaceMarkdown([
      { name: 'a.b', group: 'x', stability: 'stable', since: '0.3.0', anchor: 'a.js#A' },
      { name: 'c', group: 'y', stability: 'experimental', since: '0.3.1', anchor: 'b.js#B' },
    ]),
  },
  { name: 'empty', rows: [], out: S.surfaceMarkdown([]) },
];

// ---- uncoveredSdkExports ------------------------------------------------------------------------------
const fakeNs = { kit: 1, math: 1, dir: 1, targeting: 1, constants: 1, createSDK: 1, extra: 1, zz: 1 };
const uncoveredCases = [
  { name: 'default rows', ns: fakeNs, rows: null, out: canon(S.uncoveredSdkExports(fakeNs, S.buildSurface())) },
  { name: 'custom rows', ns: { a: 1, b: 1, c: 1 }, rows: [{ anchor: 'shared/plugins/sdk.js#a' }, { anchor: 'x' }], out: canon(S.uncoveredSdkExports({ a: 1, b: 1, c: 1 }, [{ anchor: 'shared/plugins/sdk.js#a' }, { anchor: 'x' }])) },
  { name: 'no rows', ns: { b: 1, a: 1 }, rows: [], out: canon(S.uncoveredSdkExports({ b: 1, a: 1 }, [])) },
];

const spec = { constants, overlayCases, recordCases, surfaceCases, markdownCases, uncoveredCases };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'surface', spec }] }, null, 1));
console.log('wrote', OUT, 'rows default', S.buildSurface().length,
  'rows both', S.buildSurface({ dsl, studioRoutes: routes }).length,
  'overlays', S.overlayNames().length);
