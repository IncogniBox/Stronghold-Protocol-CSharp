// tools/dump-lobbyinfo.mjs
//
// screens/lobby.js 的关卡与难度文案对拍：MODE_TEXT / STAGE_POOL / stageLabel / stageNote / difficultyInfo。
// 用 grab 取源码，注入 shared/constants.js 与 shared/randomMode.js 的真值、t、以及数据查询的替身。
// 用法：node tools/dump-lobbyinfo.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { t } from '../reference/app/shared/i18n.js';
import { DIFFICULTIES, modeIdFor } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/lobbyinfo.dump.json');
const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const SRC = readFileSync(resolve(APP, 'public/js/screens/lobby.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const grabConst = (src, name) => {
  const at = src.indexOf('const ' + name + ' =');
  if (at < 0) throw new Error('missing ' + name);
  let i = at + ('const ' + name + ' =').length, depth = 0;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return src.slice(at, i + 1);
};

const STAGES = {
  st1: { name: '战场#03 (上半) 额外' },
  st2: { name: '  x y' },
  st3: { name: '' },
  st4: { name: 5 },
};
const MODES = {
  mode_single_funny: {
    code: 'AC-9', desc: '配置里的说明', effectDescList: ['·效果一', '• 效果二', '   ', '普通'],
    lastRound: 7, stages: ['act1autochess_m02'],
  },
  mode_multi_hard: { code: 'AC-8', desc: '', effectDescList: 'x', lastRound: '9' },
  mode_multi_abyss: { code: 5, desc: 5, effectDescList: [], stages: [] },
  mode_recon_abyss: { code: 'AC-R', desc: '重构', lastRound: 20 },
};

const api = new Function('t', 'N_', 'getStage', 'getMode', 'DIFFICULTIES', 'modeIdFor', [
  grabConst(SRC, 'MODE_TEXT'),
  grabConst(SRC, 'STAGE_POOL'),
  grab(SRC, 'stageLabel'),
  grab(SRC, 'stageNote'),
  grab(SRC, 'difficultyInfo'),
  'return { MODE_TEXT, STAGE_POOL, stageLabel, stageNote, difficultyInfo };',
].join('\n'))(t, (s) => s, (id) => STAGES[id] || null, (id) => MODES[id] || null, DIFFICULTIES, modeIdFor);

const IDS = [null, '', 'act1autochess_m01', 'act2autochess_m05', 'act1autochess_m123', 'act1autochess_m1x',
  'st1', 'st2', 'st3', 'st4', 5, 'zz'];
const NOTES = [
  null, [], ['a'], ['a', 'b'], ['a', null, 5], [null], 8, 1, 0, 1.5, 'x', true,
];
const DIFFS = [
  ['solo', 'FUNNY', false, 'blitz'], ['solo', 'NORMAL', false, 'blitz'], ['solo', 'HARD', false, 'blitz'],
  ['solo', 'ABYSS', false, 'blitz'], ['single', 'HARD', false, 'blitz'], ['coop', 'FUNNY', false, 'blitz'],
  ['coop', 'HARD', false, 'blitz'], ['coop', 'ABYSS', false, 'blitz'], ['multi', 'NORMAL', false, 'blitz'],
  ['x', 'FUNNY', false, 'blitz'], ['coop', 'zzz', false, 'blitz'],
  ['coop', null, false, 'blitz'], ['coop', 'HARD', true, 'blitz'], ['coop', 'HARD', true, 'endurance'],
  ['coop', 'HARD', true, 'marathon'], ['solo', 'FUNNY', true, 'x'],
];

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

const OUTS = {
  modeText: api.MODE_TEXT,
  stagePool: api.STAGE_POOL,
  labels: IDS.map((id) => api.stageLabel(id)),
  notes: NOTES.map((n) => api.stageNote(n)),
  diffs: DIFFS.map(([mode, d]) => api.difficultyInfo(mode, d)),
};

const checks = [{
  name: 'lobbyinfo',
  spec: { stages: STAGES, modes: MODES, ids: IDS, notes: NOTES, diffs: DIFFS },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
