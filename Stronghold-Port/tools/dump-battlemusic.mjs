// tools/dump-battlemusic.mjs
//
// ui/battleMusic.js 的纯逻辑对拍：战斗 key 判定 / 存盘曲目归一 / snapshot / pick / sync 的 want 合取。
// 媒体与音频图由宿主负责，dump 只按源码抄出表达式。
// 用法：node tools/dump-battlemusic.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/battlemusic.dump.json');

const isBattleKey = (key) => typeof key === 'string' && key !== 'lobby';

const normalize = (v) => {
  if (!v || typeof v !== 'object' || typeof v.url !== 'string' || !v.url) return null;
  return { id: String(v.id || v.url), name: String(v.name || '').slice(0, 180), url: v.url };
};

const snapshot = (saved, playing, failed) => ({
  id: saved?.id || '', name: saved?.name || '', hasTrack: !!(saved && saved.url), playing, failed,
});

const pick = (track) => {
  if (!track) return null;
  return { id: String(track.id), name: String(track.name || '').slice(0, 180), url: track.url };
};

const want = (battleNow, hasSaved, failed, bgmSilent, hidden, bossMusicOn) =>
  battleNow && hasSaved && !failed && !bgmSilent && !hidden && !bossMusicOn;

const NORMALIZE = [
  undefined, null, 0, '', 'x', [], {},
  { url: '' }, { url: 5 }, { url: null }, { url: 'u' },
  { id: 'i', url: 'u' }, { id: 0, url: 'u' }, { id: '', name: 'n', url: 'u' },
  { id: 5, name: 0, url: 'u' }, { id: null, name: null, url: 'u' },
  { name: 'a'.repeat(200), url: 'u' }, { name: '中'.repeat(181), url: 'u' },
  { id: { a: 1 }, url: 'u' }, { id: true, url: 'u' },
];
const SAVED = [
  null,
  { id: 'i', name: 'n', url: 'u' },
  { id: 0, name: '', url: '' },
  { id: 5, name: 5, url: 'u' },
  { id: false, name: [], url: 1 },
];
const PICKS = [
  null, {}, { id: 'i', name: 'n', url: 'u' }, { id: 0, name: '', url: 'u' },
  { id: null, name: null, url: 'u' }, { id: 5, name: 'a'.repeat(200), url: 'u' },
  { name: 0, url: 'u' }, { name: [], url: 'u' }, { id: undefined, url: 'u' },
];
const KEYS = ['lobby', 'prep', 'combat', 'boss:1', '', null, 5, true, undefined];
const AXES = [false, true];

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

const snapshots = [];
for (const saved of SAVED) for (const playing of AXES) for (const failed of AXES) snapshots.push(snapshot(saved, playing, failed));

const wants = [];
for (const battleNow of AXES) for (const hasSaved of AXES) for (const failed of AXES) {
  for (const bgmSilent of AXES) for (const hidden of AXES) for (const bossMusicOn of AXES) {
    wants.push(want(battleNow, hasSaved, failed, bgmSilent, hidden, bossMusicOn));
  }
}

const spec = { normalizeCases: NORMALIZE, saved: SAVED, picks: PICKS, keys: KEYS, axes: AXES };
const out = {
  normalize: NORMALIZE.map(normalize),
  snapshots,
  picks: PICKS.map(pick),
  keys: KEYS.map(isBattleKey),
  wants,
};

const checks = [{ name: 'battlemusic', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
