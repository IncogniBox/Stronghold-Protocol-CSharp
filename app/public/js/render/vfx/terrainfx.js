import { boardToUnity } from './math.js';
import { GLYPH } from '../style.js';

// Tile._effect in the official battle/prefabs/[uc]tiles.ab; glyphs are classified by board3d/layout.js.
export const TERRAIN_EFFECTS = Object.freeze({ w: 'mapeff_079_dikuai_01', i: 'map_promote_01', m: 'mapeff_mud_ground_01' });

/** Map-owned loops have their own lifetime: battle resets must not remove preparation terrain effects. */
export class TerrainFx {
  constructor(ofx) { this.ofx = ofx; this.key = null; this.handles = []; this.marks = new Map(); }

  /**
   * 策略地块（恐惧 / 激发）的官方贴片：画在地形渲染器上。
   * 这些 prefab 是平铺在地块上的网格四边形（map_v079_dikuai02 等），和地形贴片同属这个渲染器——
   * 主特效层（ctx.ofx）只画得动单位身上朝相机的 billboard，平铺网格会被棋盘遮住。
   * `id` 是格的键（`fearTile:3,4`）；服务端每 2.5 秒重发一次当作续期。
   */
  markTile(id, prefab, r, c, h, ttl = 4) {
    if (!this.ofx.active || !prefab) return false;
    const now = this.ofx.time;
    const cur = this.marks.get(id);
    if (cur) { cur.until = now + ttl; return true; }
    this.marks.set(id, { prefab, r, c, h: h || 0, until: now + ttl, handle: null });
    return true;
  }

  _syncMarks() {
    const ofx = this.ofx;
    if (!ofx.active) return;
    const now = ofx.time;
    for (const [id, m] of this.marks) {
      if (m.until < now || (m.handle && (m.handle.cancelled || m.handle.done))) {
        if (m.handle) m.handle.kill();
        this.marks.delete(id);
        continue;
      }
      if (!m.handle && ofx.lib.has(m.prefab)) {
        m.handle = ofx.spawn(m.prefab, { pos: boardToUnity(m.c, m.r, m.h), groundZ: -m.h },
          { loop: true, seed: (m.r * 21 + m.c + 1) * 97 });
      }
    }
  }

  update(board, dt) {
    const effects = board?.stage?.arena ? TERRAIN_EFFECTS : { w: TERRAIN_EFFECTS.w };
    const rawHeight = board?.official?.doc?.tileDepthHeights?.[board?.stage?.scenePiece?.group];
    // [ASSUMED] Old packs keep the board approximation; fresh native wall/bench depth comes from MapSettings.
    const height = Number.isFinite(rawHeight) && rawHeight >= 0 && rawHeight <= 4 ? rawHeight : null;
    const key = board && this.ofx.active ? `${board.stageKey}|${board.areaKey}|${this.ofx.tier}|${height}` : '';
    if (key !== this.key) {
      this.clear(); this.key = key;
      if (key) {
        const grid = board.board?.grid || [];
        // This independent FX renderer does not inherit the 3D canvas's depth buffer.
        // Give its native ZTest materials the visible board's heights, including the bench
        // in front of the road. Hidden field families must not become phantom occluders.
        this.ofx.setGround((r, c) => {
          const tile = grid[r]?.[c];
          if (!tile?.drawn) return 0;
          const cls = GLYPH[tile.glyph]?.h;
          return height != null && (cls === 'wall' || cls === 'bench') ? height : tile.h;
        }, key);
        for (let r = 0; r < grid.length; r++) for (let c = 0; c < grid[r].length; c++) {
          const tile = grid[r][c], effect = effects[tile.glyph];
          if (!tile.drawn || !effect || !this.ofx.lib.has(effect)) continue;
          const handle = this.ofx.spawn(effect, {pos:boardToUnity(c, r, tile.h), groundZ:-tile.h},
            {loop:true, seed:(r * 21 + c + 1) * 97});
          if (handle) this.handles.push({glyph:tile.glyph, handle});
        }
      }
    }
    const visible = new Set(this.handles.filter(({handle})=>handle.effect && !handle.cancelled && !handle.effect.done).map(x=>x.glyph));
    board?.setNativeTerrain?.(visible);
    this._syncMarks();
    if (this.ofx.active) this.ofx.update(dt);
  }

  clear() {
    for (const {handle} of this.handles) handle.kill();
    this.handles = []; this.key = null;
    for (const m of this.marks.values()) if (m.handle) m.handle.kill();
    this.marks.clear();
    this.ofx.clear();
  }
}
