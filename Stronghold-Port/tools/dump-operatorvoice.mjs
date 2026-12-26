// tools/dump-operatorvoice.mjs
//
// public/js/ui/operatorVoice.js 的 operatorVoiceOptions 对拍：跟随全局 / 真的有树的语言 / native / 存过但这台没有。
// voicePrefs.js 不在快照里，VOICE_PICKS 与 VOICE_TREES 由用例注入。
// 用法：node tools/dump-operatorvoice.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/operatorvoice.dump.json');
const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const SRC = readFileSync(resolve(APP, 'public/js/ui/operatorVoice.js'), 'utf8');
const { VOICE_LANGS, VOICE_PICKS, VOICE_TREES } = await import('../reference/app/public/js/voicePrefs.js');
const { t, N_ } = await import('../reference/app/shared/i18n.js');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const lines = SRC.split('\n');
const a = lines.findIndex((l) => l.startsWith('const NATIVE_NAMES'));
const b = lines.findIndex((l, i) => i >= a && l.trim() === '};');
const natives = lines.slice(a, b + 1).join('\n');
const langNames = SRC.match(/const VOICE_LANG_NAMES = \{[\s\S]*?\};/)[0];

const OV = new Function('t', 'N_', 'VOICE_LANGS', 'VOICE_PICKS', 'VOICE_TREES',
  [langNames, natives, grab('hasTree'), grab('nativeLabel'), grab('operatorVoiceOptions')].join('\n') +
  '\nreturn { operatorVoiceOptions };')(
  t, N_, VOICE_LANGS, VOICE_PICKS, VOICE_TREES);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return JSON.stringify(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const MANIFESTS = [
  null,
  {},
  { voice: { c1: { a: 1 } } },
  {
    voice: { c1: { a: 1 } }, voiceJp: { c1: { a: 1 } }, voiceEn: { c1: {} },
    voiceKr: { c1: { a: 1 }, c2: { a: 1 } }, voiceNative: { c1: { a: 1 } },
    voiceNativeLangType: { c1: 'GER', c2: 'XXX', c3: 'CN_TOPOLECT' },
  },
  { voice: { c1: [] }, voiceJp: { c1: 'x' }, voiceEn: { c1: { a: 1 } } },
];
const SAVED = [undefined, '', 'jp', 'en', 'kr', 'native', 'zzz', 'GER'];
const CHARS = ['c1', 'c2', 'c9'];

const outs = [];
for (const m of MANIFESTS) for (const ch of CHARS) for (const s of SAVED) outs.push(OV.operatorVoiceOptions(m, ch, s));

const checks = [{
  name: 'operatorvoice',
  out: canon(outs),
  spec: { manifests: MANIFESTS, chars: CHARS, saved: SAVED,
    voiceLangs: VOICE_LANGS, picks: VOICE_PICKS, trees: VOICE_TREES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
