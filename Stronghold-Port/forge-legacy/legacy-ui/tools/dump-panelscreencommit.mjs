// tools/dump-panelscreencommit.mjs
//
// ui/extensions.js 的整屏挂载返回判据对拍：mountScreen 导出解析 / cleanup 解析 / stale 判定与收尾。
// extensions.js 不能 import，判据按源码逐字抄一份。
// 用法：node tools/dump-panelscreencommit.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelscreencommit.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const resolveMountScreen = (hasMountScreen, hasDefaultFn) => (hasMountScreen ? 'MountScreen' : hasDefaultFn ? 'Default' : 'None');

const resolveCleanup = (resultIsFn, hasUnmount) => (resultIsFn ? 'Function' : hasUnmount ? 'Unmount' : 'None');

const staleAfterMount = (entryClosed, disposed, isActiveEntry, currentRoute, desiredRoute) => {
  if (entryClosed || disposed || !isActiveEntry) return true;
  return currentRoute !== desiredRoute;
};

const shouldRunStaleCleanup = (kind, cleanupCalled) => kind !== 'None' && !cleanupCalled;

function runStaleCleanup(entry, kind, unmount) {
  let ran = false;
  if (kind !== 'None' && !entry.cleanupCalled) {
    entry.cleanupCalled = true;
    try { if (entry.cleanup) entry.cleanup(); ran = true; } catch { ran = true; }
  }
  if (unmount) unmount();
  return ran;
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const RESOLVE_CASES = [[true, true], [true, false], [false, true], [false, false]];
const CLEANUP_CASES = [[true, true], [true, false], [false, true], [false, false]];
const STALE_CASES = [
  [false, false, true, 'room', 'room'],
  [true, false, true, 'room', 'room'],
  [false, true, true, 'room', 'room'],
  [false, false, false, 'room', 'room'],
  [false, false, true, 'game', 'room'],
];
const SHOULD_CASES = [['None', false], ['Function', false], ['Function', true], ['Unmount', true]];
const RUN_CASES = [
  ['None', false, true], ['Function', false, true], ['Function', true, true],
  ['Unmount', false, true], ['Unmount', false, false],
];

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
  resolve: RESOLVE_CASES.map(([m, d]) => resolveMountScreen(m, d)),
  cleanup: CLEANUP_CASES.map(([f, u]) => resolveCleanup(f, u)),
  stale: STALE_CASES.map(([closed, disposed, active, cur, want]) => staleAfterMount(closed, disposed, active, cur, want)),
  should: SHOULD_CASES.map(([k, called]) => shouldRunStaleCleanup(k, called)),
  run: RUN_CASES.map(([kind, cleanupCalled, withUnmount]) => {
    let cleanupRuns = 0;
    let unmountRuns = 0;
    const entry = { cleanupCalled, cleanup: () => { cleanupRuns++; } };
    const ran = runStaleCleanup(entry, kind, withUnmount ? () => { unmountRuns++; } : null);
    return { ran, cleanupRuns, unmountRuns, cleanupCalled: entry.cleanupCalled };
  }),
};

const spec = {
  resolveCases: RESOLVE_CASES, cleanupCases: CLEANUP_CASES, staleCases: STALE_CASES,
  shouldCases: SHOULD_CASES, runCases: RUN_CASES,
};
const checks = [{ name: 'panelscreencommit', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
