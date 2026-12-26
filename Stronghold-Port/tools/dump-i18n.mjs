// tools/dump-i18n.mjs
//
// shared/i18n.js 的文本侧对拍：format 的占位符 / 复数 / 列表 / `{ dn }`、parsePluralForms、
// pluralCategory、列表分隔符、t() / tName()，外加 shared/constants.js 的 ERR_TEXT 整表。
// 端口只注册源语言 zh（t 恒返回 msgid），所以所有 format 的 lang 都归一到 zh。
// 用法：node tools/dump-i18n.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as I from '../reference/app/shared/i18n.js';
import { ERR_TEXT } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/i18n.dump.json');

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return String(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// ---- format ----
const FMT = [
  [null, { a: 1 }, undefined],
  ['没有占位符', { a: 1 }, undefined],
  ['{a}', { a: '甲' }, undefined],
  ['{a}', {}, undefined],
  ['{a}', null, undefined],
  ['{a}', 'str', undefined],
  ['{a}{b}', { a: 'A' }, undefined],
  ['{a}', { a: 3 }, undefined],
  ['{a}', { a: 1.5 }, undefined],
  ['{a}', { a: -0.5 }, undefined],
  ['{a}', { a: true }, undefined],
  ['{a}', { a: null }, undefined],
  ['{a}', { a: ['x', 'y'] }, undefined],
  ['{a}', { a: ['x', '', ['y', 'z']] }, undefined],
  ['{a}', { a: [] }, undefined],
  ['{a}', { a: { dn: '名字' } }, undefined],
  ['{a}', { a: { x: 1 } }, undefined],
  ['{a}', { a: { dn: '' } }, undefined],
  ['{a}', { a: { dn: null } }, undefined],
  ['{n|one|other}', { n: 1 }, undefined],
  ['{n|one|other}', { n: 2 }, undefined],
  ['{n|one:день|few:дня|other:дней}', { n: 1 }, undefined],
  ['{n|one:a|two:b}', { n: 5 }, undefined],
  ['{n|a|b|c}', { n: 1 }, undefined],
  ['{n|a|b}', { n: 0 }, undefined],
  ['{a|one|other}', { a: '1' }, undefined],
  ['{0}号', ['甲', '乙'], undefined],
  ['{1}{2}', ['甲'], undefined],
  ['{a}', ['甲', '乙'], undefined],
  ['第 {r} 回合 · 最终攻势', { r: 14 }, undefined],
  ['{a}', { a: 'x' }, 'en'],
  ['{a}', { a: 'x' }, 'zh-TW'],
  ['{a}', { a: 'x' }, 'zz'],
  ['A {a} B {b} C', { a: 1, b: 2 }, undefined],
];

// ---- parsePluralForms / pluralCategory / listSep ----
const FORMS = ['|second|seconds', '|one:день|few:дня|many:дней|other:дня', '|zero:a|one:b|other:c',
  '|a|b|c', '|one:a', '|other:a|other:b', '|one:a|other:b|few:c', '', '|a', '|one:|other:', 'x|a|b'];
const PLURAL = [['zh', 1], ['zh', 2], ['zh', 1.5], ['zh-TW', 1], ['en', 1], ['en', 2], ['en', 1.5], ['zz', 1], ['', 1]];
const LANGS = ['zh', 'en', 'zh-TW', 'zz'];

// ---- t ----
const T_CASES = [
  ['成功', undefined],
  ['这一级商店要 {chess} 个干员和 {item} 个装备', { chess: 2, item: 3 }],
  [null, { a: 1 }],
  ['x', { a: 1 }],
  ['{n}层', { n: ['a', 'b'] }],
  ['{a}', { a: { dn: '甲' } }],
];

// tName 在 setNameResolver 之后（顺序要紧）
const T_NAME = [['甲', undefined], ['甲', 'zh'], ['甲', 'en'], ['', 'en'], [null, 'en'], ['甲', 'zh-TW']];
I.setNameResolver((name, lang) => `<${lang}>${name}`);

// Forge 专属错误码（0.4 上游没有账号 / 模组等服务器功能）；对拍只比 0.4 的公共表。
// 与 C# 侧 `I18nParity.I18N_FORK_ERR` 保持同一份。
const FORK_ERR = new Set([
  'MOD_UNKNOWN', 'MOD_SET_LOCKED', 'MOD_CONSENT_REQUIRED',
  'AUTH_REQUIRED', 'BAD_CREDENTIALS', 'NAME_TAKEN', 'WEAK_PASSWORD',
]);
const ERR_PUBLIC = Object.fromEntries(Object.entries(ERR_TEXT).filter(([k]) => !FORK_ERR.has(k)));

const outs = {
  format: FMT.map(([tpl, params, lang]) => I.format(tpl, params === undefined ? undefined : params, { lang })),
  forms: FORMS.map((f) => I.parsePluralForms(f)),
  plural: PLURAL.map(([lang, n]) => I.pluralCategory(lang, n)),
  listSep: LANGS.map((lang) => I.format('{a}', { a: ['x', 'y'] }, { lang })),
  t: T_CASES.map(([id, params]) => (params === undefined ? I.t(id) : I.t(id, params))),
  tName: T_NAME.map(([name, lang]) => (lang === undefined ? I.tName(name) : I.tName(name, lang))),
  errText: ERR_PUBLIC,
};

const checks = [{
  name: 'i18n',
  out: canon(outs),
  spec: {
    format: FMT.map(([tpl, params, lang]) => ({ tpl: tpl ?? null, params: params === undefined ? null : params, lang: lang ?? null })),
    forms: FORMS,
    plural: PLURAL,
    langs: LANGS,
    tCases: T_CASES.map(([id, params]) => ({ id: id ?? null, params: params === undefined ? null : params })),
    tNames: T_NAME.map(([name, lang]) => ({ name: name ?? null, lang: lang ?? null })),
    errText: ERR_PUBLIC,
  },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
