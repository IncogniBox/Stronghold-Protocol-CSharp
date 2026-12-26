// tools/dump-forgenotice.mjs
//
// shared/forgeNotice.js 的对拍：声明文本 / _meta 块 / 文件头（解析、生成、盖章）/ 一行读数。
// 所有需要「现在」的调用都显式传 now（否则会读真实时钟，不可对拍）。
// 用法：node tools/dump-forgenotice.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'forgenotice.dump.json');
const F = await import('../reference/app/shared/forgeNotice.js');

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
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));

const NOW = '2026-11-14T10:00:00.000Z';
const NOW2 = '2026-11-15T11:22:33.000Z';

const constants = {
  FORGE_SOURCE: F.FORGE_SOURCE,
  FORGE_META_SCHEMA: F.FORGE_META_SCHEMA,
  FORGE_HEADER_TAG: F.FORGE_HEADER_TAG,
  notice: F.forgeNoticeText(),
};

const META_CASES = [
  { name: 'bare', opts: { now: NOW } },
  { name: 'named', opts: { now: NOW, author: '  John Doe ', packId: ' pack ' } },
  { name: 'empty-strings', opts: { now: NOW, author: '   ', packId: '' } },
  { name: 'previous-meta', opts: { now: NOW2, previous: { _meta: { author: 'old', pack: 'p', created: '2026-01-02T03:04:05.000Z' } } } },
  { name: 'previous-flat', opts: { now: NOW2, previous: { author: 'old', pack: 'p', created: '2026-01-02T03:04:05.000Z' } } },
  { name: 'previous-bad-created', opts: { now: NOW2, previous: { created: 'not a date' } } },
  { name: 'previous-not-object', opts: { now: NOW, previous: 'x' } },
  { name: 'now-invalid', opts: { now: 'x', author: 'a' } },
  { name: 'now-date-only', opts: { now: '2026-11-14', author: 'a' } },
];
// now 无效时会读真实时钟 —— 只把「不依赖 now 的字段」纳入对比
const meta = META_CASES.map((c) => {
  const out = F.forgeMeta(jsonSafe(c.opts));
  const stable = { ...out };
  if (!/^\d{4}-\d{2}-\d{2}T/.test(String(c.opts.now)) || c.opts.now === 'x') {
    delete stable.created;
    delete stable.modified;
  }
  return { name: c.name, opts: jsonSafe(c.opts), stable };
});

const WITH_CASES = [
  { name: 'plain', spec: { a: 1 }, opts: { now: NOW } },
  { name: 'keeps-meta', spec: { a: 1, _meta: { author: 'old', created: '2026-01-02T03:04:05.000Z' } }, opts: { now: NOW2 } },
  { name: 'opts-previous', spec: { a: 1 }, opts: { now: NOW2, previous: { author: 'p', created: '2026-01-02T03:04:05.000Z' } } },
  { name: 'not-object', spec: 'x', opts: { now: NOW } },
  { name: 'array', spec: [1], opts: { now: NOW } },
];
const withMeta = WITH_CASES.map((c) => ({
  name: c.name, spec: jsonSafe(c.spec), opts: jsonSafe(c.opts),
  out: F.withForgeMeta(jsonSafe(c.spec), jsonSafe(c.opts)),
}));

const HEADER_TEXTS = [
  '',
  '// @forge created=2026-01-02T03:04:05.000Z modified=2026-01-02T03:04:05.000Z source=Stronghold-Protocol-Forge author=John Doe\nconst a = 1;\n',
  '//@forge created=2026-01-02T03:04:05.000Z modified=bad pack=p source=s author=  Jane  \r\ncode',
  '//  @forge   created=2026-01-02T03:04:05.000Z author=a$&b extra=x\n',
  'const a = 1;\n// @forge author=x\n',
  '// @forge\n',
  '// @forge created=not-a-date modified=2026-13-01T00:00:00.000Z pack= author=x\n',
  null, 5,
];
const parse = HEADER_TEXTS.map((src) => ({ src, out: F.parseForgeHeader(src) }));

const HEADER_CASES = [
  { name: 'fresh', prev: '', opts: { now: NOW } },
  { name: 'named', prev: '', opts: { now: NOW, author: '张三', packId: 'pack_1' } },
  { name: 'prev', prev: '// @forge created=2026-01-02T03:04:05.000Z modified=x source=s author=Old Name\ncode', opts: { now: NOW2 } },
  { name: 'prev-bad', prev: '// @forge created=nope author=Old\n', opts: { now: NOW2, author: 'New' } },
];
const header = HEADER_CASES.map((c) => ({
  name: c.name, prev: c.prev, opts: c.opts, out: F.forgeHeader(c.prev, c.opts),
}));

const STAMP_CASES = [
  { name: 'fresh', src: 'export default 1;\n', opts: { now: NOW } },
  { name: 'existing', src: '// @forge created=2026-01-02T03:04:05.000Z modified=x source=s author=Old Name\ncode\n', opts: { now: NOW2, author: 'New' } },
  { name: 'prepend-before-author-comment', src: '// my own comment\ncode\n', opts: { now: NOW, author: 'a' } },
  { name: 'previous-on-disk', src: 'code\n', opts: { now: NOW2, previous: '// @forge created=2026-01-02T03:04:05.000Z author=Old\nx' } },
  { name: 'empty', src: '', opts: { now: NOW } },
  { name: 'not-string', src: 5, opts: { now: NOW } },
  { name: 'dollar-author', src: '// @forge created=2026-01-02T03:04:05.000Z author=Old\ncode', opts: { now: NOW, author: '$&x' } },
];
const stamp = STAMP_CASES.map((c) => ({
  name: c.name, src: c.src, opts: jsonSafe(c.opts), out: F.stampForgeHeader(c.src, jsonSafe(c.opts)),
}));

const META_LINE = [
  null, {}, { _meta: null },
  { _meta: { author: 'a', created: '2026-01-02T03:04:05.000Z', modified: '2026-11-14T10:00:00.000Z', source: 's' } },
  { _meta: { author: 'a', created: null, modified: 5, source: 's' } },
  { _meta: 'x' },
];
const metaLine = META_LINE.map((spec) => ({ spec, out: F.forgeMetaLine(spec) }));

const spec = { constants, meta, withMeta, parse, header, stamp, metaLine };
const outs = {
  constants: canon(constants), meta: canon(meta), withMeta: canon(withMeta), parse: canon(parse),
  header: canon(header), stamp: canon(stamp), metaLine: canon(metaLine),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'forgenotice', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'meta', meta.length, 'stamp', stamp.length, 'outlen', canon(spec).length);
