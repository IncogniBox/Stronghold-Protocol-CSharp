// tools/dump-forgeplan.mjs — `planForgeImport` 的计划层对拍基线（第 668 批）。
//
//   node tools/dump-forgeplan.mjs
//
// 用当前发行包的 `forgeImport.js` 跑 test/fixtures/forge 的三个包（numbers / skin / mixed）：
//   { dataDir: <app>/data, vanilla: null, scripts: false, parse: null }
// 只比**计划**（meta + roles），不写盘、不打包；media 的字节用 sha256 代替。
import { writeFileSync, mkdirSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = resolve(argOf('--app') || join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const { planForgeImport, readUntrustedDir } = await import(pathToFileURL(join(appDir, 'server', 'plugins', 'forgeImport.js')).href);

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/forgeplan.dump.json');
const dataDir = join(appDir, 'data');

const f64 = new Float64Array(1);
const u64 = new BigUint64Array(f64.buffer);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => (v === null || v === undefined ? 'null'
  : typeof v === 'number' ? bits(v)
    : typeof v === 'boolean' ? (v ? 'true' : 'false')
      : typeof v === 'string' ? JSON.stringify(v)
        : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
          : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);
const sha256 = (b) => createHash('sha256').update(b).digest('hex');

const fixtures = {
  numbers: join(appDir, 'test', 'fixtures', 'forge', 'numbers-pack'),
  skin: join(appDir, 'test', 'fixtures', 'forge', 'skin-pack'),
  mixed: join(appDir, 'test', 'fixtures', 'forge', 'mixed-pack'),
  // 官方派生：棋子点名本安装没有的官方干员，计划和报告都走本地 .cache 表。
  official: join(ROOT, 'reference', 'fixtures', 'forge-official-pack'),
};

const cases = [];
for (const [label, dir] of Object.entries(fixtures)) {
  const files = readUntrustedDir(dir);
  let out;
  try {
    const planned = planForgeImport(files, { dataDir, vanilla: null, scripts: false, parse: null });
    const meta = { ...planned.meta, media: [...planned.meta.media.entries()].map(([k, v]) => [k, sha256(v)]) };
    out = { ok: true, roles: planned.roles, meta };
  } catch (e) {
    out = { ok: false, code: e?.code ?? null, detail: e?.detail ?? String(e?.message ?? e) };
  }
  cases.push({ spec: { kind: 'plan', label, dir, dataDir, scripts: false }, out: canon(out) });
}

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: cases }, null, 2) + '\n');
console.log(`forge 计划层：${cases.length} 项 → ${OUT}`);
