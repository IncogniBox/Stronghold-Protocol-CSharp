// Stronghold.Sim / Render/FxKinds.cs
//
// 逐行移植自原工程 public/js/render/fx/kinds.js：sim 的 fx kind → 表现原型（a）/颜色（c）/默认（半径 r、时长 dur、贴图、烟色）。
// 覆盖 server/sim 会发出的所有 kind；未知 kind 先按关键字猜，再退回通用火花（FxSpec）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class FxKinds
    {
        static Dictionary<string, object> K(string a, double c,
            double? dur = null, double? r = null, bool pt = false, bool heavy = false,
            double? smoke = null, double? alpha = null)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = a, ["c"] = c };
            if (dur.HasValue) d["dur"] = dur.Value;
            if (r.HasValue) d["r"] = r.Value;
            if (pt) d["pt"] = true;
            if (heavy) d["heavy"] = true;
            if (smoke.HasValue) d["smoke"] = smoke.Value;
            if (alpha.HasValue) d["alpha"] = alpha.Value;
            return d;
        }

        /// <summary>kind → { a, c, dur?, r?, tex?, smoke?, alpha?, pt?, heavy? }。</summary>
        public static readonly Dictionary<string, Dictionary<string, object>> FX_KINDS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["blast"] = K("blast", 0xffb35c),
            ["aoe"] = K("blast", 0xffb35c), ["explode"] = K("blast", 0xff7a33), ["explosion"] = K("blast", 0xff7a33),
            ["bombard"] = K("blast", 0xffa04a, r: 1.5, pt: true, heavy: true),
            ["bombardShell"] = K("shell", 0xff5a3a, r: 1.5, pt: true),
            ["airstrike"] = K("blast", 0xff8a3d, r: 1.5, heavy: true), ["splash"] = K("blast", 0xffc27a),
            ["scorchBurst"] = K("blast", 0xff6a2a), ["champagneBomb"] = K("blast", 0xffd27a),
            ["shockBlast"] = K("blast", 0x9fd4ff, smoke: 0x1c2630),
            ["frostNova"] = K("blast", 0x9fe6ff, smoke: 0x1c2630), ["sunBurst"] = K("blast", 0xffe28a),
            ["meltdown"] = K("blast", 0xff5a2a, r: 1.5, heavy: true),
            ["iceSpike"] = K("blast", 0xbfeeff, smoke: 0x1c2630),
            ["rockfall"] = K("blast", 0xc8a878, smoke: 0x4a3f33), ["rockslide"] = K("blast", 0xc8a878, smoke: 0x4a3f33),
            ["finale"] = K("blast", 0xffd45a, r: 1.5),
            ["swordStorm"] = K("blast", 0xdfe8ff), ["swordRain"] = K("blast", 0xdfe8ff), ["liberate"] = K("blast", 0xffffff),
            ["chen3Wave"] = K("qi", 0xdfe8ff, pt: true),
            ["quadShot"] = K("volley", 0xfff2d0), ["featherArrow"] = K("counter", 0xfff2d0),
            ["burst"] = K("element", 0xd0a0ff),
            ["zone"] = K("zone", 0xffb35c, dur: 3), ["healField"] = K("zone", 0x62f08a, dur: 4),
            ["firewall"] = K("wall", 0xff6a2a, dur: 4),
            ["firewallBlock"] = K("counter", 0xff6a2a), ["tide"] = K("zone", 0x5fe0ff, dur: 3, r: 2),
            ["storm"] = K("zone", 0xd8c8a0, dur: 3),
            ["tornado"] = K("zone", 0xd8e8ff, dur: 3), ["snow"] = K("zone", 0xe8f6ff, dur: 3),
            ["telegraph"] = K("telegraph", 0xff3b30, dur: 1.2),
            ["coldWind"] = K("chill", 0x9fd4ff),
            ["heal"] = K("heal", 0x62f08a), ["healAoe"] = K("healAoe", 0x62f08a, r: 1.5), ["bandage"] = K("heal", 0x62f08a),
            ["blessing"] = K("healAoe", 0xfff0a8),
            ["cleanse"] = K("healAoe", 0xdfffff, r: 0.9), ["revive"] = K("summon", 0xfff0a8), ["reborn"] = K("summon", 0xffd45a),
            ["hpShare"] = K("heal", 0xff9aa6),
            ["spGift"] = K("sp", 0x6fd3ff), ["spGain"] = K("sp", 0x6fd3ff), ["reload"] = K("sp", 0xffe066),
            ["shield"] = K("shield", 0xdfe8ff), ["catShield"] = K("shield", 0xffe0a8), ["saltWard"] = K("shield", 0xbfeeff),
            ["shell"] = K("shield", 0xc8b890),
            ["vest"] = K("shield", 0xdfe8ff), ["sleepGuard"] = K("shield", 0xa8b6ff), ["truesilver"] = K("shield", 0xfff3b8),
            ["shieldBreak"] = K("shatter", 0xdfe8ff),
            ["summon"] = K("summon", 0x9ff0dc), ["drones"] = K("summon", 0x8fe6ff), ["drone"] = K("summon", 0x8fe6ff),
            ["sentry"] = K("summon", 0x9ff0dc),
            ["turretOnline"] = K("summon", 0xff8a6a), ["yanyouSummon"] = K("summon", 0xffb347), ["device"] = K("summon", 0xc0c8cc),
            ["appear"] = K("summon", 0xb36bff), ["copy"] = K("summon", 0xd8b0ff), ["manifoldCopy"] = K("summon", 0xd8b0ff),
            ["split"] = K("summon", 0xff9a6a),
            ["disappear"] = K("vanish", 0xb36bff), ["stealth"] = K("vanish", 0x8fa0b0), ["camouflage"] = K("vanish", 0x8fb08f),
            ["phase"] = K("vanish", 0xb36bff),
            ["substitute"] = K("vanish", 0xd8b0ff), ["swap"] = K("blink", 0xd8b0ff), ["blink"] = K("blink", 0xb36bff),
            ["teleport"] = K("blink", 0xb36bff),
            ["dollEnd"] = K("none", 0xd8b0ff),
            ["ulpiaReturn"] = K("blink", 0x9ff0dc), ["manifoldSplit"] = K("blink", 0xd8b0ff),
            ["pull"] = K("move", 0x9fd4ff), ["push"] = K("move", 0xffd9a0), ["displace"] = K("move", 0xd0c0a0),
            ["lure"] = K("move", 0xffb3ec),
            ["charge"] = K("move", 0xff9c33), ["dash"] = K("move", 0xffd9a0), ["slippery"] = K("move", 0x9fe6ff),
            ["sonic"] = K("wave", 0xc9a2ff, r: 1.5), ["pulse"] = K("wave", 0x9ff0dc), ["sermon"] = K("wave", 0xffe28a, r: 1.5),
            ["ripple"] = K("wave", 0x5fe0ff),
            ["tornadoPulse"] = K("wave", 0xd8e8ff), ["wake"] = K("wave", 0x5fe0ff), ["wolfShadow"] = K("wave", 0x8fa0b0),
            ["wolfShadowLost"] = K("vanish", 0x8fa0b0),
            ["redistribute"] = K("wave", 0x62f08a), ["dilemma"] = K("wave", 0xc9a2ff),
            ["heatwave"] = K("lanes", 0xff6a2a, r: 1.5, pt: true),
            ["domain"] = K("domain", 0x8a5cd0),
            ["taunt"] = K("mark", 0xff9c33), ["palsy"] = K("mark", 0xc77dff), ["emergency"] = K("mark", 0xff5a4a),
            ["fear"] = K("mark", 0x9b7bff),
            ["lock"] = K("reticle", 0xff5a4a), ["droneLock"] = K("reticle", 0x8fe6ff), ["wanted"] = K("reticle", 0xffc600),
            ["expose"] = K("reticle", 0xff7b8a),
            ["reveal"] = K("reticle", 0x9fd4ff), ["anchor"] = K("reticle", 0x9fd4ff),
            ["buff"] = K("buff", 0xffd45a), ["overload"] = K("buff", 0xff7a33), ["overclock"] = K("buff", 0xff9c33),
            ["talent"] = K("buff", 0xffd45a),
            ["knack"] = K("buff", 0xffd45a), ["bloodBattle"] = K("buff", 0xff4b3e), ["sword"] = K("buff", 0xdfe8ff),
            ["equip"] = K("buff", 0x4ed8af),
            ["garrisonGrant"] = K("buff", 0x4ed8af), ["extraAttack"] = K("buff", 0xffe066), ["soul"] = K("buff", 0xb36bff),
            ["jungleSoul"] = K("buff", 0x7fd37a),
            ["candle"] = K("buff", 0xffb347), ["mote"] = K("buff", 0xfff0a8), ["ember"] = K("buff", 0xff7a33),
            ["ignite"] = K("buff", 0xff6a2a),
            ["flame"] = K("buff", 0xff6a2a), ["grow"] = K("buff", 0x7fd37a), ["weightlessBuff"] = K("buff", 0xcfe0ff),
            ["yanyouFlame"] = K("flame", 0xff8a3d, r: 1),
            ["takeoff"] = K("lift", 0xcfe0ff), ["levitate"] = K("lift", 0xcfe0ff), ["weightless"] = K("lift", 0xcfe0ff),
            ["sleep"] = K("sleep", 0xa8b6ff), ["crit"] = K("crit", 0xffe066),
            ["dodge"] = K("dodge", 0xffffff), ["riposte"] = K("counter", 0xffd9a0), ["counter"] = K("counter", 0xffd9a0),
            ["block"] = K("counter", 0xdfe8ff),
            ["thorns"] = K("counter", 0xff9aa6), ["downed"] = K("down", 0xbfeee2), ["stone"] = K("down", 0xc0b8a8, smoke: 0x5a5448),
            ["dp"] = K("dp", 0x9fd4ff), ["coin"] = K("coin", 0xffc600), ["steal"] = K("coin", 0xffc600),
            ["crateBreak"] = K("crate", 0xc89a5a),
            ["lpLoss"] = K("lp", 0xff3b30),
            ["hitCap"] = K("none", 0xffffff),
            ["bulletClear"] = K("wave", 0xd8b0ff), ["logosLexicon"] = K("mark", 0xc9a2ff), ["logosExecute"] = K("strike", 0xb07dff),
            ["mantraArc"] = K("bolt", 0xc77dff), ["mantraGrant"] = K("mark", 0xc77dff), ["mantraGate"] = K("reticle", 0xc77dff),
            ["veenBounce"] = K("counter", 0xffd27a), ["veenVolley"] = K("volley", 0xffd27a),
            ["harpoon"] = K("beam", 0xd0c0a0), ["arrowRain"] = K("volley", 0xfff2d0), ["mark"] = K("reticle", 0xff7b8a),
            ["bounce"] = K("counter", 0xffd9a0), ["dying"] = K("mark", 0xff5a4a),
            ["beam"] = K("beam", 0xff7a5a), ["link"] = K("beam", 0x9ff0dc), ["lightning"] = K("bolt", 0xc9a2ff),
            ["tentacle"] = K("beam", 0x5fe0ff),
            ["note"] = K("note", 0xff5a9e),
            // 颂乐人偶 盟约的 Fever（对齐 Web 端 js/render/fx/kinds.js）：品红团队光环，20 s
            ["fever"] = K("buff", 0xff5fa2, dur: 20),
            ["sandChains"] = K("beam", 0xd8c8a0), ["sandChainsCharged"] = K("beam", 0xffd45a),
            ["strike"] = K("strike", 0xffe6a8), ["volley"] = K("volley", 0xfff2d0), ["column"] = K("pillar", 0x9ff0dc),
            ["obelisk"] = K("pillar", 0xc9a2ff),
            ["duskDragon"] = K("blast", 0x9dff6a, r: 1.5), ["shadowWeave"] = K("vanish", 0x8f7bff),
            ["reweave"] = K("summon", 0x8f7bff),
            ["slash"] = K("counter", 0xfff0d0), ["devour"] = K("vanish", 0xff4b3e), ["undying"] = K("shield", 0xffd45a),
            ["summonBurst"] = K("blast", 0xe8c878, smoke: 0x4a3f33),
            ["summonStun"] = K("blast", 0xcfe0ff, smoke: 0x2a2e36),
            ["radiantSword"] = K("pillar", 0xffe8a0), ["paperDoll"] = K("blast", 0xc9a2ff, smoke: 0x2c2436),
            ["bondMilestone"] = K("buff", 0xffc600), ["bondProc"] = K("buff", 0x4ed8af), ["bondShare"] = K("wave", 0x4ed8af),
            ["garrison"] = K("buff", 0x4ed8af), ["layer"] = K("buff", 0xffe066), ["sp"] = K("sp", 0x6fd3ff),
            // 0.4.1 新增：盐炮 / 炮台 / 规程皮肤标记 / 官方命中 / 百炼嘉维尔流血等
            ["saltCannonShot"] = K("shell", 0xe5ded1, r: 1.5, pt: true),
            ["saltCannonHit"] = K("explode", 0xff9c33, r: 1.5),
            ["cannonOnline"] = K("summon", 0xff8a6a),
            ["turdusCamou"] = None(),
            ["turdusHot"] = None(),
            ["zebraCamou"] = None(),
            ["varkisShield"] = None(),
            ["varkisShieldEnd"] = None(),
            ["fxHit"] = K("none", 0xffffff),
            ["mantraHop"] = None(),
            ["skadiWard"] = None(),
            ["lfkghtHit"] = None(),
            ["achuntHit"] = None(),
            ["gvialBleed"] = None(),
            ["philaeRage"] = None(),
            ["philaeRageLoop"] = None(),
            ["amiyaHeal"] = None(),
            ["aphrisPath"] = None(),
            ["aphrisHit"] = None(),
            ["asclnDread"] = None(),
            ["asclnDreadEnd"] = None(),
        };

        /// <summary>`{ a: 'none' }`：不画任何东西（只有官方特效层会画）。</summary>
        static Dictionary<string, object> None()
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = "none" };

        /// <summary>后加 kind 的关键字猜测（按顺序），最后退回通用火花。</summary>
        static readonly (Regex re, string archetype)[] FX_GUESS =
        {
            (new Regex("heal|cure|mend|regen", RegexOptions.IgnoreCase), "heal"),
            (new Regex("shield|ward|barrier|guard", RegexOptions.IgnoreCase), "shield"),
            (new Regex("summon|spawn|call|deploy", RegexOptions.IgnoreCase), "summon"),
            (new Regex("blast|bomb|explo|burst|boom|nova|strike", RegexOptions.IgnoreCase), "blast"),
            (new Regex("zone|field|area|wall|mist|fog|pool", RegexOptions.IgnoreCase), "zone"),
            (new Regex("buff|boost|power|rage|charge|up$", RegexOptions.IgnoreCase), "buff"),
            (new Regex("mark|lock|target|wanted|expose", RegexOptions.IgnoreCase), "reticle"),
            (new Regex("teleport|blink|warp|swap", RegexOptions.IgnoreCase), "blink"),
            (new Regex("stealth|hide|vanish|cloak", RegexOptions.IgnoreCase), "vanish"),
            (new Regex("pull|push|knock|dash|leap", RegexOptions.IgnoreCase), "move"),
            (new Regex("pulse|wave|ring|sonic", RegexOptions.IgnoreCase), "wave"),
        };

        static readonly string[] GUESS_TARGET =
        {
            "heal", "shield", "summon", "aoe", "zone", "buff", "lock", "blink", "disappear", "displace", "pulse",
        };

        /// <summary>0.4 固定静默的 phase（`SILENT_PHASES`；不再有包增量 installSilentPhases）。</summary>
        static readonly HashSet<string> SILENT_PHASES = new HashSet<string>(StringComparer.Ordinal) { "bombed", "warning" };

        public static bool SilentPhase(string kind)
            => kind != null && SILENT_PHASES.Contains(kind);

        /// <summary>fx kind 的表现 spec（extra.kind / extra.element 可能挑更好的颜色）。</summary>
        public static Dictionary<string, object> FxSpec(string kind, Dictionary<string, object> extra = null)
        {
            string k = kind ?? "";
            if (k == "phase" && extra != null && SilentPhase(extra.TryGetValue("kind", out var ek) ? ek as string : null))
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = "none", ["c"] = (double)0xffffff };

            Dictionary<string, object> spec;
            if (!FX_KINDS.TryGetValue(k, out spec))
            {
                spec = null;
                for (int i = 0; i < FX_GUESS.Length; i++)
                    if (FX_GUESS[i].re.IsMatch(k)) { spec = Copy(FX_KINDS[GUESS_TARGET[i]]); break; }
                if (spec == null) spec = new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = "generic", ["c"] = (double)0xfff2d0 };
            }
            else spec = Copy(spec);

            string el = extra != null && extra.TryGetValue("element", out var elv) ? elv as string : null;
            if (el != null && (Str(spec, "a") == "blast" || Str(spec, "a") == "zone" || Str(spec, "a") == "element"))
            {
                double? c = el == "burn" ? 0xff7a33 : el == "neural" ? 0xff5ad0
                    : (el == "necrosis" || el == "apoptosis") ? 0x9dff6a : el == "erosion" ? 0x6fe0ff : (double?)null;
                if (c.HasValue) spec["c"] = c.Value;
            }
            string dmgType = extra != null && extra.TryGetValue("dmgType", out var dtv) ? dtv as string : null;
            string extraKind = extra != null && extra.TryGetValue("kind", out var ekv) ? ekv as string : null;
            bool arts = dmgType == "arts" || Regex.IsMatch(extraKind ?? "", "arts|magic", RegexOptions.IgnoreCase);
            if (arts && Str(spec, "a") == "blast") spec["c"] = (double)0xc77dff;
            return spec;
        }

        static Dictionary<string, object> Copy(Dictionary<string, object> d)
            => d == null ? null : new Dictionary<string, object>(d, StringComparer.Ordinal);

        static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v as string : null;

        /// <summary>爆炸 / 预警覆盖的格子（tiles 给 [[r,c]…] 时直接过滤；'box' 切比雪夫；其它按圆盘）。</summary>
        public static List<(int r, int c)> TilesAround(double x, double y, double r, object tiles)
        {
            var outp = new List<(int, int)>();
            if (tiles is List<object> list)
            {
                foreach (var t in list)
                    if (t is List<object> tc && tc.Count >= 2 && tc[0] is double && tc[1] is double
                        && Math.Floor((double)tc[0]) == (double)tc[0] && Math.Floor((double)tc[1]) == (double)tc[1])
                    {
                        outp.Add(((int)(double)tc[0], (int)(double)tc[1]));
                        if (outp.Count >= 80) break;
                    }
                return outp;
            }
            string mode = tiles as string;
            int cr = (int)Projection.JsRound(y), cc = (int)Projection.JsRound(x);
            int R = (int)Math.Max(0, Math.Min(6, Math.Floor(r)));
            for (int dr = -R; dr <= R; dr++)
                for (int dc = -R; dc <= R; dc++)
                    if (mode == "box" || dr * dr + dc * dc <= r * r + 0.25) outp.Add((cr + dr, cc + dc));
            return outp;
        }

        /// <summary>过 (round(y), round(x)) 的直线墙：axis 'row' = 该行，否则该列；截到场 rect（缺省 ±4 格），再夹到 19×21。</summary>
        public static List<(int r, int c)> WallTiles(double x, double y, string axis, Rect rect)
        {
            var outp = new List<(int r, int c)>();
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return outp;
            int R = (int)Projection.JsRound(y), C = (int)Projection.JsRound(x);
            if (axis == "row")
            {
                int a = rect != null ? rect.c0 : C - 4, b = rect != null ? rect.c1 : C + 4;
                for (int c = a; c <= b; c++) outp.Add((R, c));
            }
            else
            {
                int a = rect != null ? rect.r0 : R - 4, b = rect != null ? rect.r1 : R + 4;
                for (int r = a; r <= b; r++) outp.Add((r, C));
            }
            outp.RemoveAll(t => t.r < 0 || t.r > 18 || t.c < 0 || t.c > 20);
            return outp;
        }
    }
}
