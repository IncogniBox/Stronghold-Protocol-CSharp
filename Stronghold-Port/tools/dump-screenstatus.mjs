// tools/dump-screenstatus.mjs
//
// ui/assetDownload.js 与 ui/resumeMatch.js 的显示/流程判定对拍。
// 下载队列与 identity / net / store 在快照里缺失，dump 只抄表达式与注入的替身。
// 用法：node tools/dump-screenstatus.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/screenstatus.dump.json');

// ---- assetDownload ----
const busy = (state) => ['preparing', 'downloading'].includes(state.phase);
const status = (state) => state.phase === 'complete' ? '本次素材下载完成'
  : state.phase === 'preparing' ? '正在读取素材清单…'
    : state.phase === 'paused' ? '素材下载已暂停'
      : state.phase === 'error' ? '无法读取素材清单，请检查网络后重试。'
        : state.phase === 'partial' ? `有 ${state.failures.length} 个素材下载失败`
          : '正在下载素材…';
const label = (state) => state.phase === 'complete' ? '素材已下载'
  : state.phase === 'paused' ? '继续下载素材' : '下载完整素材';
const actionLabel = (state) => state.phase === 'complete' ? '重新检查'
  : state.phase === 'paused' ? '继续下载素材' : '重试下载';
const counts = (state) => {
  const ready = state.cached || 0;
  const missing = Math.max(0, (state.total || 0) - ready);
  return {
    ready, missing, sizeText: (state.bytes / 1048576).toFixed(1),
    showMissing: state.total > 0, showLocalMissing: !!state.localMissing,
    showFailures: !!state.failures.length,
    failureRows: state.failures.slice(0, 30).map((item) => ({ url: item.url, status: item.status })),
    progressMax: state.total || 1, done: state.done,
  };
};

const STATES = [
  { phase: 'idle', failures: [] },
  { phase: 'preparing', failures: [] },
  { phase: 'downloading', failures: [] },
  { phase: 'complete', cached: 5, total: 10, bytes: 1572864, done: 5, failures: [] },
  { phase: 'paused', cached: 0, total: 10, bytes: 0, done: 1, failures: [] },
  { phase: 'error', failures: [] },
  { phase: 'partial', failures: [{ url: 'a', status: 404 }, { url: 'b', status: 500 }], total: 3, cached: 1, bytes: 1048576, done: 1 },
  { phase: 'partial', failures: [], total: 0, cache: null, bytes: 0, done: 0 },
  { phase: 'downloading', total: 0, bytes: undefined, localMissing: true, failures: [] },
  { phase: null, total: 5, cached: 2, done: 2, bytes: 1234567, failures: [] },
  { phase: 'x', total: null, cached: null, failures: [] },
  {
    phase: 'partial', total: 40, cached: 3, done: 3, bytes: 104857,
    failures: Array.from({ length: 35 }, (_, i) => ({ url: 'u' + i, status: 500 })),
  },
];

// ---- resumeMatch ----
const visible = (items) => !!items.length;
const canClose = (busyFlag) => !busyFlag;
const resumeSteps = (item) => [
  ['entered', true], ['patchSession', true], ['close', null], ['setName', item.name], ['connect', null],
];
const rowLabel = (item) => `${item.name || '博士'} · 同盟 ${item.code || '—'}`;

const ITEMS = [[], [{}], [{ id: 'a' }]];
const STEPS = [{ name: 'N' }, {}, { name: '' }, { name: 5 }];
const LABELS = [{ name: 'N', code: 'C' }, {}, { name: '', code: '' }, { name: 0, code: 0 }, { name: 5, code: 6 }];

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
  busy: STATES.map(busy),
  status: STATES.map(status),
  label: STATES.map(label),
  action: STATES.map(actionLabel),
  counts: STATES.map(counts),
  visible: ITEMS.map(visible),
  canClose: [true, false].map(canClose),
  steps: STEPS.map(resumeSteps),
  labels: LABELS.map(rowLabel),
  failText: '此对局仍在其他窗口中，或当前浏览器无法安全恢复。请关闭原窗口后重试。',
};

const spec = { states: STATES, items: ITEMS, closeFlags: [true, false], steps: STEPS, labels: LABELS };
const checks = [{ name: 'screenstatus', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
