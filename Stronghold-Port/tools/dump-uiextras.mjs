// tools/dump-uiextras.mjs
//
// 三块小判据的对拍：
//   render/app/tune.js   — 相机 / 拖拽 / 高亮的常量（纯模块，直接 import 真的）；
//   ui/matchChrome.js    — 退出文案与「暂离」旗标何时结束；
//   ui/skins.js          — 皮肤选择的写入口（skins.js 依赖缺失的 store.js，判据按源码抄）。
// 用法：node tools/dump-uiextras.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import {
  CAMERA_MS, PEN_CAMERA_MS, FOLD_CAMERA_MS, BOARD3D_RETRY_MS, BOARD3D_STABLE_MS, RANGE_GROUPS, LEADER_HIT_STYLE,
  CHAIN_KINDS, DROP_PENDING_MS, DRAG_HOLD_TILES, DEPLOY_REPLAY_MS,
} from '../reference/app/public/js/render/app/tune.js';
import { SKIN_LIMITS } from '../reference/app/shared/protocol.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiextras.dump.json');

const EXIT_TEXT = {
  soloRest: '独立模拟的休整期没有时间限制，你可以随时继续。',
  soloQuit: '放弃模拟将立即结束本局并返回大厅，本局进度不会保留，也不会进行结算。',
};
const awayEnds = (s, prev) => (!!prev?.match?.public && !s?.match?.public) || (!!s?.match?.result && !prev?.match?.result);

const str = (v) => (typeof v === 'string' && v ? v : null);
const isObj = (v) => v !== null && typeof v === 'object' && !Array.isArray(v);
const parseStoredSkins = (raw) => {
  const out = {};
  if (!isObj(raw)) return out;
  let kept = 0;
  for (const [charId, skinId] of Object.entries(raw)) {
    if (kept >= SKIN_LIMITS.entries) break;
    if (!str(charId) || !str(skinId)) continue;
    out[charId] = skinId;
    kept++;
  }
  return out;
};
const setSkins = (entries) => parseStoredSkins(entries);
const setSkin = (current, charId, skinId) => {
  const id = str(charId), skin = str(skinId);
  if (!id || !skin) return null;
  return parseStoredSkins({ ...parseStoredSkins(current), [id]: skin });
};
const clearSkin = (current, charId) => {
  const id = str(charId);
  const next = { ...parseStoredSkins(current) };
  if (!(id in next)) return null;
  delete next[id];
  return parseStoredSkins(next);
};
const skinFor = (entries, charId) => (str(charId) ? parseStoredSkins(entries)[charId] || null : null);

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const AWAY = [
  [null, null],
  [{ match: { public: {} } }, { match: {} }],
  [{ match: { public: {} } }, { match: { public: {} } }],
  [{ match: { result: {} } }, { match: {} }],
  [{ match: {} }, { match: { result: {} } }],
  [{ match: {} }, null],
  [{ match: { result: {} } }, null],
];

const SKIN_SETS = [
  null,
  {},
  { char_a: 's1' },
  { char_a: 's1', char_b: 's2', bad: '' },
  { char_a: 5 },
  Object.fromEntries(Array.from({ length: SKIN_LIMITS.entries + 3 }, (_, i) => ['char_' + i, 's' + i])),
];
const SKIN_OPS = [
  ['char_a', 's9'], ['char_c', 's3'], ['', 's1'], ['char_a', ''], [5, 's1'], [null, null], ['char_a', 7],
];
const CLEAR = ['char_a', 'char_b', 'no', '', null, 5];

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
  tune: {
    CAMERA_MS, PEN_CAMERA_MS, FOLD_CAMERA_MS, BOARD3D_RETRY_MS, BOARD3D_STABLE_MS,
    RANGE_GROUPS: [...RANGE_GROUPS], LEADER_HIT_STYLE,
    CHAIN_KINDS: [...CHAIN_KINDS], DROP_PENDING_MS, DRAG_HOLD_TILES, DEPLOY_REPLAY_MS,
  },
  exitText: EXIT_TEXT,
  away: AWAY.map(([s, p]) => awayEnds(s, p)),
  skins: {
    set: SKIN_SETS.map(setSkins),
    setSkin: SKIN_SETS.slice(0, 3).map((cur) => SKIN_OPS.map(([id, skin]) => setSkin(cur, id, skin))),
    clear: SKIN_SETS.slice(0, 3).map((cur) => CLEAR.map((id) => clearSkin(cur, id))),
    for: SKIN_SETS.slice(0, 3).map((cur) => ['char_a', 'char_b', 'no', '', null].map((id) => skinFor(cur, id))),
  },
};

const spec = { away: AWAY, skinSets: SKIN_SETS, skinOps: SKIN_OPS, clears: CLEAR };
const checks = [{ name: 'uiextras', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
