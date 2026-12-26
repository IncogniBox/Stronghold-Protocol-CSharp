// tools/parity040.mjs — 用 0.4 目标基线跑对拍（不切换仓库里的 reference/parity）。
//
//   node tools/parity040.mjs [--refresh]
//
// 在 %TEMP%/sp040-root 下搭一个“影子根目录”：
//   reference/app      ← 复制自仓库（首次）
//   reference/fixtures ← 复制自仓库（首次）
//   reference/parity   ← 复制自仓库（首次；--refresh 强制重新复制）
// 然后把 `reference/parity-040/` 里的同名基线覆盖进去，再对影子根目录跑 Stronghold.Sim.Parity。
// 这样仓库里的 0.3.1 基线保持绿色，同时可以看到“离 0.4 目标还差哪些用例”。
import { cpSync, existsSync, mkdirSync, readdirSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { execFileSync } from 'node:child_process';

const ROOT = resolve(import.meta.dirname, '..');
const REF = join(ROOT, 'reference');
const STAGE = join(REF, 'parity-040');
const TEMP_ROOT = join(process.env.TEMP, 'sp040-root');
const TEMP_REF = join(TEMP_ROOT, 'reference');
const refresh = process.argv.includes('--refresh');

function ensureCopy(src, dst) {
  if (existsSync(dst) && !refresh) return;
  cpSync(src, dst, { recursive: true, force: true });
}

mkdirSync(TEMP_REF, { recursive: true });
ensureCopy(join(REF, 'app'), join(TEMP_REF, 'app'));
ensureCopy(join(REF, 'fixtures'), join(TEMP_REF, 'fixtures'));
ensureCopy(join(REF, 'parity'), join(TEMP_REF, 'parity'));

// 0.4 目标基线覆盖
let overlaid = 0;
if (existsSync(STAGE)) {
  for (const f of readdirSync(STAGE)) {
    if (!f.endsWith('.json')) continue;
    cpSync(join(STAGE, f), join(TEMP_REF, 'parity', f), { force: true });
    overlaid++;
  }
}
console.log('shadow root: ' + TEMP_ROOT + '  overlaid ' + overlaid + ' baseline(s) from reference/parity-040');

execFileSync('dotnet', ['run', '--project', join(ROOT, 'src', 'Stronghold.Sim.Parity'), '-c', 'Release', '--', TEMP_ROOT], {
  cwd: ROOT, stdio: 'inherit',
});
