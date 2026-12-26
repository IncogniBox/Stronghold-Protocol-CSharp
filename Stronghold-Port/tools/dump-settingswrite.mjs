// tools/dump-settingswrite.mjs
//
// ui/settings.js 的写入口对拍：文字大小回落 / 设置浅合并 + 清洗 / 逐干员配音写入 / 快捷键文案。
// 0.4：sanitizeSettings / hotkeyLabel / TEXT_SIZES 仍由 gameLogic 转出，覆盖表清洗在 public/js/voicePrefs.js。
// 用法：node tools/dump-settingswrite.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import {
  sanitizeSettings, hotkeyLabel, TEXT_SIZES,
} from '../reference/app/public/js/ui/gameLogic.js';
import { sanitizeVoiceOverrides } from '../reference/app/public/js/voicePrefs.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/settingswrite.dump.json');

const applyTextSizeValue = (v) => (TEXT_SIZES.includes(v) ? v : 'sm');
const updateSettings = (cur, patch) => sanitizeSettings({ ...cur, ...patch });
const setVoiceLangByChar = (cur, charId, lang) => {
  const table = cur && typeof cur.voiceOverrides === 'object' && cur.voiceOverrides ? cur.voiceOverrides : {};
  const next = { ...table };
  const clear = lang === '' || lang === null;
  if (clear) delete next[charId]; else next[charId] = lang;
  const judged = sanitizeVoiceOverrides(next);
  const survived = clear ? !Object.hasOwn(judged, charId) : judged[charId] === lang;
  if (!survived) return { ok: false, settings: cur };
  return { ok: true, settings: updateSettings(cur, { voiceOverrides: judged }) };
};
const hotkeyLabelOf = (s, action) => hotkeyLabel(s && s.keys ? s.keys[action] : undefined);

const TEXTS = ['sm', 'md', 'lg', 'xl', 'xx', null, 5, 'SM'];
const CURRENTS = [null, {}, { bgm: 0.5, textSize: 'lg' }, { keys: { buy: 'KeyB' } }, { voiceOverrides: { char_a: 'jp' } }];
const PATCHES = [{ bgm: 2 }, { textSize: 'xx' }, { voiceOverrides: { char_a: 'jp' } }, { keys: { buy: 'KeyQ' } }, {}, null];
const VOICE_CURRENTS = [null, {}, { voiceOverrides: { char_a: 'jp' } }, { voiceOverrides: { char_a: 'jp', char_b: 'en' } },
  { voiceOverrides: 'x' }];
const CHARS = ['char_1_a', 'char_2_b', 'bad id', 5];
const LANGS = ['jp', '', 'cn', null, 'xx', 'native'];
const KEYMAPS = [{ keys: { buy: 'KeyB', refresh: 'Space', sell: 'KeyS' } }, {}, null, { keys: { buy: 'bad' } }];
const ACTIONS = ['buy', 'refresh', 'sell', 'nope'];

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
  textSizes: TEXTS.map(applyTextSizeValue),
  updates: CURRENTS.map((c) => PATCHES.map((p) => updateSettings(c, p))),
  voices: VOICE_CURRENTS.map((c) => CHARS.map((id) => LANGS.map((lang) => setVoiceLangByChar(c, id, lang)))),
  hotkeys: KEYMAPS.map((s) => ACTIONS.map((a) => hotkeyLabelOf(s, a))),
};

const spec = { texts: TEXTS, currents: CURRENTS, patches: PATCHES, voiceCurrents: VOICE_CURRENTS, chars: CHARS,
  langs: LANGS, keymaps: KEYMAPS, actions: ACTIONS };
const checks = [{ name: 'settingswrite', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
