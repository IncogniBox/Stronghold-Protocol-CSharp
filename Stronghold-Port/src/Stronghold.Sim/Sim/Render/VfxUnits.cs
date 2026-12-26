// Stronghold.Sim / Sim/Render/VfxUnits.cs
//
// 逐行移植自 public/js/render/units.js 的纯逻辑切片：部署朝向、敌方模型缩放、死亡剪辑时长、
// 头顶高度、可播放剪辑表、替身盒、地面层级/高度、单位深度键，以及第一方 FORMS 形态表。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class VfxUnits
    {
        // ---- 常量 ----------------------------------------------------------------------------------------------------

        public static readonly string[] DIRS = { "UP", "RIGHT", "DOWN", "LEFT" };

        public static readonly Dictionary<string, double[]> DIR_STEP = new Dictionary<string, double[]>(StringComparer.Ordinal)
        {
            ["UP"] = new double[] { 0, 1 }, ["RIGHT"] = new double[] { 1, 0 },
            ["DOWN"] = new double[] { 0, -1 }, ["LEFT"] = new double[] { -1, 0 },
        };

        public static readonly double[] SPINE_RETRY_MS = { 2000, 6000, 15000, 30000 };
        public const double SPINE_STUCK_MS = 5000;
        public const double START_CLIP_FALLBACK = 1;
        public const double FLY_HOVER = 1.3;
        public const double DISPLACE_SLIDE = 0.14;
        public const double SLIDE_FRICTION = 1;
        public const double DIE_CLIP_MAX = 8;

        public static readonly Dictionary<string, double> DOWN_STATE = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["COUNTING"] = 0, ["WAIT_DP"] = 1, ["WAIT_TILE"] = 2,
        };

        public static readonly Dictionary<string, object> DOWN_LOOK = D(
            "tint", (double)0xb4b4b4, "alpha", 0.92,
            "ring", D("0", (double)0x4ed8af, "1", (double)0xffc600, "2", (double)0xff4b3e),
            "size", 0.42, "height", 1.02);

        public static readonly Dictionary<string, double> ALIAS_TINT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["enemy_1305_mhslim"] = 0xffc48a, ["enemy_1305_mhslim_2"] = 0xff9070,
        };

        public static readonly Dictionary<string, double> EL_BAR = D2(
            "icon", 0.15, "min", 8, "max", 15, "enemy", 0.8, "gap", 1, "pulse", 0.45, "pulseHz", 1.5);

        public const double HEAD_TOP_K = 0.92;
        public const double HEAD_TILES_CAP = 2.2;
        public const double HEAD_TILES_CAP_BOSS = 3.2;

        public static readonly Dictionary<string, double> AMMO_BAR = D2("height", 0.85, "minCell", 2);
        public static readonly Dictionary<string, double> WOLF_PIPS = D2("size", 0.1, "min", 5, "max", 9, "gap", 2, "pad", 1.5, "dim", 0.25);

        public static readonly Dictionary<string, string> STEALTH_FORMS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["enemy_9008_acbunn"] = "revealed",
        };

        public static readonly Dictionary<string, double> IMP_BOX = D2("steady", 5, "transient", 2, "pad", 0.03, "padMin", 8);
        public const bool ENEMY_MODEL_FACES_LEFT = false;

        const double RAISED_Z = 0.12;

        // ---- 纯函数 --------------------------------------------------------------------------------------------------

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static Dictionary<string, double> D2(params object[] kv)
        {
            var d = new Dictionary<string, double>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = Convert.ToDouble(kv[i + 1], CultureInfo.InvariantCulture);
            return d;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static double Num(object v)
        {
            if (v == null) return double.NaN;
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s) return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            return double.NaN;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        static double JsRound(double x)
        {
            var r = Math.Floor(x + 0.5);
            return r == 0 && x < 0 ? -0.0 : r;
        }

        /// <summary>UnitInfo / piece 的部署方向（dir，否则旧 facing 符号）。</summary>
        public static string UnitDir(Dictionary<string, object> info)
        {
            var d = Get(info, "dir") is string ds ? ds.ToUpperInvariant() : null;
            if (d != null && Array.IndexOf(DIRS, d) >= 0) return d;
            return Num(Get(info, "facing")) == -1 ? "LEFT" : "RIGHT";
        }

        /// <summary>敌方模型的官方尺寸系数（enemies.json modelScale）。</summary>
        public static double EnemyModelScale(Dictionary<string, object> rec)
        {
            double k = Num(Get(rec, "modelScale"));
            return Finite(k) && k > 0.05 && k < 20 ? k : 1;
        }

        /// <summary>敌方模型的纵向拉伸（enemies.json modelScaleY）。</summary>
        public static double EnemyModelScaleY(Dictionary<string, object> rec)
        {
            double k = Num(Get(rec, "modelScaleY"));
            return Finite(k) && k > 0.2 && k < 5 ? k : 1;
        }

        /// <summary>死亡剪辑时长（anims.die，否则 'Die'），没有则 0。</summary>
        public static double DieClipDur(Dictionary<string, object> entry)
        {
            var durs = Get(entry, "animations") as Dictionary<string, object>;
            if (durs == null) return 0;
            var anims = Get(entry, "anims") as Dictionary<string, object>;
            object nameRaw = Get(anims, "die");
            string name = nameRaw is string ns && ns.Length > 0 ? ns : "Die";
            if (!durs.TryGetValue(name, out var raw)) return 0;
            double d = Num(raw);
            return Finite(d) && d > 0 ? d : 0;
        }

        /// <summary>单位的 HP 条 / 名牌离脚多少格。</summary>
        public static double HeadTilesForUnit(Dictionary<string, object> o)
        {
            double modelK = Num(Get(o, "modelK")), modelKY = Num(Get(o, "modelKY"));
            double k = (Finite(modelK) ? modelK : 1) * (Finite(modelKY) ? modelKY : 1);
            bool isEnemy = Truthy(Get(o, "isEnemy")), isBoss = Truthy(Get(o, "isBoss")), spineShown = Truthy(Get(o, "spineShown"));
            if (!isEnemy) return Style.UNIT["headroom"];
            double cap = isBoss ? HEAD_TILES_CAP_BOSS : HEAD_TILES_CAP;
            var b = spineShown ? Get(o, "bounds") as Dictionary<string, object> : null;
            double height = Num(Get(b, "height"));
            if (b != null && Finite(height) && height > 20)
            {
                double y = Num(Get(b, "y"));
                double top = Finite(y) ? y + height : height;
                return Clamp(Math.Min(Math.Max(top, 20), 900) * Style.UNIT["modelScale"] * k * HEAD_TOP_K, 0.55, cap);
            }
            if (isBoss) return HEAD_TILES_CAP;
            if (spineShown) return Clamp(Style.UNIT["headroom"] * k, 0.55, HEAD_TILES_CAP);
            return Style.UNIT["headroom"];
        }

        /// <summary>单位能播的每个剪辑（名 → 是否一次性）。保持首次插入顺序。</summary>
        public static Dictionary<string, bool> PlayedClips(Dictionary<string, object> anims, Dictionary<string, object> forms = null)
        {
            var outp = new Dictionary<string, bool>(StringComparer.Ordinal);
            void Add(object nameRaw, bool once)
            {
                if (!(nameRaw is string name) || name.Length == 0) return;
                outp[name] = outp.TryGetValue(name, out var prev) ? prev && once : once;
            }
            void Clip(object cRaw, bool endsOnce)
            {
                var c = cRaw as Dictionary<string, object>;
                if (c == null) return;
                Add(Get(c, "loop"), false); Add(Get(c, "idle"), false);
                Add(Get(c, "begin"), endsOnce); Add(Get(c, "end"), endsOnce);
            }
            void Roles(Dictionary<string, object> r)
            {
                if (r == null) return;
                Add(Get(r, "idle"), false); Add(Get(r, "deploy"), true); Add(Get(r, "die"), false);
                Clip(Get(r, "attack"), false); Clip(Get(r, "skill"), true);
                Clip(Get(r, "move"), true); Clip(Get(r, "run"), true); Clip(Get(r, "stun"), true);
                if (Get(r, "skills") is Dictionary<string, object> skills)
                    foreach (var kv in skills) Clip(kv.Value, true);
            }
            Roles(anims);
            if (forms != null)
                foreach (var kv in forms)
                {
                    var f = kv.Value as Dictionary<string, object>;
                    if (f == null) continue;
                    Add(Get(f, "change"), true); Add(Get(f, "end"), true); Add(Get(f, "leave"), true);
                    Roles(Get(f, "roles") as Dictionary<string, object>);
                }
            return outp;
        }

        static bool RectOk(object rRaw)
        {
            if (!(rRaw is List<object> r) || r.Count != 4) return false;
            var v = new double[4];
            for (int i = 0; i < 4; i++)
            {
                v[i] = Num(r[i]);
                if (!Finite(v[i])) return false;
            }
            return v[0] <= v[2] && v[1] <= v[3];
        }

        static double[] RectOf(object rRaw)
        {
            var r = rRaw as List<object>;
            return new[] { Num(r[0]), Num(r[1]), Num(r[2]), Num(r[3]) };
        }

        static double[] Join(double[] a, double[] b)
            => new[]
            {
                Math.Min(a[0], b[0]), Math.Min(a[1], b[1]), Math.Max(a[2], b[2]), Math.Max(a[3], b[3]),
            };

        static double RectArea(double[] r)
            => Math.Max(1, r[2] - r[0]) * Math.Max(1, r[3] - r[1]);

        /// <summary>单位的替身盒（skeleton 空间）：idle 为核心，其余剪辑按面积增量纳入。</summary>
        public static Dictionary<string, object> ImpostorBox(object idle, List<object> clips = null)
        {
            clips = clips ?? new List<object>();
            static List<object> C(object cRaw) => cRaw as List<object>;
            static string NameOf(object cRaw) => C(cRaw) != null && C(cRaw).Count > 0 ? C(cRaw)[0] as string : null;
            static object RectOfClip(object cRaw) => C(cRaw) != null && C(cRaw).Count > 1 ? C(cRaw)[1] : null;
            static bool OnceOfClip(object cRaw) => C(cRaw) != null && C(cRaw).Count > 2 && Truthy(C(cRaw)[2]);

            double[] core = RectOk(idle) ? RectOf(idle) : null;
            if (core == null)
                foreach (var c in clips)
                {
                    if (OnceOfClip(c) || !RectOk(RectOfClip(c))) continue;
                    var r = RectOf(RectOfClip(c));
                    core = core == null ? r : Join(core, r);
                }
            if (core == null) return null;
            double limit = RectArea(core);
            var order = new List<(string name, double[] r, bool once, double grow)>();
            foreach (var c in clips)
            {
                var rr = RectOfClip(c);
                if (!RectOk(rr)) continue;
                var r = RectOf(rr);
                order.Add((NameOf(c), r, OnceOfClip(c), RectArea(Join(core, r))));
            }
            order.Sort((a, b) =>
            {
                int c0 = a.grow.CompareTo(b.grow);
                if (c0 != 0) return c0;
                return string.CompareOrdinal(a.name, b.name);
            });
            var box = core;
            var left = new List<(string name, double[] r, bool once, double grow)>();
            foreach (var c in order)
            {
                var u = Join(box, c.r);
                if (RectArea(u) <= (c.once ? IMP_BOX["transient"] : IMP_BOX["steady"]) * limit) box = u;
                else left.Add(c);
            }
            var over = new List<object>();
            void AddOver(string name) { if (name != null && !over.Contains(name)) over.Add(name); }
            foreach (var c in clips)
                if (RectOfClip(c) is bool b && !b) AddOver(NameOf(c));
            foreach (var c in left)
                if (c.r[0] < box[0] || c.r[1] < box[1] || c.r[2] > box[2] || c.r[3] > box[3]) AddOver(c.name);
            double pad = IMP_BOX["pad"] * Math.Max(box[2] - box[0], box[3] - box[1]) + IMP_BOX["padMin"];
            return D(
                "x0", box[0] - pad, "y0", box[1] - pad,
                "w", box[2] - box[0] + 2 * pad, "h", box[3] - box[1] + 2 * pad,
                "over", over);
        }

        /// <summary>把 obj 放到正确的表面层（block row round(y) 的容器或 fallback）。</summary>
        public interface IGroundLayerCtx
        {
            object SurfaceLayer(int row);
        }

        public interface IGroundLayerObj
        {
            object Parent { get; }
            void AddTo(object layer);
        }

        public static void PlaceOnGround(IGroundLayerCtx ctx, IGroundLayerObj obj, object fallback, double y, double z)
        {
            object layer = fallback;
            var l = z > RAISED_Z && ctx != null ? ctx.SurfaceLayer((int)JsRound(y)) ?? fallback : null;
            if (l != null) layer = l;
            if (!ReferenceEquals(obj.Parent, layer)) obj.AddTo(layer);
        }

        public interface IHeightCtx
        {
            double? HeightAt(int row, int col);
        }

        /// <summary>世界点站立高度（含抬升设备）；越界/无场地 0。</summary>
        public static double GroundZ(IHeightCtx ctx, double x, double y)
        {
            if (ctx == null) return 0;
            double? h = ctx.HeightAt((int)JsRound(y), (int)JsRound(x));
            return h.HasValue && Finite(h.Value) && h.Value > 0 ? h.Value : 0;
        }

        public interface IDepthCam
        {
            double DepthOf(double x, double y, double z);
        }

        /// <summary>单位层 zIndex：越远的行越先画，抬起的件在最上，列做 tie-break。</summary>
        public static double UnitDepthKey(IDepthCam cam, double x, double y, double lift = 0)
            => -cam.DepthOf(x, y, 0) * 100 + (lift > 0 ? 40 : 0) + x * 0.001;

        // ---- FORMS ---------------------------------------------------------------------------------------------------

        static Dictionary<string, object> Loop(string name, string via = null)
            => via != null
                ? D("begin", null, "loop", name, "end", null, "via", via)
                : D("begin", null, "loop", name, "end", null);

        static Dictionary<string, object> ClipSet(string idle, string move, string die, string attack = null)
            => D(
                "idle", idle, "deploy", idle, "die", die, "move", Loop(move),
                "attack", attack != null ? Loop(attack, "attackAny") : null,
                "skill", attack != null
                    ? D("begin", null, "loop", attack, "end", null, "via", "attack", "index", 0.0, "idle", null)
                    : null);

        static Dictionary<string, object> DollRoles(string idle, string die, string attack = null)
            => D(
                "idle", idle, "deploy", idle, "die", die,
                "attack", attack != null ? D("begin", null, "loop", attack, "end", null) : null,
                "attackDown", null, "skill", null);

        /// <summary>去掉 skill 角色的剪辑集：该形态由单位自己的技能槽剪辑（anims.skills）播放。</summary>
        static Dictionary<string, object> WithoutSkill(Dictionary<string, object> roles)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in roles) if (kv.Key != "skill") outp[kv.Key] = kv.Value;
            return outp;
        }

        static Dictionary<string, object> Form(params object[] kv) => D(kv);

        static Dictionary<string, object> Rebirth(string begin, string hold, string end, Dictionary<string, object> form2 = null)
            => D(
                "reborn", D("change", begin, "end", end, "next", "form2",
                    "roles", D("idle", hold, "deploy", hold, "move", Loop(hold), "stun", Loop(hold),
                        "attack", null, "skill", null)),
                "form2", D("change", null, "roles", form2 ?? new Dictionary<string, object>(StringComparer.Ordinal)));

        static Dictionary<string, object> Prisoner(string warn, string free)
            => D(
                "warning", D("change", null, "roles", ClipSet("Idle" + warn, "Move" + warn, "Die" + warn, "Attack" + warn)),
                "liberty", D("change", null, "roles", ClipSet("Idle" + free, "Move" + free, "Die" + free, "Attack" + free)));

        static readonly Dictionary<string, object> EMBER = D(
            "husk", D("change", "Die", "end", "Revive", "next", "revived",
                "roles", ClipSet("Idle_2", "Move_2", "Die_2")),
            "revived", D("change", null, "roles", new Dictionary<string, object>(StringComparer.Ordinal)));

        static readonly Dictionary<string, object> STATUE = D(
            "stone", D("change", null, "roles", D(
                "idle", "Sleep", "deploy", "Sleep", "move", Loop("Sleep"), "stun", Loop("Sleep"),
                "attack", null, "skill", null)),
            "fly", D("change", null, "roles", ClipSet("Idle_2", "Move_2", "Die_2", "Attack_2")));

        static readonly Dictionary<string, object> JAKILL2 = ClipSet("C2_Idle", "C2_Move", "C2_Die", "C2_Attack");

        static readonly Dictionary<string, object> WINGNT = D(
            "thrown", D("change", null, "roles", ClipSet("B_Idle", "B_Move", "B_Die", "B_Attack")));

        static readonly Dictionary<string, object> PRISONER = Prisoner("2", "");
        static readonly Dictionary<string, object> PRISONER_COLOURED = Prisoner("_orange", "_red");

        public static readonly Dictionary<string, object> FORMS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [Manifold.MANIFOLD] = D(
                "Default", D("roles", D(
                    "idle", "Idle_1", "deploy", "Start", "die", "Stun", "move", Loop(null),
                    "attack", Loop("Attack", "attackAny"),
                    "skill", D("begin", null, "loop", "Attack", "end", null, "via", "attack", "index", 0.0, "idle", null),
                    "stun", Loop("Stun"))),
                "Melee", D("change", "Change_A", "combat", "A_Combat", "roles", D(
                    "idle", "A_Idle", "deploy", "A_Start", "die", "Die", "move", Loop(null),
                    "attack", Loop("A_Attack", "attackAny"),
                    "skill", D("begin", null, "loop", "A_Attack", "end", null, "via", "attack", "index", 0.0, "idle", null),
                    "stun", Loop("A_Stun"), "attackDown", null)),
                "Range", D("change", "Change_B", "combat", "B_Combat", "roles", D(
                    "idle", "B_Idle", "deploy", "B_Start", "die", "B_Die", "move", Loop(null),
                    "attack", Loop("B_Attack", "attackAny"),
                    "skill", D("begin", null, "loop", "B_Attack", "end", null, "via", "attack", "index", 0.0, "idle", null),
                    "stun", Loop("B_Stun"), "attackDown", null))),
            ["enemy_9011_acrefr"] = D("stopped", D("change", null, "roles", ClipSet("B_Idle", "B_Move", "B_Die", "B_Attack"))),
            ["char_1023_ghost2"] = D("doll", D("change", "Start_B", "end", "Die_B", "leave", "Start_2",
                "roles", DollRoles("Idle_B", "Die_B_2"))),
            ["char_4016_kazema"] = D("doll", D("change", "Start_B", "leave", "Start",
                "roles", DollRoles("Idle_B", "Die_B", "Attack_B"))),
            ["enemy_1040_bombd"] = D("bombed", D("roles", D(
                "idle", "Idle_2", "deploy", "Idle_2", "die", "Die_2",
                "move", D("begin", "Move_Begin_2", "loop", "Move_Loop_2", "end", "Move_End_2")))),
            ["enemy_2025_syufo"] = D("crawl", D("change", "Change", "roles", ClipSet("Idle_02", "Move_02", "Die_02", "Attack_02"))),
            ["enemy_9008_acbunn"] = D("revealed", D("change", null, "roles", ClipSet("Idle_B", "Move_B", "Die_B", "Attack_B"))),
            ["enemy_10081_mpplai"] = D(
                "translator_fuchou", D("change", "A_Die_B", "roles", ClipSet("B_Idle", "B_Move", "B_Die", "B_Attack")),
                "translator_youling", D("change", "A_Die_C", "roles", ClipSet("C_Idle", "C_Move", "C_Die")),
                "translator_shushi", D("change", "A_Die_D", "roles", ClipSet("D_Idle", "D_Move", "D_Die", "D_Attack"))),
            ["enemy_1288_duskls"] = EMBER,
            ["enemy_1288_duskls_2"] = EMBER,
            ["enemy_1292_duskld"] = EMBER,
            ["enemy_9010_acpupp"] = D(
                "husk", D("change", "A_Die", "end", "B_Revive", "next", "revived", "roles", ClipSet("B_Idle", "B_Move", "B_Die")),
                "revived", D("change", null, "roles", new Dictionary<string, object>(StringComparer.Ordinal))),
            ["enemy_1525_blkswb"] = Rebirth("Revive1", "Revive2", "Revive3", WithoutSkill(ClipSet("B_Idle", "B_Move", "B_Die", "B_Attack"))),
            ["enemy_1535_wlfmster"] = Rebirth("A_revive_1", "A_revive_2", "A_revive_3", ClipSet("B_Idle", "B_Move", "B_Die", "B_Attack")),
            ["enemy_1539_reid"] = Rebirth("Revive_Begin", "Revive_Loop", "Revive_End"),
            // 0.4.2 #1031：致命投石机 / 榴弹炮投出雪球后的 B_* 姿态（无切换剪辑）
            ["enemy_1388_wingnt"] = WINGNT,
            ["enemy_1388_wingnt_2"] = WINGNT,
            ["enemy_1512_mcmstr"] = D(
                "reborn", D("change", "Revive", "next", "form2", "roles", D(
                    "idle", "Idle_2", "deploy", "Idle_2", "move", Loop("Idle_2"), "stun", Loop("Idle_2"),
                    "attack", null, "skill", null)),
                "form2", D("change", null, "roles", D(
                    "idle", "Idle_2", "deploy", "Idle_2", "die", "Die", "move", Loop("Move_2"),
                    "attack", null, "skill", null, "stun", Loop("Stun_2")))),
            ["enemy_1517_xi"] = D(
                "reborn", D("change", "Revive_01", "next", "form2", "roles", new Dictionary<string, object>(StringComparer.Ordinal)),
                "form2", D("change", null, "roles", new Dictionary<string, object>(StringComparer.Ordinal))),
            ["enemy_1516_jakill"] = D(
                "reborn", D("change", "C1_Die", "roles", JAKILL2),
                "form2", D("change", null, "roles", JAKILL2)),
            ["enemy_1172_dugago"] = STATUE,
            ["enemy_1172_dugago_2"] = STATUE,
            ["enemy_1116_liprr"] = PRISONER,
            ["enemy_1116_liprr_2"] = PRISONER,
            ["enemy_1119_vofsd"] = Prisoner("2", "3"),
            ["enemy_1118_lidbox_2"] = PRISONER_COLOURED,
            ["enemy_1121_lifbos"] = PRISONER_COLOURED,
            ["enemy_1121_lifbos_2"] = PRISONER_COLOURED,
        };
    }
}
