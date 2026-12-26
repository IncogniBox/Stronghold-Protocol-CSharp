// tools/dump-itemrules.mjs
//
// 上游 0.4 `shared/itemRules.js` 的对拍：装备的「无法装备给自[编选]干员」文字 / noDiy 标记，
// 以及自选件的判定。
// 用法：node tools/dump-itemrules.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'itemrules.dump.json');
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const R = await import(`file:///${UP.replace(/\\/g, '/')}/shared/itemRules.js`);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'number') return String(v);
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const TEXTS = [
  ['编', '无法装备给自编干员', null],
  ['选', '无法装备给自选干员。其他效果', null],
  ['raw', null, '测试：无法装备给自选干员'],
  ['ok', '正常装备说明', ''],
  ['null', null, null],
  ['number', 5, 6],
  ['empty', '', ''],
];
const ITEMS = [
  ['flag', { noDiy: true }],
  ['flag-false', { noDiy: false, desc: '无法装备给自编干员' }],
  ['flag-one', { noDiy: 1 }],
  ['desc', { desc: '无法装备给自选干员' }],
  ['desc-raw', { descRaw: '无法装备给自编干员' }],
  ['plain', { desc: '攻击力 +10%' }],
  ['empty', {}],
  ['null', null],
  ['string', 'x'],
];
const RECS = [
  ['isDiy-true', { isDiy: true }],
  ['isDiy-one', { isDiy: 1 }],
  ['diyFor', { diyFor: 'chess_x' }],
  ['diyFor-empty', { diyFor: '' }],
  ['diyFor-num', { diyFor: 3 }],
  ['plain', { id: 'chess_x' }],
  ['null', null],
];

const checks = [];
const put = (name, out, spec) => checks.push({ name, out, spec });

put('itemtext', TEXTS.map(([n, d, r]) => [n, R.itemTextForbidsDiy(d, r)]), TEXTS);
put('itemforbids', ITEMS.map(([n, it]) => [n, R.itemForbidsDiy(it)]), ITEMS);
put('chessisdiy', RECS.map(([n, rec]) => [n, R.chessIsDiy(rec)]), RECS);

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: checks.map((c) => ({ name: c.name, out: canon(c.out), spec: c.spec })) }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
