// tools/dump-vfx-skillattack.mjs
//
// public/js/render/skillAttack.js 的 skillAttackMode：固定 index + 各种 info/rec/slot 组合。
// 用法：node tools/dump-vfx-skillattack.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxskillattack.dump.json');

const M = await import('../reference/app/public/js/render/skillAttack.js');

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

const IDX = {
  units: {
    char_423_blemsh: {
      kind: 'operator',
      modes: [
        { name: 'Default', attack: { animKey: 'Base' } },
        { name: 'S2', attack: { animKey: 'Attack_Down' } },
        { name: 'S3', attack: { animKey: 'Skill_3' } },
        { name: 'S4', attack: {} },
      ],
      skills: {
        ska: { mode: 1 }, skb: { mode: 2 }, skc: {}, skd: { mode: 3 }, ske: { mode: 9 },
      },
    },
    char_other: {
      kind: 'operator',
      modes: [{ name: 'Default', attack: { animKey: 'X' } }],
      skills: { so: { mode: 0 } },
    },
    char_noskill: { kind: 'operator', modes: [{ name: 'Default', attack: { animKey: 'Y' } }], skills: {} },
  },
  skills: {},
};

const CASES = [
  { label: 's1-s2', info: { spine: 'char_423_blemsh', skillIndex: 1 }, rec: { skills: [{ index: 1, skillId: 'ska' }] } },
  { label: 's0', info: { spine: 'char_423_blemsh', skillIndex: 0 }, rec: { skills: [{ index: 0, skillId: 'ska' }] } },
  { label: 's2-s3', info: { spine: 'char_423_blemsh', skillIndex: 2 }, rec: { skills: [{ index: 2, skillId: 'skb' }] } },
  { label: 's2-default', info: { spine: 'char_423_blemsh', skillIndex: 2 }, rec: { skills: [{ index: 2, skillId: 'skc' }] } },
  { label: 's1-default', info: { spine: 'char_423_blemsh', skillIndex: 1 }, rec: { skills: [{ index: 1, skillId: 'skc' }] } },
  { label: 's1-no-anim', info: { spine: 'char_423_blemsh', skillIndex: 1 }, rec: { skills: [{ index: 1, skillId: 'skd' }] } },
  { label: 's2-no-anim', info: { spine: 'char_423_blemsh', skillIndex: 2 }, rec: { skills: [{ index: 2, skillId: 'skd' }] } },
  { label: 's1-bad-mode', info: { spine: 'char_423_blemsh', skillIndex: 1 }, rec: { skills: [{ index: 1, skillId: 'ske' }] } },
  { label: 's1-no-rec', info: { spine: 'char_423_blemsh', skillIndex: 1 } },
  { label: 'slot5', info: { spine: 'char_423_blemsh', skillIndex: 5 } },
  { label: 'form', info: { spine: 'char_423_blemsh', skillIndex: 1, form: 'husk' } },
  { label: 'other-skill', info: { spine: 'char_other', skillIndex: 0 }, rec: { skills: [{ index: 0, skillId: 'so' }] } },
  { label: 'other-no-skill', info: { spine: 'char_other', skillIndex: 0 } },
  { label: 'noskill', info: { spine: 'char_noskill', skillIndex: 0 } },
  { label: 'rec-only', info: null, rec: { charId: 'char_423_blemsh', skills: [{ index: 1, skillId: 'ska' }] } },
  { label: 'frac-slot', info: { spine: 'char_423_blemsh', skillIndex: 1.5 } },
  { label: 'rec-slot2', info: { spine: 'char_423_blemsh' }, rec: { skills: [{ index: 2, skillId: 'skb' }] } },
  { label: 'null-slot', info: { spine: 'char_423_blemsh', skillIndex: null }, rec: { skills: [{ index: 1, skillId: 'ska' }] } },
  { label: 'diy-char', info: { diy: { charId: 'char_423_blemsh' }, spine: 'x', skillIndex: 1 } },
];

const outs = CASES.map((c) => {
  const o = { info: c.info ?? null, rec: c.rec ?? null };
  if ('skillIndex' in c) o.skillIndex = c.skillIndex;
  return { label: c.label, ret: M.skillAttackMode(IDX, o) };
});

const checks = [{ name: 'vxsa.modes', out: canon({ outs }), spec: { idx: IDX, cases: CASES } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'cases', CASES.length);
