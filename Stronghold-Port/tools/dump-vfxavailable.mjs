// tools/dump-vfxavailable.mjs
//
// public/js/render/vfx/available.js 的对拍：官方特效清单的多来源拼装与页面级缓存语义。
// 模块顶层没有 import（fetch 是参数注入的），可以直接跑。
// 用法：node tools/dump-vfxavailable.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import {
  FX_LIST_URL, loadFxList, listHasEffects, resetFxList,
} from '../reference/app/public/js/render/vfx/available.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxavailable.dump.json');

const FIXTURES = {
  nullList: null,
  empty: { groups: {} },
  emptyPrefabs: { groups: { 'fx/prefabs': {} } },
  fatal: { groups: { 'fx/prefabs': { a: { path: 'x' } } } },
  sourcesEmpty: { sources: [] },
  sourcesMixed: { sources: [{ groups: {} }, { groups: { 'fx/prefabs': { b: {} } } }] },
  sourcesNone: { sources: [{ groups: {} }, { groups: { 'fx/prefabs': {} } }] },
  groupsNull: { groups: null },
};

const lists = Object.entries(FIXTURES).map(([name, v]) => ({ name, got: listHasEffects(v) }));

const mkFetch = (bodies, log) => async (url) => {
  log.push(url);
  const body = bodies[url];
  return body === undefined ? { ok: false, json: async () => null } : { ok: true, json: async () => body };
};
const FAIL = async (url) => { throw new Error('unexpected fetch ' + url); };

const BODIES = {
  [FX_LIST_URL]: { groups: { 'fx/prefabs': { base: { path: 'b.prefab' } } } },
};

resetFxList();

const log1 = [];
const list1 = await loadFxList(mkFetch(BODIES, log1));

let reuse = null;
{
  const list2 = await loadFxList(FAIL);
  reuse = list2 === list1;
}

resetFxList();
const log2 = [];
const list2 = await loadFxList(mkFetch(BODIES, log2));

resetFxList();
const log3 = [];
const list3 = await loadFxList(mkFetch({}, log3));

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
  lists,
  first: { log: log1, sources: list1 },
  reuse,
  repack: { log: log2, sources: list2 },
  cleared: { log: log3, sources: list3 },
  listHasEffectsFirst: listHasEffects(list1),
  listHasEffectsCleared: listHasEffects(list3),
  hasEffectsMixed: listHasEffects(FIXTURES.sourcesMixed),
  hasEffectsNone: listHasEffects(FIXTURES.sourcesNone),
};

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{
    name: 'vfxavailable',
    spec: { fixtures: FIXTURES, bodies: BODIES, fxListUrl: FX_LIST_URL },
    out: canon(out),
  }],
}, null, 1));
console.log('wrote', OUT);
