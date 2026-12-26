// tools/dump-panelflushsched.mjs
//
// ui/extensions.js 「什么时候再跑一轮」三块判据的对拍：
//   1. flush 的再入闸（flushing / dirty / disposed）与 subscribe 的一次性守卫；
//   2. onDomChanged 的排队门；
//   3. DOM 观察器的槽位信号（subtreeHasSlot / hasSlotSignal）；
//   4. syncWrapChains 的建链与「变了才通知」。
// extensions.js 不能 import，判据按源码逐字抄一份。
// 用法：node tools/dump-panelflushsched.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelflushsched.dump.json');

// ---- 1 / 2. flush 再入闸 + 订阅 + DOM 排队 ----------------------------------------------------------------

const SCHED_CASES = [
  { name: 'single', ops: [['begin'], ['end']] },
  { name: 'reenter', ops: [['begin'], ['begin'], ['end'], ['begin'], ['end']] },
  { name: 'dirty-rerun', ops: [['begin'], ['begin'], ['end'], ['begin'], ['end']] },
  { name: 'disposed-before', ops: [['dispose'], ['begin']] },
  { name: 'disposed-mid', ops: [['begin'], ['dispose'], ['end']] },
  { name: 'dispose-with-dirty', ops: [['begin'], ['begin'], ['dispose'], ['end']] },
  { name: 'subscribe-twice', ops: [['subscribe'], ['subscribe']] },
  { name: 'subscribe-disposed', ops: [['dispose'], ['subscribe']] },
  { name: 'dom-queue-once', ops: [['dom', true, false], ['dom', true, false], ['domRan'], ['dom', true, false]] },
  { name: 'dom-empty-panels', ops: [['dom', true, true]] },
  { name: 'dom-no-signal', ops: [['dom', false, false]] },
  { name: 'dom-disposed', ops: [['dispose'], ['dom', true, false]] },
  { name: 'state-after-reenter', ops: [['begin'], ['begin'], ['state']] },
];

function runSched(ops) {
  const st = { disposed: false, flushing: false, dirty: false, subscribed: false, domFlushQueued: false };
  const out = [];
  for (const [kind, a, b] of ops) {
    if (kind === 'begin') {
      if (st.disposed) out.push('skip');
      else if (st.flushing) { st.dirty = true; out.push('markDirty'); }
      else { st.flushing = true; out.push('run'); }
    } else if (kind === 'end') {
      st.flushing = false;
      if (st.dirty && !st.disposed) { st.dirty = false; out.push('again'); }
      else out.push('idle');
    } else if (kind === 'dispose') {
      st.disposed = true;
    } else if (kind === 'subscribe') {
      if (st.subscribed || st.disposed) out.push(false);
      else { st.subscribed = true; out.push(true); }
    } else if (kind === 'dom') {
      let r;
      try {
        if (st.domFlushQueued || st.disposed || b) r = 'ignore';
        else if (!a) r = 'ignore';
        else r = 'queue';
      } catch { r = 'ignore'; }
      if (r === 'queue') st.domFlushQueued = true;
      out.push(r);
    } else if (kind === 'domRan') {
      st.domFlushQueued = false;
      out.push('ran');
    } else if (kind === 'state') {
      out.push({ disposed: st.disposed, flushing: st.flushing, dirty: st.dirty, subscribed: st.subscribed, domFlushQueued: st.domFlushQueued });
    }
  }
  return {
    out,
    state: { disposed: st.disposed, flushing: st.flushing, dirty: st.dirty, subscribed: st.subscribed, domFlushQueued: st.domFlushQueued },
  };
}

// ---- 3. 槽位信号 --------------------------------------------------------------------------------------------------

const SLOT_SELECTOR = '[data-mod-slot]';

const node = (nodeType, matches, query) => ({
  nodeType, matches: matches === true, query: query === true,
});

const NODES = [
  node(1, true, false),    // 自己就是宿主
  node(1, false, true),    // 子树里有宿主
  node(1, false, false),   // 与槽位无关
  node(3, true, true),     // 文本节点：nodeType !== 1，直接跳过
  node(1, false, false),
];

const subtreeHasSlot = (n) => {
  if (!n || n.nodeType !== 1) return false;
  if (typeof n.matches === 'function' && n.matches(SLOT_SELECTOR)) return true;
  return typeof n.querySelector === 'function' && !!n.querySelector(SLOT_SELECTOR);
};

const fakeNode = (spec) => ({
  nodeType: spec.nodeType,
  matches: (sel) => sel === SLOT_SELECTOR && spec.matches,
  querySelector: (sel) => (sel === SLOT_SELECTOR && spec.query ? { host: true } : null),
});

const hasSlotSignal = (records) => {
  for (const rec of records || []) {
    if (rec.type === 'attributes') {
      const el = rec.target;
      if (el && typeof el.matches === 'function' && el.matches(SLOT_SELECTOR)) return true;
      continue;
    }
    for (const n of rec.addedNodes || []) if (subtreeHasSlot(n)) return true;
    for (const n of rec.removedNodes || []) if (subtreeHasSlot(n)) return true;
  }
  return false;
};

const SIGNAL_CASES = [
  [],
  [{ type: 'attributes', target: 0 }],
  [{ type: 'attributes', target: 1 }],
  [{ type: 'childList', added: [2], removed: [] }],
  [{ type: 'childList', added: [1], removed: [] }],
  [{ type: 'childList', added: [3], removed: [] }],
  [{ type: 'childList', added: [2], removed: [0] }],
  [{ type: 'attributes', target: 0 }, { type: 'childList', added: [2], removed: [] }],
];

// ---- 4. syncWrapChains -------------------------------------------------------------------------------------------

const WRAP_CASES = [
  { panels: ['p/a'], links: { 'p/a': [{ id: 'l1', component: 'hud' }] }, changed: true },
  { panels: ['p/a', 'p/b'], links: { 'p/a': [{ id: 'l1', component: 'hud' }], 'p/b': [{ id: 'l2', component: 'hud' }, { id: 'l3', component: 'shop' }] }, changed: true },
  { panels: ['p/a'], links: { 'p/a': [{ id: 'l1', component: 'hud' }] }, changed: false },
  { panels: ['p/a'], links: {}, changed: true },
  { panels: [], links: {}, changed: false },
  { panels: ['p/a'], links: { 'p/a': [{ id: 'l1', component: 'hud' }, { id: 'l2', component: 'hud' }] }, changed: true },
];

function runWrap(spec) {
  const byComponent = new Map();
  let links = 0;
  for (const rec of spec.panels) {
    for (const link of spec.links[rec] || []) {
      if (!byComponent.has(link.component)) byComponent.set(link.component, []);
      byComponent.get(link.component).push(link);
      links++;
    }
  }
  const notify = spec.changed === true;
  return {
    byComponent: [...byComponent.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0))
      .map(([k, v]) => [k, v.map((l) => l.id)]),
    links,
    notify,
  };
}

// ---- 输出 ---------------------------------------------------------------------------------------------------------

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

const schedOut = SCHED_CASES.map((c) => runSched(c.ops));

const signalOut = {
  subtree: NODES.map((n) => subtreeHasSlot(fakeNode(n))),
  records: SIGNAL_CASES.map((records) => {
    const built = records.map((r) => r.type === 'attributes'
      ? { type: 'attributes', target: fakeNode(NODES[r.target]) }
      : { type: 'childList', addedNodes: (r.added || []).map((i) => fakeNode(NODES[i])), removedNodes: (r.removed || []).map((i) => fakeNode(NODES[i])) });
    return hasSlotSignal(built);
  }),
};

const wrapOut = WRAP_CASES.map(runWrap);

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [
    { name: 'panelflushsched', spec: { cases: SCHED_CASES }, out: canon(schedOut) },
    { name: 'paneldomsignals', spec: { nodes: NODES, cases: SIGNAL_CASES }, out: canon(signalOut) },
    { name: 'panelwrapsync', spec: { cases: WRAP_CASES }, out: canon(wrapOut) },
  ],
}, null, 1));
console.log('wrote', OUT);
