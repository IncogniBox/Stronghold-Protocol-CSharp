// tools/dump-ui-uiplugins.mjs
//
// public/js/ui/uiPlugins.js 的纯逻辑对拍（界面插件目录 / 开关 / 推荐）。
// 用法：node --experimental-loader ./tools/observe-stub-loader.mjs tools/dump-ui-uiplugins.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiuiplugins.dump.json');
const U = await import('../reference/app/public/js/ui/uiPlugins.js');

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

const PLUGINS = [
  null, [], 'x',
  [
    { id: 'ui-a', class: 'ui', status: 'loaded', scope: ['personal'] },
    { id: 'ui-b', class: 'ui', status: 'loaded', scope: ['room', 'personal'] },
    { id: 'ui-c', class: 'ui', status: 'loaded', scope: ['room'] },
    { id: 'ui-d', class: 'server', status: 'loaded', scope: ['personal'] },
    { id: 'ui-e', class: 'ui', status: 'disabled', scope: ['personal'] },
    { id: 'BAD', class: 'ui', status: 'loaded', scope: ['personal'] },
    null, 'x', { id: 'ui-f', class: 'ui', status: 'loaded', scope: 'personal' },
    { id: 'ui-g', class: 'ui', status: 'loaded', scope: ['personal'], extra: 1 },
  ],
];
const SET_CASES = [
  [[], 'ui-a', true], [['ui-b'], 'ui-a', true], [['ui-a', 'ui-c'], 'ui-a', false],
  [['ui-b', 'ui-c'], 'bad id', true], [['ui-b'], 'ui-b', true],
  [['p1', 'p2', 'p3', 'p4', 'p5', 'p6', 'p7', 'p8'], 'p9', true],
  [['p1', 'p2', 'p3', 'p4', 'p5', 'p6', 'p7'], 'p8', true],
  [null, 'ui-a', true], [['ui-a'], 'ui-a', false],
];
const REC_CASES = [
  [[], 'ui-a', true], [['ui-a'], 'ui-a', false], [['ui-b', 'ui-a'], 'ui-c', true],
  [['ui-a'], 'BAD', true], [[], 'ui-a', false], [null, 'ui-x', true],
];
const ROOMS = [
  null, {}, [], { uiRecommend: ['ui-a', 'bad id', 'ui-a'] },
  { content: { uiRecommend: ['ui-b', 'ui-a'] } },
  { state: { uiRecommend: ['ui-c'] } },
  { state: { content: { uiRecommend: ['ui-d', 'ui-a'] } } },
  { uiRecommend: ['ui-a'], state: { uiRecommend: ['ui-b'] }, content: { uiRecommend: ['ui-a', 'ui-c'] } },
  { uiRecommend: 'x', state: { uiRecommend: [5, 'bad id', 'ui-e'] } },
  { state: 'x', content: 'y' },
];
const VISIBLE = [
  [ROOMS[3], false, []], [ROOMS[3], true, ['ui-z', 'ui-a']], [ROOMS[3], true, ['ui-z']],
  [ROOMS[5], true, ['ui-z']], [ROOMS[6], false, ['ui-z']], [ROOMS[6], true, ['ui-z', 'ui-a']],
  [null, true, ['ui-a']], [ROOMS[1], true, ['ui-a', 'BAD']],
];

const outs = {
  pref: U.UI_PREF, recommendPref: U.UI_RECOMMEND_PREF,
  errors: { PLUGIN_SLOT: 'PLUGIN_SLOT', PLUGIN_RATE: 'PLUGIN_RATE', PLUGIN_STORAGE: 'PLUGIN_STORAGE', PLUGIN_INTENT: 'PLUGIN_INTENT', PLUGIN_SHAPE: 'PLUGIN_SHAPE', PLUGIN_LIMIT: 'PLUGIN_LIMIT' },
  maxPlugins: 8,
  entries: PLUGINS.map((p) => U.uiPluginEntries(p).map((x) => x.id)),
  set: SET_CASES.map(([ids, id, on]) => {
    U.uiPlugins.set({ ids: ids ?? [] });
    const r = U.setUiPlugin(id, on);
    return { r, ids: U.uiPlugins.get().ids };
  }),
  recommend: REC_CASES.map(([ids, id, on]) => {
    U.uiRecommend.set({ ids: ids ?? [] });
    const r = U.toggleRecommend(id, on);
    return { r, ids: U.uiRecommend.get().ids };
  }),
  server: ROOMS.map((r) => U.serverRecommend(r)),
  visible: VISIBLE.map(([r, host, local]) => U.visibleRecommend(r, host, local)),
};

const checks = [{
  name: 'uiplugins', out: canon(outs),
  spec: { plugins: PLUGINS, setCases: SET_CASES, recCases: REC_CASES, rooms: ROOMS, visible: VISIBLE },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
