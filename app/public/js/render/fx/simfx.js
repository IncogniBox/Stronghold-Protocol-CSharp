// public/js/render/fx/simfx.js — FxSystem placement of a sim fx event.
// Installed on FxSystem.prototype by ./system.js (a method container: never instantiated; `this` is the effect system).

import { SHOT_HEIGHT, bodyZ } from './camera.js';
import { fxSpec, tilesAround, wallTiles, TILE_MARK_EFFECTS, TILE_MARK_PUFFS, TILE_MARK_IMAGES } from './kinds.js';
import { clamp } from './limits.js';
import { boardToUnity } from '../vfx/math.js';
import { heatwaveLanes } from '../vfx/lanes.js';

/**
 * An fx anchored on a unit (extra.id) is drawn at that unit's rendered position while the event's own (x, y) is within
 * this many tiles of it (it happens on the unit); farther away the fx happens at (x, y) — the sim puts the caster in
 * `id` of many area / target effects (an 'aoe' ahead of the caster, a 'crit' on the victim, 蕾缪安's 'bombard').
 */
const ANCHOR_SNAP = 0.75;

/** 地块标记的官方特效多少战斗秒没有续期就收掉（服务端每 2.5 秒重发一次）。 */
const TILE_MARK_TTL = 4;

const num = (v, d) => { const n = typeof v === 'number' ? v : typeof v === 'string' && v.trim() !== '' ? Number(v) : NaN; return Number.isFinite(n) ? n : d; };

export class FxSim {
  // ---- sim fx (b.ev ['fx', kind, x, y, extra]) -------------------------------------------------------------

  /** Unit view of an fx's `id` / `src` / … (null when unknown or gone). */
  _viewOf(id) {
    if (id == null || !this.ctx.view) return null;
    const v = this.ctx.view(id);
    return v && !v.destroyed ? v : null;
  }

  /**
   * Where an fx happens: on its anchor unit `ex.id` (at the unit's rendered position, so it sticks to a moving unit)
   * when the event's (x, y) is that unit's spot (within ANCHOR_SNAP tiles) or has none; otherwise at (x, y) on the ground
   * — the sim often names the caster in `id` of an effect elsewhere ('aoe' at a target or ahead of the caster, 'crit'
   * on the victim, 'zone' where a skill lands), which used to be drawn on the caster.
   */
  _where(x, y, ex) {
    const v = this._viewOf(ex.id);
    if (v && Number.isFinite(v.x) && Number.isFinite(v.y)) {
      const here = !Number.isFinite(x) || !Number.isFinite(y) || Math.hypot(v.x - x, v.y - y) <= ANCHOR_SNAP;
      if (here) return { x: v.x, y: v.y, z: (v.z || 0) + (v.hover || 0), v };
    }
    return this._point(x, y);
  }

  /** An fx at the sim position (x, y), on the ground there. */
  _point(x, y) {
    return { x, y, z: Number.isFinite(x) && Number.isFinite(y) ? this._groundZ(x, y) : 0, v: null };
  }

  /**
   * b.ev 'fx': every kind the sim / content emits has a visual (FX_KINDS archetypes: blast, shell, zone, telegraph,
   * heal, sp, shield, shatter, summon, vanish, blink, move, wave, mark, reticle, buff, lift, sleep, crit, dodge,
   * counter, dp, coin, crate, down, beam, bolt, strike, volley, pillar, lp, chill, element, flame, qi, lanes), except kinds whose
   * archetype is 'none' (hitCap: a leader hit cancelled by 限伤 draws nothing); unknown kinds get a generic sparkle. `extra` keys used: id (anchor unit — or the shooter of a `pt` kind), r | radius, dur | duration,
   * t (shell flight, game s), src / from / to / target / targets (unit ids), fx, fy / fromX, fromY / tx, ty (positions),
   * element, n, scale, kind, tiles, hold ('lock': the reticle waits while the shooter's skill runs), dr / dc (a
   * direction in tiles: 'qi' points its blade that way), dir (a facing: 'lanes' runs its `n` lanes that way).
   */
  /**
   * 地块标记的官方贴片（TILE_MARK_EFFECTS，官方客户端提取）。
   * 这些 prefab 是**平铺在地块上的网格四边形**，和地形贴片同属地形渲染器（vfx/terrainfx.js 的 markTile）——
   * 主特效层（ctx.ofx）只画得动单位身上朝相机的 billboard，平铺网格会被棋盘遮住，所以优先交给地形层。
   * 地形层不可用时退回主特效层（能画 billboard 的那套）；两者都没有才由调用方画程序化光晕。
   * 服务端每 2.5 秒重发一次，当作续期。
   */
  tileMark(kind, x, y) {
    const keys = TILE_MARK_EFFECTS[kind];
    if (!Array.isArray(keys) || !keys.length || !Number.isFinite(x) || !Number.isFinite(y)) return false;
    const c = Math.round(x), r = Math.round(y);
    const h = this._groundZ(c, r);
    const id = kind + ':' + c + ',' + r;
    // 官方贴片是平铺网格：交给地形渲染器（和地形贴片共用地面高度与深度预通道）
    const terrain = this.ctx.terrainFx;
    let spawned = false;
    if (terrain) {
      for (let i = 0; i < keys.length; i++) if (terrain.markTile(id + '#' + i, keys[i], r, c, h)) spawned = true;
    }
    const ofx = this.ctx.ofx;
    const key = keys[0];
    if (!ofx || !ofx.active || !ofx.lib.has(key)) return spawned;
    const now = ofx.time || 0;
    const live = this._tileMarks || (this._tileMarks = new Map());
    for (const [k, m] of live) {
      const alive = m.until >= now && m.handles.some((hd) => hd && !hd.cancelled && !hd.done);
      if (alive) continue;
      for (const hd of m.handles) hd?.kill();
      live.delete(k);
    }
    const cur = live.get(id);
    if (cur) { cur.until = now + TILE_MARK_TTL; return true; }
    const opts = { loop: true, seed: (r * 21 + c + 1) * 97 };
    const arm = () => {
      if (!ofx.active) return;
      const handles = [];
      for (const [dc, dr] of TILE_MARK_PUFFS) {
        const handle = ofx.spawn(key, { pos: boardToUnity(c + dc, r + dr, h), groundZ: -h }, opts);
        if (handle) handles.push(handle);
      }
      if (handles.length) live.set(id, { handles, until: (ofx.time || 0) + TILE_MARK_TTL });
    };
    if (ofx.lib.def(key)) arm();
    else ofx.lib.load(key).then(arm, () => {});
    return true;
  }

  simFx(kind, x, y, extra) {
    const ex = extra && typeof extra === 'object' ? extra : {};
    const spec = fxSpec(kind, ex);
    if (spec.a === 'none') return; // an event the screen does not show (hitCap, skadiWard, gvialBleed — official layer only)
    const at = spec.pt ? this._point(Number(x), Number(y)) : this._where(Number(x), Number(y), ex);
    if (!Number.isFinite(at.x) || !Number.isFinite(at.y)) return;
    // 蕾缪安 S2: the aimed snipe ('crit' on the locked enemy, from her) ends that aim lock
    if (kind === 'crit' && ex.src != null && ex.id != null) {
      for (const L of this.locks) if (L.src === ex.src && L.id === ex.id) this._releaseLock(L);
    }
    const col = spec.c;
    const r = clamp(num(ex.r ?? ex.radius, spec.r ?? 1), 0.3, 30);
    const ts = this.ctx.timeScale ? Math.max(0.25, this.ctx.timeScale()) : 2;
    const dur = num(ex.dur ?? ex.duration, spec.dur ?? 0) / ts;
    const cam = this.ctx.cam();
    const chest = (v, out = this._p) => (v ? this._chest(v, out) : cam.project(at.x, at.y, at.z + 0.5, out));
    const p = chest(at.v);
    const s = p.s;
    switch (spec.a) {
      case 'blast': {
        if (r >= 12) { this.flashScreen(col, 0.5); break; }
        if (kind === 'bombard') { this._touchLocks(ex.id ?? ex.src ?? null); this._landed(ex.id ?? ex.src ?? null, at.x, at.y, r); }
        this.explosion(at.x, at.y, at.z, r, col, { smoke: spec.smoke, heavy: !!spec.heavy, tiles: ex.tiles ? tilesAround(at.x, at.y, r, ex.tiles) : null });
        break;
      }
      case 'shell': {
        // 蕾缪安 S3: a shell fired now by `id` that lands at (x, y) after `t` game seconds (its 'bombard' explodes there)
        const flight = num(ex.t ?? ex.flight ?? ex.dur ?? ex.duration, 1) / ts;
        this._touchLocks(ex.id ?? ex.src ?? null);
        this.mortar(this._viewOf(ex.id ?? ex.src), at.x, at.y, r, flight);
        break;
      }
      // `key`: one zone the sim re-sends as it moves / grows (an update in place, never a second layer — zones.js)
      case 'zone': this.zone(at.x, at.y, at.z, r, col, Math.max(0.6, dur || 1.5), spec.tex, false, ex.key != null ? String(ex.key) : null); break;
      // 地块标记（恐惧地块 / 激发地块）：2D 特效层直接画官方烘焙的整格贴图（这一层必定渲染），
      // 同时再 spawn 一次官方 prefab 本体（地形层/主特效层），有官方特效时提供流动细节。
      case 'tileMark': {
        const rr = Math.round(at.y), cc = Math.round(at.x);
        const mk = ex.key != null ? 'mark:' + String(ex.key) : `mark:${kind}:${cc},${rr}`;
        this.domainField(mk, [[rr, cc]], col, Math.max(1.2, dur || 1.5), null, TILE_MARK_IMAGES[kind] || null);
        this.tileMark(kind, at.x, at.y);
        break;
      }
      // 国度 (“邪魔的利刃”'s 3×3, 国度's range): a tile field the sim re-sends every pulse, updated in place by `key` (zones.js)
      case 'domain': this.domainField(ex.key != null ? String(ex.key) : null, ex.tiles, col, Math.max(0.3, dur || 0.75)); break;
      case 'wall': {
        // a line of burning tiles through the anchor tile along `axis` ('col' | 'row', from the sim event)
        const rect = this.ctx.fieldRect ? this.ctx.fieldRect() : null;
        const owner = this._viewOf(ex.id);
        this.tileFlash(wallTiles(Number(x), Number(y), ex.axis === 'row' ? 'row' : 'col', rect), col, Math.max(0.6, dur || 1.5), false,
          owner ? { owner, axis: ex.axis, dir: ex.dir || owner.dir } : null);
        break;
      }
      case 'telegraph': {
        const d = Math.max(0.4, dur || 1);
        if (r >= 12) { this.flashScreen(col, 0.45, d); break; }
        if (ex.tiles) this.tileFlash(tilesAround(at.x, at.y, r, ex.tiles), col, d, true);
        else this.zone(at.x, at.y, at.z, r, col, d, 'ring', true);
        break;
      }
      // 盟约寒风 (谢拉格's field-wide wind — the device emits it with no anchor unit): a blizzard up the field and a
      // stronger cold flash (PR #386); an operator's own cold (灵知 S3's start, 麦哲伦 S1's pulse every 3 s: `id` = the
      // unit) keeps the light flurry and the softer flash — a full-screen blizzard every pulse would bury the field
      case 'chill':
        if (ex.id == null) { this.flashScreen(col, 0.45, 1); this.snowfall(col, true); } else { this.flashScreen(col, 0.35, 0.8); this.snowfall(col); }
        break;
      case 'heal': this.heal(at.v || { x: at.x, y: at.y, z: at.z }, 0); break;
      case 'healAoe': {
        this.ring(at.x, at.y, at.z, 0.2, r, col, 0.6);
        const n = this.quality === 'low' ? 4 : 9;
        for (let i = 0; i < n; i++) {
          const a = Math.random() * Math.PI * 2, d = Math.random() * r * 0.85;
          const q = cam.project(at.x + Math.cos(a) * d, at.y + Math.sin(a) * d, at.z + 0.2);
          this.particle('plus', q.x, q.y, { tint: col, vy: -q.s * 0.9, life: 0.8, s0: q.s / 64 * 0.3, s1: q.s / 64 * 0.18, a0: 0.9, a1: 0, fadeIn: 0.1 });
        }
        break;
      }
      case 'sp': {
        for (let i = 0; i < (this.quality === 'low' ? 3 : 7); i++) {
          this.particle('dot', p.x + (Math.random() - 0.5) * s * 0.6, p.y + (Math.random() - 0.2) * s * 0.4, { tint: col, vy: -s * (0.6 + Math.random() * 0.6), life: 0.7, s0: s / 32 * 0.2, s1: 0, a0: 1, a1: 0, fadeIn: 0.05 });
        }
        this.particle('glow', p.x, p.y, { tint: col, life: 0.3, s0: s / 128 * 0.6, s1: s / 128 * 1.1, a0: 0.7, a1: 0 });
        break;
      }
      case 'shield': {
        this.particle('hex', p.x, p.y, { tint: col, life: 0.55, s0: s / 128 * 0.9, s1: s / 128 * 1.25, a0: 0.85, a1: 0, sx: 0.85 });
        this.particle('glow', p.x, p.y, { tint: col, life: 0.4, s0: s / 128 * 0.9, s1: s / 128 * 1.3, a0: 0.5, a1: 0 });
        break;
      }
      case 'shatter': {
        this.particle('hex', p.x, p.y, { tint: col, life: 0.25, s0: s / 128 * 1.1, s1: s / 128 * 1.5, a0: 0.9, a1: 0 });
        for (let i = 0; i < (this.quality === 'low' ? 5 : 12); i++) {
          const a = Math.random() * Math.PI * 2;
          this.particle('shard', p.x + Math.cos(a) * s * 0.3, p.y + Math.sin(a) * s * 0.3, { tint: col, vx: Math.cos(a) * s * 1.6, vy: Math.sin(a) * s * 1.2 - s * 0.3, g: s * 3, life: 0.55, s0: s / 32 * 0.16, s1: s / 32 * 0.05, a0: 1, a1: 0, spin: (Math.random() - 0.5) * 12 });
        }
        break;
      }
      case 'summon': {
        const g = cam.project(at.x, at.y, at.z);
        this.particle('pillar', g.x, g.y, { tint: col, life: 0.55, s0: g.s / 64 * 0.8, s1: g.s / 64 * 0.3, a0: 0.9, a1: 0, sx: 1, ay: 1 });
        this.ring(at.x, at.y, at.z, 0.1, 0.9, col, 0.5, 'hex');
        this.burst(g.x, g.y - g.s * 0.3, g.s, 8, col, { speed: 1.4, up: 0.8, life: 0.5, tex: 'dot' });
        break;
      }
      case 'vanish': {
        this.particle('glow', p.x, p.y, { tint: col, life: 0.4, s0: s / 128 * 0.7, s1: s / 128 * 1.5, a0: 0.8, a1: 0 });
        this.smoke(p.x, p.y, s * 0.7, 0x2c2436, 0.5);
        this.burst(p.x, p.y, s, 7, col, { speed: 1.5, tex: 'dot', life: 0.45 });
        break;
      }
      case 'blink': {
        const fx0 = num(ex.fx ?? ex.fromX, NaN), fy0 = num(ex.fy ?? ex.fromY, NaN);
        if (Number.isFinite(fx0) && Number.isFinite(fy0)) {
          const q = cam.project(fx0, fy0, at.z + 0.5, this._q);
          this.smoke(q.x, q.y, q.s * 0.6, 0x2c2436, 0.45);
          this.particle('glow', q.x, q.y, { tint: col, life: 0.3, s0: q.s / 128 * 0.8, s1: q.s / 128 * 0.2, a0: 0.8, a1: 0 });
          this.streak(fx0, fy0, at.x, at.y, at.z + 0.5, col, 0.3);
        }
        this.particle('glow', p.x, p.y, { tint: col, life: 0.35, s0: s / 128 * 0.3, s1: s / 128 * 1.2, a0: 0.9, a1: 0 });
        this.burst(p.x, p.y, s, 6, col, { speed: 1.4, tex: 'dot', life: 0.4 });
        break;
      }
      case 'move': {
        const fx0 = num(ex.fromX ?? ex.fx ?? ex.x0, NaN), fy0 = num(ex.fromY ?? ex.fy ?? ex.y0, NaN);
        const tx = num(ex.tx, NaN), ty = num(ex.ty, NaN);
        if (Number.isFinite(fx0) && Number.isFinite(fy0)) this.streak(fx0, fy0, at.x, at.y, at.z + 0.35, col, 0.35);
        else if (Number.isFinite(tx) && Number.isFinite(ty)) this.streak(at.x, at.y, tx, ty, at.z + 0.35, col, 0.35);
        const g = cam.project(at.x, at.y, at.z + 0.05);
        for (let i = 0; i < (this.quality === 'low' ? 2 : 5); i++) {
          this.particle('smoke', g.x + (Math.random() - 0.5) * g.s * 0.5, g.y, { add: false, tint: 0x6b6358, vx: (Math.random() - 0.5) * g.s * 0.6, vy: -g.s * 0.2, drag: 2, life: 0.5, s0: g.s / 128 * 0.25, s1: g.s / 128 * 0.55, a0: 0.45, a1: 0 });
        }
        break;
      }
      // a travelling blade (赤刃明霄陈 S3's 龙剑气) when the official trail is not playing (官方特效 off, or
      // chen3_skill_03_trail_01 not installed — skillfx returns true and skips this case when the trail is drawn):
      // a short trail from where it was to where it is, plus a crescent head turned the way it moves. The sim sends
      // one of these every 0.12 s, and the trail outlives that gap so the events join into one sweeping wave.
      // Trail, head and heading share one height; the head is projected after streak(), which reuses this._p /
      // this._q (projected before it, the head was drawn at the trail's start, one event behind)
      case 'qi': {
        const z = at.z + 0.35;
        const fx0 = num(ex.fromX, NaN), fy0 = num(ex.fromY, NaN);
        if (Number.isFinite(fx0) && Number.isFinite(fy0)) this.streak(fx0, fy0, at.x, at.y, z, col, 0.34);
        const h = cam.project(at.x, at.y, z, this._p), hx = h.x, hy = h.y, hs = h.s;
        const dr = num(ex.dr, NaN), dc = num(ex.dc, NaN);
        let rot = 0;
        if (Number.isFinite(dr) && Number.isFinite(dc) && (dr || dc)) {
          const q = cam.project(at.x + dc * 0.5, at.y + dr * 0.5, z, this._q);
          // the `slash` sprite's crescent bulges along its local −y, so this turns that edge onto the travel direction
          rot = Math.atan2(q.x - hx, -(q.y - hy));
        }
        this.particle('slash', hx, hy, { tint: col, life: 0.3, s0: hs / 128 * 1.3, s1: hs / 128 * 2.0, a0: 0.9, a1: 0, rot });
        this.particle('glow', hx, hy, { tint: col, life: 0.26, s0: hs / 128 * 0.8, s1: hs / 128 * 1.5, a0: 0.55, a1: 0 });
        break;
      }
      // 塔露拉 S3 簇火 without the official projectile (官方特效 off, or projectile_chr_oxi_s_3_heatwave's trail not
      // installed): one `heatwave` per volley at her tile; a fire streak along each lane the kit's shots fly
      // (render/vfx/lanes.js: up to 11 tiles behind her to wave_exit_distance past the far edge, the lane window shifted
      // inside the field). [ASSUMED] a streak of the whole path stands in for the travelling shot; low quality draws one
      // streak per lane and no core or embers
      case 'lanes': {
        const lanes = heatwaveLanes({ x: Number(x), y: Number(y), dir: ex.dir, n: ex.n }, this.ctx.fieldRect ? this.ctx.fieldRect() : null);
        const z = at.z + 0.15, hot = 0xfff0c0;
        const steps = this.quality === 'low' ? 0 : 3;
        for (const L of lanes) {
          this.streak(L.x0, L.y0, L.x1, L.y1, z, col, 0.7);
          if (this.quality !== 'low') this.streak(L.x0, L.y0, L.x1, L.y1, z + 0.04, hot, 0.4);
          for (let s = 1; s <= steps; s++) {
            const f = 0.4 + 0.5 * (s / (steps + 1));
            const q = cam.project(L.x0 + (L.x1 - L.x0) * f, L.y0 + (L.y1 - L.y0) * f, z, this._p);
            this.particle('glow', q.x, q.y, { tint: col, life: 0.45, s0: q.s / 128 * 0.4, s1: q.s / 128 * 0.85, a0: 0.7, a1: 0 });
          }
        }
        break;
      }
      case 'wave': {
        const k = clamp(num(ex.scale, 1), 0.5, 4);
        const rr = Math.max(0.8, r * (ex.scale ? Math.min(2, k / 2) : 1));
        for (let i = 0; i < 3; i++) this.ring(at.x, at.y, at.z, 0.15 + i * 0.15, rr * (0.7 + i * 0.25), col, 0.45 + i * 0.12);
        this.particle('glow', p.x, p.y, { tint: col, life: 0.3, s0: s / 128 * 0.5, s1: s / 128 * 1.2, a0: 0.7, a1: 0 });
        break;
      }
      case 'mark': case 'reticle': {
        if (kind === 'lock') {
          // `id` is always the locked enemy: the reticle sticks to its view even a little off the event's spot
          // (`hold`: 蕾缪安 S3 — the reticle waits while her skill runs, however long nothing is in range)
          const lv = at.v || this._viewOf(ex.id);
          this._touchLocks(ex.src ?? null);
          this._lock(lv, ex.src ?? null, lv ? lv.x : at.x, lv ? lv.y : at.y, lv ? bodyZ(cam, lv, SHOT_HEIGHT.aim) : at.z + 0.55, !!ex.hold);
          break;
        }
        const v = at.v;
        const hz = v ? (v.z || 0) + (v.hover || 0) + (v._headTiles || 1.2) + 0.25 : at.z + 1.4;
        const q = cam.project(at.x, at.y, hz, this._q);
        if (spec.a === 'mark') {
          this.particle('glow', q.x, q.y, { tint: col, life: 0.6, s0: q.s / 128 * 0.5, s1: q.s / 128 * 0.7, a0: 0.8, a1: 0 });
          this.numberAt(q.x, q.y, '!', col, 0.8);
        } else {
          this.particle('ring', p.x, p.y, { tint: col, life: 0.6, s0: s / 128 * 1.3, s1: s / 128 * 0.7, a0: 0.95, a1: 0, spin: 3 });
          this.particle('hex', p.x, p.y, { tint: col, life: 0.6, s0: s / 128 * 0.5, s1: s / 128 * 0.9, a0: 0.8, a1: 0, spin: -2 });
        }
        break;
      }
      case 'buff': {
        const g = cam.project(at.x, at.y, at.z + 0.05);
        const n = this.quality === 'low' ? 3 : 6;
        for (let i = 0; i < n; i++) {
          const ox = (Math.random() - 0.5) * g.s * 0.7;
          this.particle('chevron', g.x + ox, g.y - g.s * (0.1 + Math.random() * 0.5), { tint: col, vy: -g.s * (1 + Math.random() * 0.5), life: 0.65, s0: g.s / 64 * 0.22, s1: g.s / 64 * 0.12, a0: 0.95, a1: 0, rot: -Math.PI / 2, fadeIn: 0.06 });
        }
        this.ring(at.x, at.y, at.z, 0.2, 0.75, col, 0.4);
        this.particle('glow', p.x, p.y, { tint: col, life: 0.35, s0: s / 128 * 0.6, s1: s / 128 * 1.1, a0: 0.6, a1: 0 });
        break;
      }
      case 'lift': {
        const g = cam.project(at.x, at.y, at.z);
        this.ring(at.x, at.y, at.z, 0.2, 0.8, col, 0.5);
        for (let i = 0; i < (this.quality === 'low' ? 3 : 7); i++) {
          this.particle('streak', g.x + (Math.random() - 0.5) * g.s * 0.6, g.y - g.s * Math.random() * 0.4, { tint: col, vy: -g.s * 1.8, life: 0.4, s0: g.s / 128 * 0.4, s1: g.s / 128 * 0.2, a0: 0.8, a1: 0, rot: -Math.PI / 2, sx: 1 });
        }
        break;
      }
      case 'sleep': {
        const v = at.v;
        const hz = v ? (v.z || 0) + (v._headTiles || 1.2) : at.z + 1.2;
        const q = cam.project(at.x + 0.2, at.y, hz, this._q);
        for (let i = 0; i < 3; i++) this.particle('st_sleep', q.x + i * q.s * 0.12, q.y - i * q.s * 0.12, { add: false, vy: -q.s * 0.5, vx: q.s * 0.15, life: 0.9 + i * 0.2, s0: q.s / 32 * 0.22, s1: q.s / 32 * 0.32, a0: 1, a1: 0, fadeIn: 0.1 * i });
        break;
      }
      case 'crit': {
        this.particle('spark', p.x, p.y, { tint: col, life: 0.28, s0: s / 64 * 1.3, s1: s / 64 * 0.2, a0: 1, a1: 0, rot: Math.random() * Math.PI });
        this.particle('glow', p.x, p.y, { tint: 0xffffff, life: 0.18, s0: s / 128 * 0.9, s1: s / 128 * 1.4, a0: 0.9, a1: 0 });
        this.burst(p.x, p.y, s, 8, col, { speed: 3.2, life: 0.3, size: 0.5 });
        break;
      }
      case 'dodge': {
        this.particle('soft', p.x, p.y, { tint: 0xffffff, life: 0.3, s0: s / 128 * 0.5, s1: s / 128 * 0.9, a0: 0.5, a1: 0 });
        this.particle('slash', p.x, p.y, { tint: col, life: 0.22, s0: s / 128 * 0.8, s1: s / 128 * 1.1, a0: 0.7, a1: 0, rot: -0.5 });
        // num:'m' — the sim already decided this dodge would have been a red number (PRTS yellow MISS, #ff9000).
        if (ex.num === 'm' && at.v && this.ctx.settings?.damageNumbers !== false && this.ctx.settings?.officialDamageNumbers) {
          this.officialNumber(at.v, 0, 'miss');
        }
        break;
      }
      case 'counter': {
        this.particle('spark', p.x, p.y, { tint: col, life: 0.22, s0: s / 64 * 0.9, s1: 0, a0: 1, a1: 0 });
        this.particle('slash', p.x, p.y, { tint: col, life: 0.22, s0: s / 128 * 0.9, s1: s / 128 * 1.2, a0: 0.9, a1: 0, rot: 0.6 });
        this.burst(p.x, p.y, s, 4, col, { speed: 2.4, life: 0.25 });
        break;
      }
      case 'dp': {
        // #657: only settled resource receipts draw digits; this legacy effect keeps its particle.
        this.particle('shard', p.x, p.y, { tint: col, vy: -s * 0.6, life: 0.9, s0: s / 32 * 0.28, s1: s / 32 * 0.22, a0: 1, a1: 0 });
        break;
      }
      case 'coin': {
        for (let i = 0; i < 4; i++) this.particle('coin', p.x + (Math.random() - 0.5) * s * 0.4, p.y, { add: false, vx: (Math.random() - 0.5) * s, vy: -s * (1.2 + Math.random() * 0.6), g: s * 4, life: 0.7, s0: s / 48 * 0.2, s1: s / 48 * 0.16, a0: 1, a1: 0.2 });
        break;
      }
      case 'crate': this.crateBreak(at.x, at.y, at.z); break;
      case 'down': {
        this.smoke(p.x, p.y, s * 0.6, spec.smoke ?? 0x1a1a1a, 0.5);
        this.burst(p.x, p.y, s, 5, col, { speed: 1.2, tex: 'dot', life: 0.5, g: 2 });
        break;
      }
      case 'beam': case 'bolt': {
        const a = this._viewOf(ex.from ?? ex.src) || (spec.a === 'bolt' ? null : at.v);
        const b = this._viewOf(ex.to ?? ex.target) || (a === at.v ? null : at.v);
        if (a && b && a !== b) this._beam(a, b, col, spec.a === 'bolt' ? 0.28 : 0.4, spec.a === 'bolt' ? 1 : 0.4);
        else this.strike(at.x, at.y, at.z, col);
        break;
      }
      case 'flame': {
        // at the event's spot (the locked target), not snapped onto the dragon hovering 0.25 tile from it
        const fx0 = Number(x), fy0 = Number(y);
        this._flame(ex.id ?? ex.src ?? null, ex.target ?? ex.to ?? null, fx0, fy0, r, col, Math.max(0.2, dur || 0.5));
        break;
      }
      case 'strike': case 'pillar': this.strike(at.x, at.y, at.z, col, spec.a === 'pillar'); break;
      // 颂乐人偶：祥子的颂乐音符（飞向目标的小音符）
      case 'note': {
        const src = this._viewOf(ex.from ?? ex.src ?? ex.id);
        const tgt = this._viewOf(ex.to ?? ex.target);
        if (src && tgt && src !== tgt) this.attack(src, tgt, 'note');
        else this.burst(p.x, p.y, s, 5, col, { speed: 1.6, life: 0.35 });
        break;
      }
      // 服务端战斗：音符在飞行中的实时位置（fx/fy = 上一处，x/y = 当前）——官方音符 prefab 的两张素材：
      // 拖尾 oblvns_trail_01 沿屏幕运动方向拉长并旋转，头部叠 star_02 星光（与 ave-mujica 工坊面板一致）。
      case 'amNoteFly': {
        const z = at.z + 0.42;
        const fx0 = num(ex.fx, NaN), fy0 = num(ex.fy, NaN);
        const h = cam.project(at.x, at.y, z, this._p);
        let ang = 0, seg = 0;
        if (Number.isFinite(fx0) && Number.isFinite(fy0)) {
          const q = cam.project(fx0, fy0, z, this._q);
          seg = Math.hypot(h.x - q.x, h.y - q.y);
          if (seg > 0.5) ang = Math.atan2(h.y - q.y, h.x - q.x);
        }
        const size = Math.max(10, Math.min(40, h.s * 0.42));
        const tr = this.tex.noteTrail, hd = this.tex.noteHead;
        if (tr && tr.valid) {
          const th = Math.max(4, size * 0.55), len = size * 2.2;
          const s0 = th / (tr.height || 64);
          this.particle('noteTrail', h.x, h.y, {
            life: 0.16, tint: 0xffffff, s0, s1: s0 * 0.9,
            sx: len / ((tr.width || 64) * s0), a0: 0.95, a1: 0, rot: ang, anchorX: 1,
          });
        } else if (Number.isFinite(fx0) && Number.isFinite(fy0)) {
          this.streak(fx0, fy0, at.x, at.y, z, 0xff9ac4, 0.12);
        }
        if (hd && hd.valid) {
          const hs = Math.max(8, size * 0.85);
          this.particle('noteHead', h.x, h.y, {
            life: 0.16, tint: 0xffffff, s0: hs / (hd.width || 64), s1: (hs * 0.9) / (hd.width || 64), a0: 1, a1: 0,
          });
        } else {
          this.particle('glow', h.x, h.y, { tint: 0xff7ab8, life: 0.16, s0: (h.s / 128) * 0.5, s1: (h.s / 128) * 0.8, a0: 0.7, a1: 0 });
        }
        break;
      }
      // 服务端战斗：音符出生 / 命中的小爆闪
      case 'amNoteBurst': {
        this.burst(p.x, p.y, s, 5, col, { speed: 1.6, life: 0.3 });
        this.particle('glow', p.x, p.y, { tint: 0xff5a9e, life: 0.2, s0: (s / 128) * 0.5, s1: (s / 128) * 0.9, a0: 0.6, a1: 0 });
        break;
      }
      // 官方命中 prefab 不可用时的兜底爆闪；音符自然消失（amNoteEnd / expire）不画。
      case 'amNoteHit':
      case 'amNoteEnd': {
        if (spec.a === 'amNoteEnd' && ex.kind !== 'hit') break;
        this.burst(p.x, p.y, s, 5, col, { speed: 1.6, life: 0.3 });
        this.particle('glow', p.x, p.y, { tint: 0xff5a9e, life: 0.2, s0: (s / 128) * 0.5, s1: (s / 128) * 0.9, a0: 0.6, a1: 0 });
        break;
      }
      case 'volley': {
        const list = Array.isArray(ex.targets) ? ex.targets.slice(0, 12) : [];
        const src = this._viewOf(ex.src ?? ex.id);
        for (const id of list) {
          const t = this._viewOf(id);
          if (!t) continue;
          if (src && src !== t) this.attack(src, t, 'arrow');
          else { const q = this._chest(t, this._q); this.burst(q.x, q.y, q.s, 4, col, { speed: 2, life: 0.3 }); }
        }
        if (!list.length) this.burst(p.x, p.y, s, 6, col, { speed: 2.4, life: 0.35 });
        break;
      }
      case 'lp': this.leak(); break;
      case 'element': {
        const el = ex.element;
        const c2 = el === 'burn' ? 0xff7a33 : el === 'neural' ? 0xff5ad0 : el === 'necrosis' || el === 'apoptosis' ? 0x9dff6a : el === 'erosion' ? 0x6fe0ff : col;
        this.particle('glow', p.x, p.y, { tint: c2, life: 0.45, s0: s / 128 * 1.2, s1: s / 128 * 2.6, a0: 1, a1: 0 });
        this.ring(at.x, at.y, at.z, 0.2, 1.5, c2, 0.55);
        this.burst(p.x, p.y, s, 12, c2, { speed: 3, life: 0.5 });
        break;
      }
      default: {
        this.particle('spark', p.x, p.y, { tint: col, life: 0.35, s0: s / 64 * 0.6, s1: 0, a0: 0.9, a1: 0, rot: Math.random() });
        this.particle('glow', p.x, p.y, { tint: col, life: 0.3, s0: s / 128 * 0.4, s1: s / 128 * 0.9, a0: 0.6, a1: 0 });
        this.burst(p.x, p.y, s, 4, col, { speed: 1.6, tex: 'dot', life: 0.35 });
      }
    }
  }
}
