// mods-src/stardust-1/fix-audit-4-8.mjs
// 审查修复（数据部分）：
//   4) 乌萨斯学生自治团 effectId 补齐 effects 记录
//   5) 联合 unionShip effectId 补齐 effects 记录
//   6) 协防干员成员表补回「暴躁铁皮」
//   7) config.modes[*].activeBondIds 补齐后加的 10 条盟约
//   8) 崩解源石 effect 共享文案改回基础款数值（-20）
// 用法：node mods-src/stardust-1/fix-audit-4-8.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const bonds = read(join(VDIR, 'bonds.json'));
const effects = read(join(VDIR, 'effects.json'));
const cfg = read(join(VDIR, 'config.json'));

// 4) 乌萨斯学生自治团
if (bonds.ursusStudentShip && !effects[bonds.ursusStudentShip.effectId]) {
  const b = bonds.ursusStudentShip;
  effects[b.effectId] = {
    effectId: b.effectId,
    effectType: 'BOND',
    name: b.name,
    desc: b.desc,
    descRaw: b.descRaw,
    phaseType: b.phaseType,
    phaseCounts: b.phaseCounts || [],
    counterType: 'NONE',
    continuedRound: -1,
    decoIconId: null,
    enemyPrice: 0,
    buffs: b.buffs || [],
    params: b.bb || {},
  };
  console.log('+ effects', b.effectId);
}

// 5) 联合
if (bonds.unionShip && !effects[bonds.unionShip.effectId]) {
  const b = bonds.unionShip;
  effects[b.effectId] = {
    effectId: b.effectId,
    effectType: 'BOND',
    name: b.name,
    desc: b.desc,
    descRaw: b.descRaw,
    phaseType: 'NONE',
    phaseCounts: [],
    counterType: 'NONE',
    continuedRound: -1,
    decoIconId: null,
    enemyPrice: 0,
    buffs: b.buffs || [{ key: 'other_bond_add_trigger_cnt', countType: 'NONE', bb: { count: 1 }, bbStr: {} }],
    params: { count: 1 },
  };
  console.log('+ effects', b.effectId);
}

// 6) 协防干员成员表补回 chess_char_5_22_a
{
  const es = bonds.emptyShip;
  if (es) {
    const order = ['chess_char_1_20_a', 'chess_char_4_22_a', 'chess_char_5_20_a', 'chess_char_5_22_a', 'chess_char_6_15_a', 'chess_char_6_19_a', 'chess_x_stardust_1021kroos2_a'];
    const next = order.filter((id) => id !== 'chess_char_5_22_a' || true);
    // 以现有成员为准，按固定顺序插入 5_22
    const cur = (es.members || []).filter((id) => id !== 'chess_char_5_22_a');
    cur.push('chess_char_5_22_a');
    cur.sort((a, b) => order.indexOf(a) - order.indexOf(b));
    es.members = cur;
    es.visibleMembers = cur.slice();
    console.log('~ emptyShip members:', cur.join(','));
  }
}

// 7) activeBondIds 补齐
{
  const ADD = ['taraShip', 'dreamCastleShip', 'deepseaShip', 'reunionShip', 'blacksteelShip', 'rhineShip', 'higashiShip', 'ursusStudentShip', 'unionShip', 'pineShip'];
  let modes = 0, touched = 0;
  for (const [, m] of Object.entries(cfg.modes || {})) {
    if (!Array.isArray(m.activeBondIds)) continue;
    modes++;
    let ch = false;
    for (const id of ADD) {
      if (bonds[id] && !m.activeBondIds.includes(id)) { m.activeBondIds.push(id); ch = true; }
    }
    if (ch) touched++;
  }
  console.log(`~ activeBondIds: ${touched}/${modes} 个模式补齐`);
}

// 8) 崩解源石 effect 文案（共享：基础款 -20）
if (effects.eff_stardust_quassusore) {
  effects.eff_stardust_quassusore.desc = '造成伤害时使目标防御力-20，至多5层';
  effects.eff_stardust_quassusore.descRaw = '造成伤害时使目标防御力<@ba.vup>-20</>，至多<@autochess.dgreen>5</>层';
  console.log('~ eff_stardust_quassusore desc → -20');
}

write(join(VDIR, 'bonds.json'), bonds);
write(join(VDIR, 'effects.json'), effects);
write(join(VDIR, 'config.json'), cfg);
console.log('done');
