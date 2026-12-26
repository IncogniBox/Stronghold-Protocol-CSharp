// mods-src/stardust-1/adjust-piggy-bank.mjs
// 驮兽储蓄罐调整：阶级 3 → 4；普通随机 1~6 → 2~5 资金，精锐 2~12 → 4~10 资金。
// 用法：node mods-src/stardust-1/adjust-piggy-bank.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const items = read(ITEMS);
const effects = read(EFFECTS);

const PLAN = [
  { id: 'chess_item_3_11_e_a', min: 2, max: 5, desc: '装备时销毁，并随机获得2~5资金', descRaw: '<@ba.vdown>装备时销毁</>，并随机获得<@ba.vup>2~5</>资金' },
  { id: 'chess_item_3_11_e_b', min: 4, max: 10, desc: '装备时销毁，并随机获得4~10资金', descRaw: '<@ba.vdown>装备时销毁</>，并随机获得<@ba.vup>4~10</>资金' },
];

for (const s of PLAN) {
  const it = items[s.id];
  if (!it) { console.log('! missing', s.id); continue; }
  it.tier = 4;
  it.desc = s.desc;
  it.descRaw = s.descRaw;
  const eff = effects[it.effectId];
  if (eff) {
    eff.desc = s.desc;
    eff.descRaw = s.descRaw;
    for (const b of eff.buffs || []) {
      if (b.key !== 'equip_destory_gain_random_coin') continue;
      b.bb = { ...(b.bb || {}), min: s.min, max: s.max };
    }
  }
  for (const b of it.buffs || []) {
    if (b.key !== 'equip_destory_gain_random_coin') continue;
    b.bb = { ...(b.bb || {}), min: s.min, max: s.max };
  }
  console.log(`~ ${s.id}: tier=${it.tier} price=${it.price} 资金 ${s.min}~${s.max}`);
}

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(EFFECTS, JSON.stringify(effects));
console.log('done');
