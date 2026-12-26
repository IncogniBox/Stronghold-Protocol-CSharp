// tools/dump-matchchoices.mjs
//
// server/match/choices.js 的对拍（抽卡生成侧）：真实 data/*.json + 三个 mode + 固定种子；覆盖悬赏的官方结构化
// 抽签（initial / boss / hunter）、道具补给 / 机密商店 / 战术决策 / 重构决策，以及 cardView。
// 用法：node tools/dump-matchchoices.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchchoices.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const C = await import('../reference/app/server/match/choices.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups', 'support',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

const MODES = ['mode_multi_hard', 'mode_single_funny', 'mode_multi_abyss'];
const ROUNDS = [1, 2, 3, 4, 9, 11, 15];
const SEEDS = [1, 7, 42];
const STAGE = 'act1autochess_m01';

const probes = {
  modes: MODES,
  rounds: ROUNDS,
  seeds: SEEDS,
  stageId: STAGE,
  itemFilterPrefix: 'chess_item_5',
  bondFilterPrefix: 'laterano',
};

const gds = Object.fromEntries(MODES.map((m) => [m, new GameData(data, m)]));
const itemFilter = (id) => !id.startsWith(probes.itemFilterPrefix);
const bondFilter = (id) => !id.startsWith(probes.bondFilterPrefix);

// ---- 文本 / 常量 --------------------------------------------------------------------------------------------------
put('FAMILY_NAMES', C.FAMILY_NAMES);
put('MULTI_ROUND_BOUNTY_BATTLES', C.MULTI_ROUND_BOUNTY_BATTLES);
const allBounty = data.choices.cards.bounty;
put('isMultiRoundBounty', allBounty.map((c) => C.isMultiRoundBounty(c)));
put('bountyBattles', allBounty.map((c) => C.bountyBattles(c)));
put('bountyText', [
  ...allBounty.filter((c) => C.isMultiRoundBounty(c)).slice(0, 4).map((c) => C.bountyText(c.desc || '', c)),
  C.bountyText('之后的<@ba.vdown>每场</>作战添加1只', { rounds: 99 }),
  C.bountyText('后续每场作战添加1只', { multiRound: true }),
  C.bountyText('普通文本', { rounds: 1 }),
  C.bountyText(null, { rounds: 99 }),
  C.bountyText('', { rounds: 99 }),
]);
put('bountyDraftKind', [1, 2, 3, 7, 8, 9, 10, 11, 14, 20].map((r) => C.bountyDraftKind(r)));
put('draftBounty', allBounty.map((c) => ['', 'initial', 'boss', 'hunter'].map((k) => C.draftBounty(c, k || null))));

// ---- 战术卡的目标盟约 ----------------------------------------------------------------------------------------------
const tactics = data.choices.cards.tactic;
put('cardTargetBonds', tactics.map((c) => [c.effectId, C.cardTargetBonds(gds[MODES[0]], c.effectId)]));
put('reinforcementBond', tactics.map((c) => [c.effectId, C.reinforcementBond(gds[MODES[0]], c.effectId)]));

// ---- 主抽签 --------------------------------------------------------------------------------------------------------
for (const modeId of MODES) {
  const gd = gds[modeId];
  for (const round of ROUNDS) {
    for (const seed of SEEDS) {
      const name = `draft.${modeId}.${round}.${seed}`;
      const draft = C.generateDraft(gd, createRng(seed), round);
      put(name, draft);
      if (draft) put('view.' + name, draft.cards.map(C.cardView));
    }
  }
  // 人多时一人一张
  put(`draft.${modeId}.seed5`, C.generateDraft(gd, createRng(5), 11));
  // 过滤面
  put(`draft.${modeId}.filtered`, C.generateDraft(gd, createRng(9), 1, { itemAvailable: itemFilter, stageId: STAGE, bondAvailable: bondFilter }));
  put(`draft.${modeId}.shopFiltered`, C.generateDraft(gd, createRng(9), 11, { itemAvailable: itemFilter, stageId: STAGE, bondAvailable: bondFilter }));
}

// ---- 三个家族的独立入口 --------------------------------------------------------------------------------------------
for (const round of [3, 9, 11, 1, 15]) {
  for (const n of [3, 6, 8]) {
    for (const seed of SEEDS) {
      put(`shop.${round}.${n}.${seed}`, C.shopDraftCards(gds[MODES[0]], createRng(seed), n, round));
      put(`shopFiltered.${round}.${n}.${seed}`, C.shopDraftCards(gds[MODES[0]], createRng(seed), n, round, itemFilter));
      put(`tactic.${round}.${n}.${seed}`, C.tacticDraftCards(gds[MODES[0]], createRng(seed), n, { round, stageId: STAGE }));
      put(`tacticBond.${round}.${n}.${seed}`, C.tacticDraftCards(gds[MODES[0]], createRng(seed), n, { round, stageId: STAGE, bondAvailable: bondFilter }));
    }
  }
}

// ---- 重构决策：0.4 已随侦察模式整块删除 --------------------------------------------------------------

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })), probes }, null, 1));
console.log('matchchoices: ' + Object.keys(got).length + ' items -> ' + OUT);
