// Stronghold.Sim / Render/Style.cs
//
// 逐行移植自原工程 public/js/render/style.js 的纯常量表（地形高度 / 字形材质 / 调色板），
// 供 Unity 表现层画棋盘与血条使用。只搬数据与查询，不含 PIXI 逻辑。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed class GlyphStyle
    {
        public string mat;
        public string h;
    }

    /// <summary>伤害数字的位图字体样式（style.js DMG_STYLE）。</summary>
    public sealed class DmgStyle
    {
        public string font;
        public List<object> fill;
        public string stroke;
    }

    public static class Style
    {
        /// <summary>地形高度（格）：墙 / 禁行块 / 分隔墙 / 手牌台 / 射击台 / 土丘。</summary>
        public static readonly Dictionary<string, double> TILE_H = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["wall"] = 0.42,
            ["forbid"] = 0.3,
            ["sep"] = 0.55,
            ["bench"] = 0.16,
            ["platform"] = 0.465,
            ["mound"] = 0.26,
        };

        /// <summary>字形 → 材质 + 高度类（stages.json legend，DATA.md §12）。</summary>
        public static readonly Dictionary<string, GlyphStyle> GLYPH = new Dictionary<string, GlyphStyle>(StringComparer.Ordinal)
        {
            ["#"] = new GlyphStyle { mat = "forbid", h = "forbid" },
            ["X"] = new GlyphStyle { mat = "sep", h = "sep" },
            ["r"] = new GlyphStyle { mat = "road", h = null },
            ["R"] = new GlyphStyle { mat = "roadN", h = null },
            ["f"] = new GlyphStyle { mat = "floor", h = null },
            ["p"] = new GlyphStyle { mat = "preview", h = null },
            ["h"] = new GlyphStyle { mat = "wall", h = "wall" },
            ["b"] = new GlyphStyle { mat = "fence", h = null },
            ["a"] = new GlyphStyle { mat = "hand", h = "bench" },
            ["A"] = new GlyphStyle { mat = "temp", h = "bench" },
            ["S"] = new GlyphStyle { mat = "start", h = null },
            ["E"] = new GlyphStyle { mat = "end", h = null },
            ["I"] = new GlyphStyle { mat = "telin", h = null },
            ["O"] = new GlyphStyle { mat = "telout", h = null },
            ["m"] = new GlyphStyle { mat = "mire", h = null },
            ["g"] = new GlyphStyle { mat = "smog", h = null },
            ["d"] = new GlyphStyle { mat = "deepsea", h = null },
            ["i"] = new GlyphStyle { mat = "infection", h = null },
            ["w"] = new GlyphStyle { mat = "duelGrass", h = null },
        };

        /// <summary>tileKey（stage 用了 legend 外的字形）→ 字形。</summary>
        public static readonly Dictionary<string, string> TILEKEY_GLYPH = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tile_forbidden"] = "#", ["tile_road"] = "r", ["tile_floor"] = "f", ["tile_wall"] = "h",
            ["tile_fence_bound"] = "b", ["tile_fence"] = "b", ["tile_achand"] = "a", ["tile_start"] = "S",
            ["tile_end"] = "E", ["tile_telin"] = "I", ["tile_telout"] = "O", ["tile_mire"] = "m",
            ["tile_smog"] = "g", ["tile_deepsea"] = "d", ["tile_infection"] = "i",
            ["tile_grass"] = "r", ["tile_hole"] = "#", ["tile_duel_grassland"] = "w",
            // 规程 arena 之外的 void
            ["tile_acempty"] = "#",
        };

        /// <summary>[ASSUMED] 整备区单位：更小、略往前（2026-11-17）。</summary>
        public static readonly Dictionary<string, double> BENCH_UNIT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["forward"] = 0.15, ["scale"] = 0.9,
        };

        /// <summary>整备区装备图标（踏板的较长边 / 悬浮高度）。</summary>
        public static readonly Dictionary<string, double> BENCH_ITEM = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["size"] = 0.62, ["lift"] = 0.12,
        };

        /// <summary>调色板（0xRRGGBB 以 double 存放，字符串保持原样）。</summary>
        public static readonly Dictionary<string, object> COLORS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["bgTop"] = "#0b0f0e",
            ["bgMid"] = "#131a18",
            ["bgBottom"] = "#07090a",
            ["fog"] = new List<object> { 0.62, 0.68, 0.72 },
            ["mint"] = (double)0x4ed8af,
            ["mintHi"] = (double)0x59f4ca,
            ["gold"] = (double)0xffc600,
            ["gateRed"] = (double)0xff3b30,
            ["gateRedDeep"] = (double)0xd0453b,
            ["objBlue"] = (double)0x39a7ff,
            ["objBlueDeep"] = (double)0x2d7fd6,
            ["legal"] = (double)0x3ce08c,
            ["illegal"] = (double)0xff4040,
            ["range"] = (double)0xff9c33,
            ["rangeStand"] = (double)0x4ed8af,
            ["hpAlly"] = (double)0x5fe07a,
            ["hpAllyLow"] = (double)0xe8c547,
            ["hpEnemy"] = (double)0xff4b3e,
            ["hpBoss"] = (double)0xff2d55,
            ["hpGhost"] = (double)0xfff0c8,
            ["hpBack"] = (double)0x0c0f0e,
            ["hpNeg"] = (double)0xff4b3e,
            ["sp"] = (double)0x6fd3ff,
            ["spReady"] = (double)0xffe066,
            ["spActive"] = (double)0xffb347,
            ["fever"] = (double)0xff5a9e, // 颂乐人偶 Fever 的玫红技能条
            ["ammo"] = (double)0xffd04a,
            ["wolf"] = (double)0xe8f0ff,
            ["energy"] = (double)0xb07dff,
            ["shield"] = (double)0xdfe8ff,
        };

        /// <summary>棋手品质色（theme.css --tier-1…6）。</summary>
        public static readonly double[] TIER_COLORS = { 0x9aa5a0, 0x9aa5a0, 0x7fd37a, 0x52b6ff, 0xb98cff, 0xffc600, 0xff6b3d };

        /// <summary>敌人框色。</summary>
        public static readonly Dictionary<string, double> ENEMY_FRAME = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["normal"] = 0xc84a3c, ["elite"] = 0xff7a33, ["boss"] = 0xff2d55,
        };

        /// <summary>命中染色（物理 / 法术 / 真实 / 治疗 / 元素）。</summary>
        public static readonly Dictionary<string, double> HIT_TINT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["phys"] = 0xffd9a0, ["arts"] = 0xc77dff, ["true"] = 0xffffff, ["heal"] = 0x62f08a, ["elem"] = 0xff7b3a,
        };

        /// <summary>
        /// 投射物表现（按 b.ev 'atk' 的 projKind）：look 画法 / speed 格每秒 / 尺寸（格）/ 颜色 / 命中爆点。
        /// speed 是 sim PROJECTILE_SPEEDS 的备份（boomerang 的 back = BOOMERANG_RETURN_SPEED）；
        /// 浏览器优先用 /sim/constants.js 的真值，Node 与未加载时用这张表。
        /// </summary>
        public static readonly Dictionary<string, Dictionary<string, object>> PROJ =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["arrow"] = P("tracer", 14, 0xfff6dc, 0xffc45a, len: 1.05, width: 0.2, head: 0.36, muzzle: 0xffd27a, hit: "spark"),
            ["note"] = P("note", 12, 0xffffff, 0xff5a9e, len: 0.7, width: 0.35, head: 0.5, trail: 0xff8ab8, hit: "spark"),
            ["bolt"] = P("orb", 11, 0xf4e2ff, 0xb36bff, len: 0.6, width: 0.34, head: 0.52, trail: 0xa35cff, muzzle: 0xc77dff, hit: "arts"),
            ["orb"] = P("orb", 10, 0xeafff0, 0x3fe07a, len: 0.55, width: 0.3, head: 0.48, trail: 0x62f08a, muzzle: 0x62f08a, hit: "heal"),
            ["bomb"] = P("shell", 8, 0xffeed0, 0xff8a3d, len: 0.85, width: 0.3, head: 0.56, trail: 0xff9c4a, arc: 1.1, smoke: 0x2e2824, muzzle: 0xffb35c, hit: "boom"),
            ["lob"] = P("shell", 8, 0xfff4dc, 0xffb04a, len: 0.7, width: 0.26, head: 0.5, trail: 0xffc27a, arc: 1.4, smoke: 0x3a322c, muzzle: 0xffc27a, hit: "splash"),
            ["drone"] = P("dart", 16, 0xe4fbff, 0x57c9ff, len: 0.7, width: 0.16, head: 0.3, trail: 0x57c9ff, hit: "zap"),
            ["enemy"] = P("orb", 10, 0xffe2da, 0xff3b30, len: 0.55, width: 0.28, head: 0.44, trail: 0xff4a3a, muzzle: 0xff6a5a, hit: "enemy"),
            ["boomerang"] = P("boomerang", 15, 0xfff4d6, 0x9ff0dc, len: 0.4, width: 0.3, head: 0.5, trail: 0x9ff0dc, hit: "spark", back: 3.75),
            ["droneBomb"] = P("shell", 5, 0xffe2c8, 0xff5a3a, len: 0.6, width: 0.3, head: 0.5, trail: 0xff7a4a, arc: 0.35, smoke: 0x2e2824, hit: "boom", once: true),
        };

        static Dictionary<string, object> P(string look, double speed, double tint, double glow,
            double? len = null, double? width = null, double? head = null, double? trail = null,
            double? muzzle = null, string hit = null, double? arc = null, double? smoke = null,
            bool once = false, double? back = null)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["look"] = look, ["speed"] = speed, ["tint"] = tint, ["glow"] = glow,
            };
            if (len.HasValue) d["len"] = len.Value;
            if (width.HasValue) d["width"] = width.Value;
            if (head.HasValue) d["head"] = head.Value;
            if (trail.HasValue) d["trail"] = trail.Value;
            if (muzzle.HasValue) d["muzzle"] = muzzle.Value;
            if (hit != null) d["hit"] = hit;
            if (arc.HasValue) d["arc"] = arc.Value;
            if (smoke.HasValue) d["smoke"] = smoke.Value;
            if (once) d["once"] = true;
            if (back.HasValue) d["back"] = back.Value;
            return d;
        }

        /// <summary>状态键（b.ev 'status' + UF 标记）→ 图标图集键 / 颜色（render/textures.js）。</summary>
        public static readonly Dictionary<string, string> STATUS_ICON = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["stun"] = "stun", ["freeze"] = "freeze", ["cold"] = "cold", ["stealth"] = "stealth", ["shield"] = "shield",
            ["fragile"] = "fragile", ["artsFragile"] = "fragile", ["physFragile"] = "fragile", ["elemFragile"] = "fragile",
            ["sleep"] = "sleep", ["invulnerable"] = "invuln", ["silence"] = "silence", ["slow"] = "slow",
            ["sluggish"] = "slow", ["bind"] = "bind", ["groundbind"] = "bind", ["fear"] = "fear", ["tremble"] = "fear",
            ["weaken"] = "weaken", ["levitate"] = "levitate", ["taunt"] = "taunt", ["defDown"] = "weaken",
            ["resDown"] = "weaken", ["aspdDown"] = "slow", ["disarm"] = "silence", ["burn"] = "burn",
            ["burnBurst"] = "burn", ["neural"] = "neural", ["neuralBurst"] = "neural", ["necrosis"] = "necrosis",
            ["apoptosis"] = "necrosis", ["substitute"] = "doll", ["healFree"] = "healFree", ["refraction"] = "refraction",
        };

        /// <summary>命名空间 / 内容状态的图标关键字兜底（按顺序）。</summary>
        static readonly (Regex re, string icon)[] STATUS_GUESS =
        {
            (new Regex("frost|chill|cold", RegexOptions.IgnoreCase), "cold"),
            (new Regex("freez", RegexOptions.IgnoreCase), "freeze"),
            (new Regex("scorch|burn|ignit|flame", RegexOptions.IgnoreCase), "burn"),
            (new Regex("stun|daze", RegexOptions.IgnoreCase), "stun"),
            (new Regex("sleep|slumber", RegexOptions.IgnoreCase), "sleep"),
            (new Regex("silenc", RegexOptions.IgnoreCase), "silence"),
            (new Regex("slow|slugg|bind|root|snare", RegexOptions.IgnoreCase), "slow"),
            (new Regex("fear|trembl", RegexOptions.IgnoreCase), "fear"),
            (new Regex("fragil|shred|expos|wanted|vulner|mark", RegexOptions.IgnoreCase), "fragile"),
            (new Regex("weak|down$", RegexOptions.IgnoreCase), "weaken"),
            (new Regex("shield|resist|guard|ward|barrier", RegexOptions.IgnoreCase), "shield"),
            (new Regex("invul|immun", RegexOptions.IgnoreCase), "invuln"),
            (new Regex("stealth|camou|invis", RegexOptions.IgnoreCase), "stealth"),
            (new Regex("levit|float", RegexOptions.IgnoreCase), "levitate"),
            (new Regex("taunt", RegexOptions.IgnoreCase), "taunt"),
            (new Regex("neural", RegexOptions.IgnoreCase), "neural"),
            (new Regex("necro|apopt|erosion", RegexOptions.IgnoreCase), "necrosis"),
        };

        /// <summary>
        /// 折射图标在被沉默时不画（RES 加成已关，状态不能看起来还生效）；其它图标照画。
        /// </summary>
        public static bool StatusIconSuppressed(string key, ICollection<string> statuses)
        {
            if (key != "ab:refraction" && key != "refraction") return false;
            if (statuses == null) return false;
            return statuses.Contains("silence");
        }

        /// <summary>状态键 → 图标键；没有图标返回 null。</summary>
        public static string StatusIconKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (STATUS_ICON.TryGetValue(key, out var direct)) return direct;
            string tail = key.IndexOf(':') >= 0 ? key.Substring(key.LastIndexOf(':') + 1) : key;
            if (STATUS_ICON.TryGetValue(tail, out var hit)) return hit;
            foreach (var (re, icon) in STATUS_GUESS)
                if (re.IsMatch(tail)) return icon;
            return null;
        }

        /// <summary>伤害数字位图字体样式（按伤害类型）。</summary>
        public static readonly Dictionary<string, DmgStyle> DMG_STYLE = new Dictionary<string, DmgStyle>(StringComparer.Ordinal)
        {
            ["phys"] = new DmgStyle { font = "sp-dmg-phys", fill = new List<object> { "#fffbe8", "#ffb35c" }, stroke = "#3b1400" },
            ["arts"] = new DmgStyle { font = "sp-dmg-arts", fill = new List<object> { "#fbe8ff", "#c77dff" }, stroke = "#2a0b45" },
            ["true"] = new DmgStyle { font = "sp-dmg-true", fill = new List<object> { "#ffffff", "#e8e8e8" }, stroke = "#2a2a2a" },
            ["heal"] = new DmgStyle { font = "sp-dmg-heal", fill = new List<object> { "#eafff0", "#62f08a" }, stroke = "#07361a" },
            ["elem"] = new DmgStyle { font = "sp-dmg-elem", fill = new List<object> { "#fff4e0", "#ff7b3a" }, stroke = "#3a1000" },
            ["crit"] = new DmgStyle { font = "sp-dmg-crit", fill = new List<object> { "#ffd0d0", "#ff2a2a" }, stroke = "#4a0000" },
            ["cost"] = new DmgStyle { font = "sp-dmg-cost", fill = new List<object> { "#ffffff", "#ffffff" }, stroke = "#333333" },
            ["costLoss"] = new DmgStyle { font = "sp-dmg-cost-loss", fill = new List<object> { "#ff4545", "#ff4545" }, stroke = "#401010" },
            ["sp"] = new DmgStyle { font = "sp-dmg-sp", fill = new List<object> { "#6fd3e2", "#6fd3e2" }, stroke = "#173238" },
            ["miss"] = new DmgStyle { font = "sp-dmg-miss", fill = new List<object> { "#ffe0a8", "#ff9000" }, stroke = "#4a2400" },
        };

        /// <summary>b.ev 的 dmg type → 样式键。</summary>
        public static string DmgStyleKey(string type)
        {
            if (type == "phys" || type == "arts" || type == "true" || type == "heal") return type;
            if (type == "burn" || type == "neural" || type == "necrosis" || type == "apoptosis" || type == "erosion" || type == "element")
                return "elem";
            return "phys";
        }

        /// <summary>活性源石调色板（3D 着色器的线性色 + 2D 每格叠加的脉冲色）。</summary>
        public static readonly Dictionary<string, object> ORIGINIUM = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["base"] = new List<object> { 0.16, 0.05, 0.05 },
            ["crust"] = new List<object> { 0.3, 0.1, 0.07 },
            ["vein"] = new List<object> { 1.0, 0.46, 0.18 },
            ["spec"] = new List<object> { 1.0, 0.78, 0.52 },
            ["glow"] = (double)0xff6a3d,
        };

        /// <summary>线性色通道 → canvas 存的 0–255 sRGB 值（与着色器 colorspace_fragment 一致）。</summary>
        public static double LinearToSrgb255(double v)
        {
            double k = v;
            double s = k <= 0.0031308 ? k * 12.92 : 1.055 * Math.Pow(Math.Max(0, k), 1.0 / 2.4) - 0.055;
            return Math.Max(0, Math.Min(255, Math.Floor(s * 255 + 0.5)));
        }

        /// <summary>线性 rgb → canvas 用的 #rrggbb。</summary>
        public static string LinearToHex(IReadOnlyList<object> rgb)
        {
            var sb = new System.Text.StringBuilder("#");
            foreach (var v in rgb)
                sb.Append(((int)LinearToSrgb255(Convert.ToDouble(v))).ToString("x2"));
            return sb.ToString();
        }

        /// <summary>单位表现尺寸（格）。</summary>
        public static readonly Dictionary<string, double> UNIT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["modelScale"] = 1.0 / 320.0,
            ["diamond"] = 0.78,
            ["headroom"] = 1.18,
            ["barWidth"] = 0.64,
            ["bossBarWidth"] = 2.2,
        };

        /// <summary>地形高度类 → 高度（格）；未知/无高度返回 0。</summary>
        public static double HeightOf(string heightClass)
            => heightClass != null && TILE_H.TryGetValue(heightClass, out var h) ? h : 0;

        /// <summary>字形 → 高度（格）。</summary>
        public static double GlyphHeight(string glyph)
        {
            if (glyph != null && GLYPH.TryGetValue(glyph, out var g)) return HeightOf(g.h);
            return 0;
        }
    }
}
