// tools/dump-ui-settings.mjs
//
// public/js/ui/gameLogic/settings.js 的纯逻辑对拍（0.4：voiceOverrides / uiTheme / themeMotion 等）。
// voiceLangFor / sanitizeVoiceOverrides 在 0.4 移到 public/js/voicePrefs.js。
// 用法：node tools/dump-ui-settings.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uisettings.dump.json');
const S = await import('../reference/app/public/js/ui/gameLogic/settings.js');
const V = await import('../reference/app/public/js/voicePrefs.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const AUDIO = {
  voice: { char_1: { a: 1 } },
  voiceJp: { char_1: { b: 1 } },
  voiceEn: { char_2: { c: 1 } },
  voiceKr: { char_3: {} },
  voiceNative: { char_4: { d: 1 } },
};
const VOICE_RAW = [
  { char_001_x: 'jp', bad: 'cn', char_2: 'xx', char_3: {}, ['char_' + 'a'.repeat(70)]: 'cn' },
  { char_001_y: 'en', char_002_z: 'kr', char_005_n: 'native' },
  null, [], { char_1: 'cn' },
  { ['char_1_' + 'a'.repeat(80)]: 'jp' },
];
const SETTINGS_RAW = [
  null,
  {},
  { bgm: 0.567, sfx: -1, voice: 2, muted: true, damageNumbers: false, prepDeployFold: false, otherSkins: false },
  { ammoCount: true }, { mysticEnergy: true }, { ammoEnergyCount: false, ammoCount: true }, { ammoEnergyCount: 'x' },
  { quality: 'low', officialFx: 'full', frameRate: 30, textSize: 'xl', voiceLang: 'kr' },
  { quality: 'ultra', officialFx: 'auto', frameRate: 45, textSize: 'huge', voiceLang: 'zz' },
  { frameRate: 0 }, { frameRate: 120, officialFx: 'lite', combatMetrics: true, workshopSkins: false },
  { keys: { refresh: 'KeyG' } }, { keys: 'bad' },
  { voiceNative: true, voiceOverrides: { char_1: 'en', bad: 'jp' } },
  { prepDeployFold: 'partial', uiTheme: 'terminal', themeMotion: false, fullscreenWakeLock: true },
  { prepDeployFold: 'x', uiTheme: 'bad theme!', themeMotion: 'no', fullscreenWakeLock: 'yes' },
  { voiceOverrides: { char_7: 'native', char_8: 'xx' } },
];
const FOR_CASES = [
  ['char_1', 'en', { char_1: 'jp' }, { audio: AUDIO }],
  ['char_1', 'en', { char_1: 'kr' }, { audio: AUDIO }],
  ['char_2', 'en', null, { audio: AUDIO }],
  ['char_3', 'kr', { char_3: 'kr' }, { audio: AUDIO }],
  ['char_4', 'en', null, { audio: AUDIO, native: true }],
  ['char_1', 'zz', { char_1: 'xx' }, { audio: AUDIO }],
  ['char_9', 'jp', { char_9: 'cn' }, null],
  ['char_9', 'en', { char_9: 'jp' }, null],
  ['char_9', 'en', { char_9: 'kr' }, null],
  ['char_1', 'en', {}, { audio: {} }],
  [null, 'en', {}, null],
  [5, 'en', { 5: 'jp' }, null],
];

const outs = {
  textSizes: S.TEXT_SIZES,
  fxModes: S.OFFICIAL_FX_MODES,
  voiceLangs: S.VOICE_LANGS,
  defaults: S.DEFAULT_SETTINGS,
  voiceRaw: VOICE_RAW.map((r) => V.sanitizeVoiceOverrides(r)),
  for: FOR_CASES.map(([id, g, ov, opts]) => V.voiceLangFor(id, g, ov, opts)),
  sanitize: SETTINGS_RAW.map((r) => S.sanitizeSettings(r)),
};
const checks = [{
  name: 'uisettings', out: canon(outs),
  spec: { voiceRaw: VOICE_RAW, settingsRaw: SETTINGS_RAW, forCases: FOR_CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
