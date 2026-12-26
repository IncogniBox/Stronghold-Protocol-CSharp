// render/vfx/tier.js — 设置「官方特效」 (settings `officialFx`): 'auto' | 'off' | 'lite' | 'full' → the tier the
// official battle effects run at. 'auto' (the default) is 完整 on a desktop and 精简 on a touch device; nothing runs
// when no effects were extracted from the local client (the setting is hidden then, ui/settings.js).

export const OFFICIAL_FX = Object.freeze(['auto', 'off', 'lite', 'full']);

/** A touch-first device (coarse pointer, no fine one): the light tier by default. */
export function touchDevice() {
  try {
    const mm = globalThis.matchMedia;
    if (typeof mm !== 'function') return false;
    return mm('(pointer: coarse)').matches && !mm('(any-pointer: fine)').matches;
  } catch { return false; }
}

/** The effective tier of a setting value ('off' | 'lite' | 'full'). */
export function resolveOfficialFx(value, available = true, touch = touchDevice()) {
  if (!available) return 'off';
  if (value === 'off' || value === 'lite' || value === 'full') return value;
  // 'auto' 在桌面也走精简：完整档用原始尺寸贴图（一个特效 10+ 张、单张可达 1024²），在浏览器的 raw-GL 路径上会让
  // 战场明显卡顿甚至丢 3D 棋盘上下文（用户反馈）；精简是半尺寸贴图 + 发射 ×0.5 + FxLODSetting，观感差别很小。
  // 需要完整观感可在设置里手动选「完整」。
  return 'lite';
}
