// tools/dump-notices.mjs
//
// shared/plugins/notices.js 的纯逻辑对拍（公告校验 / 目录上限 / 排序 / 本地化 / 已读存储）。
// 用法：node tools/dump-notices.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/notices.dump.json');
const N = await import('../reference/app/shared/plugins/notices.js');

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
const mk = (id, title = 't', body = 'b', extra = {}) => ({ id, title, body, ...extra });

const NOTICES = [
  null, {}, 'x', [],
  [mk('n1')],
  [mk('n1', 't', 'b', { date: '2024-02-29' })],
  [mk('n1', 't', 'b', { date: '2023-02-29' })],
  [mk('n1', 't', 'b', { date: '2024-2-9' })],
  [mk('Bad')], [mk('n1'), mk('n1')],
  [mk('n1', '')], [mk('n1', ' t\r\n')], [mk('n1', 't', 'b\u0001')],
  [mk('n1', 't', 'b', { extra: 1 })],
  [mk('n1', 't', 'b', { date: 5 }), mk('n2', 't', 'b', { date: null })],
  [mk('n1', 't', 'b', { i18n: { en: { title: 'T', body: 'B' } } })],
  [mk('n1', 't', 'b', { i18n: { 'bad lang': { title: 'T', body: 'B' } } })],
  [mk('n1', 't', 'b', { i18n: { en: { title: 'T', body: 'B' }, EN: { title: 'T2', body: 'B2' } } })],
  [mk('n1', 't', 'b', { i18n: { en: { title: 'T', body: 'B', x: 1 } } })],
  [mk('n1', 't', 'b', { i18n: { en: { title: '', body: 'B' } } })],
  [mk('n1', 't', 'b', { i18n: 'x' })],
  [mk('n1', 't', 'x'.repeat(81))],
  Array.from({ length: 21 }, (_, i) => mk('n' + i)),
  [mk('n1', 'x'.repeat(80), 'x'.repeat(2000))],
];
const DOCS = [
  null, {}, { a: 1, notices: [], theme: {} }, { theme: {}, b: 2, a: 1, notices: [{ id: 'n' }] },
];
const PAIRS = [
  [{ date: '2024-01-01' }, { date: '2024-01-02' }],
  [{ date: '2024-01-02' }, {}], [{}, { date: '2024-01-02' }], [{}, {}],
  [{ pluginId: 'a' }, { pluginId: 'b' }], [{ pluginId: 'a', id: 'x' }, { pluginId: 'a', id: 'y' }],
];
const L10N = [
  [{ title: 'T', body: 'B' }, 'en'],
  [{ title: 'T', body: 'B', i18n: { en: { title: 'TE', body: 'BE' } } }, 'en'],
  [{ title: 'T', body: 'B', i18n: { en: { title: 'TE', body: 'BE' } } }, 'EN'],
  [{ title: 'T', body: 'B', i18n: { 'zh-TW': { title: 'TC', body: 'BC' } } }, 'zh-TW'],
  [{ title: 'T', body: 'B', i18n: { en: { title: 'TE', body: 'BE' } } }, 'fr'],
  [{ title: 'T', body: 'B', i18n: { en: { title: '', body: 'BE' } } }, 'en'],
  [{ i18n: { en: { title: 'TE', body: 'BE' } } }, null],
];
const CAP = (() => {
  const entries = [
    { id: 'pa', notices: [mk('a1', 't1', 'x'.repeat(1500), { date: '2024-03-01' }), mk('a2', 't2', 'y', { date: '2024-01-01' })] },
    { id: 'pb', notices: [mk('b1', 't3', 'z'.repeat(1500), { date: '2024-02-01' })] },
  ];
  const big = [];
  for (let i = 0; i < 40; i++) big.push({ id: 'p' + i, notices: [mk('x' + i, 't', 'q'.repeat(1500), { date: `2024-01-${String((i % 28) + 1).padStart(2, '0')}` })] });
  return { entries, big };
})();
const PLUGINS = [
  null, [],
  [{ id: 'pa', name: '甲', notices: [mk('a1', 't1', 'b1', { date: '2024-01-02' })] },
    { id: 'pb', notices: [mk('b1', 't2', 'b2', { date: '2024-01-03' })] }],
  [{ id: 'pa', status: 'disabled', notices: [mk('a1')] }, { id: 'pb', status: 'loaded', notices: [mk('b1')] }],
  [{ id: 'pa', notices: [mk('a1'), mk('a2')] }],
];
const STORES = [
  null, { getItem: () => '["a","b"]' }, { getItem: () => 'not json' }, { getItem: () => '{"x":1}' },
  { getItem: () => '["a",1,"", "' + 'x'.repeat(81) + '"]' }, { getItem: () => { throw new Error('boom'); } },
];

const record = () => {
  const calls = [];
  return { calls, setItem: (k, v) => calls.push([k, v]) };
};
const w1 = record(); const wSeen = N.writeSeen(new Set(['a', 'b']), w1);
const w2 = record(); const wMark = N.markSeen(['c'], { getItem: () => '["a"]', setItem: w2.setItem });
const w3 = record(); const wFail = N.writeSeen(['a'], { setItem: () => { throw new Error('no'); } });

const outs = {
  limits: N.NOTICE_LIMITS, seenKey: N.NOTICES_SEEN_KEY,
  isDate: ['2024-02-29', '2023-02-29', '2024-2-9', '2024-13-01', '0000-01-01', '2024-00-10', 5, null]
    .map((x) => N.isNoticeDate(x)),
  read: NOTICES.map((n) => N.readNotices(n)),
  doc: DOCS.map((d) => N.manifestTextWithoutNotices(d)),
  compare: PAIRS.map(([a, b]) => N.compareNotices(a, b)),
  cap: [N.capCatalogueNotices(CAP.entries), N.capCatalogueNotices(CAP.big)]
    .map((entries) => entries.map((e) => ({ id: e.id, hasNotices: 'notices' in e, ids: Array.isArray(e.notices) ? e.notices.map((n) => n.id) : null }))),
  collect: PLUGINS.map((p) => N.collectNotices(p).map((n) => ({ pluginId: n.pluginId, id: n.id, date: n.date ?? null }))),
  l10n: L10N.map(([n, lang]) => N.localizeNotice(n, lang)),
  view: [N.noticeView(PLUGINS[2], 'en', new Set(['pb/b1']), (p) => (p && p.name) || String(p && p.id))],
  seen: STORES.map((s) => Array.from(N.readSeen(s))),
  write: [wSeen, w1.calls, wMark, Array.from(wMark), w2.calls, wFail, w3.calls],
};

const checks = [{
  name: 'notices', out: canon(outs),
  spec: { notices: NOTICES, docs: DOCS, pairs: PAIRS, l10n: L10N, cap: CAP, plugins: PLUGINS, stores: STORES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
