// tools/dump-plugintag.mjs
//
// public/js/ui/pluginTag.js 的纯助手对拍：sizeText / roomPluginFacts / ruleLine / isModdedRoom /
// pluginTagText / pluginMicro。rulePhrases 从 shared/plugins/rules.js 截取（N_ 恒等）。
// 用法：node tools/dump-plugintag.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/plugintag.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/pluginTag.js'), 'utf8');
const RULES = readFileSync(resolve(ROOT, 'reference/app/shared/plugins/rules.js'), 'utf8');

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
const line = (src, prefix) => src.split('\n').find((l) => l.startsWith(prefix));
const grabConst = (src, name) => {
  const key = 'export const ' + name + ' =';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length, depth = 0;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return src.slice(at + 'export '.length, i + 1);
};
const grabConstObject = (src, prefix) => {
  const at = src.indexOf(prefix);
  if (at < 0) throw new Error('missing ' + prefix);
  const open = src.indexOf('{', at);
  let d = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d++;
    else if (src[j] === '}' && --d === 0) {
      const end = src.indexOf(';', j);
      return src.slice(at, end + 1);
    }
  }
  throw new Error('unbalanced ' + prefix);
};

const rulePhrases = new Function('N_', [
  grabConstObject(RULES, 'export const RULE_SWITCHES').replace('export ', ''),
  line(RULES, 'export const RULE_NAMES').replace('export ', ''),
  "const isObj = (v) => !!v && typeof v === 'object' && !Array.isArray(v);",
  "const own = (o, k) => Object.prototype.hasOwnProperty.call(o, k);",
  grab(RULES, 'ruleOption'), grab(RULES, 'rulePhrases'),
  'return rulePhrases;',
].join('\n'))((s) => s);

const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));

const RE = new Function('t', 'rulePhrases', [
  grabConst(SRC, 'sizeText'),
  grab(SRC, 'roomPluginFacts'),
  grab(SRC, 'ruleLine'),
  grabConst(SRC, 'isModdedRoom'),
  grabConst(SRC, 'pluginTagText'),
  grabConst(SRC, 'pluginMicro'),
  'return { sizeText, roomPluginFacts, ruleLine, isModdedRoom, pluginTagText, pluginMicro };',
].join('\n'))(t, rulePhrases);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Set) return '{"__set":[' + [...v].sort().map((s) => JSON.stringify(s)).join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const R3 = {
  content: {
    plugins: [{ id: 'a', auto: true, class: 'content' }, { id: 'b' }, { id: 3 }, { auto: true }, null, 'x'],
    warnings: [{ code: 'W1', text: 't' }, { text: 'x' }, null],
    vs: '1.2', vanilla: false, cs: 'cs1',
    modes: [{ id: 'm1' }, { id: 2 }], modeId: 'm1', dataBytes: 1234,
    rules: { shopBias: 'bondBias' },
  },
  hostId: 'p1',
  inMatch: false,
};
const R4 = { content: { vanilla: true }, hostId: 'p2', inMatch: true };
const R5 = { content: { plugins: 'x', warnings: 'y', modes: {}, rules: [], dataBytes: '12' }, hostId: null };

const FACTS = [
  { room: null, myId: 'p1' },
  { room: {}, myId: 'p1' },
  { room: R3, myId: 'p1' },
  { room: R3, myId: 'p2' },
  { room: R4, myId: 'p2' },
  { room: R5, myId: null },
  { room: { content: { vanilla: false }, hostId: 'p1' }, myId: 'p1' },
];
const SIZES = [null, 'x', true, 0, 500, 1023, 1024, 1048575, 1048576, 1310720, 1.4 * 1048576];
const MODDED = [null, {}, R3, R4, { content: 'x' }];
const TAGTEXT = [null, {}, R3, R4];
const MICRO = [null, {}, { id: 'a' }, { id: 'a', version: '1.2', artBytes: 2048 }, { id: 'b', version: 0, artBytes: 1048576 }, { id: 'c', artBytes: 'x' }, { id: 7, version: 2 }];
const RULE_CASES = [null, {}, { shopBias: 'bondBias' }, { shopBias: 'official' }, { unequip: 'allow', prepLoadout: 'prep' }, []];

const checks = [
  { name: 'size', out: canon(SIZES.map(RE.sizeText)), spec: { cases: SIZES } },
  { name: 'facts', out: canon(FACTS.map((c) => RE.roomPluginFacts(c.room, c.myId))), spec: { cases: FACTS } },
  { name: 'modded', out: canon(MODDED.map(RE.isModdedRoom)), spec: { cases: MODDED } },
  { name: 'ruleline', out: canon(RULE_CASES.map((r) => RE.ruleLine(r))), spec: { cases: RULE_CASES } },
  { name: 'tagtext', out: canon(TAGTEXT.map((r) => RE.pluginTagText(r))), spec: { cases: TAGTEXT } },
  { name: 'micro', out: canon(MICRO.map(RE.pluginMicro)), spec: { cases: MICRO } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
