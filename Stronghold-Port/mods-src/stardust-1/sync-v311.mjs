// mods-src/stardust-1/sync-v311.mjs
// 跟进官方第三期下半（act3autochess@V3_1_1）。2026-12-16 维护者决定：
//   · 第一类「官方下半改过、星尘还停在上半」的数据全部同步（Boss / 卫戍 / 敌人 / 效果 / 谢拉格盟约 /
//     关卡权重 / 选择池 / 阵营 / BGM / 装备编号），并顺带修正风丸「纸偶」、凯瑟琳「爬行号」的召唤物绑定；
//   · 干员模组等级全部改回官方（status.equipLevel 与 module.level/active），不再是「按阶级 +1」；
//   · 夕保留星尘重做版，9 名干员的星尘自建羁绊成员保留；星尘自建棋子 / 盟约 / 装备 / 策略 / 卫戍原样保留。
//
// 判定规则（三方差分）：星尘某条 == 上半（v3_1）且下半不同 → 视为「停在上半」，换成下半；
// 星尘与上下半都不同 → 星尘自改，保留；星尘没有、下半有 → 官方新增，补上；星尘独有 → 保留。
//
// 用法：node mods-src/stardust-1/sync-v311.mjs [--dry]
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions');
const read = (dir, name) => JSON.parse(readFileSync(join(VDIR, dir, `${name}.json`), 'utf8').replace(/^\uFEFF/, ''));
/** 深比较用的规范串（键排序；数组保持顺序） */
const canon = (v) => {
  if (Array.isArray(v)) return `[${v.map(canon).join(',')}]`;
  if (v && typeof v === 'object') {
    return `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`;
  }
  return JSON.stringify(v);
};
const clone = (v) => JSON.parse(JSON.stringify(v));
const DRY = process.argv.includes('--dry');

const V1 = 'act3autochess-v3_1';       // 上半
const V2 = 'act3autochess-v3_1_1';     // 下半
const ST = 'stardust-1';

const FILES = ['waves', 'stages', 'items', 'enemies', 'garrisons', 'effects', 'bands', 'bosses',
  'choices', 'factions', 'bonds', 'tokens'];

let changed = 0;
for (const name of FILES) {
  const a = read(V1, name), b = read(V2, name), cur = read(ST, name);
  let stale = 0, added = 0, custom = 0;
  const keptRemoved = [];
  for (const k of new Set([...Object.keys(a), ...Object.keys(b), ...Object.keys(cur)])) {
    const va = a[k], vb = b[k], vc = cur[k];
    if (canon(vb) === canon(vc)) continue;                         // 已一致
    if (!(k in cur)) {                                             // 官方下半新增
      cur[k] = clone(vb);
      added++;
      continue;
    }
    if (!(k in b) && canon(va) === canon(vc)) {                    // 官方下半删掉了，星尘还留着
      // 不做删除：星尘自建关卡 / 盟约可能仍引用这些条目，多留一条不会影响官方内容
      keptRemoved.push(k);
      continue;
    }
    if (canon(va) === canon(vc)) {                                 // 星尘停在上半
      cur[k] = clone(vb);
      stale++;
      continue;
    }
    custom++;                                                      // 星尘自改：保留
  }
  console.log(`${name}: 更新 ${stale} 条，补官方新增 ${added} 条，保留星尘自改 ${custom} 条`
    + (keptRemoved.length ? `，官方移除但保留 ${keptRemoved.length} 条（${keptRemoved.slice(0, 4).join(',')}${keptRemoved.length > 4 ? '…' : ''}）` : ''));
  if (!DRY && (stale || added)) {
    writeFileSync(join(VDIR, ST, `${name}.json`), JSON.stringify(cur));
    changed += stale + added;
  }
}

// ---- config：只把经济表里的模组等级恢复成官方（其余星尘自改保留）----
{
  const cfg = read(ST, 'config');
  const off = read(V2, 'config');
  const before = JSON.stringify(cfg.economy.chessStatus);
  const after = JSON.stringify(off.economy.chessStatus);
  if (before !== after) {
    cfg.economy.chessStatus = clone(off.economy.chessStatus);
    console.log('config.economy.chessStatus: 模组等级恢复官方（普通 0 / 精锐 1，6 阶精锐 3）');
    if (!DRY) {
      writeFileSync(join(VDIR, ST, 'config.json'), JSON.stringify(cfg));
      changed++;
    }
  }
}

// ---- chess：官方记录恢复官方 status / 模组等级；星尘自建棋子按同一口径归一 ----
{
  const chess = read(ST, 'chess');
  const off = read(V2, 'chess');
  let restored = 0, normalized = 0;
  const goldEquip = (tier) => (Number(tier) >= 6 ? 3 : 1);
  for (const [id, rec] of Object.entries(chess)) {
    if (!rec || rec.tier == null) continue;
    const src = off[id];
    if (src) {
      let touched = false;
      if (src.status && JSON.stringify(rec.status) !== JSON.stringify(src.status)) {
        rec.status = clone(src.status);
        touched = true;
      }
      if (src.module && rec.module) {
        const lvl = src.module.level ?? rec.module.level;
        const act = src.module.active ?? rec.module.active;
        if (rec.module.level !== lvl || rec.module.active !== act) {
          rec.module.level = lvl;
          rec.module.active = act;
          touched = true;
        }
      }
      if (touched) restored++;
      continue;
    }
    // 星尘自建棋子：与官方经济表同口径（普通 0、精锐 1、6 阶精锐 3）
    const want = rec.isGolden ? goldEquip(rec.tier) : 0;
    let touched = false;
    rec.status = rec.status || {};
    if (rec.status.equipLevel !== want) {
      rec.status.equipLevel = want;
      touched = true;
    }
    if (rec.module && typeof rec.module === 'object') {
      const active = want > 0;
      if (rec.module.level !== want || rec.module.active !== active) {
        rec.module.level = want;
        rec.module.active = active;
        touched = true;
      }
    }
    if (touched) normalized++;
  }
  console.log(`chess: 官方记录恢复官方模组等级 ${restored} 条；星尘自建棋子归一 ${normalized} 条`);
  if (!DRY && (restored || normalized)) {
    writeFileSync(join(VDIR, ST, 'chess.json'), JSON.stringify(chess));
    changed += restored + normalized;
  }
}

console.log(DRY ? '(dry run，未写入)' : `共写入 ${changed} 处改动`);

