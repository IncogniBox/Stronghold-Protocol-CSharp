// tools/dump-zip.mjs
//
// shared/zip.js 的对拍：写侧（排序 / 固定时间戳 / store 与 deflate 的选择 / 偏移与中央目录）与
// 读侧（全部拒绝码、名字解码的三条路、目录条目、上限）。
// 读侧的畸形归档由本文件里的小 builder 手写（它只用来造敌意输入，被测的是 zip.js 的 zipRead）。
// 用法：node tools/dump-zip.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { deflateRawSync } from 'node:zlib';
import { crc32, zipWrite, zipRead, decodeEntryName } from '../reference/app/shared/zip.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/zip.dump.json');

const hex = (b) => Buffer.from(b).toString('hex');
const hexBuf = (h) => Buffer.from(h, 'hex');

// ---- 写侧用例 -----------------------------------------------------------------------------------------------------

const lcg = (n, seed = 12345) => {
  const out = Buffer.alloc(n);
  let s = seed;
  for (let i = 0; i < n; i++) { s = (s * 1103515245 + 12345) & 0x7fffffff; out[i] = (s >>> 16) & 0xff; }
  return out;
};

const writeCases = [
  { entries: [] },
  {
    entries: [
      { name: 'b.txt', data: Buffer.alloc(0) },
      { name: 'a.txt', data: Buffer.from('hello') },
      { name: '中文.txt', data: Buffer.from([0xff, 0x00, 0x7f]) },
      { name: 'dir/', data: Buffer.alloc(0) },
      { name: 'Z.txt', data: Buffer.from([1, 2, 3]) },
      { name: 'a/b/c.bin', data: Buffer.from([0, 0, 1, 2, 3]) },
    ],
  },
  { entries: [{ name: 'rnd.bin', data: lcg(600) }] },
  { entries: [{ name: 'x.txt', data: Buffer.from('x'.repeat(500)) }, { name: 'y.txt', data: Buffer.from('y'.repeat(2000)) }] },
  { entries: [{ name: 'mix.bin', data: Buffer.concat([lcg(300), Buffer.from('a'.repeat(300))]) }] },
];

const writes = [];
const deflated = {};
for (const c of writeCases) {
  const out = zipWrite(c.entries);
  writes.push(hex(out));
  for (const e of c.entries) {
    const raw = Buffer.isBuffer(e.data) ? e.data : Buffer.from(e.data ?? '');
    deflated[hex(raw)] = hex(deflateRawSync(raw, { level: 9 }));
  }
}

// ---- 造归档的小 builder（只用于读侧敌意输入） ----------------------------------------------------------------------

function buildZip(specs, eocd = {}) {
  let offset = 0;
  const locals = [];
  const centrals = [];
  for (const s of specs) {
    const name = Buffer.isBuffer(s.name) ? s.name : Buffer.from(s.name, 'utf8');
    const localName = s.localName ?? name;
    const centralName = s.centralName ?? name;
    const data = s.data ?? Buffer.alloc(0);
    const payload = s.payload ?? data;
    const flags = s.flags ?? 0;
    const localFlags = s.localFlags ?? flags;
    const method = s.method ?? 0;
    const localMethod = s.localMethod ?? method;
    const crc = s.crc ?? crc32(data);
    const rawSize = s.rawSize ?? data.length;
    const compSize = payload.length;
    const localExtra = s.localExtra ?? Buffer.alloc(0);
    const centralExtra = s.centralExtra ?? Buffer.alloc(0);

    const local = Buffer.alloc(30 + localName.length + localExtra.length + compSize);
    local.writeUInt32LE(0x04034b50, 0);
    local.writeUInt16LE(20, 4);
    local.writeUInt16LE(localFlags, 6);
    local.writeUInt16LE(localMethod, 8);
    local.writeUInt16LE(0, 10);
    local.writeUInt16LE(0x0021, 12);
    local.writeUInt32LE(crc, 14);
    local.writeUInt32LE(compSize, 18);
    local.writeUInt32LE(rawSize, 22);
    local.writeUInt16LE(localName.length, 26);
    local.writeUInt16LE(localExtra.length, 28);
    localName.copy(local, 30);
    localExtra.copy(local, 30 + localName.length);
    payload.copy(local, 30 + localName.length + localExtra.length);
    locals.push({ at: offset, buf: local });
    offset += local.length;

    const central = Buffer.alloc(46 + centralName.length + centralExtra.length);
    central.writeUInt32LE(0x02014b50, 0);
    central.writeUInt16LE(20, 4);
    central.writeUInt16LE(20, 6);
    central.writeUInt16LE(flags, 8);
    central.writeUInt16LE(method, 10);
    central.writeUInt16LE(0, 12);
    central.writeUInt16LE(0x0021, 14);
    central.writeUInt32LE(crc, 16);
    central.writeUInt32LE(compSize, 20);
    central.writeUInt32LE(rawSize, 24);
    central.writeUInt16LE(centralName.length, 28);
    central.writeUInt16LE(centralExtra.length, 30);
    central.writeUInt16LE(0, 32);
    central.writeUInt16LE(0, 34);
    central.writeUInt16LE(0, 36);
    central.writeUInt32LE(0, 38);
    central.writeUInt32LE(s.localOffset ?? locals[locals.length - 1].at, 42);
    centralName.copy(central, 46);
    centralExtra.copy(central, 46 + centralName.length);
    centrals.push(central);
  }
  const localPart = Buffer.concat(locals.map((l) => l.buf));
  const centralPart = Buffer.concat(centrals);
  const tail = Buffer.alloc(22 + (eocd.comment ? eocd.comment.length : 0));
  tail.writeUInt32LE(0x06054b50, 0);
  tail.writeUInt16LE(eocd.disk ?? 0, 4);
  tail.writeUInt16LE(eocd.diskCd ?? 0, 6);
  tail.writeUInt16LE(eocd.countThisDisk ?? specs.length, 8);
  tail.writeUInt16LE(eocd.count ?? specs.length, 10);
  tail.writeUInt32LE(eocd.centralSize ?? centralPart.length, 12);
  tail.writeUInt32LE(eocd.centralOffset ?? localPart.length, 16);
  tail.writeUInt16LE(eocd.comment ? eocd.comment.length : 0, 20);
  if (eocd.comment) eocd.comment.copy(tail, 22);
  return Buffer.concat([localPart, centralPart, tail]);
}

const patch = (b, at, bytes) => { const c = Buffer.from(b); Buffer.from(bytes).copy(c, at); return c; };

// ---- 读侧用例 -----------------------------------------------------------------------------------------------------

const storeZip = (specs, eocd) => buildZip(specs, eocd);
const goodTwo = storeZip([
  { name: 'a.txt', data: Buffer.from('hello') },
  { name: 'b.txt', data: Buffer.from('world!') },
]);
const deflateArchive = zipWrite([{ name: 'x.txt', data: Buffer.from('x'.repeat(1000)) }]);

const utf8Name = Buffer.from('中文.txt', 'utf8');
const gbkName = Buffer.from([0xb2, 0xe2, 0xca, 0xd4, 0x2e, 0x74, 0x78, 0x74]); // 「测试.txt」的 GBK 字节
const asciiName = Buffer.from('test.txt');
const uniExtra = (() => {
  const n = Buffer.from('中文.txt', 'utf8');
  const e = Buffer.alloc(9 + n.length);
  e.writeUInt16LE(0x7075, 0);
  e.writeUInt16LE(5 + n.length, 2);
  e.writeUInt8(1, 4);
  e.writeUInt32LE(crc32(asciiName), 5);
  n.copy(e, 9);
  return e;
})();

const readCases = [
  // 正常
  { hex: hex(goodTwo) },
  { hex: hex(storeZip([{ name: utf8Name, data: Buffer.from('hi'), flags: 0x0800 }])) },
  { hex: hex(deflateArchive) },
  { hex: hex(storeZip([{ name: 'dir/', data: Buffer.alloc(0) }, { name: 'a/b/', data: Buffer.alloc(0) },
    { name: 'a/c.txt', data: Buffer.from('ok') }])) },
  { hex: hex(storeZip([{ name: gbkName, data: Buffer.from('gbk') }])) },
  { hex: hex(storeZip([{ name: asciiName, localExtra: uniExtra, centralExtra: uniExtra, data: Buffer.from('u') }])) },
  { hex: hex(storeZip([{ name: asciiName, centralExtra: uniExtra, data: Buffer.from('u') }])) },
  // 名字问题
  { hex: hex(storeZip([{ name: '../', data: Buffer.alloc(0) }])) },
  { hex: hex(storeZip([{ name: '/etc/passwd', data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: 'a\\b.txt', data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: 'C:/x.txt', data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: 'a//b.txt', data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: 'a/../b.txt', data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: '', data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: Buffer.alloc(256, 0x61), data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: Buffer.from([0xff, 0xfe]), data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: Buffer.from([0xff]), data: Buffer.from('x'), flags: 0x0800 }])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('1') }, { name: 'a.txt', data: Buffer.from('2') }])) },
  // 头字段
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x'), flags: 0x0001 }])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x'), localFlags: 0x0001 }])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x'), method: 99 }])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x'), localMethod: 99 }])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x') }], { count: 0xffff })) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x') }], { disk: 1 })) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x') }], { countThisDisk: 2 })) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x') }], { centralSize: 999 })) },
  { hex: hex(patch(goodTwo, goodTwo.length - 22 - 46 - 8, [0, 0, 0, 0])) },
  { hex: hex(patch(goodTwo, 0, [0, 0, 0, 0])) },
  { hex: hex(storeZip([{ name: 'a.txt', localName: Buffer.from('b.txt'), data: Buffer.from('x') }])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x'), crc: 0x12345678 }])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x'), rawSize: 9 }])) },
  // 结构 / 截断
  { hex: '' },
  { hex: hex(Buffer.alloc(10, 0x41)) },
  { hex: hex(Buffer.alloc(22)) },
  { hex: hex(Buffer.concat([goodTwo, Buffer.from([0])])) },
  { hex: hex(storeZip([{ name: 'a.txt', data: Buffer.from('x') }], { count: 2 })) },
  // 上限
  { hex: hex(goodTwo), limits: { maxEntries: 1 } },
  { hex: hex(goodTwo), limits: { maxFileBytes: 2 } },
  { hex: hex(deflateArchive), limits: { maxTotalBytes: 500 } },
  { hex: hex(storeZip([{ name: 'r.bin', data: lcg(400) }])), limits: { maxTotalBytes: 200 } },
  // 0x7075 的 CRC 不对：退回 UTF-8 名字
  { hex: hex(storeZip([{ name: asciiName, localExtra: patch(uniExtra, 5, [0, 0, 0, 0]), centralExtra: patch(uniExtra, 5, [0, 0, 0, 0]), data: Buffer.from('u') }])) },
];

const reads = readCases.map((c) => {
  const r = zipRead(hexBuf(c.hex), c.limits ?? {});
  if (!r.ok) return { ok: false, error: r.error };
  return { ok: true, names: r.entries.map((e) => e.name), data: r.entries.map((e) => hex(e.data)), skippedDirs: r.skippedDirs };
});

// ---- 名字解码（直接调） ------------------------------------------------------------------------------------------

const nameCases = [
  { name: hex(utf8Name), extra: '', flags: 0x0800 },
  { name: hex(utf8Name), extra: '', flags: 0 },
  { name: hex(gbkName), extra: '', flags: 0 },
  { name: hex(Buffer.from([0xff, 0xfe])), extra: '', flags: 0 },
  { name: hex(Buffer.from([0xff])), extra: '', flags: 0x0800 },
  { name: hex(asciiName), extra: hex(uniExtra), flags: 0 },
  { name: hex(asciiName), extra: hex(patch(uniExtra, 5, [9, 9, 9, 9])), flags: 0 },
  { name: hex(Buffer.alloc(0)), extra: '', flags: 0 },
];

const names = nameCases.map((c) => {
  const r = decodeEntryName(hexBuf(c.name), c.extra ? hexBuf(c.extra) : Buffer.alloc(0), c.flags);
  return r.ok ? { ok: true, name: r.name } : { ok: false };
});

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

const spec = {
  writeEntries: writeCases.map((c) => c.entries.map((e) => ({ name: e.name, data: hex(e.data ?? Buffer.alloc(0)) }))),
  deflated,
  readCases,
  nameCases,
};
const out = { writes, reads, names };
const checks = [{ name: 'zip', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
