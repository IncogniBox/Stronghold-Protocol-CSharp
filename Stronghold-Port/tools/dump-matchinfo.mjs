// tools/dump-matchinfo.mjs
//
// public/js/ui/matchInfo.js 的 matchInfoModel 对拍：两种灰盟约、说明顺序的盟约列表（核心 / 附加）、被禁干员排序、
// 每个盟约的禁用成员数、被排除的自选干员。模块顶层导入 UI 组件与 gameLogic，用 detailpanel-stub-loader.mjs 兜住。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-matchinfo.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchinfo.dump.json');
const M = await import('../reference/app/public/js/ui/matchInfo.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return '[' + [...v.entries()].map(canon).join(',') + ']';
  if (v instanceof Set) return '[' + [...v].map(canon).join(',') + ']';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const CHESS = {
  c1: { tier: 1 }, c2: { tier: 3 }, c3: { tier: 2 }, c4: {}, c5: { tier: '2' },
};
const chess = (id) => CHESS[id] || null;

const BONDS = [
  { bondId: 'b2', identifier: 2, bondOrder: 1, isCore: true, visibleMembers: ['c1', 'c2', 'c9'] },
  { bondId: 'b1', identifier: 1, bondOrder: 1, isCore: true, visibleMembers: ['c1', 'c3'] },
  { bondId: 'b3', bondOrder: 0, isCore: false, visibleMembers: ['c2'] },
  { bondId: 'b4', identifier: 0, isCore: false, visibleMembers: [] },
  null, 'x', { bondId: 5 }, { identifier: 1 },
];

const PUBS = [
  null,
  {},
  { drawnDisabledBonds: ['b1', 'b2'], bannedChess: ['c2', 'c1', 'c9', 7] },
  { disabledBonds: ['b3'], removedBonds: ['b4'], bannedChess: ['c3', 'c5'] },
  { drawnDisabledBonds: ['b1'], bannedChess: [] },
];
const MODES = [null, { inactiveBondIds: ['b3'] }, { inactiveBondIds: ['b1', 'b2'] }, {}];
const PRIVS = [null, { diyBanned: [] }, { diyBanned: ['s1'], diy: { picks: {} } }];
const DIYDATA = [null, { chess: CHESS, backups: {} }];

const PROBES = ['b1', 'b2', 'b3', 'b4', 'zzz'];

const out = [];
for (const pub of PUBS) {
  for (const mode of MODES) {
    for (const priv of PRIVS) {
      for (const diyData of DIYDATA) {
        const m = M.matchInfoModel(pub, { bonds: BONDS, chess, mode, priv, diyData });
        out.push({
          drawn: [...m.sets.drawn].sort(),
          off: [...m.sets.off].sort(),
          state: PROBES.map((id) => m.stateOf(id)),
          bonds: m.bonds.map((b) => b.bondId),
          core: m.core.map((b) => b.bondId),
          addon: m.addon.map((b) => b.bondId),
          banned: m.banned,
          perBond: [...m.perBond.entries()],
          diyBanned: m.diyBanned,
        });
      }
    }
  }
}

const checks = [{
  name: 'matchinfo',
  out: canon(out),
  spec: { chess: CHESS, bonds: BONDS, pubs: PUBS, modes: MODES, privs: PRIVS, diyData: DIYDATA, probes: PROBES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
