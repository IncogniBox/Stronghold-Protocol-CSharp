// tools/dump-modcomponents.mjs
//
// public/js/ui/modComponents.js 的纯逻辑对拍：引擎具名组件的注册表、包裹链求值、失败隔离与报告去重。
// ui/modComponents.js 顶层依赖 vendor/preact 的 `h`（仓库里缺 vendor），用 modcomponents-stub-loader.mjs 兜住。
// 用法：node --experimental-loader ./tools/modcomponents-stub-loader.mjs tools/dump-modcomponents.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/modcomponents.dump.json');
const M = await import('../reference/app/public/js/ui/modComponents.js');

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

const impl = (props) => ({ __impl: true, name: 'impl', props: props === undefined ? null : props });
impl.__name = 'impl';

/** 链上的一环：按 spec 造出 wrap / makeCtx / report（与端口 ModComponents.Link 同形）。 */
function makeLink(id, w, reports) {
  const link = {
    component: id, pack: w.pack, panel: w.panel, mode: w.mode,
    report: (code, msg) => reports.push([code, msg]),
    makeCtx: (props) => ({ component: id, props, tag: w.tag ?? null }),
  };
  switch (w.wrap) {
    case 'tag':
      link.wrap = (ctx) => (orig) => ({ __wrap: ctx.tag, orig: orig === undefined ? null : orig, props: ctx.props });
      break;
    case 'throws':
      link.wrap = () => { throw new Error('boom ' + w.tag); };
      break;
    case 'nonfn':
      link.wrap = () => 42;
      break;
    case 'renderThrows':
      link.wrap = () => () => { throw new Error('render ' + w.tag); };
      break;
    case 'rendersNull':
      link.wrap = () => () => null;
      break;
    case 'rendersUndefined':
      link.wrap = () => () => undefined;
      break;
    default:
      link.wrap = () => (orig) => ({ __wrap: 'plain', orig: orig === undefined ? null : orig });
      break;
  }
  return link;
}

const CASES = [
  { name: 'plain', component: 'game.bondStrip', props: { a: 1 }, sets: [] },
  { name: 'oneWrap', component: 'game.bondStrip', props: { a: 1 },
    sets: [{ id: 'game.bondStrip', links: [{ pack: 'p1', panel: 'n1', mode: 'wrap', wrap: 'tag', tag: 'w1' }] }] },
  { name: 'replace', component: 'game.hud.topBar', props: { x: 'y' },
    sets: [{ id: 'game.hud.topBar', links: [{ pack: 'p2', panel: 'n2', mode: 'replace', wrap: 'tag', tag: 'r1' }] }] },
  { name: 'two', component: 'game.hud.topBar', props: { a: 0 },
    sets: [{ id: 'game.hud.topBar', links: [
      { pack: 'p1', panel: 'n1', mode: 'wrap', wrap: 'tag', tag: 'w1' },
      { pack: 'p2', panel: 'n2', mode: 'replace', wrap: 'tag', tag: 'r2' },
    ] }] },
  { name: 'wrapThrows', component: 'game.shopCard', props: {},
    sets: [{ id: 'game.shopCard', links: [{ pack: 'p3', panel: 'n3', mode: 'wrap', wrap: 'throws', tag: 't1' }] }] },
  { name: 'nonFn', component: 'game.shopCard', props: {},
    sets: [{ id: 'game.shopCard', links: [{ pack: 'p3', panel: 'n3', mode: 'replace', wrap: 'nonfn', tag: 't2' }] }] },
  { name: 'renderThrows', component: 'loadout.detail', props: { d: 1 },
    sets: [{ id: 'loadout.detail', links: [{ pack: 'p4', panel: 'n4', mode: 'wrap', wrap: 'renderThrows', tag: 't3' }] }] },
  { name: 'rendersNull', component: 'loadout.detail', props: {},
    sets: [{ id: 'loadout.detail', links: [{ pack: 'p4', panel: 'n4', mode: 'wrap', wrap: 'rendersNull', tag: 't4' }] }] },
  { name: 'rendersUndefined', component: 'loadout.detail', props: {},
    sets: [{ id: 'loadout.detail', links: [{ pack: 'p4', panel: 'n4', mode: 'wrap', wrap: 'rendersUndefined', tag: 't5' }] }] },
  { name: 'innerBadOuterGood', component: 'briefing.bonds', props: { m: 1 },
    sets: [{ id: 'briefing.bonds', links: [
      { pack: 'p5', panel: 'n5', mode: 'wrap', wrap: 'throws', tag: 'bad' },
      { pack: 'p6', panel: 'n6', mode: 'wrap', wrap: 'tag', tag: 'outer' },
    ] }] },
  { name: 'allBad', component: 'briefing.banned', props: {},
    sets: [{ id: 'briefing.banned', links: [
      { pack: 'p7', panel: 'n7', mode: 'wrap', wrap: 'nonfn', tag: 'nofn' },
      { pack: 'p8', panel: 'n8', mode: 'replace', wrap: 'rendersNull', tag: 'nil' },
    ] }] },
  { name: 'emptyAndStringLinks', component: 'sweep.bonds', props: {},
    sets: [
      { id: 'sweep.bonds', links: [] },
      { id: 'game.bondStrip', links: 'x' },
      { id: 'game.bondStrip', links: [{ pack: 'p9', panel: 'n9', mode: 'wrap', wrap: 'tag', tag: 'w9' }] },
    ] },
  { name: 'unknownComponentWithChain', component: 'not.a.component', props: {},
    sets: [{ id: 'not.a.component', links: [{ pack: 'p10', panel: 'n10', mode: 'wrap', wrap: 'tag', tag: 'w10' }] }] },
  { name: 'lobbyPicker', component: 'lobby.modPicker', props: { available: ['a'], selected: ['a'] },
    sets: [{ id: 'lobby.modPicker', links: [{ pack: 'p11', panel: 'n11', mode: 'wrap', wrap: 'tag', tag: 'w11' }] }] },
];

function runCase(c) {
  M.clearComponentWraps();
  const reports = [];
  const table = new Map();
  for (const s of c.sets || []) {
    if (s.links === 'x') table.set(s.id, 'x');
    else table.set(s.id, (s.links || []).map((w) => makeLink(s.id, w, reports)));
  }
  const sig = M.setComponentWraps(table);
  const sigAgain = M.setComponentWraps(table);
  const known = M.MOD_COMPONENT_IDS.includes(c.component);
  const comp = known ? M.modComponent(c.component, (props) => impl(props)) : null;
  const out1 = known ? canon(comp(c.props)) : 'n/a';
  const out2 = known ? canon(comp(c.props)) : 'n/a';
  const wrappedAfter = M.wrappedComponentIds();
  const linksAfter = M.componentWrapLinks(c.component);
  const sigEmpty = M.setComponentWraps(new Map());
  const wrappedEmpty = M.wrappedComponentIds();
  return {
    sig, sigAgain, sigEmpty, out1, out2, reported: reports,
    wrapped: wrappedAfter, links: linksAfter, wrappedEmpty,
  };
}

const RESULTS = CASES.map(runCase);

const BAD_INPUTS = [['nope', 'fn'], ['nope', 'null'], ['game.bondStrip', 'null'], ['game.bondStrip', 'number']];
const BAD = BAD_INPUTS.map(([id, kind]) => {
  const fn = kind === 'fn' ? impl : kind === 'number' ? 5 : null;
  try {
    M.modComponent(id, fn);
    return 'ok';
  } catch (e) {
    return e && e.message ? e.message : String(e);
  }
});

const checks = [{
  name: 'modcomponents',
  ids: M.MOD_COMPONENT_IDS,
  modes: M.MOD_WRAP_MODES,
  spec: { cases: CASES, bad: BAD_INPUTS },
  out: canon(RESULTS),
  bad: BAD,
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(RESULTS).length);
