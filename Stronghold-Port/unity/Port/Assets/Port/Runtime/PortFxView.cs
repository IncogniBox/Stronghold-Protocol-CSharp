// unity/Port/Assets/Port/Runtime/PortFxView.cs
//
// FxSim 的 Unity 落地：把移植后的表现数据（粒子 / 地面环 / 持续区域 / 地块闪烁 / 光束 / 火焰 /
// 投射物 / 锁 / 伤害数字 / 标签）画出来。
//   * 地面类（环、区域、地块闪烁、阴影）放在棋盘地面上（世界 x=列、z=行、y=高度）；
//   * 屏幕类（粒子、光束、数字……）用移植的 ProjCamera 反投影到相机前的一个平面上再画成 billboard，
//     屏幕位置与 PIXI 版本逐像素一致。
// 这是纯表现层：只读 FxSim，不参与模拟。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stronghold.Port
{
    public sealed class PortFxView : MonoBehaviour
    {
        public PortBattleHost host;

        /// <summary>屏幕类效果的反投影平面高度（格）：高于棋盘与单位，保证不被遮挡。</summary>
        const double FX_Z = 4.0;
        const int ORDER_GROUND = 25;
        const int ORDER_GROUND_EDGE = 26;
        const int ORDER_PART_ADD = 60;
        const int ORDER_PART = 55;
        const int ORDER_BEAM = 65;
        const int ORDER_PROJ = 68;
        const int ORDER_LOCK = 70;
        const int ORDER_TEXT = 80;

        const string CHARS = "0123456789+-MIS!";

        sealed class Pooled
        {
            public GameObject go;
            public SpriteRenderer sr;
        }

        readonly List<Pooled> _pool = new List<Pooled>();
        int _used;
        Transform _root;
        Quaternion _camRot;
        bool _built;

        Sprite _soft, _dot, _ring, _plus, _spark, _hex, _glow, _orb;
        Sprite _streak, _pillar, _slash, _muzzle, _tracer, _shock, _reticle, _boomerang, _smoke, _flare;
        Sprite _chevron, _shard, _solid, _vig;
        Sprite[] _glyphs;
        /// <summary>伤害数字的字体层（Bender 字体网格）；没有字体资源时退回 `_glyphs`。</summary>
        readonly List<PortDmgText> _texts = new List<PortDmgText>();
        int _textUsed;
        /// <summary>官方特效包里的通用贴图（`local/fx/tex`，webp 已由 tools/convert-fx-textures.py 转 png）。</summary>
        Sprite _fxSmoke, _fxStar;
        Mesh _fillMesh, _borderMesh, _beamMesh;
        GameObject _fillGo, _borderGo, _beamGo;
        readonly List<Vector3> _beamVerts = new List<Vector3>();
        readonly List<Color> _beamCols = new List<Color>();
        readonly List<int> _beamTris = new List<int>();
        readonly List<Vector3> _beamPts = new List<Vector3>();
        readonly List<double> _beamScale = new List<double>();

        // ---- 生命周期 ------------------------------------------------------------------------------------------

        public void Render(FxSim sim)
        {
            if (sim == null || host == null || host.Proj == null) return;
            if (host.ViewCamera == null) return;
            if (!_built) Build();
            _camRot = host.ViewCamera.transform.rotation;
            _used = 0;
            DrawParticles(sim);
            DrawGroundAreas(sim);
            DrawTileFlashes(sim);
            DrawBeams(sim);
            DrawProjectiles(sim);
            DrawLocks(sim);
            DrawTexts(sim);
            DrawScreenOverlay(sim);
            HideRest();
        }

        /// <summary>最近一次 Render 用到的精灵数（冒烟断言用）。</summary>
        public int LiveSprites => _used;
        /// <summary>最近一次 Render 用到的伤害数字（字体网格）数（冒烟断言用）。</summary>
        public int LiveTexts => _textUsed;
        /// <summary>光束 mesh 的顶点数（JS 是 PIXI Graphics 的实心线段；冒烟断言用）。</summary>
        public int BeamVerts { get; private set; }
        /// <summary>最近一次 Render 里带图标的屏幕弹出数（冒烟断言用）。</summary>
        public int PopIcons { get; private set; }
        /// <summary>弹出图标的加色光晕边长（px，JS `tex.glow` × 0.9 × 容器缩放；冒烟断言用）。</summary>
        public double PopGlowPx { get; private set; }
        /// <summary>最近一个弹出标签的颜色（金币色弹出是 0xffe066，其余白色；冒烟断言用）。</summary>
        public Color PopLabelTint { get; private set; }

        public void Clear()
        {
            _used = 0;
            _textUsed = 0;
            HideRest();
            if (_fillMesh != null) _fillMesh.Clear();
            if (_borderMesh != null) _borderMesh.Clear();
            if (_beamMesh != null) _beamMesh.Clear();
            BeamVerts = 0;
        }

        void Build()
        {
            _root = new GameObject("FxLayer").transform;
            _root.SetParent(transform, false);
            _soft = FxSoftSprite();
            _dot = FxDotSprite();
            _ring = FxRingSprite();
            _plus = FxPlusSprite();
            _spark = FxSparkSprite();
            _hex = FxHexSprite();
            _glow = FxGlowSprite();
            _orb = FxOrbSprite();
            _streak = FxStreakSprite();
            _pillar = FxPillarSprite();
            _slash = FxSlashSprite();
            _muzzle = FxMuzzleSprite();
            _tracer = FxTracerSprite();
            _shock = FxShockSprite();
            _reticle = FxReticleSprite();
            _boomerang = FxBoomerangSprite();
            _smoke = FxSmokeSprite();
            _flare = FxFlareSprite();
            _chevron = FxChevronSprite();
            _shard = FxShardSprite();
            _solid = Make(8, (x, y) => 1);
            // textures.js redVignette：径向渐变 `createRadialGradient(128,128,70, 128,128,182)`，alpha 0 → 0.9 线性
            // （归一化到 ±1 后内半径 70/128、外半径 182/128；不是 smoothstep，边中点约 0.47、四角约 0.82）
            _vig = Make(64, (x, y) =>
            {
                double d = Math.Sqrt(x * x + y * y);
                return Clamp01((d - 70.0 / 128.0) / (182.0 / 128.0 - 70.0 / 128.0)) * 0.9;
            });
            _glyphs = BuildGlyphs();
            _fillGo = MakeMeshObject("TileFlashFill", null, 24, out _fillMesh);
            _borderGo = MakeMeshObject("TileFlashBorder", null, 25, out _borderMesh);
            // 光束 / 连线：JS 是 PIXI Graphics 的实心线段（三遍描边，斜接转折），这里用同形状的三角带
            _beamGo = MakeMeshObject("BeamStrips", null, ORDER_BEAM, out _beamMesh);
            // 官方特效包贴图（有资源树时覆盖程序化的 soft / spark）
            _fxSmoke = FxSprite("smoke_01");
            _fxStar = FxSprite("star_01");
            _built = true;
        }

        /// <summary>`local/fx/tex` 里按前缀取一张 png（没有资源树 / 没转换时返回 null）。</summary>
        static Sprite FxSprite(string prefix)
        {
            var url = PortAssets.FindAsset("/assets/local/fx/tex", prefix);
            return url != null ? PortAssets.SpriteOf(url) : null;
        }

        // ---- 绘制通道 ------------------------------------------------------------------------------------------

        void DrawParticles(FxSim sim)
        {
            foreach (var p in sim.Particles.Parts)
            {
                var col = Rgb((int)p.tint);
                col.a = (float)p.alpha;
                if (col.a <= 0.004f) continue;
                // PIXI 精灵的基础尺寸就是帧尺寸：像素 = 帧宽高 × scale
                var f = FrameOf(p.tex);
                double wPx = f.x * p.scaleX, hPx = f.y * p.scaleY;
                // 锚点：PIXI 绕锚点旋转，`Screen` 收的是中心点，所以要把 (0.5 − anchor) × 尺寸转到屏幕里再加
                double offX = (0.5 - p.anchorX) * wPx, offY = (0.5 - p.ay) * hPx;
                double ca = Math.Cos(p.rotation), sa = Math.Sin(p.rotation);
                Screen(Tex(p.tex), p.x + offX * ca - offY * sa, p.y + offX * sa + offY * ca, wPx, hPx,
                    p.rotation * Mathf.Rad2Deg, col, p.add ? ORDER_PART_ADD : ORDER_PART);
            }
        }

        void DrawGroundAreas(FxSim sim)
        {
            foreach (var r in sim.Rings.Rings)
            {
                var col = Rgb((int)r.tint);
                col.a = (float)r.alpha;
                // `rings.js` 的 ring(..., tex)：`ring` / `shock` / `hex` 都是 128² 的帧，缩放仍按 128 归一
                Ground(Tex(r.tex) ?? _ring, r.x, r.y, r.z + 0.012, 2 * r.rad, 2 * r.rad, col, ORDER_GROUND_EDGE);
            }
            foreach (var z in sim.Zones.Zones)
            {
                var disc = Rgb((int)z.tint);
                disc.a = (float)z.discA;
                Ground(_soft, z.x, z.y, z.z + 0.02, 2 * z.rad, 2 * z.rad, disc, ORDER_GROUND);
                var edge = Rgb((int)z.tint);
                edge.a = (float)z.edgeA;
                Ground(_ring, z.x, z.y, z.z + 0.022, 2.1 * z.rad, 2.1 * z.rad, edge, ORDER_GROUND_EDGE);
            }
            foreach (var f in sim.Beams.Flames)
            {
                var disc = Rgb((int)f.col);
                disc.a = (float)f.discA;
                Ground(_soft, f.x, f.y, f.z + 0.02, 2 * f.r, 2 * f.r, disc, ORDER_GROUND);
                var edge = Rgb(0xffb347);
                edge.a = (float)f.edgeA;
                Ground(_ring, f.x, f.y, f.z + 0.022, 2.05 * f.r, 2.05 * f.r, edge, ORDER_GROUND_EDGE);
            }
        }

        /// <summary>地块闪烁：每块地的四角反投影到该格高度，组成一个带顶点色的 mesh（填充 + 边框）。</summary>
        void DrawTileFlashes(FxSim sim)
        {
            if (_fillMesh == null) return;
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            var bverts = new List<Vector3>();
            var bcols = new List<Color>();
            var btris = new List<int>();
            int vi = 0, bi = 0;
            double lwSeen = 0;
            foreach (var f in sim.Zones.TileFlashes)
            {
                if (f.quads.Count == 0) continue;
                var baseCol = Rgb((int)f.tint);
                var fill = baseCol;
                fill.a = (float)f.fillA;
                var line = baseCol;
                line.a = (float)f.lineA;
                for (int i = 0; i < f.quads.Count && i < f.tiles.Count; i++)
                {
                    var q = f.quads[i];
                    if (q.Count < 8) continue;
                    var (r, c) = f.tiles[i];
                    double z = HeightAt(r, c) + 0.015;
                    var vs = new Vector3[4];
                    bool ok = true;
                    for (int k = 0; k < 4; k++)
                    {
                        var u = host.Proj.Unproject(q[k * 2], q[k * 2 + 1], z);
                        if (!u.HasValue) { ok = false; break; }
                        vs[k] = PortCameraRig.WorldOf(u.Value.x, u.Value.y, z);
                    }
                    if (!ok) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        verts.Add(vs[k]);
                        cols.Add(fill);
                    }
                    tris.Add(vi); tris.Add(vi + 1); tris.Add(vi + 2);
                    tris.Add(vi); tris.Add(vi + 2); tris.Add(vi + 3);
                    vi += 4;
                    // 描边（zones.js `tileFlash` 的 Graphics 描边）：线宽 `max(1, p.s·0.03)` **屏幕像素**、居中在
                    // 多边形边上（内外各半个线宽）。四条边各做一个屏幕空间的四边形（两端各延长半个线宽补角），
                    // 再逐点反投影到该格高度——固定宽度的贴图做不到这一点（此前是 8% 格宽的边框贴图）。
                    double lw = Math.Max(1.0, host.Proj.ScaleAt(c, r, z) * 0.03);
                    lwSeen = lw;
                    double hw = lw * 0.5;
                    double cxq = (q[0] + q[2] + q[4] + q[6]) * 0.25;
                    double cyq = (q[1] + q[3] + q[5] + q[7]) * 0.25;
                    for (int k = 0; k < 4; k++)
                    {
                        int k2 = (k + 1) % 4;
                        double ax = q[k * 2], ay = q[k * 2 + 1];
                        double bx2 = q[k2 * 2], by2 = q[k2 * 2 + 1];
                        double ex = bx2 - ax, ey = by2 - ay;
                        double len = Math.Sqrt(ex * ex + ey * ey);
                        if (len < 1e-6) continue;
                        double ux = ex / len, uy = ey / len;
                        double nx = uy, ny = -ux;
                        if ((ax - cxq) * nx + (ay - cyq) * ny < 0) { nx = -nx; ny = -ny; }
                        var scr = new[]
                        {
                            (ax + nx * hw - ux * hw, ay + ny * hw - uy * hw),
                            (bx2 + nx * hw + ux * hw, by2 + ny * hw + uy * hw),
                            (bx2 - nx * hw + ux * hw, by2 - ny * hw + uy * hw),
                            (ax - nx * hw - ux * hw, ay - ny * hw - uy * hw),
                        };
                        var wv = new Vector3[4];
                        bool ok2 = true;
                        for (int m = 0; m < 4; m++)
                        {
                            var u = host.Proj.Unproject(scr[m].Item1, scr[m].Item2, z);
                            if (!u.HasValue) { ok2 = false; break; }
                            wv[m] = PortCameraRig.WorldOf(u.Value.x, u.Value.y, z);
                        }
                        if (!ok2) continue;
                        for (int m = 0; m < 4; m++) { bverts.Add(wv[m]); bcols.Add(line); }
                        btris.Add(bi); btris.Add(bi + 1); btris.Add(bi + 2);
                        btris.Add(bi); btris.Add(bi + 2); btris.Add(bi + 3);
                        bi += 4;
                    }
                }
            }
            ApplyMesh(_fillMesh, _fillGo, verts, cols, tris, null);
            ApplyMesh(_borderMesh, _borderGo, bverts, bcols, btris, null);
            TileFlashLineWidth = lwSeen;
            TileFlashBorderVerts = bverts.Count;
        }

        /// <summary>最近一次地块闪烁描边的线宽（屏幕 px，JS `max(1, p.s·0.03)`；冒烟断言用）。</summary>
        public double TileFlashLineWidth { get; private set; }

        /// <summary>最近一次地块闪烁描边的顶点数（每条边一个四边形，每块地 16 个；冒烟断言用）。</summary>
        public int TileFlashBorderVerts { get; private set; }

        void DrawBeams(FxSim sim)
        {
            _beamVerts.Clear();
            _beamCols.Clear();
            _beamTris.Clear();
            var right = _camRot * Vector3.right;
            var up = _camRot * Vector3.up;
            foreach (var pass in sim.BeamDraw)
                Strip(pass.pts, pass.width, Rgb((int)pass.color), pass.alpha, right, up);
            foreach (var f in sim.Beams.Flames)
                foreach (var pass in f.jet)
                    foreach (var seg in pass.segs)
                        Quad(seg.x0, seg.y0, seg.x1, seg.y1, seg.width, Rgb((int)seg.color), seg.alpha, right, up);
            BeamVerts = _beamVerts.Count;
            ApplyMesh(_beamMesh, _beamGo, _beamVerts, _beamCols, _beamTris, null);
        }

        void DrawProjectiles(FxSim sim)
        {
            var list = sim.ProjVisList;
            for (int i = 0; i < list.Count && i < sim.Projs.Count; i++)
            {
                var v = list[i];
                var pr = sim.Projs[i];
                // 薄弹（tracer / dart）的拖尾与核心各用 tracer 128×32 / dot 32²
                string look = pr.spec != null && pr.spec.TryGetValue("look", out var lv) ? lv as string : null;
                bool thin = look == "tracer" || look == "dart";
                if (v.trailA > 0.004)
                {
                    var col = Rgb((int)pr.trailTint);
                    col.a = (float)v.trailA;
                    var tf = FrameOf(thin ? "tracer" : "streak");
                    Screen(thin ? _tracer : _streak, v.trailX, v.trailY, tf.x * v.trailSX, tf.y * v.trailSY,
                        v.trailRot * Mathf.Rad2Deg, col, ORDER_PROJ - 1);
                }
                if (v.haloA > 0.004)
                {
                    var col = Rgb((int)pr.glow);
                    col.a = (float)v.haloA;
                    var hf = FrameOf("glow");
                    Screen(_glow, v.haloX, v.haloY, hf.x * v.haloScale, hf.y * v.haloScale, 0, col,
                        ORDER_PROJ - 1);
                }
                if (v.coreA > 0.004)
                {
                    var col = Rgb((int)pr.glow);
                    col.a = (float)v.coreA;
                    // 薄弹用 dot 32²，回环用 boomerang 64²，其余（orb / shell）用 orb 64²
                    string coreName = thin ? "dot" : look == "boomerang" ? "boomerang" : "orb";
                    var cf = FrameOf(coreName);
                    Screen(Tex(coreName), v.coreX, v.coreY, cf.x * v.coreSX,
                        cf.y * (v.coreSY ?? v.coreSX), v.coreRot * Mathf.Rad2Deg, col, ORDER_PROJ);
                }
                if (v.shadowA > 0.004 && v.shadowSX > 0)
                {
                    var u = host.Proj.Unproject(v.shadowX, v.shadowY, 0);
                    if (u.HasValue)
                    {
                        double s = host.Proj.ScaleAt(u.Value.x, u.Value.y, 0);
                        if (s > 1e-6)
                        {
                            double gz = HeightAt((int)Math.Round(u.Value.y), (int)Math.Round(u.Value.x));
                            var col = new Color(0f, 0f, 0f, (float)v.shadowA);
                            Ground(_soft, u.Value.x, u.Value.y, gz + 0.008,
                                128 * v.shadowSX / s, 128 * v.shadowSY / s, col, ORDER_GROUND);
                        }
                    }
                }
            }
        }

        void DrawLocks(FxSim sim)
        {
            foreach (var L in sim.Locks.Locks)
            {
                var col = Rgb(0xff5a4a);
                col.a = (float)L.ringA;
                Screen(_reticle, L.ringX, L.ringY, 128 * L.ringScale, 128 * L.ringScale,
                    L.ringRot * Mathf.Rad2Deg, col, ORDER_LOCK);
                col.a = (float)L.coreA;
                Screen(_glow, L.coreX, L.coreY, 128 * L.coreScale, 128 * L.coreScale, 0, col, ORDER_LOCK - 1);
            }
        }

        void DrawTexts(FxSim sim)
        {
            PopIcons = 0;
            _textUsed = 0;
            foreach (var t in sim.Numbers.Nums)
            {
                if (!t.visible || t.alpha <= 0.004 || string.IsNullOrEmpty(t.text)) continue;
                if (DmgText(t.text, t.style, t.X, t.Y, t.W, t.H, (float)t.alpha, ORDER_TEXT)) continue;
                var col = Rgb(NumberColor(t.style));
                col.a = (float)t.alpha;
                Text(t.text, t.X, t.Y, t.W, t.H, col, ORDER_TEXT);
            }
            foreach (var l in sim.Numbers.Labels)
            {
                // JS `numberAt`：`BitmapText(DMG_STYLE.true, 26px)`、anchor (0.5, 1)、整条字形乘 `tint`
                var tint = Rgb((int)l.tint);
                double lh = 26 * l.scale * 0.95;
                if (DmgLabel(l.text, "true", 0.5, l.x, l.positionY - lh / 2, lh, tint, (float)l.alpha, ORDER_TEXT + 1))
                    continue;
                var col = Color.white;
                col.a = (float)l.alpha;
                double w = 0.66 * 26 * l.scale * Math.Max(1, l.text.Length);
                Text(l.text, l.x, l.positionY, w, 26 * l.scale, col, ORDER_TEXT + 1);
            }
            foreach (var p in sim.Pops.Pops)
            {
                var col = Rgb((int)p.tint);
                col.a = (float)p.alpha;
                var icon = PopIcon(p.icon);
                if (icon != null)
                {
                    PopIcons++;
                    // JS：图标按长边 46px 缩放（`46 / max(w, h)`），后面一层 `tex.glow` 的 0.9 倍加色光晕
                    double longer = Math.Max(1, Math.Max(icon.rect.width, icon.rect.height));
                    double side = 46 * p.scale;
                    double iw = icon.rect.width / longer * side, ih = icon.rect.height / longer * side;
                    PopGlowPx = 128 * 0.9 * p.scale;
                    Screen(_glow, p.x, p.y, PopGlowPx, PopGlowPx, 0, col, ORDER_TEXT, Additive);
                    Screen(icon, p.x, p.y, iw, ih, 0, col, ORDER_TEXT + 1);
                }
                // 标签 26px（`BitmapText(DMG_STYLE.heal)`）：JS 不论有没有图标都从容器中心右移 26px、左端对齐；
                // tint 是金币色（COLORS.gold）时文字用 0xffe066，其余纯白
                double labelX = p.x + 26 * p.scale;
                double labelH = 26 * p.scale * 0.95;
                var labelCol = (int)p.tint == 0xffc600 ? Rgb(0xffe066) : Color.white;
                PopLabelTint = labelCol;
                if (!DmgLabel(p.label, "heal", 0d, labelX, p.y, labelH, labelCol, (float)p.alpha, ORDER_TEXT + 2))
                {
                    double w = 0.66 * 26 * p.scale * Math.Max(1, p.label.Length);
                    labelCol.a = (float)p.alpha;
                    Text(p.label, labelX + w / 2, p.y, w, 26 * p.scale, labelCol, ORDER_TEXT + 2);
                }
            }
        }

        /// <summary>全屏色脉冲（flashScreen）与红色暗角（leak）。</summary>
        void DrawScreenOverlay(FxSim sim)
        {
            TintOverlayAdditive = false;
            if (sim.TintAlpha > 0.004)
            {
                var col = Rgb((int)sim.TintColor);
                col.a = (float)sim.TintAlpha;
                // `fx/system.js` 的 `tintSprite.blendMode = ADD`：全屏色脉冲是加色，不是普通 alpha 混合
                FullScreen(_solid, col, ORDER_TEXT + 10, Additive);
                TintOverlayAdditive = Additive != null;
            }
            if (sim.VigAlpha > 0.004)
            {
                var col = new Color(0.85f, 0.06f, 0.06f, (float)sim.VigAlpha);
                FullScreen(_vig, col, ORDER_TEXT + 11);
            }
        }

        /// <summary>最近一次 Render 的全屏色脉冲是否用加色材质画的（冒烟断言用）。</summary>
        public bool TintOverlayAdditive { get; private set; }

        /// <summary>
        /// 红色暗角贴图在归一化坐标（−1…1）处的 alpha（冒烟断言用；0 = 中心透明、四角 ≈ 0.82）。
        /// </summary>
        public float VigAlphaAt(double x, double y)
        {
            if (_vig == null) Build();
            var tex = _vig != null ? _vig.texture as Texture2D : null;
            if (tex == null) return -1f;
            int px = Mathf.Clamp((int)((x + 1) * 0.5 * tex.width), 0, tex.width - 1);
            int py = Mathf.Clamp((int)((y + 1) * 0.5 * tex.height), 0, tex.height - 1);
            return tex.GetPixel(px, py).a;
        }

        /// <summary>铺满整个视口的 billboard（反投影视口两角到 FX_Z 平面）。</summary>
        void FullScreen(Sprite tex, Color col, int order, Material mat = null)
        {
            if (tex == null || col.a <= 0.004f || host.ViewWidth <= 0 || host.ViewHeight <= 0) return;
            var a = host.Proj.Unproject(0, 0, FX_Z);
            var b = host.Proj.Unproject(host.ViewWidth, host.ViewHeight, FX_Z);
            if (!a.HasValue || !b.HasValue) return;
            double cx = (a.Value.x + b.Value.x) / 2, cy = (a.Value.y + b.Value.y) / 2;
            double w = Math.Abs(b.Value.x - a.Value.x), h = Math.Abs(b.Value.y - a.Value.y);
            if (w <= 0 || h <= 0) return;
            var sr = Next(order);
            sr.sprite = tex;
            sr.color = col;
            sr.sharedMaterial = mat;
            sr.transform.position = new Vector3((float)cx, (float)cy, (float)FX_Z);
            sr.transform.rotation = _camRot;
            sr.transform.localScale = new Vector3((float)w, (float)h, 1f);
        }

        static int NumberColor(string style)
        {
            if (style != null && Style.HIT_TINT.TryGetValue(style, out var c)) return (int)c;
            if (style == "crit") return 0xff4d4d;
            return 0xffffff;
        }

        // ---- 基础绘制 ------------------------------------------------------------------------------------------

        /// <summary>屏幕像素坐标（PIXI：左上原点、y 向下）→ 世界 billboard。</summary>
        void Screen(Sprite tex, double px, double py, double wPx, double hPx, double rotDeg, Color col, int order,
            Material mat = null)
        {
            if (tex == null || col.a <= 0.004f || wPx < 0.5 || hPx < 0.5) return;
            var u = host.Proj.Unproject(px, py, FX_Z);
            if (!u.HasValue) return;
            double wx = u.Value.x, wy = u.Value.y;
            double s = host.Proj.ScaleAt(wx, wy, FX_Z);
            if (!(s > 1e-6)) return;
            var sr = Next(order);
            sr.sprite = tex;
            sr.sharedMaterial = mat;
            sr.color = col;
            sr.transform.position = new Vector3((float)wx, (float)wy, (float)FX_Z);
            sr.transform.rotation = _camRot * Quaternion.Euler(0f, 0f, -(float)rotDeg);
            // 精灵的自然尺寸不一定是 1×1（矩形帧 / ppu=100 的贴图）：按 rect / ppu 归一，画出来正好是 wPx × hPx 像素
            var rect = tex.rect;
            float natW = Math.Max(1e-4f, rect.width / tex.pixelsPerUnit);
            float natH = Math.Max(1e-4f, rect.height / tex.pixelsPerUnit);
            sr.transform.localScale = new Vector3((float)(wPx / s) / natW, (float)(hPx / s) / natH, 1f);
        }

        /// <summary>地面上的椭圆（世界尺寸，单位是格）。</summary>
        void Ground(Sprite tex, double gx, double gy, double z, double w, double h, Color col, int order)
        {
            if (tex == null || col.a <= 0.004f || w <= 0 || h <= 0) return;
            var sr = Next(order);
            sr.sprite = tex;
            sr.color = col;
            sr.transform.position = PortCameraRig.WorldOf(gx, gy, z);
            sr.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            sr.transform.localScale = new Vector3((float)w, (float)h, 1f);
        }

        /// <summary>屏幕点 → FX_Z 平面上的世界点与该点处的像素/格。</summary>
        bool ScreenPoint(double px, double py, out Vector3 w, out double s)
        {
            w = Vector3.zero; s = 0;
            var u = host.Proj.Unproject(px, py, FX_Z);
            if (!u.HasValue) return false;
            s = host.Proj.ScaleAt(u.Value.x, u.Value.y, FX_Z);
            if (!(s > 1e-6)) return false;
            w = new Vector3((float)u.Value.x, (float)FX_Z, (float)u.Value.y);
            return true;
        }

        /// <summary>
        /// 折线描边（JS `PIXI Graphics.lineStyle` + `moveTo`/`lineTo`）：实心无纹理的三角带，
        /// 顶点法线取相邻两段的平均（斜接转折），半宽按该点处的像素/格换算。
        /// </summary>
        void Strip(List<double> pts, double wPx, Color col, double alpha, Vector3 right, Vector3 up)
        {
            int n = pts.Count / 2;
            if (n < 2 || wPx < 0.5 || alpha <= 0.004) return;
            _beamPts.Clear();
            _beamScale.Clear();
            for (int i = 0; i < n; i++)
            {
                if (!ScreenPoint(pts[i * 2], pts[i * 2 + 1], out var w, out var s)) return;
                _beamPts.Add(w);
                _beamScale.Add(s);
            }
            var c = col;
            c.a = (float)alpha;
            int baseIdx = _beamVerts.Count;
            for (int i = 0; i < n; i++)
            {
                // 屏幕坐标（y 向下）里相邻两段的法线，端点只有一段
                double nx = 0, ny = 0;
                if (i > 0)
                {
                    double dx = pts[i * 2] - pts[i * 2 - 2], dy = pts[i * 2 + 1] - pts[i * 2 - 1];
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    if (len > 1e-6) { nx -= dy / len; ny += dx / len; }
                }
                if (i < n - 1)
                {
                    double dx = pts[i * 2 + 2] - pts[i * 2], dy = pts[i * 2 + 3] - pts[i * 2 + 1];
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    if (len > 1e-6) { nx -= dy / len; ny += dx / len; }
                }
                double nl = Math.Sqrt(nx * nx + ny * ny);
                if (nl > 1e-6) { nx /= nl; ny /= nl; } else { nx = 0; ny = 1; }
                double half = wPx * 0.5 / _beamScale[i];
                var off = right * (float)(nx * half) - up * (float)(ny * half);
                _beamVerts.Add(_beamPts[i] + off); _beamCols.Add(c);
                _beamVerts.Add(_beamPts[i] - off); _beamCols.Add(c);
            }
            for (int i = 0; i + 1 < n; i++)
            {
                int v = baseIdx + i * 2;
                _beamTris.Add(v); _beamTris.Add(v + 1); _beamTris.Add(v + 2);
                _beamTris.Add(v + 1); _beamTris.Add(v + 3); _beamTris.Add(v + 2);
            }
        }

        /// <summary>
        /// 单段四边形（JS 火舌每段各自 `moveTo`/`lineTo`，平头端点、弯折处同样留缝）：
        /// 两端各按自己的像素/格取半宽。
        /// </summary>
        void Quad(double x0, double y0, double x1, double y1, double wPx, Color col, double alpha,
            Vector3 right, Vector3 up)
        {
            double dx = x1 - x0, dy = y1 - y0;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.4 || wPx < 0.5 || alpha <= 0.004) return;
            if (!ScreenPoint(x0, y0, out var w0, out var s0)) return;
            if (!ScreenPoint(x1, y1, out var w1, out var s1)) return;
            double nx = -dy / len, ny = dx / len;
            double h0 = wPx * 0.5 / s0, h1 = wPx * 0.5 / s1;
            var o0 = right * (float)(nx * h0) - up * (float)(ny * h0);
            var o1 = right * (float)(nx * h1) - up * (float)(ny * h1);
            var c = col;
            c.a = (float)alpha;
            int v = _beamVerts.Count;
            _beamVerts.Add(w0 + o0); _beamCols.Add(c);
            _beamVerts.Add(w0 - o0); _beamCols.Add(c);
            _beamVerts.Add(w1 + o1); _beamCols.Add(c);
            _beamVerts.Add(w1 - o1); _beamCols.Add(c);
            _beamTris.Add(v); _beamTris.Add(v + 1); _beamTris.Add(v + 2);
            _beamTris.Add(v + 1); _beamTris.Add(v + 3); _beamTris.Add(v + 2);
        }

        void Text(string s, double cx, double bottomY, double wPx, double hPx, Color col, int order)
        {
            if (string.IsNullOrEmpty(s) || hPx < 1 || wPx < 1) return;
            int n = s.Length;
            double per = wPx / n;
            double gw = Math.Min(per * 0.9, hPx * 0.6);
            for (int i = 0; i < n; i++)
            {
                char ch = char.ToUpperInvariant(s[i]);
                int g = CHARS.IndexOf(ch);
                if (g < 0) continue;
                double px = cx - wPx / 2 + per * (i + 0.5);
                Glyph(g, px, bottomY - hPx / 2, gw, hPx, col, order);
            }
        }

        void Glyph(int g, double px, double py, double wPx, double hPx, Color col, int order)
        {
            if (col.a <= 0.004f || wPx < 0.5 || hPx < 0.5) return;
            var u = host.Proj.Unproject(px, py, FX_Z);
            if (!u.HasValue) return;
            double s = host.Proj.ScaleAt(u.Value.x, u.Value.y, FX_Z);
            if (!(s > 1e-6)) return;
            var sr = Next(order);
            sr.sprite = _glyphs[g];
            sr.color = col;
            sr.transform.position = new Vector3((float)u.Value.x, (float)u.Value.y, (float)FX_Z);
            sr.transform.rotation = _camRot;
            // 字形精灵是 0.6×1 世界单位（3×5 像素、5 ppu）
            sr.transform.localScale = new Vector3((float)(wPx / s / 0.6), (float)(hPx / s), 1f);
        }

        SpriteRenderer Next(int order)
        {
            Pooled p;
            if (_used < _pool.Count) p = _pool[_used];
            else
            {
                var go = new GameObject("fx");
                go.transform.SetParent(_root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _dot;
                p = new Pooled { go = go, sr = sr };
                _pool.Add(p);
            }
            _used++;
            p.go.SetActive(true);
            p.sr.sortingOrder = order;
            p.sr.sharedMaterial = null;   // 池里复用：加色光晕之后要退回默认精灵材质
            return p.sr;
        }

        Material _additive;
        /// <summary>屏幕弹出图标的加色光晕材质（JS `tex.glow` 的 ADD 混合）。</summary>
        Material Additive
        {
            get
            {
                if (_additive != null) return _additive;
                var sh = Shader.Find("Port/Additive");
                if (sh != null) _additive = new Material(sh);
                return _additive;
            }
        }

        readonly Dictionary<string, Sprite> _popIcons = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>弹出图标：`fx:coin` 用金币贴图（JS `fx.tex.coin`），其余是资源树里的 URL（羁绊图标）。</summary>
        Sprite PopIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_popIcons.TryGetValue(key, out var hit)) return hit;
            Sprite sprite = null;
            if (key == "fx:coin") sprite = host != null ? host.CoinIcon() : null;
            else
            {
                var tex = PortAssets.Texture(key);
                if (tex != null)
                    sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f), 100f);
            }
            _popIcons[key] = sprite;
            return sprite;
        }

        void HideRest()
        {
            for (int i = _used; i < _pool.Count; i++)
                if (_pool[i].go != null && _pool[i].go.activeSelf) _pool[i].go.SetActive(false);
            for (int i = _textUsed; i < _texts.Count; i++) _texts[i].SetActive(false);
        }

        /// <summary>池里取一个伤害数字对象（每帧按用量复用）。</summary>
        PortDmgText NextText()
        {
            PortDmgText t;
            if (_textUsed < _texts.Count) t = _texts[_textUsed];
            else
            {
                t = new PortDmgText(_root, "dmg" + _texts.Count);
                _texts.Add(t);
            }
            _textUsed++;
            return t;
        }

        /// <summary>
        /// 伤害数字（`render/fx/numbers.js` 的 BitmapText）：Bender 字体网格 + 渐变填充 / 描边 / 阴影。
        /// 没有字体资源时返回 false，调用方回退到 3×5 字形精灵。
        /// </summary>
        bool DmgText(string s, string style, double cx, double bottomY, double wPx, double hPx, float alpha, int order)
        {
            if (PortDmgText.Font == null) return false;
            var u = host.Proj.Unproject(cx, bottomY - hPx / 2, FX_Z);
            if (!u.HasValue) return true;
            double sc = host.Proj.ScaleAt(u.Value.x, u.Value.y, FX_Z);
            if (!(sc > 1e-6)) return true;
            NextText().Apply(s, style, hPx, sc,
                new Vector3((float)u.Value.x, (float)u.Value.y, (float)FX_Z), _camRot, order, alpha);
            return true;
        }

        /// <summary>
        /// 字体标签（`BitmapText` 语义）：`anchorX` 0 = 左端对齐、0.5 = 居中；`cy` 是字形盒的竖向中心；
        /// `tint` 乘整条字形（填充 / 描边）。字体缺失时返回 false，调用方回退到 3×5 字形精灵。
        /// </summary>
        bool DmgLabel(string s, string style, double anchorX, double cx, double cy, double hPx, Color tint,
            float alpha, int order)
        {
            if (PortDmgText.Font == null) return false;
            var u = host.Proj.Unproject(cx, cy, FX_Z);
            if (!u.HasValue) return true;
            double sc = host.Proj.ScaleAt(u.Value.x, u.Value.y, FX_Z);
            if (!(sc > 1e-6)) return true;
            NextText().Apply(s, style, hPx, sc,
                new Vector3((float)u.Value.x, (float)u.Value.y, (float)FX_Z), _camRot, order, alpha, tint, (float)anchorX);
            return true;
        }

        Sprite Tex(string name)
        {
            switch (name)
            {
                case "glow":
                    return _glow;
                case "soft":
                    return _fxSmoke ?? _soft;
                case "smoke":
                    return _fxSmoke ?? _smoke;
                case "ring":
                    return _ring;
                case "shock":
                    return _shock;
                case "reticle":
                    return _reticle;
                case "boomerang":
                    return _boomerang;
                case "hex":
                    return _hex;
                case "plus":
                    return _plus;
                case "orb":
                    return _orb;
                case "flare":
                    return _flare;
                case "spark":
                case "st_sleep":
                    return _fxStar ?? _spark;
                case "streak":
                    return _streak;
                case "tracer":
                    return _tracer;
                case "pillar":
                    return _pillar;
                case "muzzle":
                    return _muzzle;
                case "slash":
                    return _slash;
                case "chevron":
                    return _chevron;
                case "shard":
                    return _shard;
                case "coin":
                    return host != null ? host.CoinIcon() : _shard;
                default:
                    return _dot;
            }
        }

        double HeightAt(int r, int c)
        {
            if (host == null || host.Board == null) return 0;
            if (r < 0 || c < 0 || r >= host.BoardRows || c >= host.BoardCols) return 0;
            var t = host.Board.Tile(r, c);
            return t != null ? Style.GlyphHeight(t.glyph) : 0;
        }

        // ---- 资源 ----------------------------------------------------------------------------------------------

        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        static double Smooth(double a, double b, double x)
        {
            double t = Clamp01((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        static Color Rgb(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        static Texture2D MakeTexture(int n, Func<double, double, double> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    double dx = (x + 0.5) / n * 2 - 1;
                    double dy = (y + 0.5) / n * 2 - 1;
                    byte a = (byte)Math.Round(Clamp01(alpha(dx, dy)) * 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Sprite Make(int n, Func<double, double, double> alpha)
        {
            var tex = MakeTexture(n, alpha);
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        /// <summary>按 canvas 像素坐标（左上原点、y 向下）逐像素生成贴图；`alpha` 收到像素中心。</summary>
        static Texture2D MakePixelTexture(int w, int h, Func<double, double, double> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int x = 0; x < w; x++)
                {
                    double y = h - 0.5 - row;    // Unity 第 0 行在底部
                    byte a = (byte)Math.Round(Clamp01(alpha(x + 0.5, y)) * 255);
                    px[row * w + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>矩形帧：ppu = 宽（自然宽度 1 个世界单位），画的时候按帧像素尺寸换算。</summary>
        static Sprite MakeFrame(int w, int h, Func<double, double, double> alpha)
        {
            var tex = MakePixelTexture(w, h, alpha);
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }

        // ---- fxAtlas 的粒子帧（render/textures.js FX_DRAW） --------------------------------------------------
        // 归一化半径 1 = 单元边界；stops 之间线性插值（与 canvas 的 createRadialGradient 一致）。

        static Sprite _fxSoft, _fxDot, _fxRing, _fxPlus, _fxShard, _fxSpark, _fxHex, _fxChevron;
        static Sprite _fxGlow, _fxOrb, _fxStreak, _fxPillar, _fxSlash, _fxMuzzle, _fxTracer;
        static Sprite _fxShock, _fxReticle, _fxBoomerang, _fxSmokeTex, _fxFlareTex;

        /// <summary>FX_DRAW 的帧尺寸（textures.js 694-702 行：粒子像素尺寸 = 帧宽高 × scale）。</summary>
        static readonly Dictionary<string, Vector2> FxFrames = new Dictionary<string, Vector2>(StringComparer.Ordinal)
        {
            ["glow"] = new Vector2(128, 128), ["soft"] = new Vector2(128, 128), ["ring"] = new Vector2(128, 128),
            ["hex"] = new Vector2(128, 128), ["shock"] = new Vector2(128, 128), ["reticle"] = new Vector2(128, 128),
            ["smoke"] = new Vector2(128, 128), ["flare"] = new Vector2(128, 128),
            ["pillar"] = new Vector2(64, 256),
            ["spark"] = new Vector2(64, 64), ["plus"] = new Vector2(64, 64), ["orb"] = new Vector2(64, 64),
            ["chevron"] = new Vector2(64, 64), ["boomerang"] = new Vector2(64, 64), ["muzzle"] = new Vector2(64, 64),
            ["coin"] = new Vector2(48, 48),
            ["dot"] = new Vector2(32, 32), ["shard"] = new Vector2(32, 32), ["square"] = new Vector2(32, 32),
            ["slash"] = new Vector2(128, 64),
            ["streak"] = new Vector2(128, 32), ["tracer"] = new Vector2(128, 32), ["bolt"] = new Vector2(128, 32),
        };

        /// <summary>按贴图名取帧像素尺寸（没登记的按 128²）。</summary>
        static Vector2 FrameOf(string name)
            => name != null && FxFrames.TryGetValue(name, out var f) ? f : new Vector2(128, 128);

        /// <summary>`soft`：radial stops [[0, 0.8], [1, 0]]。</summary>
        public static Sprite FxSoftSprite()
            => _fxSoft ?? (_fxSoft = Make(64, (x, y) => 0.8 * Clamp01(1 - Math.Sqrt(x * x + y * y))));

        /// <summary>`dot`：radial stops [[0, 1], [0.5, 0.7], [1, 0]]。</summary>
        public static Sprite FxDotSprite()
            => _fxDot ?? (_fxDot = Make(64, (x, y) =>
            {
                double d = Math.Sqrt(x * x + y * y);
                return d <= 0.5 ? 1 - 0.6 * d : Math.Max(0, 1.4 - 1.4 * d);
            }));

        /// <summary>`glow`（128²）：radial stops [[0, 1], [0.25, 0.6], [1, 0]]。</summary>
        public static Sprite FxGlowSprite()
            => _fxGlow ?? (_fxGlow = Make(64, (x, y) =>
            {
                double d = Math.Sqrt(x * x + y * y);
                return d <= 0.25 ? 1 - d / 0.25 * 0.4 : d >= 1 ? 0 : 0.6 * (1 - (d - 0.25) / 0.75);
            }));

        /// <summary>`orb`（64²）：radial stops [[0, 1], [0.3, 0.85], [0.55, 0.3], [1, 0]]。</summary>
        public static Sprite FxOrbSprite()
            => _fxOrb ?? (_fxOrb = Make(64, (x, y) =>
            {
                double d = Math.Sqrt(x * x + y * y);
                if (d <= 0.3) return 1 - d / 0.3 * 0.15;
                if (d <= 0.55) return 0.85 - (d - 0.3) / 0.25 * 0.55;
                return d >= 1 ? 0 : 0.3 * (1 - (d - 0.55) / 0.45);
            }));

        /// <summary>`ring`：渐变内径 0.34·w（= 0.68 个半宽）、外径半宽，stops 0 / 0.55 / 0.75 / 1 → 0 / 1 / 0.5 / 0。</summary>
        public static Sprite FxRingSprite()
            => _fxRing ?? (_fxRing = Make(64, (x, y) =>
            {
                double d = Math.Sqrt(x * x + y * y);
                double t = (d - 0.68) / 0.32;
                if (t <= 0 || t >= 1) return 0;
                if (t <= 0.55) return t / 0.55;
                if (t <= 0.75) return 1 - (t - 0.55) / 0.2 * 0.5;
                return 0.5 * (1 - (t - 0.75) / 0.25);
            }));

        /// <summary>`plus`：radial stops [[0, 0.5], [1, 0]] + 两条 10×36 的白条（64² 单元）。</summary>
        public static Sprite FxPlusSprite()
            => _fxPlus ?? (_fxPlus = Make(64, (x, y) =>
            {
                double d = Math.Sqrt(x * x + y * y);
                bool bar = (Math.Abs(x) <= 0.156 && Math.Abs(y) <= 0.5625)
                    || (Math.Abs(y) <= 0.156 && Math.Abs(x) <= 0.5625);
                return bar ? 1 : 0.5 * Math.Max(0, 1 - d);
            }));

        /// <summary>`shard`：32² 单元里的菱形 (16,1)(24,16)(16,31)(8,16)（归一化到半宽）。</summary>
        public static Sprite FxShardSprite()
            => _fxShard ?? (_fxShard = Make(64, (x, y) =>
                Math.Abs(x) / 0.75 + Math.Abs(y) / 0.969 <= 1 ? 1 : 0));

        /// <summary>`spark`（64²）：radial stops [[0, 0.9], [0.2, 0.35], [1, 0]] + 四角星多边形。</summary>
        public static Sprite FxSparkSprite()
            => _fxSpark ?? (_fxSpark = Make(64, (x, y) =>
            {
                double d = Math.Sqrt(x * x + y * y);
                double a = d <= 0.2 ? 0.9 - 2.75 * d : d >= 1 ? 0 : 0.35 * (1 - (d - 0.2) / 0.8);
                // (cx,y+2)(cx+3,cy−3)(x+w−2,cy)(cx+3,cy+3)(cx,y+w−2)(cx−3,cy+3)(x+2,cy)(cx−3,cy−3)
                var star = new[]
                {
                    0.0, 0.9375, 0.094, 0.094, 0.9375, 0.0, 0.094, -0.094,
                    0.0, -0.9375, -0.094, -0.094, -0.9375, 0.0, -0.094, 0.094,
                };
                return InPoly(x, y, star) ? 1 : a;
            }));

        /// <summary>`hex`（128²）：外六边形 r54 / 5px、内六边形 r42 / 2px（0.6）、六个 6px 方块在 r60。</summary>
        public static Sprite FxHexSprite()
            => _fxHex ?? (_fxHex = Make(128, (x, y) =>
            {
                const double PI = Math.PI;
                double d = Math.Sqrt(x * x + y * y);
                double th = Math.Atan2(y, x);
                double m = ((th % (PI / 3)) + PI / 3) % (PI / 3);
                double rr = Math.Cos(PI / 6) / Math.Cos(m - PI / 6);
                double a = Math.Abs(d - 54.0 / 64.0 * rr) <= 2.5 / 64.0 ? 1 : 0;
                if (Math.Abs(d - 42.0 / 64.0 * rr) <= 1.0 / 64.0) a = Math.Max(a, 0.6);
                for (int k = 0; k < 6; k++)
                {
                    double ang = k * PI / 3;
                    double qx = Math.Cos(ang) * 60.0 / 64.0, qy = Math.Sin(ang) * 60.0 / 64.0;
                    if (Math.Abs(x - qx) <= 3.0 / 64.0 && Math.Abs(y - qy) <= 3.0 / 64.0) a = 1;
                }
                return a;
            }));

        /// <summary>`chevron`（64²）：(14,8)(30,8)(52,32)(30,56)(14,56)(36,32) 的填充多边形（白色，用时再 tint）。</summary>
        public static Sprite FxChevronSprite()
            => _fxChevron ?? (_fxChevron = Make(64, (x, y) =>
            {
                var poly = new[]
                {
                    -0.5625, 0.75, -0.0625, 0.75, 0.625, 0.0,
                    -0.0625, -0.75, -0.5625, -0.75, 0.125, 0.0,
                };
                return InPoly(x, y, poly) ? 1 : 0;
            }));

        /// <summary>`streak`（128×32）：锥形软带 + 白色亮芯 + 左端渐隐（textures.js 845-854，fadeTail 0.6）。</summary>
        public static Sprite FxStreakSprite()
        {
            if (_fxStreak != null) return _fxStreak;
            // 主体路径：(1,14) → (114,6) → 二次贝塞尔（控制点 127,16）→ (114,26) → (1,18)
            var body = new List<double> { 1, 14, 114, 6 };
            for (int i = 1; i <= 24; i++)
            {
                double t = i / 24.0, u = 1 - t;
                body.Add(u * u * 114 + 2 * u * t * 127 + t * t * 114);
                body.Add(u * u * 6 + 2 * u * t * 16 + t * t * 26);
            }
            body.Add(1); body.Add(18);
            var poly = body.ToArray();
            // 白色亮芯：(1,15.5) (114,13.5) (124,16) (114,18.5) (1,16.5)
            var core = new[] { 1.0, 15.5, 114.0, 13.5, 124.0, 16.0, 114.0, 18.5, 1.0, 16.5 };
            _fxStreak = MakeFrame(128, 32, (px, py) =>
            {
                double bodyCov = Coverage(px, py, (x, y) => InPoly(x, y, poly));
                double a = bodyCov * BandAlpha(py, 16, 10, 0.95);
                double coreCov = Coverage(px, py, (x, y) => InPoly(x, y, core));
                a = coreCov + a * (1 - coreCov);                       // 白芯盖在带上
                double t = Clamp01(px / 120);                          // fadeTail：0 → 0.55·0.6 → 1
                double tail = t <= 0.55 ? t / 0.55 * 0.6 : 0.6 + (t - 0.55) / 0.45 * 0.4;
                return a * tail;
            });
            return _fxStreak;
        }

        /// <summary>`pillar`（64×256）：横向三角渐变柱，顶部按 1 − v/0.35 挖空（textures.js 766-773）。</summary>
        public static Sprite FxPillarSprite()
            => _fxPillar ?? (_fxPillar = MakeFrame(64, 256, (px, py) =>
            {
                if (py < 1 || py > 255) return 0;                      // fillRect(x, y+1, w, h-2)
                double h = 1 - Math.Abs(2 * px / 64 - 1);
                double v = py / 256;
                double erase = v < 0.35 ? 1 - v / 0.35 : 0;
                return h * (1 - erase);
            }));

        /// <summary>`slash`（128×64）：双椭圆月牙，外缘 3px 亮边、中线最亮（textures.js 829-843）。</summary>
        public static Sprite FxSlashSprite()
            => _fxSlash ?? (_fxSlash = MakeFrame(128, 64, (px, py) =>
            {
                if (px <= 1 || px >= 127 || py <= 1 || py >= 63) return 0;   // 裁剪到 (x+1, y+1, w-2, h-2)
                double g = SlashGradient(px);
                double a = 0;
                for (int i = 0; i < 4; i++)                                  // 2×2 超采样
                {
                    double x = px + ((i & 1) != 0 ? 0.25 : -0.25);
                    double y = py + (i < 2 ? -0.25 : 0.25);
                    double outer = EllipseQ(x, y, 64, 76.8, 60.16, 64);
                    double inner = EllipseQ(x, y, 64, 90.88, 55.04, 64);
                    double s = outer <= 1 && inner > 1 ? 0.85 : 0;            // 填色带 globalAlpha 0.85
                    double th = Math.Atan2((y - 76.8) / 64, (x - 64) / 60.16);
                    if (th < 0) th += Math.PI * 2;
                    if (th >= Math.PI * 1.06 && th <= Math.PI * 1.94
                        && Math.Abs(Math.Sqrt(outer) - 1) * 64 <= 1.5) s = 1; // 3px 描边（满 alpha）
                    a += s;
                }
                return a / 4 * g;
            }));

        /// <summary>`muzzle`（64²）：右侧喷出的枪口锥 + 上下两片小翼 + 火花处的热核（textures.js 807-816）。</summary>
        public static Sprite FxMuzzleSprite()
        {
            if (_fxMuzzle != null) return _fxMuzzle;
            var cone = new List<double> { 12, 25 };
            for (int i = 1; i <= 16; i++)                     // 上弧 (12,25) → (62,32)，控制点 (38,20)
            {
                double t = i / 16.0, u = 1 - t;
                cone.Add(u * u * 12 + 2 * u * t * 38 + t * t * 62);
                cone.Add(u * u * 25 + 2 * u * t * 20 + t * t * 32);
            }
            for (int i = 1; i <= 16; i++)                     // 下弧 (62,32) → (12,39)，控制点 (38,44)
            {
                double t = i / 16.0, u = 1 - t;
                cone.Add(u * u * 62 + 2 * u * t * 38 + t * t * 12);
                cone.Add(u * u * 32 + 2 * u * t * 44 + t * t * 39);
            }
            var body = cone.ToArray();
            var finUp = new[] { 14.0, 29.0, 30.0, 13.0, 21.0, 32.0 };
            var finDn = new[] { 14.0, 35.0, 30.0, 51.0, 21.0, 32.0 };
            _fxMuzzle = MakeFrame(64, 64, (px, py) =>
            {
                // 锥体：横向渐变 12 → 62 由 0.95 收到 0
                double g = px <= 12 ? 0.95 : px >= 62 ? 0 : 0.95 * (1 - (px - 12) / 50);
                double cov = Coverage(px, py,
                    (x, y) => InPoly(x, y, body) || InPoly(x, y, finUp) || InPoly(x, y, finDn));
                double jet = g * cov;
                // 火花热核：径向 11px，stops 0 / 0.5 / 1 → 1 / 0.6 / 0
                double d = Math.Sqrt((px - 12) * (px - 12) + (py - 32) * (py - 32));
                double hot = d <= 5.5 ? 1 - d / 5.5 * 0.4 : d >= 11 ? 0 : 0.6 * (1 - (d - 5.5) / 5.5);
                return jet + hot * (1 - jet);
            });
            return _fxMuzzle;
        }

        /// <summary>`tracer`（128×32）：带状辉光 + 白芯 + 左端渐隐（0.45）+ 右端亮头（textures.js 856-866）。</summary>
        public static Sprite FxTracerSprite()
        {
            if (_fxTracer != null) return _fxTracer;
            var core = new[] { 1.0, 15.2, 118.0, 13.4, 118.0, 18.6, 1.0, 16.8 };
            _fxTracer = MakeFrame(128, 32, (px, py) =>
            {
                double a = px >= 1 && px <= 119 && py >= 1 && py <= 31 ? TracerBand(py) : 0;
                double coreCov = Coverage(px, py, (x, y) => InPoly(x, y, core));
                a = coreCov + a * (1 - coreCov);
                // fadeTail 0.45：0 → 0.55·0.45 → 1（渐变到 x+120）
                double tail = px <= 66 ? px / 66 * 0.45 : px >= 120 ? 1 : 0.45 + (px - 66) / 54 * 0.55;
                a = Clamp01(a * tail);
                // 右端亮头：径向 9px，stops 0 / 0.45 / 1 → 1 / 0.75 / 0
                double d = Math.Sqrt((px - 118) * (px - 118) + (py - 16) * (py - 16));
                double head = d <= 4.05 ? 1 - d / 4.05 * 0.25 : d >= 9 ? 0 : 0.75 * (1 - (d - 4.05) / 4.95);
                return head + a * (1 - head);
            });
            return _fxTracer;
        }

        /// <summary>`shock`（128²）：细锐环 + 内侧余波（textures.js 725-728）。</summary>
        public static Sprite FxShockSprite()
            => _fxShock ?? (_fxShock = Make(128, (x, y) =>
            {
                double t = Math.Sqrt(x * x + y * y) * 64 / 63;
                if (t >= 1 || t <= 0.52) return 0;
                if (t <= 0.8) return 0.16 * (t - 0.52) / 0.28;
                if (t <= 0.9) return 0.16 + (t - 0.8) / 0.1 * 0.84;
                if (t <= 0.96) return 1 - (t - 0.9) / 0.06 * 0.7;
                return 0.3 * (1 - (t - 0.96) / 0.04);
            }));

        /// <summary>`reticle`（128²）：外圈 r36 / 内圈 r27、四条轴向长刻度、四角括号、中心点（textures.js 729-746）。</summary>
        public static Sprite FxReticleSprite()
        {
            if (_fxReticle != null) return _fxReticle;
            _fxReticle = Make(128, (x, y) =>
            {
                double ox = x * 64, oy = y * 64;
                double d = Math.Sqrt(ox * ox + oy * oy);
                double a = Math.Max(Stroke(d, 36, 2.5), 0.55 * Stroke(d, 27, 1));
                for (int k = 0; k < 4; k++)                      // 轴向长刻度 r22..50、线宽 5
                {
                    double ang = k * Math.PI / 2, ca = Math.Cos(ang), sa = Math.Sin(ang);
                    a = Math.Max(a, Stroke(SegDist(ox, oy, ca * 22, sa * 22, ca * 50, sa * 50), 0, 2.5));
                }
                for (int k = 0; k < 4; k++)                      // 四角括号：短横 + 短竖，线宽 4
                {
                    double sx = (k & 1) != 0 ? 1 : -1, sy = (k & 2) != 0 ? 1 : -1;
                    double bx = sx * 52, by = sy * 52;
                    a = Math.Max(a, Stroke(SegDist(ox, oy, bx - sx * 14, by, bx, by), 0, 2));
                    a = Math.Max(a, Stroke(SegDist(ox, oy, bx, by, bx, by - sy * 14), 0, 2));
                }
                return Math.Max(a, Clamp01(4.5 - d));             // 中心点
            });
            return _fxReticle;
        }

        /// <summary>`boomerang`（64²）：两段弯臂在 (32,35) 处收成肘；填充 0.9 + 2.5px 白描边（textures.js 795-805）。</summary>
        public static Sprite FxBoomerangSprite()
        {
            if (_fxBoomerang != null) return _fxBoomerang;
            var path = new List<double> { 32, 35 - 21 };
            void Quad(double x0, double y0, double cx, double cy, double x1, double y1)
            {
                for (int i = 1; i <= 8; i++)
                {
                    double t = i / 8.0, u = 1 - t;
                    path.Add(u * u * x0 + 2 * u * t * cx + t * t * x1 + 32);
                    path.Add(u * u * y0 + 2 * u * t * cy + t * t * y1 + 35);
                }
            }
            Quad(0, -21, 19, -17, 27, 14);
            Quad(27, 14, 21, 18, 14, 11);
            Quad(14, 11, 8, -5, 0, -8);
            Quad(0, -8, -8, -5, -14, 11);
            Quad(-14, 11, -21, 18, -27, 14);
            Quad(-27, 14, -19, -17, 0, -21);
            var poly = path.ToArray();
            _fxBoomerang = MakeFrame(64, 64, (px, py) =>
            {
                double fill = 0.9 * Coverage(px, py, (x, y) => InPoly(x, y, poly));
                double line = Coverage(px, py, (x, y) => PathDist(x, y, poly) <= 1.25);
                return line + fill * (1 - line);
            });
            return _fxBoomerang;
        }

        /// <summary>`flare`（128²）：热核 + 四条长芒（60×5）+ 四条短芒（30×3），芒尖渐隐（textures.js 752-765）。</summary>
        public static Sprite FxFlareSprite()
        {
            if (_fxFlareTex != null) return _fxFlareTex;
            var rays = new[]
            {
                0.0, 60.0, 5.0, Math.PI / 2, 60.0, 5.0, Math.PI, 60.0, 5.0, Math.PI * 1.5, 60.0, 5.0,
                Math.PI / 4, 30.0, 3.0, Math.PI * 0.75, 30.0, 3.0, Math.PI * 1.25, 30.0, 3.0,
                Math.PI * 1.75, 30.0, 3.0,
            };
            _fxFlareTex = MakeFrame(128, 128, (px, py) =>
            {
                double d = Math.Sqrt((px - 64) * (px - 64) + (py - 64) * (py - 64));
                double a = 0;
                if (d < 63)
                {
                    double t = d / 63;   // stops 0 / 0.12 / 0.4 / 1 → 0.95 / 0.55 / 0.1 / 0
                    a = t <= 0.12 ? 0.95 - t / 0.12 * 0.4
                        : t <= 0.4 ? 0.55 - (t - 0.12) / 0.28 * 0.45
                        : 0.1 * (1 - (t - 0.4) / 0.6);
                }
                for (int i = 0; i < rays.Length; i += 3)
                {
                    double ang = rays[i], len = rays[i + 1], half = rays[i + 2];
                    double cov = RayCoverage(px, py, ang, len, half);
                    if (cov <= 0) continue;
                    double ca = Math.Cos(ang), sa = Math.Sin(ang);
                    double lx = (px - 64) * ca + (py - 64) * sa;
                    double c = cov * Clamp01(1 - lx / len);   // 芒尖线性渐隐
                    a = c + a * (1 - c);
                }
                return a;
            });
            return _fxFlareTex;
        }

        /// <summary>`smoke`（128²）：14 团固定种子的径向烟（rng(77)），stops [[0, 0.22], [1, 0]]（textures.js 747-750）。</summary>
        public static Sprite FxSmokeSprite()
        {
            if (_fxSmokeTex != null) return _fxSmokeTex;
            var puffs = new List<double>();
            var rng = new VfxRng(77);
            for (int i = 0; i < 14; i++)
            {
                puffs.Add(30 + rng.Next() * 68);
                puffs.Add(30 + rng.Next() * 68);
                puffs.Add(18 + rng.Next() * 22);
            }
            _fxSmokeTex = MakeFrame(128, 128, (px, py) =>
            {
                double a = 0;
                for (int i = 0; i < puffs.Count; i += 3)
                {
                    double dx = px - puffs[i], dy = py - puffs[i + 1];
                    double d = Math.Sqrt(dx * dx + dy * dy), rad = puffs[i + 2];
                    if (d >= rad) continue;
                    double c = 0.22 * (1 - d / rad);
                    a = c + a * (1 - c);
                }
                return a;
            });
            return _fxSmokeTex;
        }

        /// <summary>三角芒的覆盖率（局部坐标 x 沿芒、y 垂直，宽度在芒尖收到 0）。</summary>
        static double RayCoverage(double px, double py, double ang, double len, double half)
        {
            double ca = Math.Cos(ang), sa = Math.Sin(ang);
            int hit = 0;
            for (int i = 0; i < 4; i++)
            {
                double x = px + ((i & 1) != 0 ? 0.25 : -0.25);
                double y = py + (i < 2 ? -0.25 : 0.25);
                double lx = (x - 64) * ca + (y - 64) * sa;
                double ly = -(x - 64) * sa + (y - 64) * ca;
                if (lx >= 0 && lx <= len && Math.Abs(ly) <= half * (1 - lx / len)) hit++;
            }
            return hit / 4.0;
        }

        /// <summary>圆环 / 线段的像素覆盖（半宽 half 的边缘留 0.5px 过渡）。</summary>
        static double Stroke(double dist, double radius, double half)
            => Clamp01(half + 0.5 - Math.Abs(dist - radius));

        static double SegDist(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay;
            double len2 = dx * dx + dy * dy;
            double t = len2 > 1e-12 ? Clamp01(((px - ax) * dx + (py - ay) * dy) / len2) : 0;
            double qx = ax + dx * t - px, qy = ay + dy * t - py;
            return Math.Sqrt(qx * qx + qy * qy);
        }

        /// <summary>点到闭合折线的最短距离。</summary>
        static double PathDist(double px, double py, double[] poly)
        {
            double best = double.MaxValue;
            int n = poly.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
                best = Math.Min(best, SegDist(px, py, poly[i * 2], poly[i * 2 + 1], poly[j * 2], poly[j * 2 + 1]));
            return best;
        }

        /// <summary>tracer 的竖向渐变：y 1..31，stops 0 / 0.32 / 0.5 / 0.68 / 1 → 0 / 0.22 / 0.75 / 0.22 / 0。</summary>
        static double TracerBand(double y)
        {
            double t = Clamp01((y - 1) / 30);
            if (t <= 0.32) return 0.22 * t / 0.32;
            if (t <= 0.5) return 0.22 + (t - 0.32) / 0.18 * 0.53;
            if (t <= 0.68) return 0.75 - (t - 0.5) / 0.18 * 0.53;
            return 0.22 * (1 - (t - 0.68) / 0.32);
        }

        /// <summary>canvas 线性渐变：cy±half 之间 0 → peak → 0，范围外为 0。</summary>
        static double BandAlpha(double y, double cy, double half, double peak)
        {
            double t = (y - (cy - half)) / (2 * half);
            if (t <= 0 || t >= 1) return 0;
            return t <= 0.5 ? t / 0.5 * peak : (1 - t) / 0.5 * peak;
        }

        /// <summary>slash 的横向渐变 stops：0 / 0.28 / 0.55 / 0.82 / 1 → 0 / 0.8 / 1 / 0.7 / 0。</summary>
        static double SlashGradient(double x)
        {
            double t = Clamp01(x / 128);
            if (t <= 0.28) return t / 0.28 * 0.8;
            if (t <= 0.55) return 0.8 + (t - 0.28) / 0.27 * 0.2;
            if (t <= 0.82) return 1 - (t - 0.55) / 0.27 * 0.3;
            return 0.7 * (1 - (t - 0.82) / 0.18);
        }

        static double EllipseQ(double x, double y, double cx, double cy, double rx, double ry)
        {
            double dx = (x - cx) / rx, dy = (y - cy) / ry;
            return dx * dx + dy * dy;
        }

        /// <summary>2×2 超采样的覆盖率（canvas 的抗锯齿近似）。</summary>
        static double Coverage(double px, double py, Func<double, double, bool> inside)
        {
            int hit = 0;
            if (inside(px - 0.25, py - 0.25)) hit++;
            if (inside(px + 0.25, py - 0.25)) hit++;
            if (inside(px - 0.25, py + 0.25)) hit++;
            if (inside(px + 0.25, py + 0.25)) hit++;
            return hit / 4.0;
        }

        /// <summary>even-odd 多边形命中（pts = x0,y0,x1,y1,…）。</summary>
        static bool InPoly(double px, double py, double[] pts)
        {
            bool inside = false;
            int n = pts.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double ax = pts[i * 2], ay = pts[i * 2 + 1];
                double bx = pts[j * 2], by = pts[j * 2 + 1];
                if ((ay > py) != (by > py) && px < (bx - ax) * (py - ay) / (by - ay) + ax) inside = !inside;
            }
            return inside;
        }

        /// <summary>3×5 像素字模（数字 / 符号 / MISS），ppu=5 → 每个字形 0.6×1 世界单位。</summary>
        static Sprite[] BuildGlyphs()
        {
            string[] bits =
            {
                "111101101101111", // 0
                "010110010010111", // 1
                "111001111100111", // 2
                "111001111001111", // 3
                "101101111001001", // 4
                "111100111001111", // 5
                "111100111101111", // 6
                "111001010010010", // 7
                "111101111101111", // 8
                "111101111001111", // 9
                "000010000010000", // +
                "000000111000000", // -
                "101111101101101", // M
                "011100010010111", // I
                "111100111001111", // S
                "001010000010000", // !
            };
            int w = CHARS.Length * 4;
            var tex = new Texture2D(w, 5, TextureFormat.RGBA32, false);
            var px = new Color32[w * 5];
            for (int i = 0; i < w * 5; i++) px[i] = new Color32(0, 0, 0, 0);
            for (int g = 0; g < CHARS.Length; g++)
            {
                string b = bits[g];
                for (int row = 0; row < 5; row++)
                    for (int col = 0; col < 3; col++)
                        if (b[row * 3 + col] == '1')
                            px[(4 - row) * w + g * 4 + col] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            var glyphs = new Sprite[CHARS.Length];
            for (int g = 0; g < CHARS.Length; g++)
                glyphs[g] = Sprite.Create(tex, new UnityEngine.Rect(g * 4, 0, 3, 5), new Vector2(0.5f, 0.5f), 5f);
            return glyphs;
        }

        GameObject MakeMeshObject(string name, Texture2D tex, int order, out Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var mf = go.AddComponent<MeshFilter>();
            mesh = new Mesh();
            mesh.MarkDynamic();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            if (sh == null) sh = Shader.Find("Unlit/Texture");
            var mat = new Material(sh);
            if (tex != null) mat.mainTexture = tex;
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        static void ApplyMesh(Mesh mesh, GameObject go, List<Vector3> verts, List<Color> cols,
            List<int> tris, List<Vector2> uv)
        {
            mesh.Clear();
            if (go != null) go.SetActive(verts.Count > 0);
            if (verts.Count == 0) return;
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            if (uv != null) mesh.SetUVs(0, uv);
            mesh.RecalculateBounds();
        }
    }
}
