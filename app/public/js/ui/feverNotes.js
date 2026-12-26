// 颂乐人偶：每名在场成员身上的 Fever 积攒图标。
//
// 图标如今直接画进渲染层（render/units.js 的 `UnitView.setFeverNote`）：它在模型的 HUD 容器里，
// 跟着模型缩放/移动，所以只处于角色模型之上，会被其它 DOM UI 覆盖。
// 这里只负责把快照里的 Fever 值分发给本机场上的成员。

const BOND_ID = 'aveMujica';
const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
let lastRaw = null;

/**
 * 按当前快照/棋盘刷新图标。`visible` 为假（不在本机战斗）时全部收起。
 * @param {{ fever: any, board: any[]|null, chess: any, view: any, visible: boolean }} s
 */
export function syncFeverNotes({ fever, board, chess, view, visible }) {
  const map = new Map();
  if (visible && fever && Array.isArray(board) && chess) {
    // 触发 Fever 后积攒值清零（图标的空态）；Fever 期间顶部条显示的是剩余窗口，不拿来填这枚图标。
    const cap = Number(fever.max) > 0 ? Number(fever.max) : 450;
    const ratio = fever.active ? 0 : clamp((Number(fever.v) || 0) / cap, 0, 1);
    for (const p of board) {
      if (!p || p.kind !== 'chess' || !Number.isInteger(p.uid)) continue;
      const rec = chess[p.id];
      if (!(rec && Array.isArray(rec.bonds) && rec.bonds.includes(BOND_ID))) continue;
      map.set(p.uid, ratio);
    }
  }
  const raw = (view && view.raw) || view || null;
  lastRaw = raw;
  if (raw && typeof raw.setFeverNotes === 'function') raw.setFeverNotes(map);
}

/** 离开战斗 / 离开对局：把图标全部收起。 */
export function clearFeverNotes() {
  try { lastRaw?.setFeverNotes?.(new Map()); } catch { /* the view may be gone */ }
  lastRaw = null;
}
