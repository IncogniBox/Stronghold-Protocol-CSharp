// Stronghold.Sim / UiBonds.cs
//
// 逐行移植自 public/js/ui/gameLogic/bonds.js：盟约排序、层数、成员名单、调和、本局禁用。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>保持插入顺序的字符串集合（JS 的 Set）。</summary>
    public sealed class BondStrSet
    {
        public readonly List<string> Items = new List<string>();
        readonly HashSet<string> _set = new HashSet<string>(StringComparer.Ordinal);
        public int Count => Items.Count;
        public bool Has(string s) => s != null && _set.Contains(s);
        public bool Add(string s)
        {
            if (s == null || !_set.Add(s)) return false;
            Items.Add(s);
            return true;
        }
        public static BondStrSet Of(IEnumerable<object> list)
        {
            var set = new BondStrSet();
            if (list != null) foreach (var v in list) if (v is string s) set.Add(s);
            return set;
        }
    }

    public static class UiBonds
    {
        // ---- 装备位策略（roomMods 的投影点） --------------------------------------------------------------

        static MorphSlotPolicy morphSlots = MorphSlots.OFFICIAL_SLOT_POLICY;

        /// <summary>0.4 已删除全局 morphPairing：档位随调用参数显式传入（缺省 official）。</summary>
        public static string MorphOption() => null;
        public static void SetMorphSlotPolicy(object option) => morphSlots = MorphSlots.MorphSlotPolicyOf(option);
        public static MorphSlotPolicy SlotPolicy() => morphSlots;

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        static bool Truthy(object v) => Json.Truthy(v);

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        // ---- 排序 / 层数 -------------------------------------------------------------------------------

        /// <summary>盟约条排序：本局禁用最后，然后激活、层数、人数、档位、核心、id。</summary>
        public static List<object> SortBonds(List<object> bonds, Func<string, Dictionary<string, object>> getBond = null)
        {
            var list = Arr(bonds).Where(b => IsObj(b) && Get(b, "bondId") is string).ToList();
            double N(object v) => Finite(v) ? (double)v : 0;
            list.Sort((a, b) =>
            {
                int d = (Truthy(Get(a, "off")) ? 1 : 0) - (Truthy(Get(b, "off")) ? 1 : 0);
                if (d != 0) return d;
                d = (Truthy(Get(b, "active")) ? 1 : 0) - (Truthy(Get(a, "active")) ? 1 : 0);
                if (d != 0) return d;
                d = N(Get(b, "layers")).CompareTo(N(Get(a, "layers")));
                if (d != 0) return d;
                d = N(Get(b, "count")).CompareTo(N(Get(a, "count")));
                if (d != 0) return d;
                d = N(Get(b, "tier")).CompareTo(N(Get(a, "tier")));
                if (d != 0) return d;
                bool ca = getBond != null && Truthy(Get(getBond((string)Get(a, "bondId")), "isCore"));
                bool cb = getBond != null && Truthy(Get(getBond((string)Get(b, "bondId")), "isCore"));
                d = (cb ? 1 : 0) - (ca ? 1 : 0);
                if (d != 0) return d;
                return string.CompareOrdinal((string)Get(a, "bondId"), (string)Get(b, "bondId"));
            });
            return list;
        }

        /// <summary>人数对应的档位（降序盟约：超过上限即 0 档）。</summary>
        public static double BondTier(object count, List<object> thresholds, object maxCount = null)
        {
            double c = Finite(count) ? (double)count : 0;
            if (Finite(maxCount) && c > (double)maxCount) return 0;
            double t = 0;
            foreach (var th in thresholds ?? new List<object>())
                if (th is double td && c >= td) t += 1;
            return t;
        }

        /// <summary>下一个阈值，已满则 null。</summary>
        public static object NextThreshold(object count, List<object> thresholds)
        {
            foreach (var th in thresholds ?? new List<object>())
                if (th is double td && ToNum(count) < td) return th;
            return null;
        }

        static double ToNum(object v)
        {
            if (v is double d) return d;
            if (v is string s && double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var r)) return r;
            return double.NaN;
        }

        // ---- 成员资格 -----------------------------------------------------------------------------------

        /// <summary>变形同构体授予的盟约（`mode` 缺省 official）。</summary>
        public static List<string> GrantedBonds(List<object> items, Func<string, Dictionary<string, object>> getItem = null,
            string mode = null)
        {
            var granted = Rules.GrantedBondsByMorph(items, id => getItem != null ? getItem(id) : null, mode ?? MorphOption());
            return granted.OfType<string>().ToList();
        }

        static List<string> GrantedBondsOf(List<string> own, object items,
            Func<string, Dictionary<string, object>> getItem, Func<string, bool> hasBond, string mode = null)
        {
            var outp = new List<string>(own);
            foreach (var b in Rules.GrantedBondsByMorph(items, id => getItem != null ? getItem(id) : null,
                         mode ?? MorphOption(), hasBond))
                if (b is string s && !outp.Contains(s)) outp.Add(s);
            return outp;
        }

        /// <summary>一枚棋子的盟约：记录自己的 + 装备授予（0.4 已删除特质授予与 removed 参数）。</summary>
        public static List<string> PieceBondIds(Dictionary<string, object> chess, List<object> items,
            Func<string, Dictionary<string, object>> getItem = null, string mode = null)
        {
            var own = Arr(Get(chess, "bonds")).Where(b => b is string).Select(b => (string)b).ToList();
            return GrantedBondsOf(own, items, getItem, null, mode);
        }

        /// <summary>本局被摘除的盟约。</summary>
        public static BondStrSet RemovedBondSet(Dictionary<string, object> pub)
        {
            var set = new BondStrSet();
            foreach (var b in Arr(Get(pub, "removedBonds")))
                if (b is string s && s.Length > 0) set.Add(s);
            return set;
        }

        /// <summary>变形同构体的配对清单（装备天赋栏）。</summary>
        public static List<object> MorphPairings(List<object> itemRecs, List<object> bondRecs,
            BondStrSet off = null, List<object> carried = null, string mode = null)
        {
            var recs = Arr(itemRecs).Where(IsObj).Select(x => (Dictionary<string, object>)x).ToList();
            var byId = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var r in recs) if (Get(r, "id") is string id) byId[id] = r;
            Dictionary<string, object> GetItem(string id) => id != null && byId.TryGetValue(id, out var v) ? v : null;
            var worn = new BondStrSet();
            foreach (var b in GrantedBonds(carried, id => GetItem(id) as Dictionary<string, object>, mode)) worn.Add(b);
            var carriedIds = new BondStrSet();
            foreach (var it in Arr(carried))
            {
                object id = it is string s ? s : Get(it, "id");
                if (id is string ids) carriedIds.Add(ids);
            }
            string FamOf(Dictionary<string, object> r)
                => Get(r, "baseId") is string b && b.Length > 0 ? b : Get(r, "id") as string;

            var groups = new Dictionary<string, Dictionary<string, Dictionary<string, object>>>(StringComparer.Ordinal);
            var groupOrder = new List<string>();
            var famOrder = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (int order = 0; order < recs.Count; order++)
            {
                var r = recs[order];
                if (Truthy(Get(r, "canGiveBond"))) continue;
                if (!(Get(r, "giveBondId") is string gb) || gb.Length == 0) continue;
                if (!groups.TryGetValue(gb, out var g))
                {
                    g = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
                    groups[gb] = g;
                    groupOrder.Add(gb);
                    famOrder[gb] = new List<string>();
                }
                var fam = FamOf(r);
                if (fam == null) continue;
                if (g.TryGetValue(fam, out var e))
                {
                    ((List<object>)e["ids"]).Add(Get(r, "id"));
                    continue;
                }
                string name = Get(r, "name") is string rn && rn.Length > 0 ? rn : fam;
                g[fam] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = fam,
                    ["name"] = name,
                    ["tier"] = GameLogicShared.Int(Get(r, "tier"), 99),
                    ["order"] = (double)order,
                    ["ids"] = new List<object> { Get(r, "id") },
                };
                famOrder[gb].Add(fam);
            }

            var outp = new List<object>();
            foreach (var bRaw in Arr(bondRecs))
            {
                var b = bRaw as Dictionary<string, object>;
                if (b == null) continue;
                string bondId = Get(b, "bondId") as string;
                if (bondId == null || !groups.TryGetValue(bondId, out var g)) continue;
                bool bondWorn = worn.Has(bondId);
                var items = famOrder[bondId].Select(f => g[f]).ToList();
                items.Sort((x, y) =>
                {
                    int d = ((double)x["tier"]).CompareTo((double)y["tier"]);
                    if (d != 0) return d;
                    return ((double)x["order"]).CompareTo((double)y["order"]);
                });
                var itemOut = items.Select(e => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = e["id"], ["name"] = e["name"],
                    ["worn"] = bondWorn && ((List<object>)e["ids"]).Any(id => id is string s && carriedIds.Has(s)),
                }).ToList();
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bondId"] = bondId,
                    ["name"] = Get(b, "name") is string bn && bn.Length > 0 ? bn : bondId,
                    ["off"] = off != null && off.Has(bondId),
                    ["worn"] = bondWorn,
                    ["items"] = itemOut,
                });
            }
            return outp;
        }

        /// <summary>调和盟约 id。</summary>
        public const string HARMONY_BOND = "maniShip";

        /// <summary>场上的调和干员（按棋子去重）。</summary>
        public static List<object> HarmonyMembers(Dictionary<string, object> priv,
            Func<string, Dictionary<string, object>> getChess = null)
        {
            var outp = new List<object>();
            var seen = new HashSet<object>();
            Dictionary<string, object> C(string id) => getChess != null && id != null ? getChess(id) : null;
            foreach (var pRaw in Arr(Get(priv, "board")))
            {
                var p = pRaw as Dictionary<string, object>;
                if (p == null || !Equals(Get(p, "kind"), "chess")) continue;
                var pid = Get(p, "id");
                var c = C(pid is string ps ? ps : null);
                if (!(Get(c, "bonds") is List<object> bonds) || !bonds.Any(x => Equals(x, HARMONY_BOND))) continue;
                object baseId = Get(c, "baseId");
                if (!Truthy(baseId))
                    baseId = pid is string s ? System.Text.RegularExpressions.Regex.Replace(s, "_b$", "_a") : pid;
                if (!seen.Add(baseId)) continue;
                var name = Get(C(baseId as string), "name");
                if (!Truthy(name)) name = Get(c, "name");
                if (!Truthy(name)) name = baseId;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = baseId, ["name"] = name });
            }
            return outp;
        }

        sealed class GrantInfo
        {
            public bool on, hand;
            public List<object> items;
        }

        sealed class DiyInfo
        {
            public bool on, hand, owned;
            public Dictionary<string, object> rec;
            public Dictionary<string, object> pick;
        }

        /// <summary>盟约弹窗的成员行：可见成员 + 授予成员 + 自选棋子。</summary>
        public static List<object> BondMembers(Dictionary<string, object> bond, Dictionary<string, object> priv,
            object banned = null, Func<string, Dictionary<string, object>> getChess = null,
            Func<string, Dictionary<string, object>> getItem = null,
            Func<Dictionary<string, object>, Dictionary<string, object>> pieceRecord = null,
            string mode = null)
        {
            var bannedSet = banned is BondStrSet bs ? bs
                : banned is List<object> bl ? BondStrSet.Of(bl) : new BondStrSet();
            var members = Get(bond, "visibleMembers") is List<object> vm ? vm
                : Get(bond, "members") is List<object> mm ? mm : new List<object>();
            string bondId = Get(bond, "bondId") as string;

            Dictionary<string, object> C(string id) => getChess != null && id != null ? getChess(id) : null;
            object BaseOf(object id)
            {
                var c = C(id as string);
                var b = Get(c, "baseId");
                if (Truthy(b)) return b;
                return id is string s ? System.Text.RegularExpressions.Regex.Replace(s, "_b$", "_a") : id;
            }

            var onBoard = new HashSet<object>();
            var owned = new HashSet<object>();
            var inHand = new HashSet<object>();
            var memberSet = new HashSet<object>(members);
            var granted = new Dictionary<object, GrantInfo>();
            var grantedOrder = new List<object>();

            Dictionary<string, object> RecOf(Dictionary<string, object> p)
                => pieceRecord != null ? pieceRecord(p) : C(Get(p, "id") as string);

            bool Grants(Dictionary<string, object> p)
                => bondId != null && GrantedBondsOf(new List<string>(), Get(p, "items"), getItem, null, mode).Contains(bondId);

            bool DiyOfBond(Dictionary<string, object> rec)
                => IsObj(rec) && Get(rec, "diyFor") is string && Get(rec, "bonds") is List<object> rb && rb.Any(x => Equals(x, bondId));

            var diy = new Dictionary<string, DiyInfo>(StringComparer.Ordinal);
            var diyOrder = new List<string>();

            bool DiyOf(Dictionary<string, object> p, bool on, bool hand)
            {
                var rec = RecOf(p);
                if (!DiyOfBond(rec)) return false;
                var slot = (string)Get(rec, "diyFor");
                if (diy.TryGetValue(slot, out var g))
                {
                    g.on = g.on || on;
                    g.hand = g.hand || hand;
                    return true;
                }
                var pick = Get(p, "diy") is Dictionary<string, object> pd && Get(pd, "charId") is string
                    ? pd : null;
                Dictionary<string, object> normal;
                if (Truthy(Get(rec, "isGolden")))
                {
                    var q = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["kind"] = "chess", ["id"] = slot,
                    };
                    if (pick != null) q["diy"] = pick;
                    normal = RecOf(q);
                }
                else normal = rec;
                var chosen = DiyOfBond(normal) && Equals(Get(normal, "diyFor"), slot) ? normal : rec;
                diy[slot] = new DiyInfo { on = on, hand = hand, owned = true, rec = chosen, pick = pick };
                diyOrder.Add(slot);
                return true;
            }

            List<object> ItemIds(Dictionary<string, object> p)
                => Arr(Get(p, "items")).Select(it => it is string s ? (object)s : Get(it, "id"))
                    .Where(x => x is string).ToList();

            foreach (var pRaw in Arr(Get(priv, "board")))
            {
                var p = pRaw as Dictionary<string, object>;
                if (p == null || !Equals(Get(p, "kind"), "chess")) continue;
                var baseId = BaseOf(Get(p, "id"));
                onBoard.Add(baseId);
                owned.Add(baseId);
                if (DiyOf(p, true, false)) continue;
                if (!memberSet.Contains(baseId) && !granted.ContainsKey(baseId) && Grants(p))
                {
                    granted[baseId] = new GrantInfo { on = true, hand = false, items = ItemIds(p) };
                    grantedOrder.Add(baseId);
                }
            }
            foreach (var pair in new[] { new { list = Get(priv, "hand"), hand = true }, new { list = Get(priv, "temp"), hand = false } })
            {
                foreach (var pRaw in Arr(pair.list))
                {
                    var p = pRaw as Dictionary<string, object>;
                    if (p == null || !Equals(Get(p, "kind"), "chess")) continue;
                    var baseId = BaseOf(Get(p, "id"));
                    owned.Add(baseId);
                    if (pair.hand) inHand.Add(baseId);
                    if (DiyOf(p, false, pair.hand)) continue;
                    if (memberSet.Contains(baseId) || !Grants(p)) continue;
                    if (!granted.TryGetValue(baseId, out var g))
                    {
                        granted[baseId] = new GrantInfo { on = false, hand = pair.hand, items = ItemIds(p) };
                        grantedOrder.Add(baseId);
                    }
                    else if (pair.hand) g.hand = true;
                }
            }
            foreach (var slotId in UiDiy.DiyPicks(priv).Keys.ToList())
            {
                if (diy.ContainsKey(slotId)) continue;
                var rec = RecOf(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "chess", ["id"] = slotId });
                if (DiyOfBond(rec) && Equals(Get(rec, "diyFor"), slotId))
                {
                    diy[slotId] = new DiyInfo { on = false, hand = false, owned = false, rec = rec, pick = null };
                    diyOrder.Add(slotId);
                }
            }
            var diyBanned = new BondStrSet();
            foreach (var x in Arr(Get(priv, "diyBanned"))) if (x is string s) diyBanned.Add(s);

            var rows = new List<Dictionary<string, object>>();
            foreach (var idRaw in members)
            {
                var c = C(idRaw as string);
                var ct = Get(c, "tier");
                var cn = Get(c, "name");
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = idRaw,
                    ["tier"] = ct ?? 0.0,
                    ["name"] = cn ?? idRaw,
                    ["onBoard"] = onBoard.Contains(idRaw),
                    ["owned"] = owned.Contains(idRaw),
                    ["inHand"] = inHand.Contains(idRaw),
                    ["banned"] = bannedSet.Has(idRaw as string),
                });
            }
            foreach (var id in grantedOrder)
            {
                var g = granted[id];
                var c = C(id as string);
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["tier"] = Get(c, "tier") ?? 0.0,
                    ["name"] = Get(c, "name") ?? id,
                    ["onBoard"] = g.on,
                    ["owned"] = true,
                    ["inHand"] = g.hand,
                    ["banned"] = false,
                    ["granted"] = true,
                    ["items"] = g.items,
                });
            }
            foreach (var id in diyOrder)
            {
                var g = diy[id];
                var row = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["tier"] = Get(g.rec, "tier") ?? 0.0,
                    ["name"] = Get(g.rec, "name") ?? id,
                    ["onBoard"] = g.on,
                    ["owned"] = g.owned,
                    ["inHand"] = g.hand,
                    ["banned"] = bannedSet.Has(id) || diyBanned.Has(id),
                    ["diy"] = true,
                    ["rec"] = g.rec,
                };
                if (g.pick != null) row["pick"] = g.pick;
                rows.Add(row);
            }
            rows.Sort((a, b) =>
            {
                int d = (Truthy(b["onBoard"]) ? 1 : 0) - (Truthy(a["onBoard"]) ? 1 : 0);
                if (d != 0) return d;
                d = (Truthy(b["owned"]) ? 1 : 0) - (Truthy(a["owned"]) ? 1 : 0);
                if (d != 0) return d;
                double ta = ToNum(a["tier"]), tb = ToNum(b["tier"]);
                if (!double.IsNaN(ta) && !double.IsNaN(tb))
                {
                    d = ta.CompareTo(tb);
                    if (d != 0) return d;
                }
                return string.CompareOrdinal(Str(a["id"]), Str(b["id"]));
            });
            return rows.Cast<object>().ToList();
        }

        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            return v == null ? "null" : v.ToString();
        }

        /// <summary>成员表头人数：在场（或计手牌）。</summary>
        public static double MemberHeadCount(List<object> rows, bool countsHand = false)
        {
            double n = 0;
            foreach (var rRaw in Arr(rows))
            {
                var r = rRaw as Dictionary<string, object>;
                if (r != null && (Truthy(Get(r, "onBoard")) || (countsHand && Truthy(Get(r, "inHand"))))) n++;
            }
            return n;
        }

        /// <summary>每个盟约里被禁用的成员数。</summary>
        public static List<KeyValuePair<string, double>> BannedPerBond(List<object> bonds, List<object> bannedChess)
        {
            var banned = new BondStrSet();
            foreach (var x in Arr(bannedChess)) if (x is string s) banned.Add(s);
            var outp = new List<KeyValuePair<string, double>>();
            foreach (var bRaw in Arr(bonds))
            {
                var b = bRaw as Dictionary<string, object>;
                if (b == null) continue;
                var members = Get(b, "visibleMembers") is List<object> vm ? vm : new List<object>();
                outp.Add(new KeyValuePair<string, double>(Get(b, "bondId") as string,
                    members.Count(id => id is string s && banned.Has(s))));
            }
            return outp;
        }

        public sealed class BondSets
        {
            public readonly BondStrSet Drawn = new BondStrSet();
            public readonly BondStrSet Off = new BondStrSet();
        }

        /// <summary>本局的两种灰盟约：抽选禁用（drawn）与模式静态禁用（off；0.4 不再并入 removedBonds）。</summary>
        public static BondSets DisabledBondSets(Dictionary<string, object> pub, List<object> staticInactive = null)
        {
            var off = new BondStrSet();
            foreach (var x in Arr(staticInactive)) if (x is string s) off.Add(s);
            var src = Get(pub, "drawnDisabledBonds") is List<object> dd ? dd
                : Get(pub, "disabledBonds") is List<object> db ? db : new List<object>();
            var drawn = new BondStrSet();
            foreach (var x in src) if (x is string s && !off.Has(s)) drawn.Add(s);
            var result = new BondSets();
            foreach (var x in drawn.Items) result.Drawn.Add(x);   // 用 Add 才会填 Has 的索引
            foreach (var x in off.Items) result.Off.Add(x);
            return result;
        }

        /// <summary>简报里盟约圆盘的提示。</summary>
        public static string BriefingBondTip(string name, string state, double bannedN = 0, bool regulationCore = false)
        {
            if (state != null && regulationCore)
                return name + "：该核心盟约的干员无法出现，同属其他亮着的核心盟约的除外";
            if (state == "off") return name + "：本局禁用（该盟约不会激活）";
            if (state == "drawn" || bannedN > 0)
                return bannedN != 0
                    ? name + "：部分盟约所含干员阵容不完整（" + JsNumText(bannedN) + " 名干员无法出现）"
                    : name + "：部分盟约所含干员阵容不完整";
            return name;
        }

        static string JsNumText(double d) => GameLogicShared.JsNum(d);

        /// <summary>模式从不激活的盟约。</summary>
        public static BondStrSet ModeOffBonds(Dictionary<string, object> mode)
        {
            var set = new BondStrSet();
            if (IsObj(mode)) foreach (var x in Arr(Get(mode, "inactiveBondIds"))) if (x is string s) set.Add(s);
            return set;
        }

        /// <summary>策略围绕的、本模式关掉的盟约。</summary>
        public static List<object> BandOffBonds(Dictionary<string, object> band, BondStrSet off)
        {
            if (off == null || off.Count == 0 || !(Get(band, "bondIds") is List<object> ids)) return new List<object>();
            return ids.Where(b => b is string s && off.Has(s)).ToList();
        }

        /// <summary>策略草稿上「本局禁用××盟约」的说明行。</summary>
        public static string BandOffLine(List<object> names)
        {
            var list = Arr(names).Where(n => n is string s && s.Length > 0).ToList();
            if (list.Count == 0) return "";
            var joined = string.Concat(list.Select(n => "【" + (string)n + "】"));
            return "本局禁用" + joined + "盟约，此策略效果可能无法发挥";
        }
    }
}
