// Stronghold.Sim / Content/ContentSupport.cs
//
// 逐行移植自原工程 server/sim/content/support/index.js 的**战斗侧**：数据记录读取、buff 参数、核心盟约集合、
// 玩家盟约状态（tier / layers / 成员资格）、单位分类、几何关系、直接加成 mods、战斗标记与层数增益。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ContentSupport
    {
        public static readonly int[][] N4 =
        {
            new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 },
        };
        public static readonly int[][] N8 =
        {
            new[] { 1, -1 }, new[] { 1, 0 }, new[] { 1, 1 }, new[] { 0, -1 }, new[] { 0, 1 },
            new[] { -1, -1 }, new[] { -1, 0 }, new[] { -1, 1 },
        };

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        // ---- 数据记录 ----

        public static Dictionary<string, object> BondRecord(Battle b, string id) => b?.data?.RawBond(id);
        public static Dictionary<string, object> ItemRecord(Battle b, string id) => b?.data?.RawItem(id);
        public static Dictionary<string, object> GarrisonRecord(Battle b, string id) => b?.data?.RawGarrison(id);
        public static Dictionary<string, object> BandRecord(Battle b, string id) => b?.data?.RawBand(id);
        public static string BandEffectId(Battle b, object id)
            => Convert.ToString(G(BandRecord(b, Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture)), "effectRef")
                                ?? id, System.Globalization.CultureInfo.InvariantCulture);
        public static Dictionary<string, object> EffectRecord(Battle b, string id) => b?.data?.RawEffect(id);
        /// <summary>
        /// 每位玩家的规程策略替换（support/index.js playerBondRecord）：输入里的 bondEffectOverrides 是
        /// 效果 id → 效果 id 的映射，从不复用盟约 id；命中时用替换效果记录覆盖 effectId / buffs / params / 描述。
        /// </summary>
        public static Dictionary<string, object> PlayerBondRecord(Battle b, object pid, string bondId)
        {
            var rec = BondRecord(b, bondId);
            if (rec == null) return null;
            var ps = b?.players?.FirstOrDefault(p => Equals(p.playerId, pid));
            var overrides = ps?.input != null && ps.input.TryGetValue("bondEffectOverrides", out var ov)
                ? ov as Dictionary<string, object> : null;
            string effectId = overrides != null && G(rec, "effectId") is string baseEffect
                && overrides.TryGetValue(baseEffect, out var mapped) ? mapped as string : null;
            var effect = effectId != null ? EffectRecord(b, effectId) : null;
            if (effect == null) return rec;
            var merged = new Dictionary<string, object>(rec, StringComparer.Ordinal)
            {
                ["effectId"] = effectId,
                ["buffs"] = G(effect, "buffs"),
                ["params"] = G(effect, "params"),
                ["effectDesc"] = G(effect, "desc"),
                ["effectDescRaw"] = G(effect, "descRaw"),
            };
            return merged;
        }
        public static Dictionary<string, object> ChessRecord(Battle b, string id) => b?.data?.RawChess(id);

        /// <summary>装备的注册键：effectRef（否则 id）去掉 `_a` / `_b`。</summary>
        public static string ItemKeyOf(Battle b, object id)
        {
            string sid = Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture);
            var rec = ItemRecord(b, sid);
            string key = Convert.ToString(G(rec, "effectRef") ?? sid ?? "", System.Globalization.CultureInfo.InvariantCulture);
            return Regex.Replace(key, "_[ab]$", "");
        }

        public static bool IsGoldenId(object id)
            => Regex.IsMatch(Convert.ToString(id ?? "", System.Globalization.CultureInfo.InvariantCulture), "_b$");

        /// <summary>记录上的 buffs（`{ key, bbKey, p }`）。</summary>
        public static List<Dictionary<string, object>> BuffsOf(Dictionary<string, object> rec)
        {
            var outp = new List<Dictionary<string, object>>();
            foreach (var bv in LA(rec, "buffs") ?? new List<object>())
            {
                if (!(bv is Dictionary<string, object> bd)) continue;
                var p = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in O(bd, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal)) p[kv.Key] = kv.Value;
                foreach (var kv in O(bd, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal)) p[kv.Key] = kv.Value;
                object bbKey = G(O(bd, "bbStr"), "key") is string s ? s : null;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = G(bd, "key"), ["bbKey"] = bbKey, ["p"] = p,
                });
            }
            return outp;
        }

        /// <summary>第一条 key / bbStr.key 命中的 buff 的 `{ ...bb, ...bbStr }`。</summary>
        public static Dictionary<string, object> BuffParams(Dictionary<string, object> rec, string key)
        {
            foreach (var bf in BuffsOf(rec))
                if (Equals(bf["key"], key) || Equals(bf["bbKey"], key)) return bf["p"] as Dictionary<string, object>;
            return null;
        }

        public static Dictionary<string, object> BuffParams(Dictionary<string, object> rec, Regex key)
        {
            foreach (var bf in BuffsOf(rec))
                if (key.IsMatch(Convert.ToString(bf["key"] ?? "", System.Globalization.CultureInfo.InvariantCulture))
                    || key.IsMatch(Convert.ToString(bf["bbKey"] ?? "", System.Globalization.CultureInfo.InvariantCulture)))
                    return bf["p"] as Dictionary<string, object>;
            return null;
        }

        // ---- 核心盟约 ----

        static readonly ConditionalWeakTable<Battle, HashSet<string>> CORE_BONDS =
            new ConditionalWeakTable<Battle, HashSet<string>>();

        public static HashSet<string> CoreBondIds(Battle b)
            => CORE_BONDS.GetValue(b, bb =>
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                if (bb?.data == null) return set;
                foreach (var id in bb.data.BondIds())
                    if (Json.Truthy(G(bb.data.RawBond(id), "isCore"))) set.Add(id);
                return set;
            });

        public static bool IsCoreBond(Battle b, string id) => id != null && CoreBondIds(b).Contains(id);

        // ---- 玩家盟约状态 ----

        public static PlayerState Player(Battle b, object pid) => b != null && pid != null ? b.GetPlayer(pid) : null;

        public static Dictionary<string, object> BondState(Battle b, object pid, string bondId)
        {
            var ps = Player(b, pid);
            return ps?.bonds != null && bondId != null && ps.bonds.TryGetValue(bondId, out var v)
                ? v as Dictionary<string, object> : null;
        }

        public static double BondTier(Battle b, object pid, string bondId)
        {
            var st = BondState(b, pid, bondId);
            return st != null && Json.Truthy(G(st, "active")) ? Math.Max(1, Math.Floor(Num(G(st, "tier"), 1))) : 0;
        }

        public static bool BondActive(Battle b, object pid, string bondId, double minTier = 1)
            => BondTier(b, pid, bondId) >= minTier;

        public static double BondLayers(Battle b, object pid, string bondId)
            => Math.Max(0, Num(G(BondState(b, pid, bondId), "layers")));

        public static List<string> ActiveBondIds(Battle b, object pid)
        {
            var outp = new List<string>();
            var bonds = Player(b, pid)?.bonds;
            if (bonds != null)
                foreach (var kv in bonds)
                    if (kv.Value is Dictionary<string, object> bd && Json.Truthy(G(bd, "active"))) outp.Add(kv.Key);
            return outp;
        }

        /// <summary>层数最多的已激活盟约（并列取数据顺序）；没有返回 null。</summary>
        public static string TopActiveBond(Battle b, object pid)
        {
            string best = null;
            double bl = -1;
            foreach (var id in b?.data?.BondIds() ?? new List<string>())
            {
                if (!BondActive(b, pid, id)) continue;
                double l = BondLayers(b, pid, id);
                if (l > bl) { bl = l; best = id; }
            }
            return best;
        }

        public static Dictionary<string, object> ContentInfo(Battle b, object pid)
            => Player(b, pid)?.input != null && Player(b, pid).input.TryGetValue("contentInfo", out var ci)
                ? ci as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);

        public static List<string> MatchBands(Battle b, object pid)
        {
            if (LA(ContentInfo(b, pid), "matchBands") is List<object> mb && mb.Count > 0)
                return mb.Select(x => BandEffectId(b, x)).ToList();
            return (b?.players ?? new List<PlayerState>())
                .Select(p => p.bandId != null ? BandEffectId(b, p.bandId) : null)
                .Where(x => !string.IsNullOrEmpty(x)).ToList();
        }

        // ---- 单位 ----

        public static bool IsOp(Unit u) => u != null && u.kind == "op";
        public static bool OnField(Unit u) => u != null && u.alive && u.deployed;

        public static bool IsElite(Unit u)
            => u != null && u.def != null && (Json.Truthy(G(u.def, "golden")) || IsGoldenId(G(u.def, "id")));

        public static double TierOf(Unit u)
        {
            if (u == null) return 1;
            if (u.kind == "op")
                return Math.Max(1, Math.Floor(Num(G(u.def, "tier") ?? G(O(u.def, "raw"), "tier"), 1)));
            return u.ownerUnit != null ? TierOf(u.ownerUnit) : 1;
        }

        public static bool IsGroundOp(Unit u)
            => IsOp(u) && Convert.ToString(G(u.def, "position"), System.Globalization.CultureInfo.InvariantCulture) == "MELEE";

        public static string BaseChessId(Unit u)
        {
            string baseId = G(u?.def, "baseId") as string;
            if (baseId != null) return baseId;
            return Regex.Replace(Convert.ToString(u?.defId ?? "", System.Globalization.CultureInfo.InvariantCulture), "_b$", "_a");
        }

        public static List<object> ItemsOf(Unit u)
            => u != null && u.items != null ? u.items : new List<object>();

        public static bool HasItemKey(Battle b, Unit u, string key)
            => ItemsOf(u).Any(id => ItemKeyOf(b, id) == key);

        public static double GoldenItemCount(Unit u) => ItemsOf(u).Count(IsGoldenId);

        static readonly ConditionalWeakTable<Unit, object> BONDS_CACHE = new ConditionalWeakTable<Unit, object>();

        /// <summary>一名干员的成员资格（自己的 bonds ∪ 变形同构体授予；0.4 已删除特质 / 引擎级授予）。</summary>
        public static List<string> UnitBonds(Battle b, Unit u)
        {
            if (!IsOp(u)) return new List<string>();
            var items = ItemsOf(u);
            bool plus = (u.player as PlayerState)?.morphPairing == "plus";
            string morphed = plus ? "plus" : "official";
            var own = LA(u.def, "bonds") ?? LA(O(u.def, "raw"), "bonds") ?? new List<object>();
            var grants = u.pieceData != null ? LA(u.pieceData, "bondGrants") : null;
            string key = (plus ? "plus|" : "") + string.Join("|", items.Select(x => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture)))
                + (grants != null ? "|grants:" + string.Join(",", grants.OfType<string>()) : "");
            if (BONDS_CACHE.TryGetValue(u, out var cached) && cached is Dictionary<string, object> cd
                && Equals(G(cd, "key"), key) && G(cd, "bonds") is List<string> hit) return hit;
            var frozen = own.OfType<string>().ToList();
            if (grants != null)
                foreach (var g in grants)
                    if (g is string gs && !frozen.Contains(gs)) frozen.Add(gs);
            foreach (var id in Rules.GrantedBondsByMorph(items,
                         x => ItemRecord(b, Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture)),
                         morphed, id => BondRecord(b, id) != null))
                if (id is string s && !frozen.Contains(s)) frozen.Add(s);
            BONDS_CACHE.AddOrUpdate(u, KitShared.M("key", key, "bonds", frozen));
            return frozen;
        }

        /// <summary>u 是否吃 bondId 的效果（调和盟约成员享受所有核心盟约）。</summary>
        public static bool IsMember(Battle b, Unit u, string bondId)
        {
            var own = UnitBonds(b, u);
            if (own.Contains(bondId)) return true;
            var rec = BondRecord(b, bondId);
            bool union = rec != null && Equals(G(rec, "bondCategory"), "UNION");
            if (union)
                return own.Contains("unionShip") && BondActive(b, u.ownerId, "unionShip");
            return IsCoreBond(b, bondId) && own.Contains("maniShip") && BondActive(b, u.ownerId, "maniShip");
        }

        /// <summary>玩家 pid 吃 bondId 效果的干员（可选 token）。</summary>
        public static List<Unit> BondMembers(Battle b, object pid, string bondId, bool fieldOnly = false, bool tokens = false)
        {
            var outp = new List<Unit>();
            foreach (var u in b.allyUnits)
            {
                if (!Equals(u.ownerId, pid)) continue;
                if (u.kind != "op" && !(tokens && u.kind == "token")) continue;
                if (fieldOnly && !OnField(u)) continue;
                var who = u.kind == "token" ? u.ownerUnit : u;
                if (who != null && IsMember(b, who, bondId)) outp.Add(u);
            }
            return outp;
        }

        public static List<Unit> PlayerOps(Battle b, object pid, bool fieldOnly = false)
            => b.allyUnits.Where(u => u.kind == "op" && Equals(u.ownerId, pid) && (!fieldOnly || OnField(u))).ToList();

        // ---- 几何 ----

        public static (int r, int c) FrontTile(Unit u, int k = 1)
        {
            var cell = Dir.FrontOf(u.tileR, u.tileC, u.dir, k);
            return (cell.r, cell.c);
        }

        public static List<(int r, int c)> SideTiles(Unit u)
        {
            var a = Dir.OffsetTile(u.tileR, u.tileC, 1, 0, u.dir);
            var b = Dir.OffsetTile(u.tileR, u.tileC, -1, 0, u.dir);
            return new List<(int, int)> { (a.r, a.c), (b.r, b.c) };
        }

        public static Unit AllyAt(Battle b, int r, int c, object pid = null)
        {
            var u = b.UnitAt(r, c);
            if (u == null || u.side != "ally" || !u.alive || u.kind == "device") return null;
            return pid == null || Equals(u.ownerId, pid) ? u : null;
        }

        public static List<Unit> AlliesAround(Battle b, Unit u, IEnumerable<int[]> offsets = null)
        {
            var outp = new List<Unit>();
            foreach (var off in offsets ?? N4)
            {
                var cell = Dir.OffsetTile(u.tileR, u.tileC, off[0], off[1], u.dir);
                var a = AllyAt(b, cell.r, cell.c, u.ownerId);
                if (a != null && !ReferenceEquals(a, u)) outp.Add(a);
            }
            return outp;
        }

        public static List<Unit> RowMates(Battle b, Unit u)
            => b.allyUnits.Where(a => a.kind == "op" && Equals(a.ownerId, u.ownerId) && OnField(a) && a.tileR == u.tileR).ToList();

        public static int TileKey(Unit u)
            => u.side == "ally" ? u.tileR * Constants.COLS + u.tileC
                : (int)Math.Floor(u.y + 0.5) * Constants.COLS + (int)Math.Floor(u.x + 0.5);

        public static bool OnKeys(Unit target, IEnumerable<int> keys)
        {
            if (target == null || keys == null) return false;
            if (target.side != "ally") return Body.BodyInRange((IBodyUnit)target, keys as ICollection<int> ?? keys.ToList());
            int k = TileKey(target);
            return keys.Contains(k);
        }

        public static bool InRange(Unit u, Unit target)
            => u != null && target != null && u.rangeKeySet != null && OnKeys(target, u.rangeKeySet);

        // ---- buff / fx / 状态 ----

        /// <summary>直接乘算属性的 mods（atk/def/hp 比例 → *Pct；零与非有限值略过）。</summary>
        public static Dictionary<string, object> DirectMods(double atk = 0, double def = 0, double hp = 0,
            Dictionary<string, object> extra = null)
        {
            var m = new Dictionary<string, object>(StringComparer.Ordinal);
            void Put(string pct, string mul, double v)
            {
                if (double.IsNaN(v) || double.IsInfinity(v) || v == 0) return;
                if (Constants.DIRECT_BONUS_STACKING == "multiply") m[mul] = Math.Max(0, 1 + v);
                else m[pct] = v;
            }
            Put("atkPct", "atkMul", atk);
            Put("defPct", "defMul", def);
            Put("hpPct", "hpMul", hp);
            if (extra != null) foreach (var kv in extra) m[kv.Key] = kv.Value;
            return m;
        }

        /// <summary>跨整场战斗的被动 buff（死亡 / 再部署后仍在；同 key 替换）。</summary>
        public static object PassiveBuff(Battle b, Unit u, string key, Dictionary<string, object> mods,
            Dictionary<string, object> extra = null)
        {
            var desc = KitShared.M("key", key, "mods", mods, "persist", true, "allowDead", true, "refresh", "replace");
            if (extra != null) foreach (var kv in extra) desc[kv.Key] = kv.Value;
            return b.AddBuff(u, desc);
        }

        /// <summary>挂在单位上的客户端特效。</summary>
        public static void FxOn(Battle b, string kind, Unit u, object src, string key,
            Dictionary<string, object> extra = null)
        {
            if (u == null) return;
            var d = KitShared.M("x", u.x, "y", u.y, "id", (double)u.id, "src", src, "key", key);
            if (extra != null) foreach (var kv in extra) d[kv.Key] = kv.Value;
            b.Fx(kind, d);
        }

        static readonly ConditionalWeakTable<Battle, Dictionary<string, object>> STORES =
            new ConditionalWeakTable<Battle, Dictionary<string, object>>();

        /// <summary>按命名空间的每场临时对象（第一次用时 init()）。</summary>
        public static object BattleStore(Battle b, string ns, Func<object> init = null)
        {
            var m = STORES.GetValue(b, _ => new Dictionary<string, object>(StringComparer.Ordinal));
            if (!m.TryGetValue(ns, out var v))
            {
                v = init != null ? init() : new Dictionary<string, object>(StringComparer.Ordinal);
                m[ns] = v;
            }
            return v;
        }

        /// <summary>战斗 → 休整期的通用标记（undefined 语义用 remove=true）。</summary>
        public static object SetBattleMark(Battle b, object pid, string key, object value, bool remove = false)
        {
            if (b == null || pid == null || string.IsNullOrEmpty(key)) return null;
            if (!b._perPlayer.TryGetValue(Convert.ToString(pid, System.Globalization.CultureInfo.InvariantCulture), out var pp)
                || pp == null) return null;
            pp.marks = pp.marks ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (remove) pp.marks.Remove(key);
            else pp.marks[key] = value;
            return pp.marks.TryGetValue(key, out var v) ? v : null;
        }

        /// <summary>本场 contentInfo.handPieces（比赛层写入的整备区棋子：slot/id/uid/bonds/position）。</summary>
        public static List<Dictionary<string, object>> HandPieces(Battle b, object pid)
        {
            var ci = ContentInfo(b, pid);
            var list = ci != null && ci.TryGetValue("handPieces", out var hp) ? hp as List<object> : null;
            return list == null ? new List<Dictionary<string, object>>() : list.OfType<Dictionary<string, object>>().ToList();
        }

        /// <summary>把整备区棋子放到指定格（规程 handSwitch / summonFromBench 用）。</summary>
        public static Unit SpawnHandPiece(Battle b, object pid, Dictionary<string, object> piece, int row, int col)
        {
            if (b == null || piece == null) return null;
            var ps = b.GetPlayer(pid);
            if (ps == null) return null;
            var inp = KitShared.M(
                "kind", "op", "chessId", G(piece, "id"),
                "row", (double)row, "col", (double)col, "abs", true,
                "uid", G(piece, "uid"),
                // 整备区棋子的盟约（含变形同构体授予）随棋子一起上场。
                "pieceData", KitShared.M("bondGrants", G(piece, "bonds")));
            var u = b.CreateAllyFromInput(ps, inp);
            if (u == null) return null;
            b.SetupUnit(u, null);
            GarrisonsBattle.InstallLate(b, u);
            if (!b.Deploy(u, new DeployOpts { initial = false }))
            {
                u.removed = true;
                return null;
            }
            return u;
        }

        public sealed class GainLayersOpts
        {
            public object playerId;
            public object bonds;
            public double n;
            public bool requireActive = true;
            public Unit source;
            public string reason = "content";
            public double cap = double.PositiveInfinity;
            public string capKey;
        }

        /// <summary>加 IN_BATTLE 层数（联防 / boss / hidden 场地不生效）。</summary>
        public static double GainLayers(Battle b, GainLayersOpts o)
        {
            if (b == null || b.flags == null || !Json.Truthy(G(b.flags, "layerGainsEnabled")) || o?.playerId == null) return 0;
            double k0 = Math.Floor(Num(o.n));
            if (!(k0 > 0)) return 0;
            var ids = o.bonds is List<object> list
                ? list.Select(x => x as string).Where(x => x != null).ToList()
                : new List<string> { o.bonds as string };
            Dictionary<string, double> caps = null;
            if (o.capKey != null && !double.IsInfinity(o.cap))
                caps = BattleStore(b, "support:layerCaps", () => new Dictionary<string, double>(StringComparer.Ordinal))
                    as Dictionary<string, double>;
            double total = 0;
            foreach (var bond in ids)
            {
                if (string.IsNullOrEmpty(bond)) continue;
                if (o.requireActive && !BondActive(b, o.playerId, bond)) continue;
                double k = k0;
                string ck = null;
                if (caps != null)
                {
                    ck = o.capKey + "|" + bond;
                    double used = caps.TryGetValue(ck, out var uv) ? uv : 0;
                    k = Math.Min(k, Math.Max(0, Math.Floor(o.cap) - used));
                    if (!(k > 0)) continue;
                }
                double added = b.AddLayers(o.playerId, bond, k, o.reason, KitShared.M("source", o.source));
                if (added > 0)
                {
                    total += added;
                    if (ck != null) caps[ck] = (caps.TryGetValue(ck, out var cur) ? cur : 0) + k;
                }
            }
            return total;
        }

        public static double LayersUsed(Battle b, string capKey, string bondId)
        {
            var caps = BattleStore(b, "support:layerCaps", () => new Dictionary<string, double>(StringComparer.Ordinal))
                as Dictionary<string, double>;
            return caps != null && caps.TryGetValue(capKey + "|" + bondId, out var v) ? v : 0;
        }
    }
}
