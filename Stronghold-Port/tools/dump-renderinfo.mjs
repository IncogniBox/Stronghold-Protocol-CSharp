// tools/dump-renderinfo.mjs
//
// public/js/render/app/info.js 的对拍：死亡粒子门 `showsDeathFx` 与视图信息清洗 `renderInfo`。
// 这个模块顶层没有依赖，可以直接 import。
// 用法：node tools/dump-renderinfo.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'renderinfo.dump.json');
const { renderInfo, showsDeathFx } = await import(pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2',
  'public/js/render/app/info.js')).href);

const INFOS = [
  { name: 'null', u: null },
  { name: 'no-id', u: { kind: 'op' } },
  { name: 'id-null', u: { id: null } },
  { name: 'id-number', u: { id: 3 } },
  { name: 'id-string', u: { id: 'u3' } },
  { name: 'minimal', u: { id: 1 } },
  { name: 'defaults', u: { id: 2, kind: '', side: 'enemy', name: null, tier: 0, golden: 0, x: '3', y: 'x', maxHp: '50' } },
  { name: 'full', u: {
    id: 7, uid: 'u7', kind: 'op', side: 'ally', ownerId: 'p1', defId: 'd7', name: 'N', tier: 2, golden: 1,
    spine: 'sp', avatar: 'av', x: 4.5, y: -2, facing: -1, maxHp: 0, boss: 1, motion: 'FLY',
    atkInterval: 1.25, dir: 'DOWN', form: 'f1', skillIndex: 2, ammoSkill: true, moduleId: 'm1',
    area: 'board', items: ['i1', 2, 'i2', null],
    itemProgress: [{ uid: 'u1', id: 'i1', current: 2, total: 8 }],
    progress: { current: 1, total: 3 },
    ownerCharId: 'owner9',
    standInFor: 'sif', skin: 'sk1',
    diy: { charId: 'c9', skillIndex: 3, uniEquipId: 'm2' },
  } },
  { name: 'types', u: {
    id: 8, uid: 0, kind: 5, side: 'other', ownerId: 0, defId: 0, name: 0, tier: '3', golden: '', x: true, y: false,
    facing: '-1', maxHp: -4, boss: '', motion: 0, atkInterval: -3, dir: 5, form: null, skillIndex: 2.5,
    ammoSkill: 1, moduleId: 7, area: '', items: 'x', itemProgress: 'x', progress: [], ownerCharId: '',
    standInFor: '', skin: '', diy: { charId: 1 },
  } },
  { name: 'diy-bad', u: { id: 9, diy: { charId: 'c1' } } },
  { name: 'diy-skill-float', u: { id: 10, diy: { charId: 'c1', skillIndex: 1.5, uniEquipId: 2 } } },
  { name: 'spine-chain', u: { id: 13, defId: 'dd' } },
  { name: 'nan-numbers', u: { id: 14, x: null, y: {}, maxHp: [], facing: -1 } },
];

const DEATHS = [
  { name: 'op', info: { kind: 'op' }, consumed: false, reason: null },
  { name: 'device', info: { kind: 'device' }, consumed: false, reason: null },
  { name: 'null-info', info: null, consumed: false, reason: null },
  { name: 'consumed', info: { kind: 'op' }, consumed: true, reason: null },
  { name: 'forced', info: { kind: 'op' }, consumed: false, reason: 'forcedExit' },
  { name: 'die', info: { kind: 'op' }, consumed: false, reason: 'die' },
  { name: 'consumed-device-forced', info: { kind: 'device' }, consumed: true, reason: 'forcedExit' },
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

const out = {
  infos: INFOS.map((c) => ({ name: c.name, got: renderInfo(c.u) })),
  deaths: DEATHS.map((c) => ({ name: c.name, got: showsDeathFx(c.info, c.consumed, c.reason) })),
};

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'renderinfo', spec: { infos: INFOS, deaths: DEATHS }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT);
