// tools/dump-panelhostshell.mjs
//
// ui/extensions.js 宿主外壳三处（apply 尾部 / subscribe / observeDom）的对拍。
// extensions.js 不能 import，判据按源码逐字抄一份；store / document / MutationObserver 都是假宿主。
// 用法：node tools/dump-panelhostshell.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelhostshell.dump.json');

const SLOT_KEY_ATTR = 'data-mod-slot-key';

// ---- 抄自 extensions.js 的三处 ------------------------------------------------------------------------------------

function runCase(spec) {
  let disposed = spec.disposed === true;
  let subscribed = false;
  let domObserver = null;
  let observed = null;
  const ops = [];
  const target = spec.domTarget === false ? null : { body: {} };
  const Observer = spec.observer === false ? null : function MutationObserver() {
    return { observe(t, o) { ops.push('observe'); observed = o; } };
  };

  function observeDom() {
    if (domObserver || disposed) return;
    const doc = spec.domTarget === false ? null : { body: {}, documentElement: {} };
    const target2 = doc && (doc.body || doc.documentElement);
    if (!target2 || typeof Observer !== 'function') return;
    domObserver = new Observer();
    domObserver.observe(target2, { childList: true, subtree: true, attributes: true, attributeFilter: [SLOT_KEY_ATTR] });
  }

  function subscribe() {
    if (subscribed || disposed) return false;
    subscribed = true;
    ops.push('store');
    observeDom();
    return true;
  }

  function apply(accepted) {
    if (disposed) return;
    if (accepted > 0) subscribe();
    ops.push('flush');
  }

  for (const [kind, arg] of spec.steps) {
    if (kind === 'apply') apply(arg);
    else if (kind === 'subscribe') subscribe();
    else if (kind === 'observe') observeDom();
    else if (kind === 'dispose') disposed = true;
  }

  return { subscribed, dom: !!domObserver, options: observed, ops };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const CASES = [
  { name: 'apply-with-panels', steps: [['apply', 2]] },
  { name: 'apply-empty', steps: [['apply', 0]] },
  { name: 'apply-twice', steps: [['apply', 2], ['apply', 2]] },
  { name: 'apply-empty-then-panels', steps: [['apply', 0], ['apply', 2]] },
  { name: 'disposed-apply', steps: [['dispose'], ['apply', 2]] },
  { name: 'no-dom-target', steps: [['apply', 2]], domTarget: false },
  { name: 'no-observer', steps: [['apply', 2]], observer: false },
  { name: 'subscribe-disposed', steps: [['dispose'], ['subscribe']] },
  { name: 'observe-after', steps: [['apply', 2], ['observe']] },
  { name: 'mixed', steps: [['apply', 2], ['apply', 0], ['dispose'], ['apply', 2]] },
  { name: 'subscribe-only', steps: [['subscribe']] },
];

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

const out = CASES.map(runCase);
const checks = [{ name: 'panelhostshell', spec: { cases: CASES }, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
