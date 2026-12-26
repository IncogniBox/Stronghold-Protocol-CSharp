// Stronghold.Sim / Placement.cs
//
// 逐行移植自 public/js/ui/gameLogic/placement.js 的纯逻辑：部署地图（deployMap / deploySets / effectiveStage）、
// 每玩家地形覆盖（stageOverrides）、放置上下文（placementContext）、可放置判定（canPlace）、
// 装备替换 / 合成判定（equipReplaces / equipMerges）、拖拽高亮与意图（boardTargets / dropIntent / dropFailureReason）。
// 视图与网络发送留在表现层。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed class PlacementEntry
    {
        public Dictionary<string, object> piece;
        public string area;      // board | hand | temp
        public double? row, col, idx;
    }

    public sealed class DeploySets
    {
        public HashSet<string> melee = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> ranged = new HashSet<string>(StringComparer.Ordinal);
    }

    public sealed class PlacementResult
    {
        public bool ok;
        public string action, reason, code;
    }

    /// <summary>一张图上的部署分类（保持 JS Map 的插入顺序）。</summary>
    public sealed class DeployMap
    {
        readonly List<string> order = new List<string>();
        readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        public int Count => map.Count;
        public bool Has(string k) => map.ContainsKey(k);
        public string Get(string k) => map.TryGetValue(k, out var v) ? v : null;
        public void Set(string k, string v)
        {
            if (map.ContainsKey(k)) map[k] = v;
            else { map[k] = v; order.Add(k); }
        }
        public void Delete(string k)
        {
            if (map.Remove(k)) order.Remove(k);
        }
        public IEnumerable<KeyValuePair<string, string>> Entries()
            => order.Where(map.ContainsKey).Select(k => new KeyValuePair<string, string>(k, map[k])).ToList();
    }

    public sealed class PlacementCtx
    {
        public Dictionary<string, object> priv;
        public Dictionary<object, PlacementEntry> pieces = new Dictionary<object, PlacementEntry>();
        public Dictionary<string, PlacementEntry> boardAt = new Dictionary<string, PlacementEntry>(StringComparer.Ordinal);
        public Dictionary<object, PlacementEntry> handAt = new Dictionary<object, PlacementEntry>();
        public DeploySets deploy;
        public double cap, count;
        public string field;
        public bool editable;
        public Func<object, object> getChess, getToken, getItem, getEffect;
        public Dictionary<string, object> backups;
        public HashSet<string> chestTiles = new HashSet<string>(StringComparer.Ordinal);
        public double? equipPerChess;
        public bool equipHand;
        public string morphMode = "official";
    }

    public static class Placement
    {
        static readonly HashSet<string> OBSTACLE_ROLES = new HashSet<string>(StringComparer.Ordinal) { "crate", "mound" };
        static readonly HashSet<string> PLATFORM_ROLES = new HashSet<string>(StringComparer.Ordinal) { "platform" };
        static readonly HashSet<string> WATER_PLATFORM_ROLES = new HashSet<string>(StringComparer.Ordinal) { "waterPlatform" };
        public static readonly HashSet<string> PROMOTE_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "use_equip_upgrade_char", "equip_round_start_upgrade_char",
        };
        static readonly Regex ChoiceRef = new Regex("^(?:choice:)?([^:#]+)#\\d+$", RegexOptions.Compiled);

        /// <summary>页面级装备位策略（bonds.setMorphSlotPolicy 写入；缺省官方档）。</summary>
        static MorphSlotPolicy _slotPolicy = MorphSlots.OFFICIAL_SLOT_POLICY;
        public static void SetSlotPolicy(object option) => _slotPolicy = MorphSlots.MorphSlotPolicyOf(option);
        public static MorphSlotPolicy SlotPolicy() => _slotPolicy;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static string Key(double r, double c) => GameLogicShared.TileKey(r, c);

        static bool InField(double r, double c)
            => r >= Geo.FIELD.r0 && r <= Geo.FIELD.r1 && c >= Geo.FIELD.c0 && c <= Geo.FIELD.c1;

        static DeployMap DeployMapOf(Dictionary<string, object> stage, Dictionary<string, object> deviceOverrides,
            Dictionary<string, object> tileOverrides, string field)
        {
            var map = new DeployMap();
            var rows = Get(stage, "rows") as List<object>;
            var legend = Get(stage, "tiles") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            for (int r = Geo.FIELD.r0; r <= Geo.FIELD.r1; r++)
                for (int c = Geo.FIELD.c0; c <= Geo.FIELD.c1; c++)
                {
                    var t = CameraLogic.FieldTile(field, r, c);
                    int sr = t[0], sc = t[1];
                    string line = rows != null && sr >= 0 && sr < rows.Count && rows[sr] is string ls ? ls : null;
                    string cls = null;
                    if (line != null)
                    {
                        string g = sc >= 0 && sc < line.Length ? line[sc].ToString() : null;
                        Dictionary<string, object> def = null;
                        if (g != null && legend.TryGetValue(g, out var tv)) def = tv as Dictionary<string, object>;
                        if (def != null)
                        {
                            var b = Get(def, "buildable");
                            var height = Get(def, "height");
                            if (Equals(height, "LOW") && (Equals(b, "ALL") || Equals(b, "MELEE"))) cls = "melee";
                            else if ((Equals(height, "HIGH") && (Equals(b, "ALL") || Equals(b, "RANGED")))
                                || (Equals(height, "LOW") && Equals(b, "RANGED"))) cls = "ranged";
                        }
                    }
                    else if (stage == null) cls = c == 9 ? null : "melee";
                    if (cls != null) map.Set(Key(r, c), cls);
                }
            var devices = Get(stage, "devices") as List<object> ?? new List<object>();
            foreach (var dRaw in devices)
            {
                if (!(dRaw is Dictionary<string, object> d) || !(Get(d, "pos") is List<object> pos) || pos.Count < 2) continue;
                var bt = CameraLogic.BoardTileOf(field, (int)Convert.ToDouble(pos[0]), (int)Convert.ToDouble(pos[1]));
                if (!InField(bt[0], bt[1])) continue;
                bool active;
                var alias = Get(d, "alias");
                if (alias != null && deviceOverrides != null && deviceOverrides.ContainsKey(Convert.ToString(alias)))
                    active = Truthy(deviceOverrides[Convert.ToString(alias)]);
                else if (Get(d, "active") is bool ba) active = ba;
                else active = !Truthy(Get(d, "hidden"));
                if (!active) continue;
                string role = Get(d, "role") as string;
                string k = Key(bt[0], bt[1]);
                if (role != null && OBSTACLE_ROLES.Contains(role)) map.Delete(k);
                else if (role != null && PLATFORM_ROLES.Contains(role)) map.Set(k, "ranged");
                else if (role != null && WATER_PLATFORM_ROLES.Contains(role)) map.Set(k, "melee");
            }
            if (tileOverrides != null)
                foreach (var kv in tileOverrides)
                {
                    var parts = kv.Key.Split(',');
                    double r = parts.Length > 0 && double.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var rr) ? rr : double.NaN;
                    double c = parts.Length > 1 && double.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var cc) ? cc : double.NaN;
                    if (!InField(r, c)) continue;
                    string v = kv.Value as string;
                    if (v == "melee" || v == "ranged") map.Set(Key(r, c), v);
                    else if (v == "none") map.Delete(Key(r, c));
                }
            return map;
        }

        /// <summary>JS deployMap(stage, { deviceOverrides, tileOverrides, field }) 的入口。</summary>
        public static DeployMap DeployMapFor(Dictionary<string, object> stage, Dictionary<string, object> o)
        {
            var dev = Get(o, "deviceOverrides") as Dictionary<string, object>;
            var tiles = Get(o, "tileOverrides") as Dictionary<string, object>;
            string field = Get(o, "field") as string ?? "normal";
            return DeployMapOf(stage, dev, tiles, field);
        }

        /// <summary>己方普通场的可部署格（棋盘坐标）：数据里的 deployTiles，或从图例 + 装置现推。</summary>
        public static DeploySets DeploySetsOf(Dictionary<string, object> stage, string field = "normal",
            Dictionary<string, object> overrides = null)
        {
            var melee = new HashSet<string>(StringComparer.Ordinal);
            var ranged = new HashSet<string>(StringComparer.Ordinal);
            var dev = IsObj(Get(overrides, "deviceOverrides")) ? Get(overrides, "deviceOverrides") as Dictionary<string, object>
                : new Dictionary<string, object>(StringComparer.Ordinal);
            var tiles = IsObj(Get(overrides, "tileOverrides")) ? Get(overrides, "tileOverrides") as Dictionary<string, object>
                : new Dictionary<string, object>(StringComparer.Ordinal);
            if (field != "normal")
            {
                foreach (var kv in DeployMapOf(stage, dev, tiles, field).Entries())
                {
                    ranged.Add(kv.Key);
                    if (kv.Value == "melee") melee.Add(kv.Key);
                }
                return new DeploySets { melee = melee, ranged = ranged };
            }
            var dt = Get(Get(stage, "deployTiles") as Dictionary<string, object>, "normal") as Dictionary<string, object>;
            if (dt != null && Get(dt, "melee") is List<object> dmelee)
            {
                foreach (var tRaw in dmelee)
                {
                    if (!(tRaw is List<object> t) || t.Count < 2) continue;
                    double r = Convert.ToDouble(t[0]), c = Convert.ToDouble(t[1]);
                    if (InField(r, c)) { melee.Add(Key(r, c)); ranged.Add(Key(r, c)); }
                }
                foreach (var tRaw in Get(dt, "rangedOnly") as List<object> ?? new List<object>())
                {
                    if (!(tRaw is List<object> t) || t.Count < 2) continue;
                    double r = Convert.ToDouble(t[0]), c = Convert.ToDouble(t[1]);
                    if (InField(r, c)) ranged.Add(Key(r, c));
                }
                return new DeploySets { melee = melee, ranged = ranged };
            }
            var rows = Get(stage, "rows") as List<object> ?? new List<object>();
            var tilesLegend = Get(stage, "tiles") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            for (int r = Geo.FIELD.r0; r <= Geo.FIELD.r1; r++)
            {
                string line = r >= 0 && r < rows.Count && rows[r] is string ls ? ls : "";
                for (int c = Geo.FIELD.c0; c <= Geo.FIELD.c1; c++)
                {
                    string g = c >= 0 && c < line.Length ? line[c].ToString() : null;
                    var tdef = g != null && tilesLegend.TryGetValue(g, out var tv) ? tv as Dictionary<string, object> : null;
                    if (tdef == null) continue;
                    string k = Key(r, c);
                    var height = Get(tdef, "height");
                    var b = Get(tdef, "buildable");
                    if (Equals(height, "LOW") && (Equals(b, "ALL") || Equals(b, "MELEE"))) { melee.Add(k); ranged.Add(k); }
                    else if (Equals(b, "ALL") || Equals(b, "RANGED")) ranged.Add(k);
                }
            }
            return new DeploySets { melee = melee, ranged = ranged };
        }

        static bool HasKeys(Dictionary<string, object> o) => o != null && o.Count > 0;

        /// <summary>把地形覆盖折进关卡：装置 active 改写、deployTiles.normal 重算；没有覆盖时原样返回。</summary>
        public static Dictionary<string, object> EffectiveStage(Dictionary<string, object> stage,
            Dictionary<string, object> overrides = null)
        {
            var dev = Get(overrides, "deviceOverrides") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var tiles = Get(overrides, "tileOverrides") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (stage == null || (!HasKeys(dev) && !HasKeys(tiles))) return stage;
            var devices = new List<object>();
            foreach (var dRaw in Get(stage, "devices") as List<object> ?? new List<object>())
            {
                if (dRaw is Dictionary<string, object> d && Get(d, "alias") != null
                    && dev.ContainsKey(Convert.ToString(Get(d, "alias"))))
                {
                    var copy = new Dictionary<string, object>(d, StringComparer.Ordinal)
                    {
                        ["active"] = Truthy(dev[Convert.ToString(Get(d, "alias"))]),
                    };
                    devices.Add(copy);
                }
                else devices.Add(dRaw);
            }
            var map = DeployMapOf(stage, dev, tiles, "normal");
            var melee = new List<object>();
            var rangedOnly = new List<object>();
            foreach (var kv in map.Entries())
            {
                var parts = kv.Key.Split(',');
                double r = double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                double c = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                (kv.Value == "melee" ? melee : rangedOnly).Add(new List<object> { r, c });
            }
            var dt = new Dictionary<string, object>(
                Get(stage, "deployTiles") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal)
            {
                ["normal"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["melee"] = melee, ["rangedOnly"] = rangedOnly,
                },
            };
            var outp = new Dictionary<string, object>(stage, StringComparer.Ordinal)
            {
                ["devices"] = devices, ["deployTiles"] = dt,
            };
            return outp;
        }

        /// <summary>按 uid 索引自己的棋子 / 手牌 / 临时区。</summary>
        public static Dictionary<object, PlacementEntry> IndexPieces(Dictionary<string, object> priv)
        {
            var map = new Dictionary<object, PlacementEntry>();
            foreach (var pRaw in Get(priv, "board") as List<object> ?? new List<object>())
            {
                if (!(pRaw is Dictionary<string, object> p) || !IsInt(Get(p, "uid"))) continue;
                map[Get(p, "uid")] = new PlacementEntry
                {
                    piece = p, area = "board", row = Get(p, "row") as double?, col = Get(p, "col") as double?,
                };
            }
            var hand = Get(priv, "hand") as List<object>;
            if (hand != null)
                for (int idx = 0; idx < hand.Count; idx++)
                {
                    if (!(hand[idx] is Dictionary<string, object> p) || !IsInt(Get(p, "uid"))) continue;
                    map[Get(p, "uid")] = new PlacementEntry { piece = p, area = "hand", idx = idx };
                }
            var temp = Get(priv, "temp") as List<object>;
            if (temp != null)
                for (int idx = 0; idx < temp.Count; idx++)
                {
                    if (!(temp[idx] is Dictionary<string, object> p) || !IsInt(Get(p, "uid"))) continue;
                    map[Get(p, "uid")] = new PlacementEntry { piece = p, area = "temp", idx = idx };
                }
            return map;
        }

        /// <summary>每玩家的地形 / 装置覆盖（机变卡）。</summary>
        public static (Dictionary<string, object> deviceOverrides, Dictionary<string, object> tileOverrides) StageOverrides(
            Dictionary<string, object> priv, Func<object, object> getEffect = null)
        {
            var deviceOverrides = new Dictionary<string, object>(StringComparer.Ordinal);
            var tileOverrides = new Dictionary<string, object>(StringComparer.Ordinal);
            var dv = Get(priv, "deviceOverrides") as Dictionary<string, object>;
            var tv = Get(priv, "tileOverrides") as Dictionary<string, object>;
            if (dv != null || tv != null)
            {
                if (dv != null) foreach (var kv in dv) deviceOverrides[kv.Key] = Truthy(kv.Value);
                if (tv != null) foreach (var kv in tv) if (kv.Value is string s) tileOverrides[kv.Key] = s;
                return (deviceOverrides, tileOverrides);
            }
            foreach (var eRaw in Get(priv, "effects") as List<object> ?? new List<object>())
            {
                if (!(eRaw is Dictionary<string, object> e)) continue;
                var id = Get(e, "id") as string;
                var m = id != null ? ChoiceRef.Match(id) : null;
                if (m == null || !m.Success) continue;
                var eff = getEffect?.Invoke(m.Groups[1].Value) as Dictionary<string, object>;
                foreach (var bRaw in Get(eff, "buffs") as List<object> ?? new List<object>())
                {
                    if (!(bRaw is Dictionary<string, object> b)) continue;
                    if (!Equals(Get(b, "key"), "auto_chess_change_map")) continue;
                    if (!(Get(b, "bb") is Dictionary<string, object> bb)) continue;
                    foreach (var kv in bb)
                        if (kv.Key.Contains("#")) deviceOverrides[kv.Key] = Num(kv.Value) != 0;
                }
            }
            return (deviceOverrides, tileOverrides);
        }

        static double Num(object v)
        {
            switch (v)
            {
                case null: return 0;
                case bool b: return b ? 1 : 0;
                case double d: return d;
                case string s:
                    return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) ? p
                        : (s.Trim().Length == 0 ? 0 : double.NaN);
                default: return double.NaN;
            }
        }

        /// <summary>建立 canPlace 用的放置上下文。</summary>
        public static PlacementCtx PlacementContext(Dictionary<string, object> priv, Dictionary<string, object> stage,
            bool editable, string field = "normal", Func<object, object> getChess = null, Func<object, object> getToken = null,
            Func<object, object> getItem = null, Func<object, object> getEffect = null,
            Dictionary<string, object> backups = null, string morphMode = "official",
            Dictionary<string, object> config = null)
        {
            var ctx = new PlacementCtx
            {
                priv = priv, getChess = getChess ?? (_ => null), getToken = getToken ?? (_ => null),
                getItem = getItem ?? (_ => null), getEffect = getEffect ?? (_ => null),
                backups = backups, field = field, editable = editable,
                morphMode = morphMode == "plus" ? "plus" : "official",
            };
            ctx.pieces = IndexPieces(priv);
            foreach (var e in ctx.pieces.Values)
            {
                if (e.area == "board") ctx.boardAt[Key(e.row ?? double.NaN, e.col ?? double.NaN)] = e;
                else if (e.area == "hand") ctx.handAt[e.idx ?? double.NaN] = e;
            }
            ctx.cap = IsInt(Get(priv, "deployCap")) ? (double)Get(priv, "deployCap") : 8;
            double deployed = 0;
            foreach (var e in ctx.pieces.Values)
                if (e.area == "board" && Equals(Get(e.piece, "kind"), "chess")) deployed += 1;
            ctx.count = IsInt(Get(priv, "deployCount")) ? (double)Get(priv, "deployCount") : deployed;
            var ov = StageOverrides(priv, ctx.getEffect);
            var ovDict = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["deviceOverrides"] = ov.deviceOverrides, ["tileOverrides"] = ov.tileOverrides,
            };
            ctx.deploy = field == "bossL" || field == "bossR"
                ? DeploySetsOf(stage, field, ovDict)
                : DeploySetsOf(EffectiveStage(stage, ovDict), "normal",
                    new Dictionary<string, object>(StringComparer.Ordinal));
            // “模拟宝藏”占格：prepMapChars 是只读预览，那一格不算可部署
            foreach (var uRaw in Get(priv, "prepMapChars") as List<object> ?? new List<object>())
            {
                if (!(uRaw is Dictionary<string, object> u)) continue;
                if (!Equals(Get(u, "defId"), "enemy_9038_achest")) continue;
                if (!IsInt(Get(u, "y")) || !IsInt(Get(u, "x"))) continue;
                ctx.chestTiles.Add(Key((double)Get(u, "y"), (double)Get(u, "x")));
            }
            var economy = Get(config, "economy") as Dictionary<string, object>;
            var ecoPer = Get(economy, "equipPerChess");
            if (IsInt(ecoPer)) ctx.equipPerChess = (double)ecoPer;
            var version = Get(config, "version") as Dictionary<string, object>;
            var rules = Get(version, "rules") as Dictionary<string, object>;
            ctx.equipHand = Equals(Get(rules, "equipHand"), true);
            return ctx;
        }

        /// <summary>棋子的部署位（MELEE / RANGED / ALL / HIGH）；发明返回 null。</summary>
        public static string PiecePosition(PlacementCtx ctx, Dictionary<string, object> piece)
        {
            if (piece == null) return null;
            var kind = Get(piece, "kind");
            if (Equals(kind, "chess"))
            {
                var chess = ctx.getChess(Get(piece, "id")) as Dictionary<string, object>;
                var rec = (UiStandIn.FieldsStandIn(ctx.priv, chess) ? UiStandIn.StandInOf(chess, ctx.backups) : null) ?? chess;
                if (HighGround.MeleeOnHighGround(rec)) return "ALL";
                return Equals(Get(rec, "position"), "MELEE") ? "MELEE" : "RANGED";
            }
            if (Equals(kind, "token"))
            {
                var t = ctx.getToken(Get(piece, "id")) as Dictionary<string, object>;
                if (Equals(Get(t, "rangedTilesOnly"), true)) return "HIGH";
                return Equals(Get(t, "position"), "MELEE") ? "MELEE" : "RANGED";
            }
            return null;
        }

        /// <summary>单位能否站在该棋盘格。</summary>
        public static bool TileAllows(PlacementCtx ctx, Dictionary<string, object> piece, double row, double col)
        {
            var pos = PiecePosition(ctx, piece);
            if (pos == null) return false;
            string k = Key(row, col);
            if (ctx.chestTiles != null && ctx.chestTiles.Contains(k)) return false;
            if (pos == "HIGH") return ctx.deploy.ranged.Contains(k) && !ctx.deploy.melee.Contains(k);
            return pos == "MELEE" ? ctx.deploy.melee.Contains(k) : ctx.deploy.ranged.Contains(k);
        }

        /// <summary>范围绑定的召唤物（只能部署在召唤者攻击范围内）可站的格；不适用返回 null。</summary>
        public static HashSet<string> SummonRange(PlacementCtx ctx, Dictionary<string, object> piece, PlacementEntry owner = null)
        {
            if (piece == null || !Equals(Get(piece, "kind"), "token")) return null;
            var grid = SummonPlacement.SummonPlacementGrid(Get(piece, "id"));
            var token = ctx?.getToken?.Invoke(Get(piece, "id")) as Dictionary<string, object>;
            if (grid == null && !Equals(Get(token, "ownerRange"), true)) return null;
            return OwnerRangeOf(ctx, piece, owner, grid);
        }

        /// <summary>范围外召唤物（战术锚点）不能站的格；不适用返回 null。</summary>
        public static HashSet<string> SummonExcluded(PlacementCtx ctx, Dictionary<string, object> piece, PlacementEntry owner = null)
        {
            if (piece == null || !Equals(Get(piece, "kind"), "token")) return null;
            var token = ctx?.getToken?.Invoke(Get(piece, "id")) as Dictionary<string, object>;
            if (!Equals(Get(token, "ownerRangeOutside"), true)) return null;
            return OwnerRangeOf(ctx, piece, owner, null);
        }

        static HashSet<string> OwnerRangeOf(PlacementCtx ctx, Dictionary<string, object> piece,
            PlacementEntry owner = null, List<object> placementGrid = null)
        {
            var at = owner;
            if (at == null)
                foreach (var e in ctx.boardAt.Values)
                    if (Equals(Get(e.piece, "uid"), Get(piece, "ownerUid")) && Equals(Get(e.piece, "kind"), "chess"))
                    { at = e; break; }
            var rec = at != null ? ctx.getChess(Get(at.piece, "id")) as Dictionary<string, object> : null;
            if (rec == null) return null;
            List<object> grid = null;
            try
            {
                if (placementGrid != null) grid = placementGrid;
                else
                {
                    var dr = UiStandIn.DeployedRecord(rec, ctx.priv, ctx.getChess, ctx.backups) ?? rec;
                    var cells = LoadoutRecord.AttackRangeGrid(dr);
                    grid = cells?.Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList();
                }
            }
            catch { /* 数据本身的范围 */ }
            var useGrid = grid ?? Get(rec, "rangeGrid") as List<object>;
            var tiles = Facing.RangeTiles(useGrid, at.row ?? 0, at.col ?? 0, Facing.PieceDir(at.piece));
            var outp = new HashSet<string>(StringComparer.Ordinal);
            foreach (var tRaw in tiles)
            {
                var t = (List<object>)tRaw;
                outp.Add(Key((double)t[0], (double)t[1]));
            }
            return outp;
        }

        static bool UnitAllowed(PlacementCtx ctx, Dictionary<string, object> piece, double row, double col, PlacementEntry owner = null)
        {
            if (!TileAllows(ctx, piece, row, col)) return false;
            string k = Key(row, col);
            var range = SummonRange(ctx, piece, owner);
            if (range != null && !range.Contains(k)) return false;
            var outr = SummonExcluded(ctx, piece, owner);
            return outr == null || !outr.Contains(k);
        }

        static PlacementResult No(string code, string reason) => new PlacementResult { ok = false, code = code, reason = reason };

        /// <summary>落子合法性（镜像服务端 canPlace）。</summary>
        public static PlacementResult CanPlace(PlacementCtx ctx, double uid, Dictionary<string, object> target)
        {
            if (ctx == null || !ctx.editable) return No("WRONG_PHASE", "当前阶段无法进行该操作");
            var src = ctx.pieces.TryGetValue(uid, out var s) ? s : null;
            if (src == null) return No("BAD_TARGET", "找不到该单位");
            if (target == null) return No("BAD_TILE", "无法部署在该位置");
            var piece = src.piece;
            var itemRec = ctx.getItem?.Invoke(Get(piece, "id")) as Dictionary<string, object>;
            bool isMagic = Equals(Get(piece, "kind"), "item") && Equals(Get(itemRec, "itemType"), "MAGIC");
            var area = Get(target, "area");

            if (Equals(area, "temp") && ctx.equipHand)
            {
                if (!Equals(Get(piece, "kind"), "item")) return No("BAD_TILE", "装备区只能放入装备");
                var idxObj = Get(target, "idx");
                double idx = IsInt(idxObj) ? (double)idxObj : double.NaN;
                if (double.IsNaN(idx) || idx < 0 || idx >= Geo.TEMP_SIZE) return No("BAD_TILE", "无法放置在该位置");
                if (src.area == "temp" && src.idx.HasValue && src.idx.Value == idx) return No("ALREADY", "位置未变化");
                var tempList = Get(ctx.priv, "temp") as List<object>;
                bool occupied = tempList != null && idx < tempList.Count && tempList[(int)idx] != null;
                return new PlacementResult { ok = true, action = occupied ? "swap" : "move" };
            }

            if (Equals(area, "hand"))
            {
                var idxObj = Get(target, "idx");
                double idx = IsInt(idxObj) ? (double)idxObj : double.NaN;
                if (double.IsNaN(idx) || idx < 0 || idx >= Geo.HAND_SIZE) return No("BAD_TILE", "无法放置在该位置");
                if (src.area == "hand" && src.idx.HasValue && src.idx.Value == idx) return No("ALREADY", "位置未变化");
                var occ = ctx.handAt.TryGetValue(idx, out var oe) ? oe : null;
                if (ctx.equipHand && Equals(Get(piece, "kind"), "item")
                    && (occ == null || !Equals(Get(occ.piece, "kind"), "chess")))
                    return No("BAD_TILE", "装备只能放入装备区");
                if (occ == null) return new PlacementResult { ok = true, action = "move" };
                if (Equals(Get(piece, "kind"), "item"))
                {
                    if (Equals(Get(occ.piece, "kind"), "chess"))
                        return isMagic ? No("BAD_TARGET", "该道具需要放置在战场上使用") : EquipCheck(ctx, piece, occ.piece);
                    return new PlacementResult { ok = true, action = "swap" };
                }
                if (src.area == "board")
                {
                    if (Equals(Get(piece, "kind"), "token")) return new PlacementResult { ok = true, action = "move" };
                    if (Equals(Get(occ.piece, "kind"), "chess"))
                    {
                        if (!TileAllows(ctx, occ.piece, src.row ?? 0, src.col ?? 0))
                            return No("BAD_TILE", "交换后的单位无法部署在原位置");
                        return new PlacementResult { ok = true, action = "swap" };
                    }
                    bool free = false;
                    for (int i = 0; i < Geo.HAND_SIZE; i++)
                    {
                        var p = ctx.handAt.TryGetValue((double)i, out var he) ? he.piece : null;
                        if (p == null || (Equals(Get(p, "kind"), "token") && Equals(Get(p, "ownerUid"), Get(piece, "uid"))))
                        { free = true; break; }
                    }
                    return free ? new PlacementResult { ok = true, action = "move" } : No("HAND_FULL", "整备区已满");
                }
                return new PlacementResult { ok = true, action = "swap" };
            }

            if (Equals(area, "board"))
            {
                var rowObj = Get(target, "row");
                var colObj = Get(target, "col");
                if (!IsInt(rowObj) || !IsInt(colObj)) return No("BAD_TILE", "无法部署在该位置");
                double row = (double)rowObj, col = (double)colObj;
                if (!InField(row, col)) return No("BAD_TILE", "无法部署在该位置");
                string k = Key(row, col);
                var occ = ctx.boardAt.TryGetValue(k, out var oe) ? oe : null;
                if (Equals(Get(piece, "kind"), "item"))
                {
                    if (isMagic) return new PlacementResult { ok = true, action = "art" };
                    if (occ == null) return No("BAD_TARGET", "请将装备拖拽至干员身上");
                    return EquipCheck(ctx, piece, occ.piece);
                }
                if (src.area == "board" && src.row.HasValue && src.col.HasValue && src.row.Value == row && src.col.Value == col)
                    return new PlacementResult { ok = true, action = "orient" };
                if (!TileAllows(ctx, piece, row, col))
                {
                    bool deployable = ctx.deploy.ranged.Contains(k);
                    var pos = PiecePosition(ctx, piece);
                    return No("BAD_TILE", deployable && pos == "MELEE" ? "近战单位只能部署在地面"
                        : deployable && pos == "HIGH" ? "只能部署在远程位" : "无法部署在该位置");
                }
                PlacementEntry ownerSwap = src.area == "board" && occ != null && Equals(Get(occ.piece, "uid"), Get(piece, "ownerUid"))
                    ? new PlacementEntry { row = src.row, col = src.col, piece = occ.piece }
                    : null;
                var range = SummonRange(ctx, piece, ownerSwap);
                if (range != null && !range.Contains(k))
                    return No("BAD_TILE", SummonPlacement.SummonPlacementGrid(Get(piece, "id")) != null
                        ? "只能部署在召唤者相邻四格" : "只能部署在召唤者攻击范围内");
                var outr = SummonExcluded(ctx, piece, ownerSwap);
                if (outr != null && outr.Contains(k)) return No("BAD_TILE", "只能部署在召唤者攻击范围外");
                if (src.area == "board")
                {
                    bool ownSummon = occ != null && Equals(Get(occ.piece, "kind"), "token")
                        && Equals(Get(occ.piece, "ownerUid"), Get(piece, "uid"));
                    if (occ != null && !ownSummon && !UnitAllowed(ctx, occ.piece, src.row ?? 0, src.col ?? 0))
                        return No("BAD_TILE", "交换后的单位无法部署在原位置");
                    return new PlacementResult { ok = true, action = occ != null ? "swap" : "move" };
                }
                if (Equals(Get(piece, "kind"), "token"))
                {
                    if (occ != null) return No("BAD_TILE", "该位置已有单位");
                    bool ownerDeployed = ctx.boardAt.Values.Any(e => Equals(Get(e.piece, "uid"), Get(piece, "ownerUid")));
                    if (IsInt(Get(piece, "ownerUid")) && !ownerDeployed) return No("BAD_TARGET", "召唤者尚未部署");
                    return new PlacementResult { ok = true, action = "move" };
                }
                if ((occ == null || !Equals(Get(occ.piece, "kind"), "chess")) && ctx.count >= ctx.cap)
                    return No("BOARD_FULL", "已达到部署上限");
                return new PlacementResult { ok = true, action = occ != null ? "swap" : "move" };
            }
            return No("BAD_TILE", "无法放置在该位置");
        }

        static PlacementResult EquipCheck(PlacementCtx ctx, Dictionary<string, object> itemPiece, Dictionary<string, object> targetPiece)
        {
            var item = ctx.getItem?.Invoke(Get(itemPiece, "id")) as Dictionary<string, object>;
            if (Equals(Get(item, "itemType"), "MAGIC"))
                return new PlacementResult { ok = false, code = "BAD_TARGET", reason = "该道具需要放置在战场上使用" };
            if (targetPiece == null || !Equals(Get(targetPiece, "kind"), "chess"))
                return new PlacementResult { ok = false, code = "BAD_TARGET", reason = "装备只能配发给干员" };
            if (ItemRules.ItemForbidsDiy(item) && ItemRules.ChessIsDiy(ctx.getChess?.Invoke(Get(targetPiece, "id"))))
                return new PlacementResult { ok = false, code = "BAD_TARGET", reason = "无法装备给自选干员" };
            return new PlacementResult { ok = true, action = "equip" };
        }

        static bool ConsumedOnEquip(Dictionary<string, object> item)
            => Get(item, "kind") is string k && k.StartsWith("consume_on_equip", StringComparison.Ordinal);

        /// <summary>官方每形态装备容量（itemRules.equipmentCapacity）。</summary>
        static double EquipmentCapacity(Dictionary<string, object> rec, double? fallback)
        {
            var slots = Get(rec, "equipSlotNum");
            if (IsInt(slots) && (double)slots > 0) return (double)slots;
            return fallback.HasValue && IsInt(fallback.Value) && fallback.Value > 0 ? fallback.Value : 2;
        }

        /// <summary>装备格满时是否弹出替换对话框。</summary>
        public static bool EquipReplaces(PlacementCtx ctx, double uid, Dictionary<string, object> targetPiece)
        {
            var items = Get(targetPiece, "items") as List<object>;
            var targetRec = ctx.getChess?.Invoke(Get(targetPiece, "id")) as Dictionary<string, object>;
            double cap = EquipmentCapacity(targetRec, ctx.equipPerChess);
            Func<object, object> getItem = ctx.getItem;
            if (ctx.morphMode == "plus")
            {
                if (items == null) return false;
                var policy = MorphSlots.PLUS_SLOT_POLICY;
                var incoming = getItem?.Invoke(Get(ctx.pieces.TryGetValue(uid, out var ent0) ? ent0.piece : null, "id")) as Dictionary<string, object>;
                // 变形不占格，永远不弹替换（JS policy.occupies(incoming) 直接看记录本身）
                if (incoming != null && MorphSlots.IsMorphCarrier(incoming)) return false;
                if (policy.slotsUsed(items, getItem) < policy.slotCap(cap)) return false;
            }
            else if (items == null || items.Count < cap) return false;
            var piece = ctx.pieces.TryGetValue(uid, out var ent) ? ent.piece : null;
            var rec = ctx.getItem?.Invoke(Get(piece, "id")) as Dictionary<string, object>;
            if (!ConsumedOnEquip(rec)) return !EquipMerges(ctx, uid);
            bool promotes = Get(rec, "buffs") is List<object> buffs
                && buffs.Any(b => b is Dictionary<string, object> bd && PROMOTE_KEYS.Contains(Get(bd, "key") as string));
            return !(promotes && Truthy(Get(targetPiece, "golden")));
        }

        /// <summary>装上去会不会完成一次装备合成（服务端改为合成，不触发替换）。</summary>
        public static bool EquipMerges(PlacementCtx ctx, double uid, double itemMergeCount = 2)
        {
            var piece = ctx?.pieces != null && ctx.pieces.TryGetValue(uid, out var ent) ? ent.piece : null;
            if (piece == null || !Equals(Get(piece, "kind"), "item")) return false;
            var rec = ctx.getItem?.Invoke(Get(piece, "id")) as Dictionary<string, object>;
            if (rec == null || Truthy(Get(rec, "isGolden")) || !Equals(Get(rec, "itemType"), "EQUIP") || !Truthy(Get(rec, "mergeable")))
                return false;
            double n = IsInt(Get(rec, "upgradeNum")) ? (double)Get(rec, "upgradeNum") : itemMergeCount;
            var upgradeId = Truthy(Get(rec, "upgradeChessId")) ? Get(rec, "upgradeChessId") : Get(rec, "goldenId");
            if (!(n > 1 && n < 100) || !Truthy(ctx.getItem?.Invoke(upgradeId))) return false;
            double have = 0;
            foreach (var e in ctx.pieces.Values)
            {
                var p = e.piece;
                if (!Equals(Get(p, "uid"), uid) && Equals(Get(p, "kind"), "item")
                    && Equals(Get(p, "id"), Get(piece, "id"))) have += 1;
                if (Equals(Get(p, "kind"), "chess") && Get(p, "items") is List<object> its)
                    foreach (var itRaw in its)
                        if (itRaw is Dictionary<string, object> it && Equals(Get(it, "id"), Get(piece, "id"))
                            && !Equals(Get(it, "uid"), uid)) have += 1;
            }
            return have + 1 >= n;
        }

        /// <summary>拖动时的合法 / 非法棋盘格。</summary>
        public static (List<object> legal, List<object> illegal) BoardTargets(PlacementCtx ctx, double uid)
        {
            var legal = new List<object>();
            var illegal = new List<object>();
            if (ctx?.pieces == null || !ctx.pieces.ContainsKey(uid)) return (legal, illegal);
            for (int r = Geo.FIELD.r0; r <= Geo.FIELD.r1; r++)
                for (int c = Geo.FIELD.c0; c <= Geo.FIELD.c1; c++)
                {
                    string k = Key(r, c);
                    if (!ctx.deploy.ranged.Contains(k) && !ctx.boardAt.ContainsKey(k)) continue;
                    var res = CanPlace(ctx, uid, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["area"] = "board", ["row"] = (double)r, ["col"] = (double)c,
                    });
                    (res.ok ? legal : illegal).Add(new List<object> { (double)r, (double)c });
                }
            return (legal, illegal);
        }

        /// <summary>落子的 g.* 意图（null = 无 / 非法）。</summary>
        public static Dictionary<string, object> DropIntent(PlacementCtx ctx, double uid, Dictionary<string, object> target)
        {
            var res = CanPlace(ctx, uid, target);
            if (!res.ok) return null;
            if (res.action == "art")
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "g.art",
                    ["fields"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["itemUid"] = uid, ["row"] = Get(target, "row"), ["col"] = Get(target, "col"),
                    },
                };
            if (res.action == "equip")
            {
                var area = Get(target, "area");
                PlacementEntry occ = Equals(area, "hand")
                    ? (ctx.handAt.TryGetValue(Get(target, "idx") as double? ?? double.NaN, out var he) ? he : null)
                    : (ctx.boardAt.TryGetValue(Key((double)Get(target, "row"), (double)Get(target, "col")), out var be) ? be : null);
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "g.equip",
                    ["fields"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["itemUid"] = uid, ["targetUid"] = Get(occ.piece, "uid"),
                    },
                    ["confirmReplace"] = EquipReplaces(ctx, uid, occ.piece),
                };
            }
            var to = Equals(Get(target, "area"), "hand") || Equals(Get(target, "area"), "temp")
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["area"] = Get(target, "area"), ["idx"] = Get(target, "idx"),
                }
                : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["area"] = "board", ["row"] = Get(target, "row"), ["col"] = Get(target, "col"),
                };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "g.move",
                ["fields"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["uid"] = uid, ["to"] = to },
            };
        }

        /// <summary>拖拽释放到该格被拒的原因（null = 无需提示）。</summary>
        public static string DropFailureReason(PlacementCtx ctx, double uid, Dictionary<string, object> tile)
        {
            if (ctx == null || !ctx.editable || ctx.pieces == null || !ctx.pieces.ContainsKey(uid) || tile == null) return null;
            Dictionary<string, object> target = null;
            var area = Get(tile, "area");
            if (Equals(area, "board"))
                target = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["area"] = "board", ["row"] = Get(tile, "row"), ["col"] = Get(tile, "col"),
                };
            else if (Equals(area, "hand"))
                target = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["area"] = "hand", ["idx"] = IsInt(Get(tile, "idx")) ? Get(tile, "idx") : Get(tile, "col"),
                };
            else if (Equals(area, "temp"))
            {
                if (!ctx.equipHand)
                    return ctx.pieces[uid].area == "temp" ? null : "临时整备区无法放入单位";
                target = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["area"] = "temp",
                    ["idx"] = IsInt(Get(tile, "idx")) ? Get(tile, "idx") : (double)Get(tile, "col") - Geo.TEMP_C0,
                };
            }
            else
            {
                if (IsInt(Get(tile, "row")) && (double)Get(tile, "row") >= Geo.FIELD.r0 && (double)Get(tile, "row") <= Geo.FIELD.r1)
                    return "无法部署在该位置";
                return null;
            }
            var res = CanPlace(ctx, uid, target);
            if (res.ok || res.code == "ALREADY") return null;
            return string.IsNullOrEmpty(res.reason) ? "无法放置在该位置" : res.reason;
        }
    }
}
