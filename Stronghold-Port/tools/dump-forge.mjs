// tools/dump-forge.mjs — forgeImport.js 输入层与纯工具层的对拍基线（第 667 批）。
//
//   node tools/dump-forge.mjs
//
// 三组：
//   ① stableJson：对象键递归排序（数组保序）；
//   ② forgeIdToPluginId：Forge 包 id / --id → 插件 id；
//   ③ readUntrustedZip：用小 zip 构造器造出正常包 / 包装目录 / 重名 / 大小写冲突 / 路径前缀 / 穿越 /
//      绝对路径 / 加密标记 / 数据描述符标记 / 链接模式 / 未知压缩 / CRC 不符 / ZIP64 等，记录「文件表（名字+sha256）」
//      或「错误码 + 文字」。
// 输出：reference/parity/forge.dump.json（checks: [{spec, out}]，out 为 JSON 文本）。
import { writeFileSync, mkdirSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { deflateRawSync } from 'node:zlib';

// `reference/app` 只是对拍用的一小块 JS 快照（没有 plugins/）；forge 直接对当前发行包取基线。
const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = resolve(argOf('--app') || join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const { stableJson, forgeIdToPluginId, readUntrustedZip, readUntrustedDir } =
  await import(pathToFileURL(join(appDir, 'server', 'plugins', 'forgeImport.js')).href);
const { planForgeRecords, rewriteForgeIds } =
  await import(pathToFileURL(join(appDir, 'server', 'plugins', 'forgeRecords.js')).href);

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/forge.dump.json');

const f64 = new Float64Array(1);
const u64 = new BigUint64Array(f64.buffer);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => (v === null || v === undefined ? 'null'
  : typeof v === 'number' ? bits(v)
    : typeof v === 'boolean' ? (v ? 'true' : 'false')
      : typeof v === 'string' ? JSON.stringify(v)
        : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
          : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

const crcTable = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    t[n] = c >>> 0;
  }
  return t;
})();
const crc32 = (buf) => {
  let c = 0xffffffff;
  for (const b of buf) c = crcTable[(c ^ b) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
};

/**
 * 最小 zip 构造器（本地头 + 中央目录，无注释）。`entries` 每项：
 * { name, data(Buffer|string), method=0|8, flags=0, external=0, crc?, comp?(Buffer) }
 */
function buildZip(entries, { zip64Locator = false, badEocd = false } = {}) {
  const locals = [];
  const centrals = [];
  let off = 0;
  for (const e of entries) {
    const data = Buffer.isBuffer(e.data) ? e.data : Buffer.from(String(e.data ?? ''), 'utf8');
    const method = e.method ?? 0;
    const comp = e.comp ?? (method === 8 ? deflateRawSync(data) : data);
    const crc = e.crc ?? crc32(data);
    const name = Buffer.from(e.name, 'utf8');
    const flags = e.flags ?? 0;
    const external = e.external ?? 0;
    const lh = Buffer.alloc(30);
    lh.writeUInt32LE(0x04034b50, 0);
    lh.writeUInt16LE(20, 4);
    lh.writeUInt16LE(flags, 6);
    lh.writeUInt16LE(method, 8);
    lh.writeUInt16LE(0, 10);
    lh.writeUInt16LE(0, 12);
    lh.writeUInt32LE(crc, 14);
    lh.writeUInt32LE(comp.length, 18);
    lh.writeUInt32LE(data.length, 22);
    lh.writeUInt16LE(name.length, 26);
    lh.writeUInt16LE(0, 28);
    const local = Buffer.concat([lh, name, comp]);
    const ch = Buffer.alloc(46);
    ch.writeUInt32LE(0x02014b50, 0);
    ch.writeUInt16LE(20, 4);
    ch.writeUInt16LE(20, 6);
    ch.writeUInt16LE(flags, 8);
    ch.writeUInt16LE(method, 10);
    ch.writeUInt16LE(0, 12);
    ch.writeUInt16LE(0, 14);
    ch.writeUInt32LE(crc, 16);
    ch.writeUInt32LE(comp.length, 20);
    ch.writeUInt32LE(data.length, 24);
    ch.writeUInt16LE(name.length, 28);
    ch.writeUInt16LE(0, 30);
    ch.writeUInt16LE(0, 32);
    ch.writeUInt16LE(0, 34);
    ch.writeUInt16LE(0, 36);
    ch.writeUInt32LE(external >>> 0, 38);
    ch.writeUInt32LE(off, 42);
    centrals.push(Buffer.concat([ch, name]));
    locals.push(local);
    off += local.length;
  }
  const cd = Buffer.concat(centrals);
  const eocd = Buffer.alloc(22);
  eocd.writeUInt32LE(0x06054b50, 0);
  eocd.writeUInt16LE(entries.length, 8);
  eocd.writeUInt16LE(entries.length, 10);
  eocd.writeUInt32LE(cd.length, 12);
  eocd.writeUInt32LE(off, 16);
  const parts = [...locals, cd];
  if (zip64Locator) {
    const loc = Buffer.alloc(20);
    loc.writeUInt32LE(0x07064b50, 0);
    parts.push(loc);
  }
  if (badEocd) eocd.writeUInt16LE(9, 20); // 注释长度落不到末尾 ⇒ 不是 EOCD
  parts.push(eocd);
  return Buffer.concat(parts);
}

const sha256 = (b) => createHash('sha256').update(b).digest('hex');
const packJson = JSON.stringify({ id: 'Demo_Pack', name: 'Demo' });

const zipCases = [
  ['正常包（store + deflate）', buildZip([
    { name: 'pack.json', data: packJson },
    { name: 'chars/a.png', data: 'png-bytes' },
    { name: 'kits/x.js', data: '// kit', method: 8 },
  ])],
  ['包装目录', buildZip([
    { name: 'pack/', data: '' },
    { name: 'pack/pack.json', data: packJson },
    { name: 'pack/sub/b.txt', data: 'hi' },
  ])],
  ['重名条目', buildZip([
    { name: 'pack.json', data: packJson },
    { name: 'a.txt', data: '1' },
    { name: 'a.txt', data: '2' },
  ])],
  ['大小写冲突', buildZip([
    { name: 'pack.json', data: packJson },
    { name: 'Art.png', data: '1' },
    { name: 'art.png', data: '2' },
  ])],
  ['文件路径是另一个的前缀', buildZip([
    { name: 'pack.json', data: packJson },
    { name: 'a', data: '1' },
    { name: 'a/b', data: '2' },
  ])],
  ['路径穿越', buildZip([
    { name: 'pack.json', data: packJson },
    { name: '../evil', data: 'x' },
  ])],
  ['绝对路径', buildZip([
    { name: 'pack.json', data: packJson },
    { name: '/abs.txt', data: 'x' },
  ])],
  ['加密标记', buildZip([
    { name: 'pack.json', data: packJson, flags: 0x1 },
  ])],
  ['数据描述符标记', buildZip([
    { name: 'pack.json', data: packJson, flags: 0x8 },
  ])],
  ['链接模式', buildZip([
    { name: 'pack.json', data: packJson },
    { name: 'link', data: 'x', external: 0o120000 << 16 },
  ])],
  ['未知压缩方法', buildZip([
    { name: 'pack.json', data: packJson },
    { name: 'z.bin', data: 'x', method: 9, comp: Buffer.from('x') },
  ])],
  ['CRC 不符', buildZip([
    { name: 'pack.json', data: packJson, crc: 0x12345678 },
  ])],
  ['ZIP64 locator', buildZip([{ name: 'pack.json', data: packJson }], { zip64Locator: true })],
  ['EOCD 注释长度不落末尾', buildZip([{ name: 'pack.json', data: packJson }], { badEocd: true })],
  ['空字节', Buffer.alloc(0)],
];

const cases = [];

// ① stableJson
{
  const values = [
    { b: 1, a: { d: 4, c: [3, { z: 1, y: 2 }] } },
    [{ x: 1 }, 'str', 2, true, null],
    {},
  ];
  cases.push({
    spec: { kind: 'stableJson', values },
    out: canon(values.map((v) => JSON.stringify(stableJson(v)))),
  });
}

// ② forgeIdToPluginId
{
  const raws = [null, '', 'Demo_Pack', 'My Great Pack!', '---a---', 'A_B__C', 'ok-id', 'x'.repeat(40), '中文', 42];
  cases.push({ spec: { kind: 'ids', raws }, out: canon(raws.map((r) => forgeIdToPluginId(r))) });
}

// ③ readUntrustedZip
for (const [label, buf] of zipCases) {
  let out;
  try {
    const files = await readUntrustedZip(buf);
    out = {
      ok: true,
      files: [...files.entries()].map(([name, data]) => [name, sha256(data)]),
    };
  } catch (e) {
    out = { ok: false, code: e?.code ?? null, detail: e?.detail ?? String(e?.message ?? e) };
  }
  cases.push({ spec: { kind: 'zip', label, b64: buf.toString('base64') }, out: canon(out) });
}

// ④ rewriteForgeIds
{
  const ids = [['old_bond', 'bond_x_demo_old_bond'], ['chess_1_a', 'chess_x_demo_1_a'], ['sk_1', 'skx_demo_1']];
  const values = [
    { name: 'old_bond', desc: 'see old_bond', effectKey: 'old_bond', base: 'chess_1_a' },
    { variants: { old_bond: { id: 'sk_1' } }, list: ['old_bond', 'keep', 'chess_1_a,sk_1'] },
    ['old_bond', { nested: 'chess_1_a' }],
    { note: 'old_bond', flavor: 'chess_1_a' },
  ];
  const map = new Map(ids);
  cases.push({
    spec: { kind: 'rewrite', ids, values },
    out: canon(values.map((v) => JSON.stringify(rewriteForgeIds(v, map)))),
  });
}

// ⑤ planForgeRecords
{
  const official = {
    effects: { eff_atk: { effectId: 'eff_atk', buffs: [{ key: 'atk' }, { key: 'def' }] } },
    garrisons: { g_official: { garrisonId: 'g_official', effectKey: 'eff_atk' } },
    items: { item_official: { id: 'item_official', buffs: [{ key: 'atk', bbStr: { key: 'atk' } }, { key: 'def', bbStr: { key: 'def' } }] } },
    bands: { band_official: { bandId: 'band_official', buffs: [{ key: 'atk' }] } },
    bonds: { bond_official: { bondId: 'bond_official', thresholds: [1] } },
  };
  const pack = {
    bonds: {
      bond_ok: { name: 'Bond OK', desc: 'd', thresholds: [{ count: 2 }] },
      bond_behavior: { name: 'B', thresholds: [1], buffs: [{ key: 'atk', bbStr: { key: 'atk' } }], bb: { x: 1 }, desc: 'dd' },
      bond_bad: { name: 'No thresholds' },
      bond_official: { name: 'skip because official' },
    },
    effects: {
      effect_ok: { effectId: 'effect_ok', name: 'E', buffs: [{ key: 'atk' }] },
      effect_bad: { effectId: 'effect_bad', name: 'E2', buffs: [{ key: 'zzz' }] },
    },
    garrisons: {
      grant: { garrisonId: 'grant', effectKey: 'custom_grant_item_on_acquire', eventType: 'SERVER_GAIN', bb: { count: 2 }, bbStr: { item: 'item_official' } },
      grant_bad_count: { garrisonId: 'g2', effectKey: 'custom_grant_item_on_acquire', eventType: 'SERVER_GAIN', bb: { count: 0 }, bbStr: { item: 'x' } },
      via_base: { garrisonId: 'g3', effectRef: 'g_official' },
      missing: { garrisonId: 'g4', name: 'none' },
    },
    traits: { trait_ok: { garrisonId: 't1', effectRef: 'g_official', name: 'T' } },
    items: {
      item_by_buffs: { id: 'i1', name: 'I', buffs: [{ key: 'atk', bbStr: { key: 'atk' } }], params: { p: 1 } },
      item_bad_buff: { id: 'i2', name: 'I2', buffs: [{ key: 'atk', bbStr: { key: 'nope' } }] },
      item_with_base: { id: 'i3', effectRef: 'eff_atk', name: 'I3' },
      item_official: { id: 'item_official', buffs: [] },
    },
    bands: {
      band_ok: { bandId: 'b1', base: 'band_official', name: 'B1' },
      band_bad: { bandId: 'b2', base: 'missing_base', buffs: [{ key: 'atk' }] },
    },
    tokens: {
      token_ok: { tokenId: 't1', stats: { maxHp: 1 }, rangeGrid: [[0, 0]] },
      token_bad: { tokenId: 't2', stats: { maxHp: 1 } },
    },
  };
  const skipped = [];
  const assumed = [];
  const allocate = (prefix, id) => `${prefix}_${id}`;
  const got = planForgeRecords({
    read: (file) => pack[file] ?? null,
    table: (name) => official[name] ?? null,
    allocate,
    skip: (p, zh, en, code, kind) => skipped.push([p, zh, en, code ?? null, kind ?? null]),
    assume: (what, zh, en) => assumed.push([what, zh, en]),
  });
  const out = {
    records: got.records,
    ids: [...got.ids.entries()],
    handled: [...got.handled],
    additions: [...got.additions.entries()],
    skipped,
    assumed,
  };
  cases.push({ spec: { kind: 'records', pack, official }, out: canon(out) });
}

// ⑥ readUntrustedDir（真实临时目录；spec 交给 C# 复刻同一棵树）
{
  const { mkdtempSync, mkdirSync: mkdir, writeFileSync, linkSync, symlinkSync, rmSync } = await import('node:fs');
  const { tmpdir } = await import('node:os');
  const dirCases = [
    ['普通目录', [
      { kind: 'file', name: 'pack.json', text: '{"id":"Demo_Pack"}' },
      { kind: 'dir', name: 'chars' },
      { kind: 'file', name: 'chars/a.png', text: 'png' },
      { kind: 'dir', name: 'chars/sub' },
      { kind: 'file', name: 'chars/sub/note.txt', text: 'hi' },
    ]],
    ['单层包装目录', [
      { kind: 'dir', name: 'wrap' },
      { kind: 'file', name: 'wrap/pack.json', text: '{"id":"W"}' },
      { kind: 'file', name: 'wrap/x.txt', text: 'x' },
    ]],
    ['硬链接', [
      { kind: 'file', name: 'a.txt', text: 'a' },
      { kind: 'hardlink', name: 'y.txt', target: 'a.txt' },
    ]],
    ['目录太深', Array.from({ length: 34 }, (_, i) => ({ kind: 'dir', name: Array.from({ length: i + 1 }, (_, j) => 'd' + j).join('/') }))],
    ['空目录', []],
    ['符号链接', [
      { kind: 'file', name: 'pack.json', text: '{}' },
      { kind: 'symlink', name: 'link', target: 'pack.json' },
    ]],
  ];
  for (const [label, entries] of dirCases) {
    const base = mkdtempSync(join(tmpdir(), 'forge-dir-'));
    let skippedSymlink = false;
    try {
      for (const e of entries) {
        const abs = join(base, e.name);
        if (e.kind === 'dir') mkdir(abs, { recursive: true });
        else if (e.kind === 'file') { mkdir(join(abs, '..'), { recursive: true }); writeFileSync(abs, e.text); }
        else if (e.kind === 'hardlink') linkSync(join(base, e.target), abs);
        else if (e.kind === 'symlink') {
          try { symlinkSync(join(base, e.target), abs); } catch { skippedSymlink = true; }
        }
      }
      let out;
      if (skippedSymlink) out = { skipped: 'symlink not permitted' };
      else {
        try {
          const files = readUntrustedDir(base);
          out = { ok: true, files: [...files.entries()].map(([name, data]) => [name, sha256(data)]).sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)) };
        } catch (e) {
          out = { ok: false, code: e?.code ?? null, detail: e?.detail ?? String(e?.message ?? e) };
        }
      }
      cases.push({ spec: { kind: 'dir', label, entries }, out: canon(out) });
    } finally {
      rmSync(base, { recursive: true, force: true });
    }
  }
}

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: cases }, null, 2) + '\n');
console.log(`forge 输入层：${cases.length} 项 → ${OUT}`);
