// tools/dump-ownershipscreen.mjs
//
// screens/ownership.js 的纯判定对拍：仅看未持有 / 罗马数字 / 空文案 / 持有卡两侧文案。
// ownershipModel 用真模块；职业名按 0.4 的 `t(PROF_NAME[...] || '')`。
import { PROF_NAME } from '../reference/app/public/js/ui/loadoutModel.js';
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import * as O from '../reference/app/public/js/ui/ownershipModel.js';

const t = (s) => (s == null ? '' : String(s));

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/ownershipscreen.dump.json');

const FORM = '0/1/1/0';
const BACKUPS = {
  units: {
    bk_a: {
      name: '补位甲', appellation: '', profession: 'WARRIOR', subProfessionName: '近卫', rarity: 4,
      forms: { [FORM]: { skills: [{ index: 0, name: '技能一' }], modules: [] } },
    },
    bk_b: { name: '补位乙', rarity: 3, forms: { [FORM]: { skills: [], modules: [] } } },
  },
};
const CHESS = {
  c_a: { chessId: 'c_a', name: '甲', charId: 'char_a', chessType: 'NORMAL', profession: 'PIONEER', backup: { charId: 'bk_a', skillIndex: 0 }, tier: 1 },
  c_b: { chessId: 'c_b', name: '乙', charId: 'char_b', chessType: 'NORMAL', profession: 'CASTER', subProfessionName: '术师', backup: { charId: 'bk_b' }, tier: 1 },
  c_c: { chessId: 'c_c', name: '', charId: 'char_c', chessType: 'NORMAL', backup: { charId: 'bk_a' }, tier: 2 },
  c_d: { chessId: 'c_d', name: '丁', charId: 'char_d', chessType: 'NORMAL', backup: { charId: 'nope' }, tier: 2 },
  c_e: { chessId: 'c_e', name: '戊', charId: 'char_e', chessType: 'PRESET', backup: { charId: 'bk_a' }, tier: 3 },
};
const LIST = Object.values(CHESS);
const ROSTER = O.ownershipRoster(LIST);

const ROMAN = ['', 'I', 'II', 'III', 'IV', 'V', 'VI'];
const visibleList = (roster, notOwned, offOnly) => (offOnly ? roster.filter((c) => !O.isOwned(notOwned, c.chessId)) : roster);
const roman = (tier) => ROMAN[tier];
const emptyText = (offOnly) => (offOnly ? '全部持有：没有由替补干员上场的棋子' : '没有可下掉的干员');
const card = (chess, owned) => {
  const si = O.standInSummary(chess, BACKUPS);
  const skill = si?.skill;
  const slot = skill && Number.isInteger(skill.index) ? `S${skill.index + 1}` : '';
  const standInName = si?.name || '替补干员';
  const label = owned ? `${chess.name}：持有` : `${chess.name}：未持有，由 ${standInName} 上场`;
  const title = owned ? `点击标记为未持有：由 ${standInName} 上场` : '点击恢复为持有';
  const profText = `${t(PROF_NAME[chess.profession])}${chess.subProfessionName ? ` · ${chess.subProfessionName}` : ''}`;
  const subText = si
    ? `${t(PROF_NAME[si.profession])}${slot ? ` · ${slot} ${skill.name || ''}` : ''}`
    : '无替补数据';
  return {
    name: chess.name,
    tierClass: `own-card--t${chess.tier}`,
    standInName, slot, skillName: skill?.name || '',
    profText, subText, label, title,
    stateText: owned ? '持有' : '未持有',
    placeholder: [...(chess.name || '?')][0],
    subPlaceholder: si ? [...(si.name || '?')][0] : null,
    standInCharId: si?.charId || '',
    hasStandIn: !!si,
  };
};

const NOT_OWNED = [null, [], ['c_a'], ['c_e', 'c_a', 'zzz']];
const OFFS = [true, false];
const TIERS = [0, 1, 6, 7, 8, null, 2.5, -1];
const OWNED = [true, false];

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const out = {
  visible: NOT_OWNED.map((no) => OFFS.map((off) => visibleList(ROSTER, no, off).map((c) => c.chessId))),
  romans: TIERS.map(roman),
  empties: OFFS.map(emptyText),
  cards: LIST.map((c) => OWNED.map((owned) => card(c, owned))),
};

const spec = { notOwned: NOT_OWNED, offs: OFFS, tiers: TIERS, owned: OWNED, chess: CHESS, backups: BACKUPS };
const checks = [{ name: 'ownershipscreen', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
