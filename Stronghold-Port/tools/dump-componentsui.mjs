// tools/dump-componentsui.mjs
//
// ui/components.js 的纯部分对拍：ICONS / roman / tier / 期限 / 延迟 / 难度 / 医生编号 / 进度 / 倒计时。
// 难度表用真 shared/constants.js（0.4 没有 difficultyLabel / isReconMode）
// 用法：node tools/dump-componentsui.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { DIFFICULTY_NAMES, DIFFICULTY_COLORS } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/componentsui.dump.json');

const ICONS = {
  check: { d: 'M9.5 16.2 5.3 12l-1.4 1.4 5.6 5.6L20.1 8.4 18.7 7z' },
  close: { d: 'M6.4 5 5 6.4 10.6 12 5 17.6 6.4 19 12 13.4 17.6 19 19 17.6 13.4 12 19 6.4 17.6 5 12 10.6z' },
  exit: { d: 'M20 3H10v2h8v14h-8v2h10zM8.4 7.4 7 6l-6 6 6 6 1.4-1.4L4.8 13H15v-2H4.8z' },
  crown: { d: 'M3 7l4.6 4.2L12 4l4.4 7.2L21 7l-1.8 10H4.8zM5 19h14v2H5z' },
  robot: { d: 'M11 2h2v3h4a3 3 0 0 1 3 3v8a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3V8a3 3 0 0 1 3-3h4zM8.5 9.5a1.75 1.75 0 1 0 0 3.5 1.75 1.75 0 0 0 0-3.5zm7 0a1.75 1.75 0 1 0 0 3.5 1.75 1.75 0 0 0 0-3.5zM9 15v1.6h6V15zM1 10h2v5H1zm20 0h2v5h-2z', eo: true },
  copy: { d: 'M8 3h11v13h-2V5H8zM5 7h10v14H5zm2 2v10h6V9z', eo: true },
  link: { d: 'M9 7H6.5a5 5 0 0 0 0 10H9v-2H6.5a3 3 0 0 1 0-6H9zm6 0h2.5a5 5 0 0 1 0 10H15v-2h2.5a3 3 0 0 0 0-6H15zM8 11h8v2H8z' },
  plus: { d: 'M11 4h2v7h7v2h-7v7h-2v-7H4v-2h7z' },
  minus: { d: 'M4 11h16v2H4z' },
  user: { d: 'M12 3a4 4 0 1 1 0 8 4 4 0 0 1 0-8zM4 21a8 7 0 0 1 16 0z' },
  users: { d: 'M9 4a3.5 3.5 0 1 1 0 7 3.5 3.5 0 0 1 0-7zM2 20a7 6.5 0 0 1 14 0zM16.5 5a3 3 0 1 1 0 6 3 3 0 0 1 0-6zm.9 8.1A6.5 6 0 0 1 22.5 20H18a8.6 8.6 0 0 0-2.4-6.1 6 6 0 0 1 1.8-.8z' },
  rook: { d: 'M5 3h3v2h2V3h4v2h2V3h3v5l-2 2v7l2 2v2H5v-2l2-2v-7L5 8z' },
  signal: { d: 'M2 17h3v4H2zm6-4h3v8H8zm6-4h3v12h-3zm6-4h3v16h-3z' },
  chart: { d: 'M4 12h4v7H4zm6-6h4v13h-4zm6 3h4v10h-4zM3 20h18v2H3z' },
  refresh: { d: 'M12 4a8 8 0 0 1 7.4 5H17v2h6V5h-2v2.3A10 10 0 0 0 2 12h2a8 8 0 0 1 8-8zm0 16a8 8 0 0 1-7.4-5H7v-2H1v6h2v-2.3A10 10 0 0 0 22 12h-2a8 8 0 0 1-8 8z' },
  snow: { d: 'M11 2h2v4.2l2.3-2.3 1.4 1.4-3.7 3.7v2h2l3.7-3.7 1.4 1.4-2.3 2.3H22v2h-4.2l2.3 2.3-1.4 1.4-3.7-3.7h-2v2l3.7 3.7-1.4 1.4-2.3-2.3V22h-2v-4.2l-2.3 2.3-1.4-1.4 3.7-3.7v-2H9l-3.7 3.7-1.4-1.4L6.2 13H2v-2h4.2L3.9 8.7l1.4-1.4L9 11h2V9L7.3 5.3l1.4-1.4L11 6.2z' },
  chevronRight: { d: 'M8.6 5 7.2 6.4 12.8 12l-5.6 5.6L8.6 19l7-7z' },
  chevronLeft: { d: 'M15.4 5l1.4 1.4-5.6 5.6 5.6 5.6-1.4 1.4-7-7z' },
  chevrons: { d: 'M5.6 5 4.2 6.4 9.8 12l-5.6 5.6L5.6 19l7-7zm7 0-1.4 1.4 5.6 5.6-5.6 5.6 1.4 1.4 7-7z' },
  hourglass: { d: 'M6 2h12v2h-1v3.5L13.5 12l3.5 4.5V20h1v2H6v-2h1v-3.5l3.5-4.5L7 7.5V4H6zm3 2v2.8l3 3.9 3-3.9V4zm0 16h6v-2.8l-3-3.9-3 3.9z', eo: true },
  dots: { d: 'M5 10.3a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4zm7 0a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4zm7 0a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4z' },
  key: { d: 'M14.5 3a6.5 6.5 0 1 1-2.6 12.5l-1.1 1.1H9v2H7v2H3v-3.6l5.5-5.5A6.5 6.5 0 0 1 14.5 3zm1.5 3a2 2 0 1 0 0 4 2 2 0 0 0 0-4z', eo: true },
  search: { d: 'M10 3a7 7 0 0 1 5.6 11.2l5.6 5.6-1.4 1.4-5.6-5.6A7 7 0 1 1 10 3zm0 2a5 5 0 1 0 0 10 5 5 0 0 0 0-10z', eo: true },
  info: { d: 'M12 2a10 10 0 1 1 0 20 10 10 0 0 1 0-20zm-1 8v7h2v-7zm0-3v2h2V7z', eo: true },
  warn: { d: 'M12 2 1 21h22zm-1 7v6h2V9zm0 7.5v2h2v-2z', eo: true },
  play: { d: 'M7 4v16l13-8z' },
  mic: { d: 'M12 14a3 3 0 0 0 3-3V5a3 3 0 0 0-6 0v6a3 3 0 0 0 3 3zm5-3a5 5 0 0 1-10 0H5a7 7 0 0 0 6 6.9V21H8v2h8v-2h-3v-3.1A7 7 0 0 0 19 11z' },
  edit: { d: 'M3 17.2V21h3.8l11-11-3.8-3.8zM20.7 7.1a1 1 0 0 0 0-1.4l-2.4-2.4a1 1 0 0 0-1.4 0l-1.8 1.8 3.8 3.8z' },
  sword: { d: 'M20 3h1v4L10.4 17.6l1.4 1.4-1.4 1.4-2.1-2.1-3.5 3.5-1.4-1.4 3.5-3.5L4.8 14.8l1.4-1.4 1.4 1.4L18 4z' },
  shield: { d: 'M12 2 4 5v6c0 5 3.4 9.3 8 11 4.6-1.7 8-6 8-11V5z' },
  wifiOff: { d: 'M2 17h3v4H2zm6-4h3v8H8zm6-4h3v12h-3zm6-4h3v16h-3zM2.4 1 23 21.6 21.6 23 1 2.4z' },
  expand: { d: 'M3 3h7v2H5v5H3zm11 0h7v7h-2V5h-5zM3 14h2v5h5v2H3zm16 0h2v7h-7v-2h5z' },
  collapse: { d: 'M8 3h2v7H3V8h5zm6 0h2v5h5v2h-7zM3 14h7v7H8v-5H3zm11 0h7v2h-5v5h-2z' },
  homePlus: { d: 'M12 2 22 10.5V21H2V10.5zm0 2.6-8 6.8V19h16v-7.6zM11 10h2v2.5h2.5v2H13V17h-2v-2.5H8.5v-2H11z', eo: true },
  rotate: { d: 'M7 2h8a2 2 0 0 1 2 2v7h-2V4H7v16h4v2H7a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2zm8 12h5a2 2 0 0 1 2 2v4a2 2 0 0 1-2 2h-5a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2zm0 2v4h5v-4z', eo: true },
  book: { d: 'M2 4h7.5A3.5 3.5 0 0 1 12 5.1 3.5 3.5 0 0 1 14.5 4H22v16h-7.5a1.5 1.5 0 0 0-1.5 1.5h-2A1.5 1.5 0 0 0 9.5 20H2zm2 2v12h5.5c.5 0 1 .1 1.5.3V7.5A1.5 1.5 0 0 0 9.5 6zm10.5 0A1.5 1.5 0 0 0 13 7.5v10.8c.5-.2 1-.3 1.5-.3H20V6z', eo: true },
  eye: { d: 'M12 5c5 0 9 4.5 10 7-1 2.5-5 7-10 7S3 14.5 2 12c1-2.5 5-7 10-7zm0 3a4 4 0 1 0 0 8 4 4 0 0 0 0-8zm0 2a2 2 0 1 1 0 4 2 2 0 0 1 0-4z', eo: true },
};

const ROMAN = ['', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X'];
const roman = (n) => ROMAN[n | 0] || '';
const tierLevel = (tier) => Math.max(1, Math.min(6, Number(tier) | 0 || 1));
const hasDeadline = (d) => Number.isFinite(d) && d > 0;
const secondsLeft = (deadline, now) => (hasDeadline(deadline) ? Math.max(0, Math.ceil((deadline - now) / 1000)) : null);
const doctorNo = (id) => {
  let h = 2166136261;
  for (const ch of String(id ?? '')) {
    h ^= ch.codePointAt(0);
    h = Math.imul(h, 16777619) >>> 0;
  }
  return String(h % 10000).padStart(4, '0');
};
const ping = (ms, online = true) => {
  const ok = online && Number.isFinite(ms);
  const tier = !ok ? 'off' : ms < 60 ? 'low' : ms < 200 ? 'medium' : 'high';
  return { ok, tier, text: ok ? Math.min(9999, Math.round(ms)) : '--', icon: ok ? 'signal' : 'wifiOff',
    title: ok ? `当前延迟 ${ms}ms` : '未连接' };
};
const difficultyInfo = (difficulty, mode) => {
  const label = DIFFICULTY_NAMES[difficulty] || null;
  const name = label || difficulty || '—';
  const color = DIFFICULTY_COLORS[difficulty] || 'var(--text-lo)';
  const iconKey = DIFFICULTY_NAMES[difficulty] ? `modeIcon/mode_${String(difficulty).toLowerCase()}_icon` : null;
  return { name, color, iconKey, hasName: label != null };
};
const progress = (value, max = 100) => {
  const m = Number.isFinite(max) && max > 0 ? max : 100;
  const v = Number.isFinite(value) ? Math.max(0, Math.min(m, value)) : 0;
  return { m, v, pct: (v / m) * 100, roundV: Math.round(v), roundM: Math.round(m) };
};
const countdown = ({ hasSeconds, seconds = null, deadline = null, now = 0, total = null, warnAt = 10, bars = 5 }) => {
  const live = !hasSeconds && hasDeadline(deadline);
  const remain = hasSeconds && Number.isFinite(Number(seconds)) ? Math.max(0, Math.floor(Number(seconds)))
    : live ? secondsLeft(deadline, now) : null;
  const warn = remain != null && remain <= warnAt;
  const text = remain == null ? '--' : String(Math.min(999, remain)).padStart(2, '0');
  const lit = remain == null ? 0 : Number.isFinite(total) && total > 0
    ? Math.max(0, Math.min(bars, Math.ceil((remain / total) * bars))) : bars;
  return { live, remain, warn, text, lit };
};

const NUM_VALUES = [-1, 0, 1, 7, 10, 11, 2.7, null, 5];
const TIERS = [1, 0, 7, 9, -2, 2.5, '3', null];
const DEADLINES = [0, -1, 10000, null, '10000'];
const DOCTOR = ['', null, 'abc', '中文', '😀', 5, 'player-1'];
const PINGS = [[50, true], [60, true], [199, true], [200, true], [99999, true], [50, false], [null, true], [NaN, true]];
const DIFFS = ['FUNNY', 'NORMAL', 'HARD', 'ABYSS', 'abyss', 'X', null];
const MODES = [null, 'recon', 'mode_recon_abyss', 'solo', 'mode_reconX', 'mode_recon'];
const PROGRESS = [[0, 100], [50, 100], [-5, 100], [150, 100], [5, 0], [5, -3], ['5', 100], [NaN, 50]];
const COUNTDOWNS = [
  { hasSeconds: false, deadline: 10000, now: 4000, total: 10 },
  { hasSeconds: true, seconds: 5 },
  { hasSeconds: true, seconds: -3 },
  { hasSeconds: true, seconds: '7.8' },
  { hasSeconds: true, seconds: null },
  { hasSeconds: false, deadline: 0, now: 4000 },
  { hasSeconds: false, deadline: 10000, now: 4000, total: null },
  { hasSeconds: true, seconds: 1000 },
  { hasSeconds: true, seconds: 10, warnAt: 10, total: 40 },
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
  icons: ICONS,
  romans: NUM_VALUES.map(roman),
  tiers: TIERS.map(tierLevel),
  deadlines: DEADLINES.map((d) => [hasDeadline(d), secondsLeft(d, 4000)]),
  doctors: DOCTOR.map(doctorNo),
  pings: PINGS.map(([ms, on]) => ping(ms, on)),
  difficulties: DIFFS.map((d) => MODES.map((m) => difficultyInfo(d, m))),
  progress: PROGRESS.map(([v, m]) => progress(v, m)),
  countdowns: COUNTDOWNS.map(countdown),
};

const spec = { numValues: NUM_VALUES, tiers: TIERS, deadlines: DEADLINES, doctor: DOCTOR, pings: PINGS,
  diffs: DIFFS, modes: MODES, progress: PROGRESS, countdowns: COUNTDOWNS };
const checks = [{ name: 'componentsui', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
