// shared/reconModes.js 的对拍基线：真实 config/bonds/chess + 合成 recon_ 记录。
// 用法：node tools/dump-recon.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as R from '../reference/app/shared/reconModes.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/recon.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const config = read('config.json');
const bonds = read('bonds.json');
const chess = read('chess.json');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// 合成 recon_ 记录（覆盖 + 新增两类）；原样放进 dump，C# 侧按同一份合成
const synthBonds = {
  recon_yanShip: { bondId: 'recon_yanShip', name: '炎·重构', thresholds: [2, 4, 6], isCore: true, genericBuffs: true, bb: { base_atk: 0.3 } },
  recon_noSuchBond: { bondId: 'recon_noSuchBond', name: 'x' },
};
const synthChess = {
  recon_chess_char_1_01_a: { chessId: 'recon_chess_char_1_01_a', baseId: 'recon_chess_char_1_01_a', goldenId: 'recon_chess_char_1_01_b', upgradeChessId: 'recon_chess_char_1_02_a', tier: 6, name: '炎·重构' },
  recon_chess_new_x: { chessId: 'recon_chess_new_x', baseId: 'recon_chess_new_x', tier: 6, name: '新' },
};
const bonds2 = { ...bonds, ...synthBonds };
const chess2 = { ...chess, ...synthChess };

const modes = config.modes;
const modesNoBase = JSON.parse(JSON.stringify(config.modes));
delete modesNoBase.mode_multi_abyss;

// 别名结果太大（整张 chess 表）⇒ 只比 overlay / 别名 / 键集合，未覆盖的项抽 3 条
const overlayOf = (chessTable, alias) => {
  const keys = Object.keys(alias);
  const out = {};
  for (const k of keys) out[k] = chessTable[k];
  const untouched = Object.keys(chessTable).filter((k) => !keys.includes(k)).slice(0, 3);
  return canon({ overlay: out, untouched: untouched.map((k) => chessTable[k]), size: Object.keys(chessTable).length });
};

const ca2 = R.reconChessAlias(chess2);
const rd = R.reconData({ bonds: bonds2, chess: chess2, other: 1 }, 'mode_recon_abyss');

const dump = {
  synthBonds, synthChess,
  constants: {
    RECON_LAST_ROUND: R.RECON_LAST_ROUND, RECON_HIDDEN_ROUND: R.RECON_HIDDEN_ROUND,
    RECON_TRIAL_ROUNDS: R.RECON_TRIAL_ROUNDS, RECON_TRAINING_ROUNDS: R.RECON_TRAINING_ROUNDS,
    RECON_TRAINEE_STAT_RATIO: R.RECON_TRAINEE_STAT_RATIO, RECON_BOND_ID: R.RECON_BOND_ID,
    RECON_PREFIX: R.RECON_PREFIX, RECON_ASSIST_IDS: R.RECON_ASSIST_IDS, RECON_LOAD_IDS: R.RECON_LOAD_IDS,
    RECON_DIFFICULTY: R.RECON_DIFFICULTY, RECON_MAX_SHOP_LEVEL: R.RECON_MAX_SHOP_LEVEL,
    RECON_FACTION_SETUP: canon(R.RECON_FACTION_SETUP),
  },
  curve: canon(R.RECON_CURVE),
  trialBosses: canon(R.RECON_TRIAL_BOSSES),
  templateIds: [1, 5, 9, 10, 19, 21].map((r) => ({ r, out: R.reconTemplateId(r) })),
  modes: {
    abyss: canon(R.reconModeFor('abyss', modes)),
    normal: canon(R.reconModeFor('normal', modes)),
    noBase: canon(R.reconModeFor('abyss', modesNoBase)),
  },
  modeWithRecon: ['mode_recon_abyss', 'mode_multi_abyss', 'mode_multi_normal', 'nope', null].map((id) => ({ id, out: canon(R.modeWithRecon(id, modes)) })),
  isRecon: ['mode_recon_abyss', 'mode_multi_abyss', '', null, 5].map((id) => ({ id, out: R.isReconModeId(id) })),
  bondAlias: canon(R.reconBondAlias(bonds2)),
  chessAlias: ca2 ? overlayOf(ca2.chess, ca2.alias) : 'null',
  chessAliasIds: ca2 ? Object.keys(ca2.alias) : [],
  bondAliasEmpty: canon(R.reconBondAlias(bonds)),
  chessAliasEmpty: R.reconChessAlias(chess) === null ? 'null' : 'non-null',
  reconData: {
    keys: Object.keys(rd || {}).sort(),
    bonds: rd ? canon(rd.bonds) : 'null',
    chess: rd ? (() => {
      const keys = Object.keys(chess2).filter((k) => k.startsWith('recon_')).map((k) => k.slice(6));
      const out = {};
      for (const k of keys) out[k] = rd.chess[k];
      return canon({ overlay: out, size: Object.keys(rd.chess).length });
    })() : 'null',
  },
  reconBondData: canon(R.reconBondData({ bonds: bonds2, other: 1 }, 'mode_recon_abyss')),
  reconDataNon: canon(R.reconData({ bonds: bonds2 }, 'mode_multi_abyss')),
};

// ensureReconModes 就地补键
const cfg = JSON.parse(JSON.stringify(config));
cfg.modes = cfg.modesNoBaseLast ? cfg.modes : cfg.modes;
const ensured = R.ensureReconModes(cfg);
dump.ensure = { has: Object.hasOwn(ensured.modes, 'mode_recon_abyss'), keys: Object.keys(ensured.modes).length };

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT);
