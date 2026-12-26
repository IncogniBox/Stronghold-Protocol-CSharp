// tools/dump-setupreroll.mjs
//
// ui/setupReroll.js 的纯判定对拍：房主 / 自己 / 全员连接 / 投票资格 / 四个按钮可用性 / 投票玩家行。
// 组件与 store 由端口负责，dump 按源码原样抄出表达式。
// 用法：node tools/dump-setupreroll.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/setupreroll.dump.json');

const P_A = [];
const P_B = [
  { playerId: 'me', name: 'Me', connected: true },
  { playerId: 'b', name: '', isBot: false, connected: false },
];
const P_C = [
  { playerId: 'me', status: 'left', connected: true },
  { playerId: 'b', isBot: true },
];
const P_D = [{ playerId: 'b', name: 'B', connected: true }];
const P_E = [{ playerId: null, name: 'N', connected: 1 }, { playerId: 1, status: 'left' }];
const P_F = [{ playerId: 'me', name: 0 }, { playerId: 'me', name: 'second' }];
const P_G = [{ playerId: undefined, name: 'U', connected: true }];

const PUBS = [
  {},
  { players: P_A },
  { players: P_B, rerollVote: { id: 3, voters: ['me', 'b'], agreed: ['me'] }, setupRevision: 2 },
  { players: P_B, rerollVote: { id: 0, voters: [], agreed: [] } },
  { players: P_C, rerollVote: { id: 1, voters: ['me', 'b'], agreed: [] }, setupRevision: 0 },
  { players: P_D, rerollVote: null },
  { players: P_E, setupRevision: null },
  { players: P_F, setupRevision: '' },
  { players: P_G },
  { players: P_B },
  { players: P_C, rerollVote: { id: 2, voters: ['b'], agreed: ['b'] } },
];

const MY_IDS = [{ has: false }, { has: true, v: 'me' }, { has: true, v: 'b' }, { has: true, v: null }, { has: true, v: 1 }];
const HOST_IDS = [{ has: false }, { has: true, v: 'me' }, { has: true, v: 'b' }, { has: true, v: null }];
const ONLINE = [false, true];

const factsOf = (pub, myId, hostId, online) => {
  const vote = pub.rerollVote;
  const host = myId === hostId;
  const players = pub.players || [];
  const me = players.find((p) => p.playerId === myId && p.status !== 'left');
  const allConnected = players.every((p) => p.isBot || p.status === 'left' || p.connected);
  const voter = !!vote?.voters.includes(myId);
  const agreed = !!vote?.agreed.includes(myId);
  return [
    host, !!me, allConnected, voter, agreed,
    !vote ? (host && me ? true : false) : true,
    !!(!vote && host && me && online && allConnected),
    !!(vote && voter && !agreed && online),
    !!(vote && voter && online),
    !!(vote && host && me && online),
    pub.setupRevision ?? 0,
    vote ? vote.agreed.length : null,
    vote ? vote.voters.length : null,
  ];
};

const voterRows = (pub) => {
  const vote = pub.rerollVote;
  if (!vote) return null;
  const players = pub.players || [];
  return vote.voters.map((id) => {
    const p = players.find((p) => p.playerId === id);
    return { id, name: p?.name || id, agreed: vote.agreed.includes(id) };
  });
};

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

const facts = [];
for (const pub of PUBS) {
  for (const m of MY_IDS) {
    for (const h of HOST_IDS) {
      for (const online of ONLINE) {
        facts.push(factsOf(pub, m.has ? m.v : undefined, h.has ? h.v : undefined, online));
      }
    }
  }
}

const voters = PUBS.map((pub) => voterRows(pub));

const spec = { pubs: PUBS, myIds: MY_IDS, hostIds: HOST_IDS, online: ONLINE };
const out = { facts, voters };
const checks = [{ name: 'setupreroll', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
