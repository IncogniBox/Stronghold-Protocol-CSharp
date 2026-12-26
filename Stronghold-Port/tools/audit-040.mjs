// tools/audit-040.mjs — 0.4 引擎 dump 审计（0.4 代码 + 0.4 数据）。
//
//   node tools/audit-040.mjs [--fix-stride] [--write] dump-tokens dump-status ...
//
// 对每个 `tools/<name>.mjs`：复制到 %TEMP%，把 `../reference/app/server|shared/` 的 import 改指
// 上游 v0.4.2，ROOT 固定为仓库，OUT 改到 %TEMP%，dataDir 指 `reference/app/data`（已切到 0.4 默认数据）；
// 跑通后与 `reference/parity/<同名>.dump.json` 逐项比较，打印差异数与前三处上下文。
// `--write`：把这次的 0.4 输出直接写回基线（数据切换后重建基线用），随后仍打印一次比较。
//
// 夹具里若自己写 `tileR * 60 + tileC` 之类的键（0.3.1 画布 stride），在 0.4 下会是「幽灵占位」；
// 加 `--fix-stride` 会把临时副本里的 `* 60 +` 换成 0.4 的 `* 21 +`。
import { readFileSync, writeFileSync, existsSync, readdirSync, statSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { resolve, join } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const UPSTREAM = process.env.SP_UPSTREAM_040 || 'D:/Stronghold-Protocol/上游/v0.4.2';
const UP_URL = 'file:///' + encodeURI(UPSTREAM).replace(/^file:\/\/\//, '');

const args = process.argv.slice(2);
const fixStride = args.includes('--fix-stride');
const writeBaseline = args.includes('--write');
const tools = args.filter((a) => a !== '--fix-stride' && a !== '--write');

function pickList(x) {
  return Array.isArray(x.items) ? x.items : Array.isArray(x.checks) ? x.checks : null;
}

function strOf(item) {
  return item.want ?? item.out ?? null;
}

/** 部分工具自己 `writeFileSync` 到 reference/parity（不是标准 OUT 变量）：跑前记 mtime，跑后报警。 */
const parityDir = join(ROOT, 'reference/parity');
function parityMtimes() {
  const m = new Map();
  for (const f of readdirSync(parityDir)) {
    if (!f.endsWith('.json')) continue;
    try { m.set(f, statSync(join(parityDir, f)).mtimeMs); } catch { /* ignore */ }
  }
  return m;
}
function warnTouched(before) {
  const after = parityMtimes();
  const touched = [];
  for (const [f, t] of after) if (before.get(f) !== t) touched.push(f);
  if (touched.length) {
    console.log('WARNING: 该工具直接写了 reference/parity：' + touched.join(', ')
      + ' —— 如果内容变了，用 `git checkout -- reference/parity/<文件>` 还原');
  }
}

for (const tool of tools) {
  const srcPath = join(ROOT, 'tools', tool + '.mjs');
  if (!existsSync(srcPath)) { console.log(tool, 'NO TOOL'); continue; }
  let s = readFileSync(srcPath, 'utf8');
  const m = s.match(/reference\/parity\/([A-Za-z0-9._-]+\.json)/)
    || s.match(/reference\/parity['"]\s*,\s*['"]([A-Za-z0-9._-]+\.json)['"]/);
  const parityName = m ? m[1] : null;
  s = s.replaceAll("'../reference/app/server/", `'${UP_URL}/server/`);
  s = s.replaceAll("'../reference/app/shared/", `'${UP_URL}/shared/`);
  s = s.replaceAll("'../reference/app/public/", `'${UP_URL}/public/`);
  s = s.replace("const ROOT = resolve(import.meta.dirname, '..');", `const ROOT = ${JSON.stringify(ROOT)};`);
  s = s.replace(/const OUT = resolve\(ROOT, ['"]reference\/parity\/[^'"]+['"]\);/, `const OUT = process.env.TEMP + '/${tool}-040.dump.json';`);
  s = s.replace(/const OUT = resolve\(ROOT, ['"]reference\/parity['"], ['"]([^'"]+)['"]\);/, `const OUT = process.env.TEMP + '/${tool}-040.dump.json';`);
  s = s.replace(/const dataDir = resolve\(ROOT, ['"]reference\/app\/data['"]\);/, `const dataDir = ${JSON.stringify(join(ROOT, 'reference/app/data'))};`);
  s = s.replace(/const dir = resolve\(ROOT, ['"]reference\/app\/data['"]\);/, `const dir = ${JSON.stringify(join(ROOT, 'reference/app/data'))};`);
  if (fixStride) s = s.replaceAll('* 60 +', '* 21 +');
  const tmp = join(process.env.TEMP, tool + '-040.mjs');
  writeFileSync(tmp, s, 'utf8');
  // 夹具常用同目录的 tools/stub-*.mjs 与 *-loader.mjs（相对路径解析）：一并复制到 %TEMP%
  let loaderArg = [];
  for (const f of readdirSync(join(ROOT, 'tools'))) {
    if (/^stub-.*\.mjs$/.test(f)) {
      writeFileSync(join(process.env.TEMP, f), readFileSync(join(ROOT, 'tools', f)));
    }
  }
  const lm = s.match(/--experimental-loader\s+\.\/tools\/([A-Za-z0-9._-]+\.mjs)/);
  if (lm) {
    writeFileSync(join(process.env.TEMP, lm[1]), readFileSync(join(ROOT, 'tools', lm[1])));
    loaderArg = ['--experimental-loader', 'file:///' + join(process.env.TEMP, lm[1]).replaceAll('\\', '/')];
  }

  const before = parityMtimes();
  try {
    const out = execFileSync('node', [...loaderArg, tmp], {
      encoding: 'utf8', timeout: 300000, env: { ...process.env, SP_UPSTREAM_040: UPSTREAM },
    });
    console.log(tool, 'OK', out.trim().split('\n').pop());
  } catch (e) {
    console.log(tool, 'RUN-ERR', String(e.stdout || e.stderr || e.message).split('\n').slice(-2).join(' | ').slice(0, 300));
    warnTouched(before);
    continue;
  }
  warnTouched(before);
  const outFile = join(process.env.TEMP, tool + '-040.dump.json');
  if (!parityName || !existsSync(join(ROOT, 'reference/parity', parityName)) || !existsSync(outFile)) {
    console.log(tool, 'no baseline to compare');
    continue;
  }
  if (writeBaseline) {
    writeFileSync(join(ROOT, 'reference/parity', parityName), readFileSync(outFile));
    console.log(tool, 'baseline rewritten', parityName);
  }
  const a = pickList(JSON.parse(readFileSync(join(ROOT, 'reference/parity', parityName), 'utf8')));
  const b = pickList(JSON.parse(readFileSync(outFile, 'utf8')));
  if (!a || !b) { console.log(tool, 'shape is not items/checks'); continue; }
  const mb = new Map(b.map((c) => [c.name, c]));
  let diff = 0, missing = 0;
  const samples = [];
  for (const c of a) {
    const d = mb.get(c.name);
    if (!d) { missing++; continue; }
    const ca = strOf(c), cb = strOf(d);
    if (ca === cb) continue;
    diff++;
    if (samples.length < 3) {
      let i = 0;
      while (i < Math.min(ca.length, cb.length) && ca[i] === cb[i]) i++;
      const s0 = Math.max(0, i - 70);
      samples.push(`  ${c.name}\n    cur ${ca.slice(s0, i + 130)}\n    new ${cb.slice(s0, i + 130)}`);
    }
  }
  console.log(`${tool} compare: total=${a.length} diff=${diff} missing=${missing}`);
  for (const line of samples) console.log(line);
}
