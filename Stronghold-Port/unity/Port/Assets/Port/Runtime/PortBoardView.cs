// unity/Port/Assets/Port/Runtime/PortBoardView.cs
//
// 棋盘表现层（第一版，只读）：按 stage.rows + legend 建格（颜色区分地面/高台/可部署），
// 以及单位标记（干员 / 召唤物 / 敌人）。坐标与模拟器一致：世界 x = 列，世界 y = 行（row 0 = 最下行，向上增大）。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortBoardView
    {
        static Sprite _white;

        public static Sprite White
        {
            get
            {
                if (_white != null) return _white;
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _white = Sprite.Create(tex, new UnityEngine.Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
                return _white;
            }
        }

        /// <summary>按舞台建棋盘，返回格数（不含空格）。</summary>
        public static int Build(Dictionary<string, object> stage, Transform parent, out Stronghold.Sim.Grid grid)
        {
            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
            int height = rows.Count;
            int width = height > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            grid = new Stronghold.Sim.Grid(stage, 0, height - 1, 0, width - 1);
            int n = 0;
            for (int r = 0; r < height; r++)
                for (int c = 0; c < width; c++)
                {
                    var tile = grid.Tile(r, c);
                    if (tile == null || tile.key == null) continue;
                    var go = new GameObject("tile_" + r + "_" + c);
                    go.transform.SetParent(parent, false);
                    go.transform.position = new Vector3(c, r, 0);
                    go.transform.localScale = new Vector3(0.96f, 0.96f, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = White;
                    sr.color = TileColor(tile);
                    sr.sortingOrder = 0;
                    n++;
                }
            return n;
        }

        public static Color TileColor(TileInfo tile)
        {
            if (tile.height == "HIGH") return new Color(0.42f, 0.45f, 0.52f);
            if (tile.build == "RANGED") return new Color(0.34f, 0.38f, 0.46f);
            if (tile.build == "ALL" || tile.build == "MELEE") return new Color(0.22f, 0.25f, 0.30f);
            return new Color(0.28f, 0.30f, 0.34f);
        }

        /// <summary>style.js 的调色板（0xRRGGBB）→ Unity 颜色。</summary>
        public static Color Palette(string key)
        {
            if (Style.COLORS.TryGetValue(key, out var v) && v is double d) return FromRgb((int)d);
            if (Style.ENEMY_FRAME.TryGetValue(key, out var e)) return FromRgb((int)e);
            return Color.white;
        }

        public static Color FromRgb(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        /// <summary>1px 在标记本地空间里的设计长度（s ≈ 50 时的中段值；逐单位由 `SetBarMetrics` 覆盖）。</summary>
        const float BarPad = 0.034f;

        /// <summary>
        /// 血条的内尺寸与**该单位自己的** 1px（标记本地单位）。JS 的边框恒为 1 CSS px，而 1px 随该单位的
        /// 像素/格变化，所以内部尺寸由这里显式记录，不再从 bg 的 localScale 反推（反推只能用创建时的固定值）。
        /// </summary>
        static readonly Dictionary<int, Vector3> _barMetrics = new Dictionary<int, Vector3>();

        /// <summary>写入血条的内尺寸 / 1px，并按 `bw + 2·pad` 摆好底条的 localScale。</summary>
        public static void SetBarMetrics(GameObject marker, float bw, float bh, float pad)
        {
            if (marker == null || !(bw > 0f) || !(bh > 0f) || !(pad > 0f)) return;
            _barMetrics[marker.GetInstanceID()] = new Vector3(bw, bh, pad);
            var hpBg = marker.transform.Find("hpbg");
            if (hpBg != null) hpBg.localScale = new Vector3(bw + 2f * pad, bh + 2f * pad, 1f);
        }

        /// <summary>读出血条的内尺寸 / 1px（没有记录时退回创建时的 0.64 / 0.075 格与设计 1px）。</summary>
        public static bool BarMetrics(GameObject marker, out float bw, out float bh, out float pad)
        {
            bw = 0.92f; bh = 0.14f; pad = BarPad;
            if (marker == null) return false;
            if (_barMetrics.TryGetValue(marker.GetInstanceID(), out var m))
            {
                bw = m.x; bh = m.y; pad = m.z;
                return true;
            }
            var hpBg = marker.transform.Find("hpbg");
            if (hpBg == null) return false;
            bw = hpBg.localScale.x - 2f * BarPad;
            bh = hpBg.localScale.y - 2f * BarPad;
            return true;
        }

        // ---- 兜底钻石（render/textures.js `diamondTexture`） ----
        /// <summary>钻石贴图边长（textures.js `DIAMOND_PX`）。</summary>
        const int DIAMOND_PX = 160;
        /// <summary>底部留白：把「脚下的 0.08 格」烘进 pivot（画布 = 160 宽 × 176 高）。</summary>
        const int DIAMOND_PAD = 16;
        static readonly Dictionary<string, Sprite> _diamonds = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        static readonly Queue<string> _diamondOrder = new Queue<string>();
        static readonly Dictionary<int, Color32[]> _pixels = new Dictionary<int, Color32[]>();

        static Color32[] PixelsOf(Texture2D tex)
        {
            if (tex == null || !tex.isReadable) return null;
            int id = tex.GetInstanceID();
            if (_pixels.TryGetValue(id, out var hit) && hit != null) return hit;
            try { hit = tex.GetPixels32(); } catch { return null; }
            _pixels[id] = hit;
            return hit;
        }

        static Color Rgb(int rgb) => FromRgb(rgb);

        /// <summary>`over` 合成（直通 alpha）。</summary>
        static Color Over(Color dst, Color src, float a)
        {
            a = Mathf.Clamp01(a);
            float oa = a + dst.a * (1f - a);
            if (oa <= 1e-5f) return new Color(0f, 0f, 0f, 0f);
            float k = dst.a * (1f - a) / oa;
            float s = a / oa;
            return new Color(src.r * s + dst.r * k, src.g * s + dst.g * k, src.b * s + dst.b * k, oa);
        }

        /// <summary>双线性采样（画布 y 向下，贴图 y 向上）。</summary>
        static Color SampleBilinear(Color32[] px, int w, int hgt, float x, float y)
        {
            float fx = Mathf.Clamp(x - 0.5f, 0f, w - 1.001f), fy = Mathf.Clamp(y - 0.5f, 0f, hgt - 1.001f);
            int x0 = (int)fx, y0 = (int)fy;
            float tx = fx - x0, ty = fy - y0;
            int x1 = Mathf.Min(w - 1, x0 + 1), y1 = Mathf.Min(hgt - 1, y0 + 1);
            int row0 = (hgt - 1 - y0) * w, row1 = (hgt - 1 - y1) * w;
            Color a = px[row0 + x0], b = px[row0 + x1], c = px[row1 + x0], d = px[row1 + x1];
            return Color.Lerp(Color.Lerp(a, b, tx), Color.Lerp(c, d, tx), ty);
        }

        /// <summary>线段的覆盖率（像素中心到线段的距离，`half` 为半宽）。</summary>
        static float SegmentCov(float x, float y, float x0, float y0, float x1, float y1, float half)
        {
            float vx = x1 - x0, vy = y1 - y0;
            float len2 = vx * vx + vy * vy;
            float t = len2 > 1e-6f ? Mathf.Clamp01(((x - x0) * vx + (y - y0) * vy) / len2) : 0f;
            float dx = x - (x0 + vx * t), dy = y - (y0 + vy * t);
            return Mathf.Clamp01(half + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
        }

        static void QuadAdd(List<Vector2> pts, Vector2 a, Vector2 c, Vector2 b)
        {
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f, u = 1f - t;
                pts.Add(new Vector2(u * u * a.x + 2f * u * t * c.x + t * t * b.x,
                    u * u * a.y + 2f * u * t * c.y + t * t * b.y));
            }
        }

        /// <summary>偶数-奇数规则的 2×2 超采样多边形覆盖。</summary>
        static float PolyCover(float x, float y, List<Vector2> poly)
        {
            int inside = 0;
            for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    float px = x + (sx - 0.5f) * 0.5f, py = y + (sy - 0.5f) * 0.5f;
                    bool hit = false;
                    for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                    {
                        var pi = poly[i];
                        var pj = poly[j];
                        if ((pi.y > py) != (pj.y > py)
                            && px < (pj.x - pi.x) * (py - pi.y) / (pj.y - pi.y) + pi.x) hit = !hit;
                    }
                    if (hit) inside++;
                }
            return inside * 0.25f;
        }

        /// <summary>
        /// 互补误差函数（Abramowitz-Stegun 7.1.26，|误差| &lt; 1.5e-7）：canvas `shadowBlur` 的高斯尾部用它算。
        /// </summary>
        static float Erfc(float x)
        {
            float z = Mathf.Abs(x);
            float t = 1f / (1f + 0.3275911f * z);
            float poly = ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t
                - 0.284496736f) * t + 0.254829592f) * t;
            float v = poly * Mathf.Exp(-z * z);   // erfc(|x|)
            return x >= 0f ? v : 2f - v;
        }

        /// <summary>
        /// 兜底钻石（`textures.js` `diamondTexture`，160²）：外发光、暗底、头像（cover 裁进内菱形）/ 冰晶 /
        /// 程序化字形、底部渐变阴影、7px 外框 + 2px 内亮线（金卡再加 2.5px 金线）。
        /// 画布是 160 宽 × 176 高（底部 16px 留白）；尺寸 / 底边高度由调用方按 `UNIT.diamond` 摆。
        /// 没有头像时画冰晶 / 程序化字形。
        /// </summary>
        public static Sprite DiamondSprite(string key, Color frame, bool enemy, bool golden, bool ice,
            Texture2D portrait)
        {
            if (_diamonds.TryGetValue(key, out var hit) && hit != null) return hit;
            int S = DIAMOND_PX, P = DIAMOND_PAD, H = S + P, h = S / 2;
            var buf = new Color[S * H];
            var src = PixelsOf(portrait);
            int pw = portrait != null ? portrait.width : 0, ph = portrait != null ? portrait.height : 0;
            float psc = src != null && pw > 0 && ph > 0 ? Mathf.Max((S - 20f) / pw, (S - 20f) / ph) * 1.02f : 0f;
            var snow = new Color(0.949f, 0.984f, 1f, 1f);
            var glyph = enemy ? Rgb(0xffd2b0) : Rgb(0xd8fff2);
            var teardrop = new List<Vector2> { new Vector2(h, h - 34f) };
            QuadAdd(teardrop, new Vector2(h, h - 34f), new Vector2(h + 26f, h), new Vector2(h + 12f, h + 22f));
            QuadAdd(teardrop, new Vector2(h + 12f, h + 22f), new Vector2(h, h + 32f), new Vector2(h - 12f, h + 22f));
            QuadAdd(teardrop, new Vector2(h - 12f, h + 22f), new Vector2(h - 26f, h), new Vector2(h, h - 34f));
            for (int y = 0; y < H; y++)
            {
                float py = y - P + 0.5f;
                for (int x = 0; x < S; x++)
                {
                    float px = x + 0.5f;
                    float dx = px - h, dy = py - h;
                    float l1 = Mathf.Abs(dx) + Mathf.Abs(dy);
                    float dGlow = (l1 - 70f) * 0.70710678f;
                    float dPic = (l1 - 64f) * 0.70710678f;
                    float dFrame = (l1 - 68f) * 0.70710678f;
                    var acc = new Color(0f, 0f, 0f, 0f);
                    // 外发光 = canvas 的 `shadowColor = col; shadowBlur = 14`（高斯 σ = 14/2 = 7）：
                    // 形状外可见的 alpha 是高斯的一半 → 0.5·erfc(d/(σ√2))；内侧被不透明填充盖住，不用画。
                    if (dGlow > 0f && dGlow < 28f)
                    {
                        float glowA = 0.5f * Erfc(dGlow / (7f * 1.41421356f));
                        if (glowA > 0f) acc = Over(acc, frame, glowA);
                    }
                    float cov = Mathf.Clamp01(0.5f - dPic);
                    if (cov > 0f)
                    {
                        acc = Over(acc, enemy ? Rgb(0x2a1414) : Rgb(0x1b2224), cov);
                        if (src != null)
                        {
                            float w2 = pw * psc, h2 = ph * psc;
                            float ix = (px - (h - w2 * 0.5f)) / psc;
                            float iy = (py - (h - h2 * 0.5f)) / psc;
                            if (ix >= 0f && iy >= 0f && ix < pw && iy < ph)
                                acc = Over(acc, SampleBilinear(src, pw, ph, ix, iy), cov);
                        }
                        else if (ice)
                        {
                            float rr = Mathf.Sqrt(dx * dx + dy * dy);
                            float frost = Mathf.Clamp01(1f - (rr - 4f) / Mathf.Max(1f, h - 4f)) * 0.95f;
                            acc = Over(acc, new Color(0.804f, 0.941f, 1f), frost * cov);
                            for (int i = 0; i < 6; i++)
                            {
                                float a = i * Mathf.PI / 3f;
                                float ax = Mathf.Cos(a), ay = Mathf.Sin(a);
                                acc = Over(acc, snow, cov * SegmentCov(px, py, h, h, h + ax * 34f, h + ay * 34f, 3f));
                                float bx = h + ax * 20f, by = h + ay * 20f;
                                for (int k = -1; k <= 1; k += 2)
                                {
                                    float aa = a + k * 0.8f;
                                    acc = Over(acc, snow, cov * SegmentCov(px, py, bx, by,
                                        bx + Mathf.Cos(aa) * 11f, by + Mathf.Sin(aa) * 11f, 3f));
                                }
                            }
                        }
                        else
                        {
                            float rr = Mathf.Sqrt(dx * dx + dy * dy);
                            float glow = Mathf.Clamp01(1f - (rr - 4f) / Mathf.Max(1f, h - 4f));
                            acc = Over(acc, enemy ? new Color(1f, 0.549f, 0.353f) : new Color(0.549f, 1f, 0.863f), glow * 0.85f * cov);
                            acc = Over(acc, glyph, PolyCover(px, py, teardrop) * cov);
                        }
                        float t = Mathf.Clamp01((py - S * 0.55f) / (S * 0.45f));
                        if (t > 0f) acc = Over(acc, Color.black, 0.45f * t * cov);
                    }
                    float covFrame = Mathf.Clamp01(3.5f - Mathf.Abs(dFrame));
                    if (covFrame > 0f) acc = Over(acc, frame, covFrame);
                    float covIn = Mathf.Clamp01(1f - Mathf.Abs(dFrame));
                    if (covIn > 0f) acc = Over(acc, golden ? Rgb(0xfff3b8) : Color.white, covIn * (golden ? 1f : 0.55f));
                    if (golden)
                    {
                        float d4 = (l1 - 76f) * 0.70710678f;
                        float covG = Mathf.Clamp01(1.25f - Mathf.Abs(d4));
                        if (covG > 0f) acc = Over(acc, new Color(1f, 0.839f, 0.353f), covG * 0.9f);
                    }
                    buf[(H - 1 - y) * S + x] = acc;
                }
            }
            var tex = new Texture2D(S, H, TextureFormat.RGBA32, false);
            tex.SetPixels(buf);
            tex.Apply();
            tex.name = key;
            // pivot 放在**留白画布底边**（(0.5,0)）；「脚上 0.08 格 − 16px 留白」由调用方的 block 基座 y 补
            var sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, S, H), new Vector2(0.5f, 0f), S);
            _diamonds[key] = sprite;
            _diamondOrder.Enqueue(key);
            while (_diamondOrder.Count > 160)
            {
                string old = _diamondOrder.Dequeue();
                if (_diamonds.TryGetValue(old, out var dead))
                {
                    _diamonds.Remove(old);
                    if (dead != null)
                    {
                        var dt = dead.texture;
                        UnityEngine.Object.Destroy(dead);
                        if (dt != null) UnityEngine.Object.Destroy(dt);
                    }
                }
            }
            return sprite;
        }

        /// <summary>
        /// 一个单位标记（兜底钻石 / 色块 + 血条）。`diamond` 有值时它就是 JS 的兜底钻石
        /// （头像已烘进贴图，不再叠 `icon`）；否则退回旧的方形色块 + 头像 Sprite。
        /// </summary>
        public static GameObject UnitMarker(Transform parent, Unit u, Sprite icon = null, Sprite diamond = null, float diamondScale = 1f)
        {
            var go = new GameObject("unit_" + u.id);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(0.58f, 0.58f, 1f);
            // 色块单独一层：JS 的 fallback 尺寸 / 底部锚点 / 上下浮都与标记根无关（根缩放 0.58 是 HUD 的本地单位约定）
            var blockGo = new GameObject("block");
            blockGo.transform.SetParent(go.transform, false);
            var sr = blockGo.AddComponent<SpriteRenderer>();
            if (diamond != null)
            {
                sr.sprite = diamond;
                sr.color = Color.white;
                blockGo.transform.localScale = new Vector3(diamondScale, diamondScale, 1f);
            }
            else
            {
                sr.sprite = White;
                sr.color = u.side == "enemy" ? Palette("normal")
                    : u.kind == "token" ? Palette("objBlue")
                    : Palette("mint");
            }
            sr.sortingOrder = 5;
            if (diamond == null && icon != null)
            {
                var igo = new GameObject("icon");
                igo.transform.SetParent(go.transform, false);
                igo.transform.localPosition = new Vector3(0f, 0f, 0f);
                var isr = igo.AddComponent<SpriteRenderer>();
                isr.sprite = icon;
                isr.sortingOrder = 6;
                var b = icon.bounds.size;
                float k = 0.88f / Mathf.Max(Mathf.Max(b.x, b.y), 1e-4f);
                igo.transform.localScale = new Vector3(k, k, 1f);
            }
            // 血条：深色底 + 按比例缩放的填充（敌红 / 我绿）；Boss 条更宽更高（UNIT.barWidth / bossBarWidth）
            bool boss = u != null && u.isBoss;
            float bw = (boss ? 2.2f : 0.64f) / 0.58f;
            float bh = (boss ? 0.12f : 0.075f) / 0.58f;
            var bg = new GameObject("hpbg");
            bg.transform.SetParent(go.transform, false);
            bg.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            bg.transform.localScale = new Vector3(bw + 2f * BarPad, bh + 2f * BarPad, 1f);
            var bgsr = bg.AddComponent<SpriteRenderer>();
            bgsr.sprite = White;
            var bgCol = Palette("hpBack");
            bgsr.color = new Color(bgCol.r, bgCol.g, bgCol.b, 0.85f);   // `units.js` bar(..., 0.85)
            bgsr.sortingOrder = 7;
            SetBarMetrics(go, bw, bh, BarPad);

            // 受伤残影（units.js 的 hpGhost）：掉血后延迟回落的浅色条，画在填充下面
            var ghost = new GameObject("hpghost");
            ghost.transform.SetParent(go.transform, false);
            ghost.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            ghost.transform.localScale = new Vector3(bw, bh, 1f);
            var gsr = ghost.AddComponent<SpriteRenderer>();
            gsr.sprite = White;
            var ghostCol = Palette("hpGhost");
            gsr.color = new Color(ghostCol.r, ghostCol.g, ghostCol.b, 0.9f);
            gsr.sortingOrder = 8;

            var fill = new GameObject("hpfill");
            fill.transform.SetParent(go.transform, false);
            fill.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            fill.transform.localScale = new Vector3(bw, bh, 1f);
            var fsr = fill.AddComponent<SpriteRenderer>();
            fsr.sprite = White;
            fsr.color = u.side == "enemy" ? Palette("hpEnemy") : Palette("hpAlly");
            fsr.sortingOrder = 9;

            // 负血池（units.js 的 negFill，斩业星熊的「我执」）：血条被打空后多出来的伤害画成红条
            var neg = new GameObject("hpneg");
            neg.transform.SetParent(go.transform, false);
            neg.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            neg.transform.localScale = new Vector3(0f, bh, 1f);
            var nsr = neg.AddComponent<SpriteRenderer>();
            nsr.sprite = White;
            nsr.color = Palette("hpNeg");
            nsr.sortingOrder = 10;
            neg.SetActive(false);

            // 护盾条（hp 条上方一条细蓝条；JS 是整幅宽、高 bh·0.35，只有真的有护盾时才显示）
            float shH = Mathf.Max(1.5f * BarPad, bh * 0.35f);
            // 护盾只有一条细蓝条（`units.js` `_buildHud` 的 `shieldBar = bar(…, COLORS.shield, 0.95)`），没有底衬
            var shfill = new GameObject("shfill");
            shfill.transform.SetParent(go.transform, false);
            shfill.transform.localPosition = new Vector3(0f, 0.52f - bh * 0.5f - BarPad, 0f);
            shfill.transform.localScale = new Vector3(bw, shH, 1f);
            var sfsr = shfill.AddComponent<SpriteRenderer>();
            sfsr.sprite = White;
            var shCol = Palette("shield");
            sfsr.color = new Color(shCol.r, shCol.g, shCol.b, 0.95f);
            sfsr.sortingOrder = 8;

            SyncMarker(go, u);
            SyncShield(go, u, false);
            return go;
        }

        /// <summary>护盾条：`visible` 为 false 时整条隐藏（JS 是整幅宽的一条细条，不按护盾量缩放）。</summary>
        public static void SyncShield(GameObject go, Unit u, bool visible, float dx = 0f)
        {
            if (go == null) return;
            var bg = go.transform.Find("shbg");
            var fill = go.transform.Find("shfill");
            if (bg != null) bg.gameObject.SetActive(visible);
            if (fill == null) return;
            fill.gameObject.SetActive(visible);
            if (!visible) return;
            var hpBg = go.transform.Find("hpbg");
            float hpY = hpBg != null ? hpBg.localPosition.y : 0.52f;
            BarMetrics(go, out var bw, out var bh, out var pad);
            float shH = Mathf.Max(1.5f * pad, bh * 0.35f);
            // 护盾条贴在血条**下沿**（`units.js` 的 `shieldBar.position.set(x0, cy - bh/2 - 1)`，按当前的 bh 每帧重排）
            float shY = hpY - bh * 0.5f - pad;
            fill.localScale = new Vector3(bw, shH, 1f);
            fill.localPosition = new Vector3(dx, shY, fill.localPosition.z);
            if (bg != null)
            {
                bg.localScale = new Vector3(bw + 2f * pad, shH + 2f * pad, 1f);
                bg.localPosition = new Vector3(dx, shY, bg.localPosition.z);
            }
        }

        /// <summary>
        /// 血条可见性（`units.js` 的 `showHp`）：敌人满血不画血条（Boss 例外），`NO_HP_BAR` 的单位整条不画。
        /// 护盾条跟着血条一起隐藏。
        /// </summary>
        public static void SetHpVisible(GameObject go, bool show)
        {
            if (go == null) return;
            foreach (var name in new[] { "hpbg", "hpghost", "hpfill", "hpneg" })
            {
                var t = go.transform.Find(name);
                if (t != null && t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            }
            if (!show)
            {
                var shbg = go.transform.Find("shbg");
                var shfill = go.transform.Find("shfill");
                if (shbg != null) shbg.gameObject.SetActive(false);
                if (shfill != null) shfill.gameObject.SetActive(false);
            }
        }

        /// <summary>血条填充（hp/maxHp）；fill 向左收缩，右端对齐（宽度取血条本身的尺寸，Boss 条更宽）。</summary>
        public static void SyncHealth(GameObject go, double hp, double maxHp, float dx = 0f, Color? fillColor = null)
        {
            if (go == null) return;
            var fill = go.transform.Find("hpfill");
            if (fill == null) return;
            BarMetrics(go, out var bw, out var bh, out _);
            double frac = maxHp > 0 ? Math.Max(0, Math.Min(1, hp / maxHp)) : 0;
            fill.localScale = new Vector3(bw * (float)frac, bh, 1f);
            // y 保留标记自己的高度（挂上骨架后血条被抬到头顶，见 PortBattleHost.AttachSpine）
            fill.localPosition = new Vector3(-bw * 0.5f * (1f - (float)frac) + dx, fill.localPosition.y, 0f);
            // 填充色（`units.js` 的 `hpFill.tint`：我方 30% 以下换成 hpAllyLow，敌人恒 hpEnemy）
            if (fillColor.HasValue)
            {
                var fsr = fill.GetComponent<SpriteRenderer>();
                if (fsr != null) fsr.color = fillColor.Value;
            }
            // 底条的 x 只由抖动驱动（`units.js` 的 `x0 = x − bw/2 + sx`）
            var hpBg = go.transform.Find("hpbg");
            if (hpBg != null) hpBg.localPosition = new Vector3(dx, hpBg.localPosition.y, hpBg.localPosition.z);
        }

        /// <summary>受伤残影的宽度（`units.js` 的 hpGhost：按 ghostHp / maxHp 画在填充下面）。</summary>
        public static void SyncHpGhost(GameObject go, double frac, float dx = 0f)
        {
            if (go == null) return;
            var ghost = go.transform.Find("hpghost");
            if (ghost == null) return;
            BarMetrics(go, out var bw, out var bh, out _);
            frac = Math.Max(0, Math.Min(1, frac));
            ghost.localScale = new Vector3(bw * (float)frac, bh, 1f);
            ghost.localPosition = new Vector3(-bw * 0.5f * (1f - (float)frac) + dx, ghost.localPosition.y, 0f);
        }

        /// <summary>负血池（`units.js` 的 negFill）：按比例画一段红条，0 时隐藏。</summary>
        public static void SyncNegFill(GameObject go, double frac, float dx = 0f)
        {
            if (go == null) return;
            var neg = go.transform.Find("hpneg");
            if (neg == null) return;
            frac = Math.Max(0, Math.Min(1, frac));
            neg.gameObject.SetActive(frac > 0);
            if (frac <= 0) return;
            BarMetrics(go, out var bw, out var bh, out _);
            neg.localScale = new Vector3(bw * (float)frac, bh, 1f);
            neg.localPosition = new Vector3(-bw * 0.5f * (1f - (float)frac) + dx, neg.localPosition.y, 0f);
        }

        /// <summary>把血条（及上方的护盾条）抬到标记本地的 y（骨架比色块高，血条要跟着上移）。</summary>
        public static void RaiseHpBar(Transform marker, float y)
        {
            if (marker == null) return;
            foreach (var name in new[] { "hpbg", "hpghost", "hpfill", "hpneg" })
            {
                var t = marker.Find(name);
                if (t != null) t.localPosition = new Vector3(t.localPosition.x, y, t.localPosition.z);
            }
            BarMetrics(marker.gameObject, out _, out var bh, out var pad);
            float shY = y + bh * 0.5f + pad;
            foreach (var name in new[] { "shbg", "shfill" })
            {
                var t = marker.Find(name);
                if (t != null) t.localPosition = new Vector3(t.localPosition.x, shY, t.localPosition.z);
            }
        }

        /// <summary>把标记挪到单位当前坐标（行号向上 = 世界 +y）。</summary>
        public static void SyncMarker(GameObject go, Unit u)
        {
            if (u == null) return;
            SyncMarker(go, u.x, u.y);
        }

        /// <summary>按插值后的坐标摆标记（render/interp.js 的 sample）。</summary>
        public static void SyncMarker(GameObject go, double x, double y)
        {
            if (go == null) return;
            go.transform.position = new Vector3((float)x, (float)y, -1f);
        }

        /// <summary>按 stage.groundPaths 画敌人行进路线（暗青色小点，按格去重）。</summary>
        public static int BuildPaths(Dictionary<string, object> stage, Transform parent)
        {
            if (stage == null || !stage.TryGetValue("groundPaths", out var pv) || !(pv is Dictionary<string, object> paths)) return 0;
            var seen = new HashSet<long>();
            int n = 0;
            foreach (var kv in paths)
            {
                if (!(kv.Value is List<object> poly)) continue;
                foreach (var pt in poly)
                {
                    if (!(pt is List<object> rc) || rc.Count < 2 || !(rc[0] is double) || !(rc[1] is double)) continue;
                    int r = (int)Math.Round((double)rc[0]), c = (int)Math.Round((double)rc[1]);
                    long key = (long)r * 100 + c;
                    if (!seen.Add(key)) continue;
                    var go = new GameObject("path_" + r + "_" + c);
                    go.transform.SetParent(parent, false);
                    go.transform.position = new Vector3(c, r, 0.1f);
                    go.transform.localScale = new Vector3(0.16f, 0.16f, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = White;
                    sr.color = new Color(0.36f, 0.62f, 0.80f, 0.55f);
                    sr.sortingOrder = 1;
                    n++;
                }
            }
            return n;
        }

        /// <summary>可部署格（stage.deployTiles 里所有 [r,c] 对）。</summary>
        public static int BuildDeployTiles(Dictionary<string, object> stage, Transform parent)
        {
            if (stage == null || !stage.TryGetValue("deployTiles", out var dv) || dv == null) return 0;
            var pairs = new List<object>();
            CollectPairs(dv, pairs, 0);
            var seen = new HashSet<long>();
            int n = 0;
            foreach (var p in pairs)
            {
                var rc = (List<object>)p;
                int r = (int)Math.Round((double)rc[0]), c = (int)Math.Round((double)rc[1]);
                long key = (long)r * 100 + c;
                if (!seen.Add(key)) continue;
                var go = new GameObject("deploy_" + r + "_" + c);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(c, r, 0.15f);
                go.transform.localScale = new Vector3(0.82f, 0.82f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = White;
                sr.color = new Color(0.30f, 0.52f, 0.85f, 0.18f);
                sr.sortingOrder = 2;
                n++;
            }
            return n;
        }

        static void CollectPairs(object node, List<object> outp, int depth)
        {
            if (node == null || depth > 6) return;
            if (node is List<object> l)
            {
                if (l.Count >= 2 && l[0] is double && l[1] is double) { outp.Add(l); return; }
                foreach (var x in l) CollectPairs(x, outp, depth + 1);
            }
            else if (node is Dictionary<string, object> d)
                foreach (var kv in d) CollectPairs(kv.Value, outp, depth + 1);
        }

        /// <summary>相机：正交，正好框住棋盘。</summary>
        public static Camera EnsureCamera(int width, int height)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("PortCamera");
                cam = go.AddComponent<Camera>();
                go.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.orthographicSize = height / 2f + 1f;
            cam.transform.position = new Vector3(width / 2f - 0.5f, (height - 1) / 2f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
            return cam;
        }
    }
}
