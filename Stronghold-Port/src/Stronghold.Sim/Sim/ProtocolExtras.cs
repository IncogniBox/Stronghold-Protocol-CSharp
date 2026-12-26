// Stronghold.Sim / ProtocolExtras.cs
//
// 逐行移植自原工程 shared/protocol.js 里**剩下的纯形状判据与派生**（loadout / ownership / diy 已在
// LoadoutModel / OwnershipModel / UiDiyModel 里）：聊天与快捷短语上限、包消息上限、b.result 结构、
// 皮肤与外观、潜能可编辑面、单位详情卡，以及 g.dev 的 action 闭枚举。
//
// 这一份不含 C2S 大表与 validateC2S（那是逐消息的字段判据；见 topics 里的后续项）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ProtocolExtras
    {
        public static readonly Dictionary<string, object> RESULT_LIMITS = KitShared.M(
            "players", 4.0, "leaked", 400.0, "unitsEnd", 64.0, "unitStats", 160.0, "layerGains", 40.0,
            "mods", 16.0, "unspawned", 400.0);
        public static readonly Dictionary<string, object> SKIN_LIMITS = KitShared.M("entries", 256.0, "idLen", 64.0, "charIdLen", 64.0);
        public static readonly Dictionary<string, object> APPEARANCE_LIMITS = KitShared.M("picks", 64.0, "avatar", 128.0 * 1024.0);
        public const int LEADER_OPS_MAX = 48;
        public static readonly List<string> DEV_ACTIONS = new List<string>
        {
            "funds", "lp", "shopLevel", "shopSlots", "layers", "band", "item", "grantChess", "spawnEnemy", "enemyOverride",
            "stage", "roundKind", "boss",
        };

        public static readonly Regex AVATAR_DATA_RE = new Regex(
            "^data:image/(?:png|jpeg|jpg|webp|gif|avif);base64,[A-Za-z0-9+/]+=*$", RegexOptions.CultureInvariant);
        public static readonly Regex AVATAR_PATH_RE = new Regex("^/[A-Za-z0-9._~%/-]*$", RegexOptions.CultureInvariant);
        public static readonly Regex CHAR_ID_RE = new Regex("^char_(?:x_[A-Za-z0-9_-]+|[0-9]+_[A-Za-z0-9_]+)$", RegexOptions.CultureInvariant);
        public static readonly Regex SKIN_ID_RE = new Regex("^[A-Za-z0-9_][A-Za-z0-9_@#+.\\-]*$", RegexOptions.CultureInvariant);
        public static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]+$", RegexOptions.CultureInvariant);

        const double BIG = 1e13;

        // ---- 小判据 ----

        static bool IsInt(object v, double lo = double.NegativeInfinity, double hi = double.PositiveInfinity)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        static bool IsNum(object v, double lo = double.NegativeInfinity, double hi = double.PositiveInfinity)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= lo && d <= hi;
        static bool IsStr(object v, double max = 64) => v is string s && s.Length <= max;
        static bool IsBool(object v) => v is bool;
        static bool IsId(object v) => v is string s && s.Length > 0 && s.Length <= 64 && ID_RE.IsMatch(s);
        static bool IsPlain(object v) => v is Dictionary<string, object>;
        static bool IsList(object v, double max, Func<object, bool> item)
            => v is List<object> l && l.Count <= max && l.All(item);
        static bool IsRec(object v) => v is Dictionary<string, object>;

        static bool IsMap(object v, double max, Func<string, bool> key, Func<object, bool> val)
        {
            if (!IsPlain(v)) return false;
            var d = (Dictionary<string, object>)v;
            if (d.Count > max) return false;
            foreach (var kv in d) if (!key(kv.Key) || !val(kv.Value)) return false;
            return true;
        }

        static bool Optional(object v, Func<object, bool> check) => ReferenceEquals(v, Undefined) || check(v);
        static bool Nullable(object v, Func<object, bool> check) => v == null || ReferenceEquals(v, Undefined) || check(v);
        static readonly object Undefined = new object();

        static object Prop(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v : Undefined;
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;

        // 0.4 没有房内文字聊天 / 快捷短语（只有表情气泡）：IsQuickId / IsQuickArg / IsChatMode 与
        // CHAT_LIMITS / QUICK_MSG_LIMITS / CHAT_MODES 一并退场。

        // ---- b.result ----

        static bool IsStat(object v) => ReferenceEquals(v, Undefined) || IsNum(v, 0, BIG);
        static bool IsModVal(object v) => v == null || IsNum(v, -BIG, BIG) || IsStr(v, 64) || IsBool(v);

        static bool IsLeak(object l)
        {
            if (!IsPlain(l)) return false;
            var d = (Dictionary<string, object>)l;
            if (!IsId(Json.Get(d, "enemyKey"))) return false;
            var mods = Prop(d, "mods");
            if (!(ReferenceEquals(mods, Undefined) || mods == null || IsMap(mods, 16, k => IsStr(k, 32), IsModVal))) return false;
            if (!Optional(Prop(d, "lpr"), v => IsNum(v, 0, 1000))) return false;
            if (!Nullable(Prop(d, "sourcePlayerId"), IsId)) return false;
            if (!Nullable(Prop(d, "tag"), v => IsStr(v, 16))) return false;
            foreach (var k in new[] { "counted", "boss", "spawned", "uniteRuntime" })
                if (!Optional(Prop(d, k), IsBool)) return false;
            return true;
        }

        static bool IsUnitEnd(object u)
        {
            if (!IsPlain(u)) return false;
            var d = (Dictionary<string, object>)u;
            return Nullable(Prop(d, "uid"), v => IsInt(v, 1, 2147483648.0))
                && IsNum(Json.Get(d, "hpPct"), 0, 1) && IsNum(Json.Get(d, "sp"), 0, 1e5) && IsBool(Json.Get(d, "alive"))
                && Optional(Prop(d, "skillActive"), IsBool) && Nullable(Prop(d, "defId"), IsId);
        }

        static bool IsUnitStat(object u)
        {
            if (!IsPlain(u)) return false;
            var d = (Dictionary<string, object>)u;
            return Nullable(Prop(d, "uid"), v => IsInt(v, 1, 2147483648.0)) && Nullable(Prop(d, "defId"), IsId)
                && Optional(Prop(d, "kind"), v => IsStr(v, 16))
                && IsStat(Prop(d, "dmg")) && IsStat(Prop(d, "kills")) && IsStat(Prop(d, "heal"))
                && IsStat(Prop(d, "taken")) && IsStat(Prop(d, "attacks"));
        }

        static bool IsPerPlayer(object p)
        {
            if (!IsPlain(p)) return false;
            var d = (Dictionary<string, object>)p;
            return IsInt(Json.Get(d, "killed"), 0, 1e5) && IsInt(Json.Get(d, "total"), 0, 1e5)
                && Optional(Prop(d, "resolved"), v => IsInt(v, 0, 1e5))
                && Optional(Prop(d, "creditedKills"), v => IsInt(v, 0, 1e9))
                && IsList(Prop(d, "leaked"), 400, IsLeak) && IsBool(Json.Get(d, "perfect"))
                && IsMap(Json.Get(d, "layerGains"), 40, IsId, v => IsNum(v, 0, 1e4))
                && IsStat(Prop(d, "coins")) && IsStat(Prop(d, "damageDealt")) && IsStat(Prop(d, "bossDamage"))
                && IsStat(Prop(d, "healingDone")) && IsStat(Prop(d, "deaths"))
                && IsList(Prop(d, "unitsEnd"), 64, IsUnitEnd)
                && (ReferenceEquals(Prop(d, "unitStats"), Undefined) || IsList(Prop(d, "unitStats"), 160, IsUnitStat));
        }

        static bool IsUnspawned(object u)
        {
            if (!IsPlain(u)) return false;
            var d = (Dictionary<string, object>)u;
            return IsId(Json.Get(d, "enemyKey")) && Nullable(Prop(d, "sourcePlayerId"), IsId)
                && Nullable(Prop(d, "tag"), v => IsStr(v, 16))
                && Optional(Prop(d, "time"), v => IsNum(v, 0, 1e6));
        }

        public static bool IsBattleResult(object v)
        {
            if (!IsPlain(v)) return false;
            var d = (Dictionary<string, object>)v;
            if (!(Json.Get(d, "reason") is string reason && (reason == "cleared" || reason == "timeout" || reason == "forced")))
                return false;
            if (!IsNum(Json.Get(d, "time"), 0, 1e5)) return false;
            if (!Optional(Prop(d, "killed"), x => IsInt(x, 0, 1e5))) return false;
            if (!Optional(Prop(d, "total"), x => IsInt(x, 0, 1e5))) return false;
            if (!Optional(Prop(d, "resolved"), x => IsInt(x, 0, 1e5))) return false;
            var pp = Prop(d, "perPlayer");
            if (!IsMap(pp, 4, IsId, IsPerPlayer) || ((Dictionary<string, object>)pp).Count == 0) return false;
            if (!(ReferenceEquals(Prop(d, "unspawned"), Undefined) || IsList(Prop(d, "unspawned"), 400, IsUnspawned))) return false;
            if (!Optional(Prop(d, "errors"), x => IsInt(x, 0, 1e9))) return false;
            if (!Optional(Prop(d, "bossHpLeft"), x => IsNum(x, 0, BIG))) return false;
            return true;
        }

        // ---- 皮肤 / 外观 ----

        public static bool IsSkinId(object v)
            => v is string s && s.Length > 0 && s.Length <= 64 && SKIN_ID_RE.IsMatch(s);

        public static bool IsCharId(object v)
            => v is string s && s.Length <= 64 && CHAR_ID_RE.IsMatch(s);

        public static bool IsSkinSelection(object v) => IsMap(v, 256, IsCharId, IsSkinId);

        // 0.4 没有 room.appearance（外观走 room.skins）：IsAppearanceMsg / IsAppearancePick / IsAppearanceAvatar 退场。

        // ---- 派生 ----

        /// <summary>玩家能设置潜能 / 练度的 charId 集合。</summary>
        public static HashSet<string> CultivationCharIds(object chess, object backups = null)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            if (chess is Dictionary<string, object> cd)
                foreach (var cObj in cd.Values)
                {
                    if (!(cObj is Dictionary<string, object> c)) continue;
                    if (Json.Get(c, "isGolden") is bool ig && ig) continue;
                    if (Json.Get(c, "isDiy") is bool idy && idy) continue;
                    if (Json.Get(c, "visible") is bool vis && !vis) continue;
                    if (Json.Get(c, "isHidden") is bool ih && ih) continue;
                    var baseId = Json.Get(c, "baseId");
                    var chessId = Json.Get(c, "chessId");
                    if (baseId != null && !Equals(baseId, chessId)) continue;
                    if (IsId(Json.Get(c, "charId"))) outp.Add((string)Json.Get(c, "charId"));
                }
            var owned = Get(Get(backups, "diy"), "ownedPool");
            if (owned is List<object> ol)
                foreach (var id in ol) if (IsId(id)) outp.Add((string)id);
            return outp;
        }

        /// <summary>非默认潜能会不会改变这名干员（插件 `char_x_` 没有曲线时不改变）。</summary>
        public static bool CharPotentialChanges(object data, object charId)
        {
            if (!(charId is string cid) || !cid.StartsWith("char_x_", StringComparison.Ordinal)) return true;
            var chess = Get(data, "chess");
            if (chess is Dictionary<string, object> cd)
                foreach (var c in cd.Values)
                    if (Get(c, "charId") is string cc && cc == cid && Potential.HasPotentialData(c)) return true;
            var unit = Get(Get(Get(data, "backups"), "units"), cid);
            if (unit != null)
            {
                if (Potential.HasPotentialData(unit)) return true;
                if (Get(unit, "forms") is Dictionary<string, object> forms)
                    foreach (var f in forms.Values) if (Potential.HasPotentialData(f)) return true;
            }
            return false;
        }

        /// <summary>一间房的内容拥有的干员 charId 集合（干员皮肤按人分组）。</summary>
        public static HashSet<string> OperatorCharIds(object data)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            if (!(data is Dictionary<string, object> dd)) return outp;
            if (Get(dd, "chess") is Dictionary<string, object> chess)
                foreach (var c in chess.Values)
                    if (IsCharId(Get(c, "charId"))) outp.Add((string)Get(c, "charId"));
            var backups = Get(dd, "backups");
            if (Get(backups, "units") is Dictionary<string, object> units)
                foreach (var id in units.Keys) if (IsCharId(id)) outp.Add(id);
            var diy = Get(backups, "diy");
            if (Get(diy, "ownedPool") is List<object> owned)
                foreach (var id in owned) if (IsCharId(id)) outp.Add((string)id);
            if (Get(diy, "operators") is Dictionary<string, object> ops)
                foreach (var id in ops.Keys) if (IsCharId(id)) outp.Add(id);
            return outp;
        }

        public static Dictionary<string, object> CheckSkinSelection(object skins, Func<string, bool> hasOperator = null)
        {
            if (!IsSkinSelection(skins)) return KitShared.M("error", "BAD_MSG", "detail", "bad skin selection");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            int dropped = 0;
            foreach (var kv in (Dictionary<string, object>)skins)
            {
                if (hasOperator != null && !hasOperator(kv.Key)) { dropped++; continue; }
                outp[kv.Key] = kv.Value;
            }
            return KitShared.M("ok", true, "skins", outp, "dropped", (double)dropped);
        }

        // ---- 单位详情卡 ----

        static double Fin(object v, double dflt = 0)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : dflt;
        static double JsRound2(double v) => Math.Floor(v * 100 + 0.5) / 100;
        static double JsRound1(double v) => Math.Floor(v * 10 + 0.5) / 10;

        static object IntervalOf(Dictionary<string, object> x)
        {
            if (IsNum(Get(x, "interval"), double.MinValue, double.MaxValue) && Num(Get(x, "interval")) > 0)
                return JsRound2((double)Get(x, "interval"));
            double bat = Fin(Get(x, "bat"), 0);
            double aspd = Fin(Get(x, "aspd"), 100) > 0 ? Fin(Get(x, "aspd"), 100) : 100;
            return bat > 0 ? (object)JsRound2(bat * 100 / aspd) : null;
        }

        static double Num(object v) => v is double d ? d : double.NaN;

        static Dictionary<string, object> StatView(Dictionary<string, object> x)
            => KitShared.M(
                "maxHp", Math.Floor(Fin(Get(x, "maxHp")) + 0.5),
                "atk", Math.Floor(Fin(Get(x, "atk")) + 0.5),
                "def", Math.Floor(Fin(Get(x, "def")) + 0.5),
                "res", JsRound1(Fin(Get(x, "res"))),
                "interval", IntervalOf(x),
                "blockCnt", Math.Max(0, Math.Floor(Fin(Get(x, "blockCnt")) + 0.5)),
                "moveSpeed", JsRound2(Fin(Get(x, "moveSpeed"))));

        /// <summary>`unitStatsEntry(u, u.s)` 的引擎单位版：读 `Unit` / `UnitStats`（详情卡属性预览）。</summary>
        public static Dictionary<string, object> UnitStatsEntry(Unit u, UnitStats s = null)
        {
            if (u == null) return UnitStatsEntry((object)null, s);
            var baseDict = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in u.@base) baseDict[kv.Key] = kv.Value;
            if (u.cultMul is ValueTuple<double, double, double> cm)
                baseDict = Potential.CultivatedStats(baseDict, (cm.Item1, cm.Item2, cm.Item3));
            Dictionary<string, object> cur = s != null ? StatDict(s) : StatView(baseDict);
            var outp = KitShared.M(
                "id", (double)u.id,
                "uid", u.uid is double ud && !double.IsNaN(ud) && !double.IsInfinity(ud) && Math.Truncate(ud) == ud
                    ? (object)ud : null,
                "defId", u.defId,
                "hp", Math.Max(0, Math.Floor((double.IsNaN(u.hp) || double.IsInfinity(u.hp) ? 0 : u.hp) + 0.5)),
                "alive", u.alive);
            foreach (var kv in cur) outp[kv.Key] = kv.Value;
            outp["base"] = StatView(baseDict);
            if (u.side != "enemy" && u.liveRangeGrid is List<object> grid)
            {
                var range = new List<object>();
                foreach (var p in grid)
                {
                    if (!(p is List<object> pair) || pair.Count < 2) continue;
                    if (!IsInt(pair[0], double.MinValue, double.MaxValue) && !IsNum(pair[0])) continue;
                    if (!IsInt(pair[1], double.MinValue, double.MaxValue) && !IsNum(pair[1])) continue;
                    range.Add(KitShared.L(BoxNum(pair[0]), BoxNum(pair[1])));
                }
                if (range.Count > 0) outp["range"] = range;
            }
            if (u.dir == "UP" || u.dir == "RIGHT" || u.dir == "DOWN" || u.dir == "LEFT") outp["dir"] = u.dir;
            outp["silenced"] = s != null && s.flags.TryGetValue("silence", out var sl) && sl;
            return outp;
        }

        static bool IsNum(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        static double BoxNum(object v) => v is double d ? d : 0;

        static Dictionary<string, object> StatDict(UnitStats s)
        {
            double aspd = s.aspd > 0 ? s.aspd : 100;
            return KitShared.M(
                "maxHp", Math.Floor(s.maxHp + 0.5),
                "atk", Math.Floor(s.atk + 0.5),
                "def", Math.Floor(s.def + 0.5),
                "res", JsRound1(s.res),
                "interval", s.bat > 0 ? (object)JsRound2(s.bat * 100 / aspd) : null,
                "blockCnt", Math.Max(0, Math.Floor(s.blockCnt + 0.5)),
                "moveSpeed", JsRound2(s.moveSpeed));
        }

        public static Dictionary<string, object> UnitStatsEntry(object u, object s = null)
        {
            var ud = u as Dictionary<string, object>;
            var own = Get(u, "base") is Dictionary<string, object> bo ? bo : new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, object> baseStats = own;
            var cultMul = Get(u, "cultMul");
            if (Json.Truthy(cultMul))
            {
                var cm = cultMul as Dictionary<string, object>;
                baseStats = Potential.CultivatedStats(own,
                    (Fin(Get(cm, "atk"), double.NaN), Fin(Get(cm, "def"), double.NaN), Fin(Get(cm, "hp"), double.NaN)));
            }
            var cur = s is Dictionary<string, object> sd ? sd : baseStats;
            List<object> range = null;
            if (!(Json.Get(ud, "side") is string side && side == "enemy") && Get(u, "liveRangeGrid") is List<object> grid)
                range = grid.Where(p => p is List<object> pair && pair.Count >= 2 && IsInt(pair[0], double.MinValue, double.MaxValue)
                        && IsInt(pair[1], double.MinValue, double.MaxValue))
                    .Select(p => (object)KitShared.L(Arr(p)[0], Arr(p)[1])).ToList();
            var outp = KitShared.M(
                "id", IsInt(Json.Get(ud, "id"), double.MinValue, double.MaxValue) ? Json.Get(ud, "id") : null,
                "uid", IsInt(Json.Get(ud, "uid"), double.MinValue, double.MaxValue) ? Json.Get(ud, "uid") : null,
                "defId", Json.Get(ud, "defId") is string df ? df : null,
                "hp", Math.Max(0, Math.Floor(Fin(Json.Get(ud, "hp")) + 0.5)),
                "alive", !(Json.Get(ud, "alive") is bool alive && !alive));
            foreach (var kv in StatView(cur)) outp[kv.Key] = kv.Value;
            outp["base"] = StatView(baseStats);
            if (range != null) outp["range"] = range;
            if (Json.Get(ud, "dir") is string dir && (dir == "UP" || dir == "RIGHT" || dir == "DOWN" || dir == "LEFT"))
                outp["dir"] = dir;
            outp["silenced"] = Json.Truthy(Get(Get(cur, "flags"), "silence"));
            return outp;
        }

        static List<object> Arr(object p) => p as List<object> ?? new List<object>();
    }
}
