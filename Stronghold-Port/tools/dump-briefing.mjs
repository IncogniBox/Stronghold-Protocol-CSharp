// tools/dump-briefing.mjs
//
// screens/briefing.js 的纯判定对拍：单人 / 就绪人数 / 首领卡 / 能力条目 / 战场池 / 准备按钮三态。
// sortedPlayers / factionTypes 用真 gameLogic.js；数据表用本地替身。
// 用法：node tools/dump-briefing.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { sortedPlayers, factionTypes } from '../reference/app/public/js/ui/gameLogic.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/briefing.dump.json');

const facts = (pub, room, myId, config, enemyOf, bossOf, stageOf) => {
  if (!pub) return null;
  const solo = room?.mode === 'solo' || String(pub?.modeId || '').includes('single');
  const players = sortedPlayers(pub);
  const me = players.find((p) => p.playerId === myId);
  const readyN = players.filter((p) => p.ready).length;
  const mode = config?.modes?.[pub.modeId];
  const boss = pub.bossId ? bossOf(pub.bossId) : null;
  const bossEnemy = boss ? enemyOf(boss.enemyKey) : null;
  const bossIconKey = boss?.enemyKey;
  const bossAbilities = Array.isArray(boss?.abilities) ? boss.abilities.slice(0, 3) : [];
  const stage = pub.stageId ? stageOf(pub.stageId) : null;
  const poolN = Array.isArray(mode?.stages) ? mode.stages.length : 0;
  const pool = poolN > 1 ? `战场随机（共${poolN}张）` : poolN === 1 ? '战场固定' : '';
  const bossRound = mode?.bossRound ?? pub.lastRound ?? 14;
  const setupRevision = pub.setupRevision ?? 0;
  const meReady = !!me?.ready;
  return {
    solo,
    players: players.map((p) => ({ playerId: p.playerId, name: p.name, ready: !!p.ready, me: p.playerId === myId })),
    readyN,
    me: !!me,
    meReady,
    reroll: !!pub.rerollVote,
    bossName: bossEnemy?.name || boss?.name || '未知领袖',
    bossIconKey: bossIconKey === undefined ? null : bossIconKey,
    bossEnemy: !!bossEnemy,
    bossAbilities,
    bossRound,
    stageName: stage?.name || pub.stageId || '—',
    pool,
    factions: factionTypes(pub.factions),
    setupRevision,
    buttonIcon: meReady ? 'check' : me ? 'play' : 'eye',
    buttonLabel: meReady ? '已就绪' : me ? '准备就绪' : '观战中',
    buttonActive: meReady,
    buttonDisabled: meReady || !me || !!pub.rerollVote,
    canReady: !meReady && !!me,
  };
};

const ENEMIES = {
  rb: { name: 'RB', iconId: 'rbicon', abilities: [{ text: 't1' }, { text: 't2', format: 'TITLE' }, { text: 't3' }, { text: 't4' }] },
  rb2: { name: '', iconId: '', abilities: [{}, { text: 5 }, { text: '' }] },
  e1: { name: 'E1' },
};
const BOSSES = {
  b1: { name: 'B1', enemyKey: 'e1', abilities: ['a', 'b', 'c', 'd'] },
  b2: { name: '', enemyKey: '', abilities: 'x' },
  b3: { name: 'B3', enemyKey: 'nope' },
};
const STAGES = { s1: { name: 'S1' }, s2: {} };
const CONFIG = { modes: { standard: { stages: [1, 2, 3], bossRound: 20 }, one: { stages: [1] }, none: {} } };
const ENEMY_OF = (k) => ENEMIES[k] || null;
const BOSS_OF = (k) => BOSSES[k] || null;
const STAGE_OF = (k) => STAGES[k] || null;

const CASES = [
  { pub: null, room: null, myId: 'p1' },
  { pub: {}, room: null, myId: 'p1' },
  { pub: { players: [{ playerId: 'p2', seat: 1, ready: true }, { playerId: 'p1', seat: 0, ready: false }], modeId: 'standard', stageId: 's1', bossId: 'b1', lastRound: 12 }, room: { mode: 'duo' }, myId: 'p1' },
  { pub: { players: [{ playerId: 'p1', seat: 0, ready: true }], rerollVote: { id: 1 }, modeId: 'one' }, room: null, myId: 'p1' },
  { pub: { players: [{ playerId: 'x', seat: 0, ready: 1 }], modeId: 'singleX' }, room: null, myId: 'p1' },
  { pub: { players: [], modeId: 'none', stageId: '', bossId: 'b1' }, room: { mode: 'solo' }, myId: null },
  { pub: { players: [{ playerId: 'p1', seat: 0 }], recon: { bossKey: 'rb' }, bossId: 'b1' }, room: null, myId: 'p1' },
  { pub: { players: [{ playerId: 'p1', seat: 0 }], recon: { bossKey: 'missing' }, bossId: 'b1' }, room: null, myId: 'p1' },
  { pub: { players: [], recon: { bossKey: 'rb2' } }, room: null, myId: 'p1' },
  { pub: { players: [], bossId: 'missing' }, room: null, myId: 'p1' },
  { pub: { players: [], bossId: 'b2' }, room: null, myId: 'p1' },
  { pub: { players: [], bossId: 'b3', stageId: 's2', modeId: 'standard', factions: ['f1', 'f2'], setupRevision: 3 }, room: null, myId: 'p1' },
  { pub: { players: [{ playerId: 'p1', seat: 0, ready: false }], modeId: 'standard' }, room: null, myId: 'p1' },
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

const out = CASES.map((c) => facts(c.pub, c.room, c.myId, CONFIG, ENEMY_OF, BOSS_OF, STAGE_OF));
const spec = { cases: CASES.map((c) => ({ pub: c.pub, room: c.room, myId: c.myId })),
  config: CONFIG, enemies: ENEMIES, bosses: BOSSES, stages: STAGES };
const checks = [{ name: 'briefing', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
