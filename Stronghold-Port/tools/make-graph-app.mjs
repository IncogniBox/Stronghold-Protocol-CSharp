// tools/make-graph-app.mjs — 生成依赖裁决对拍用的合成 app（`artifacts/graph-app`）。
//
// 包都是 dev-ext 试验场关卡的副本（只改 id / name）：
//   * alpha   —— 与 beta 互斥（`conflicts`），id 更小 ⇒ 保留；
//   * beta    —— 被 alpha 的互斥声明判负 ⇒ 拒绝；
//   * gamma   —— 依赖一个不存在的包 ⇒ 拒绝；
//   * delta   —— 操作者登记册里被**禁用** ⇒ 不装载；
//   * epsilon —— 依赖 delta ⇒ 因为 delta 不在，按「缺依赖」级联拒绝。
// JS 的期望值由 `applyModRegistry` → `adjudicatePackGraph` → `loadData(..., { excludePacks })` 给出。
import { mkdirSync, readFileSync, writeFileSync, existsSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const outDir = process.argv[3] || path.join('artifacts', 'graph-app');
const workshop = path.join(outDir, 'workshop');

const source = JSON.parse(readFileSync(path.join(appDir, 'workshop', 'dev-ext', 'stages.json'), 'utf8'));
const template = source.dev_full_sim;

const packs = [
  { id: 'alpha', make: (rec) => { rec.id = 'graph_alpha_stage'; rec.name = '图裁决 A'; }, extra: { conflicts: [{ id: 'beta' }] }, bgm: 'alpha' },
  { id: 'beta', make: (rec) => { rec.id = 'graph_beta_stage'; rec.name = '图裁决 B'; }, extra: {}, bgm: 'beta' },
  { id: 'gamma', make: (rec) => { rec.id = 'graph_gamma_stage'; rec.name = '图裁决 C'; }, extra: { dependencies: [{ id: 'missing' }] }, bgm: null },
  { id: 'delta', make: (rec) => { rec.id = 'graph_delta_stage'; rec.name = '图裁决 D'; }, extra: {}, bgm: 'delta' },
  { id: 'epsilon', make: (rec) => { rec.id = 'graph_epsilon_stage'; rec.name = '图裁决 E'; }, extra: { dependencies: [{ id: 'delta' }] }, bgm: null },
];

for (const pack of packs) {
  const dir = path.join(workshop, pack.id);
  mkdirSync(dir, { recursive: true });
  const rec = JSON.parse(JSON.stringify(template));
  pack.make(rec);
  writeFileSync(path.join(dir, 'stages.json'), JSON.stringify({ [rec.id]: rec }, null, 2));
  if (pack.bgm) {
    // 一首空字节的 mp3：足够让 `/api/music` / `/workshop-assets/` 表态（保留的包 200、被拒的包 404）。
    mkdirSync(path.join(dir, 'assets', 'bgm'), { recursive: true });
    writeFileSync(path.join(dir, 'assets', 'bgm', pack.bgm + '.mp3'), Buffer.alloc(0));
  }
  writeFileSync(path.join(dir, 'pack.json'), JSON.stringify({
    id: pack.id,
    name: '图裁决 ' + pack.id,
    version: '1.0.0',
    author: '依赖裁决对拍',
    gameVersion: '0.3.1',
    description: '依赖 / 冲突装载期裁决（adjudicatePackGraph）的对拍包。',
    content: ['stages'],
    // 带 `assets/` 目录的包要声明 licence（JS `ASSETS_NEED_LICENSE`）。
    ...(pack.bgm ? { license: 'CC0-1.0' } : {}),
    ...pack.extra,
  }, null, 2));
}

if (!existsSync(path.join(outDir, 'data'))) {
  console.error('缺少 data/（先建目录联接：data/public/server/shared → 发行包）');
  process.exit(2);
}

// 操作者登记册：delta 被明确禁用（alpha 写一条 enabled，验证「启用的显式条目 = 不动作」）。
mkdirSync(path.join(outDir, 'state'), { recursive: true });
writeFileSync(path.join(outDir, 'state', 'mod-registry.json'), JSON.stringify({
  version: 1,
  packs: {
    alpha: { state: 'enabled', installedAt: '2026-11-26T00:00:00.000Z' },
    delta: { state: 'disabled', installedAt: '2026-11-26T00:00:00.000Z', source: 'delta', digest: '0'.repeat(64) },
  },
}, null, 2) + '\n');

console.log('graph-app ready:', packs.map((p) => p.id).join(', '));
