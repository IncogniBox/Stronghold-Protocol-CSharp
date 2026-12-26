// tools/make-largeassets-app.mjs — 生成 `server/largeAssets.js` 对拍用的合成 app（假 `tools/large-assets.mjs`）。
//
//   * `artifacts/largeassets-app` —— 能跑：--list 回一份清单；--repair 打一组 NDJSON 事件后正常退出；
//   * `artifacts/largeassets-off` —— 同一个服务器用 `SP_LARGE_ASSETS=off` 起（状态 off / 重下 DISABLED），
//     它的 --list 永远失败（端点 ⇒ 503 LIST_UNAVAILABLE）。
// 两个 app 的 `public` / `server` / `shared` 都是指向发行包的目录联接，`data` / `workshop` 为空（本批不读它们）。
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');

const FAKE = `import { appendFileSync } from 'node:fs';
appendFileSync(new URL('./.calls.log', import.meta.url), process.argv.slice(2).join(' ') + '\\n');
const args = process.argv.slice(2);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
if (args.includes('--list')) {
  console.log(JSON.stringify({ type: 'list', totals: { files: 2, bytes: 10, needBytes: 0, sha: 0, longer: 0 }, groups: [{ id: 'local/scene', files: 2 }], files: [{ rel: 'assets/local/a.bin', bytes: 10 }] }));
  process.exit(0);
}
console.log(JSON.stringify({ type: 'snapshot', files: 2 })); await sleep(80);
console.log(JSON.stringify({ type: 'plan', totals: { needBytes: 10 } })); await sleep(80);
console.log(JSON.stringify({ type: 'start', total: 1, expectedBytes: 10, base: 'http://fake' })); await sleep(80);
console.log(JSON.stringify({ type: 'file', rel: 'assets/local/a.bin', size: 10, status: 'ok', sha: true })); await sleep(80);
console.log(JSON.stringify({ type: 'progress', done: 1, total: 1, receivedBytes: 10, expectedBytes: 10, bytesPerSec: 100 })); await sleep(80);
console.log(JSON.stringify({ type: 'done', repaired: 1, failed: 0 }));
process.exit(0);
`;

const FAIL_LIST = `import { appendFileSync } from 'node:fs';
appendFileSync(new URL('./.calls.log', import.meta.url), process.argv.slice(2).join(' ') + '\\n');
console.error('fake: no manifest');
process.exit(1);
`;

function scaffold(dir, tool) {
  rmSync(dir, { recursive: true, force: true });
  mkdirSync(dir, { recursive: true });
  for (const d of ['public', 'server', 'shared']) symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
  mkdirSync(path.join(dir, 'workshop'), { recursive: true });
  mkdirSync(path.join(dir, 'data'), { recursive: true });
  mkdirSync(path.join(dir, 'tools'), { recursive: true });
  writeFileSync(path.join(dir, 'tools', 'large-assets.mjs'), tool);
}

const app = path.join(root, 'largeassets-app');
scaffold(app, FAKE);
const off = path.join(root, 'largeassets-off');
scaffold(off, FAIL_LIST);

console.log('largeassets apps ready:', app, off);
