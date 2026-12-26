// Stronghold.Sim / Battle.Players.cs
//
// 逐行移植自原工程 server/sim/battle/players.js（Battle 的玩家 / 单位那一段）：棋盘坐标 → 战场坐标与方向、
// 从 PlayerBattleInput 建己方单位、按主人的 loadout 取 token def、kit / profile / skill 的 setup。
//
// `_setupUnit` 依赖的 content 层都已落地：SetupUnitKit / KitPackOf 在 Content.cs，
// installTraitAttackSpeed 在 TraitMods.cs；Battle 的 addBuff 在 Battle.Buffs.cs。
// Battle.js 的构造器段（data / stage / spawn 队列 / content install）在 Battle.Init.cs，这里只保留 players.js 的那一段。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    /// <summary>一位棋手在本场的状态（players.js 的 `ps`）。</summary>
    public sealed class PlayerState
    {
        public object playerId;
        public double seat;
        public string side;
        public double colOffset;
        public double? rowOffset;
        public string coords = "board";
        public bool mirror;
        public double facing = 1;
        /// <summary>这位棋手在这块场地上的默认朝向（镜像的右半场 RIGHT ↔ LEFT）。</summary>
        public string dir = "RIGHT";
        /// <summary>自己一块矩形（不镜像）的场地上，半场就是自己那一侧。</summary>
        public string half = "L";
        public Dictionary<string, object> bonds;
        public object bandId;
        public List<object> playerEffects = new List<object>();
        public object lpForBoss;
        public double dp;
        public List<Unit> units = new List<Unit>();
        public Dictionary<string, object> input;
        public string morphPairing;
        /// <summary>onOwnBoard 的棋盘格缓存。</summary>
        public HashSet<int> _boardKeys;
        /// <summary>颂乐人偶的 Fever：共享条（0..450）、是否正在 Fever、结束时刻、Fever 开启的持续施法。</summary>
        public bool hasFever;
        public double fever;
        public bool feverActive;
        public double feverUntil;
        /// <summary>Fever 已满 450、挂起等待任意成员下一次开技能（官方口径）。</summary>
        public bool feverPending;
        public bool feverFull;
        public int feverNotes;
        public readonly HashSet<Unit> feverCast = new HashSet<Unit>();
        public readonly HashSet<Unit> feverSaved = new HashSet<Unit>();
    }

    /// <summary>_makeAlly 的 extra（PlayerBattleInput 的几项）。</summary>
    public sealed class AllyExtra
    {
        public object uid;
        public Unit ownerUnit;
        public string skin;
        public string dir;
        public object facing;
        public Dictionary<string, object> pieceData;
    }

    public sealed partial class Battle
    {
        // ---- Battle.js 构造器里 players.js 读到的字段（构造器段落地后搬过去）----
        public string kind = "normal";
        /// <summary>本场战斗的取景矩形（Battle.js `opts.rect ?? DEFAULT_RECTS[kind]`）。</summary>
        public Rect rect;
        public List<PlayerState> players = new List<PlayerState>();
        public Dictionary<string, PlayerBattleStats> _perPlayer = new Dictionary<string, PlayerBattleStats>(StringComparer.Ordinal);
        public Dictionary<string, object> flags = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<Unit> allyUnits = new List<Unit>();
        public int _idSeq;
        public SimData.DataSource data;
        /// <summary>events.js 的 `this.log`（诊断日志）。</summary>
        public Action<string> log;

        static object Get(Dictionary<string, object> d, string k) => Json.Get(d, k);
        static string Str(object v) => v == null ? null : Convert.ToString(v, CultureInfo.InvariantCulture);
        static bool IsInt(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v;

        /// <summary>JS 的 Number(v)（缺失键由调用处给 NaN）。</summary>
        static double JsNumber(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? r : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>`p[key]` 的 Number()（键缺失 = undefined = NaN）。</summary>
        static double NumField(Dictionary<string, object> d, string k)
            => d != null && d.ContainsKey(k) ? JsNumber(d[k]) : double.NaN;

        static Dictionary<string, object> ObjOrEmpty(object v)
            => v is Dictionary<string, object> d ? d : new Dictionary<string, object>(StringComparer.Ordinal);

        static List<object> ListOrEmpty(object v)
            => v is List<object> l ? l : new List<object>();

        string PerKey(object playerId)
            => playerId == null ? "" : Convert.ToString(playerId, CultureInfo.InvariantCulture);

        // =============================================================================================================
        // _addPlayer

        public void AddPlayer(Dictionary<string, object> p)
        {
            p = p ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool bossLike = kind == "boss" || kind == "hidden";
            string side = Str(Get(p, "side")) == "R" ? "R" : "L";
            bool mirror = bossLike && side == "R";
            double colOffset = BattleUtil.Fin(Get(p, "colOffset"), 0);
            var ps = new PlayerState
            {
                playerId = Get(p, "playerId"),
                seat = Get(p, "seat") != null ? Json.Num(Get(p, "seat")) : players.Count,
                side = side,
                colOffset = colOffset,
                rowOffset = Get(p, "rowOffset") is double ro ? ro : (double?)null,
                coords = Str(Get(p, "coords")) ?? "board",
                mirror = mirror,
                facing = mirror ? -1 : 1,
                dir = mirror ? "LEFT" : "RIGHT",
                half = mirror || colOffset >= 8 ? "R" : "L",
                bonds = BattleUtil.Clone(Get(p, "bonds") ?? new Dictionary<string, object>(StringComparer.Ordinal))
                    as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                bandId = Get(p, "bandId"),
                playerEffects = BattleUtil.Clone(Get(p, "playerEffects") ?? new List<object>()) as List<object> ?? new List<object>(),
                lpForBoss = Get(p, "lpForBoss"),
                dp = Json.Num(Get(flags, "dpInit")),
                input = p,
            };
            if (Str(Get(opts, "morphPairing")) == "plus") ps.morphPairing = "plus";
            players.Add(ps);
            // `killed` / `total` / `leaked` / `perfect` 保留官方 `counted` 口径；`killedInTotal` / `leakedInTotal`
            // 是 HUD 胶囊上这块场地自己的计数；`resolved` 在结算时由它们得出。
            _perPlayer[PerKey(ps.playerId)] = new PlayerBattleStats();

            var late = new List<KeyValuePair<Unit, Dictionary<string, object>>>();
            // 规程 指令 的预备干员与普通单位一起建；它带 commandReserveFor，开战时停在原地不上场
            var inputs = new List<object>(ListOrEmpty(Get(p, "units")));
            inputs.AddRange(ListOrEmpty(Get(p, "commandReserves")));
            foreach (var x in inputs)
            {
                if (!(x is Dictionary<string, object> inp)) continue;
                try
                {
                    var unit = CreateAllyFromInput(ps, inp);
                    if (unit != null && unit.kind == "token" && unit.ownerUnit == null && Get(inp, "ownerUid") != null)
                        late.Add(new KeyValuePair<Unit, Dictionary<string, object>>(unit, inp));
                }
                catch (Exception e) { InternalError("createUnit", e); }
            }
            // 比主人先列出来的 token 棋子（棋盘顺序自上而下）：等所有单位建好后连上主人，并取主人的 loadout 变体
            foreach (var kv in late)
            {
                var t = kv.Key;
                var inp = kv.Value;
                Unit owner = ps.units.Find(x => x.kind == "op" && Equals(x.uid, Get(inp, "ownerUid")));
                if (owner == null) continue;
                t.ownerUnit = owner;
                var def = Get(inp, "def") != null ? null : TokenDef(Str(Get(inp, "tokenId")) ?? Str(Get(inp, "chessId")), owner, null);
                if (def == null || ReferenceEquals(def, t.def)) continue;
                var st = Get(def, "stats") as Dictionary<string, object>;
                t.def = def;
                t.defId = Str(Get(def, "id"));
                t.name = Str(Get(def, "name"));
                t.rangeGrid = Get(def, "rangeGrid");
                AssignBase(t, st);
                t.MarkDirty();
                t.hp = t.s.maxHp;
            }
        }

        static readonly string[] ALLY_BASE_KEYS =
        {
            "maxHp", "atk", "def", "res", "aspd", "bat", "blockCnt", "spRecovery",
            "tauntLevel", "massLevel", "hpRecoveryPerSec", "cost", "respawnTime",
        };

        static void AssignBase(Unit u, Dictionary<string, object> st)
        {
            foreach (var k in ALLY_BASE_KEYS) u.@base[k] = SimData.Num(Get(st, k), 0);
        }

        // =============================================================================================================
        // 棋盘 → 战场坐标 / 方向

        /// <summary>棋盘格 → 战场格（players.js 的 mapTile）。</summary>
        public double[] MapTile(PlayerState ps, double row, double col, bool abs = false)
        {
            if (abs || ps.coords == "field") return new[] { row, col };
            return BoardTile(ps, row, col);
        }

        /// <summary>战场格是否落在棋手 `ps` 自己的棋盘上（onOwnBoard）。</summary>
        public bool OnOwnBoard(PlayerState ps, double r, double c)
        {
            if (ps == null) return false;
            var keys = ps._boardKeys;
            if (keys == null)
            {
                keys = ps._boardKeys = new HashSet<int>();
                var B = Geo.FIELD;
                for (int br = B.r0; br <= B.r1; br++)
                    for (int bc = B.c0; bc <= B.c1; bc++)
                    {
                        var t = BoardTile(ps, br, bc);
                        keys.Add((int)t[0] * Constants.COLS + (int)t[1]);
                    }
            }
            return keys.Contains((int)r * Constants.COLS + (int)c);
        }

        /// <summary>战场格是否落在本场任意一位棋手的棋盘上（onFieldBoard）。</summary>
        public bool OnFieldBoard(double r, double c)
        {
            foreach (var ps in players) if (OnOwnBoard(ps, r, c)) return true;
            return false;
        }

        /// <summary>棋盘格 → 战场格（0.4 players.js _boardTile）。</summary>
        public double[] BoardTile(PlayerState ps, double row, double col)
        {
            bool bossLike = kind == "boss" || kind == "hidden";
            double r = row;
            if (ps != null && ps.rowOffset.HasValue) r = row + ps.rowOffset.Value;
            else if (bossLike && row >= 7) r = row + Constants.BOSS_ROW_OFFSET;
            double c = ps != null && ps.mirror
                ? (col <= 10 ? Constants.COLS - 1 - col : col)
                : col + (ps?.colOffset ?? 0);
            return new[] { r, c };
        }

        /// <summary>棋盘方向 → 战场方向（mapDir）：镜像的右半场 RIGHT ↔ LEFT。</summary>
        public string MapDir(PlayerState ps, string dir, bool abs = false)
        {
            string d = Dir.Norm(dir);
            return ps != null && ps.mirror && !abs && ps.coords != "field" ? Dir.Mirror(d) : d;
        }

        // =============================================================================================================
        // _createAllyFromInput

        public Unit CreateAllyFromInput(PlayerState ps, Dictionary<string, object> inp)
        {
            double row = NumField(inp, "row"), col = NumField(inp, "col");
            if (!IsInt(row) || !IsInt(col))
            {
                log?.Invoke("bad tile " + Str(Get(inp, "row")) + "," + Str(Get(inp, "col")) + " for "
                    + (Str(Get(inp, "chessId")) ?? Str(Get(inp, "tokenId"))));
                return null;
            }
            bool abs = Json.Truthy(Get(inp, "abs"));
            var tile = MapTile(ps, row, col, abs);
            double r = tile[0], c = tile[1];
            string dir = MapDir(ps, Str(Get(inp, "dir")), abs);

            if (Str(Get(inp, "kind")) == "token")
            {
                Unit owner = Get(inp, "ownerUid") != null
                    ? ps.units.Find(x => Equals(x.uid, Get(inp, "ownerUid"))) : null;
                var tdef = TokenDef(Str(Get(inp, "tokenId")) ?? Str(Get(inp, "chessId")), owner,
                    Get(inp, "def") as Dictionary<string, object>);
                if (tdef == null) { log?.Invoke("unknown token " + Str(Get(inp, "tokenId"))); return null; }
                var u = MakeAlly(ps, tdef, "token", r, c, new AllyExtra
                {
                    uid = Get(inp, "uid"), ownerUnit = owner, dir = dir,
                });
                u.carry = Get(inp, "carryState");
                return u;
            }

            // 单位自己的 loadout：没有 loadout 字段的条目就是默认（多人的场地上绝不取同 id 的别人的选择）；
            // standIn = 补位替身；diy = 自选槽；potential = 潜能；skin = 外观
            var lo = new BattleLoadout
            {
                skillIndex = Get(inp, "skillIndex") is double si ? si : (double?)null,
                moduleId = Str(Get(inp, "moduleId")),
            };
            if (Get(inp, "standIn") is bool stTrue && stTrue) lo.standIn = true;
            if (Get(inp, "diy") is Dictionary<string, object> diyPick) lo.diy = diyPick;
            if (!lo.standIn && Get(inp, "potential") is double pot && Potential.IsPotential(pot)) lo.potential = pot;

            var def = data != null ? data.GetChess(Str(Get(inp, "chessId")), lo) : null;
            if (def == null) { log?.Invoke("unknown chess " + Str(Get(inp, "chessId"))); return null; }
            // 自选槽自己没有身体：只作为一块自选棋子（它的 diy pick）出战
            if (Json.Truthy(Get(Get(def, "raw") as Dictionary<string, object>, "isDiy")) && Get(def, "diyFor") == null)
            {
                log?.Invoke("自选 slot " + Str(Get(inp, "chessId")) + " without a pick");
                return null;
            }
            var unit = MakeAlly(ps, def, "op", r, c, new AllyExtra
            {
                uid = Get(inp, "uid"), dir = dir,
                pieceData = Get(inp, "pieceData") as Dictionary<string, object>,
                skin = Str(Get(inp, "skin")),
            });
            unit.items = new List<object>(ListOrEmpty(Get(inp, "items")));
            if (Get(inp, "deviceInheritedStart") is double dis && dis >= 0) unit.deviceInheritedStart = (int)dis;
            double dirRatio = NumField(inp, "deviceInheritedRatio");
            if (!double.IsNaN(dirRatio) && !double.IsInfinity(dirRatio)) unit.deviceInheritedRatio = Math.Max(0, dirRatio);
            if (Get(inp, "itemProgress") is List<object> iprog)
            {
                unit.itemProgress = new List<object>();
                foreach (var prow in iprog)
                    unit.itemProgress.Add(prow is Dictionary<string, object> rd
                        ? new Dictionary<string, object>(rd, StringComparer.Ordinal)
                        : new Dictionary<string, object>(StringComparer.Ordinal));
            }
            unit.carry = Get(inp, "carryState");
            // 练度（自持有）：拥有者的 ×ATK / ×DEF / ×max HP —— 不是补位替身、也不是自选原型件的
            if (Get(inp, "cultivate") is double cult && Potential.IsCultivate(cult)
                && !Json.Truthy(Get(def, "standInFor"))
                && !Json.Truthy(Get(Get(def, "raw") as Dictionary<string, object>, "diyProto")))
            {
                var mul = data != null ? data.CultivateMul(cult) : null;
                if (mul.HasValue)
                {
                    unit.cultivate = cult;
                    unit.cultMul = mul.Value;
                    unit.MarkDirty();
                }
            }
            // 规程 指令：预备干员替代某名干员，开战时先不上场
            if (Get(inp, "commandReserveFor") != null)
            {
                unit.commandReserveFor = Get(inp, "commandReserveFor");
                unit.deferDeploy = true;
                unit.respawnAt = double.PositiveInfinity;
            }
            // 规程 指令：提高该干员每场 IN_BATTLE 层数上限
            double clCap = NumField(inp, "commandLayerCapBonus");
            if (clCap > 0) unit.commandLayerCapBonus = clCap;
            if (Json.Truthy(Get(inp, "stardustSplash"))) unit.stardustSplash = true;
            return unit;
        }

        /// <summary>
        /// Token def：内联 def（PlayerBattleInput `def` / spawnToken `opts.def`）照给，否则取数据记录里属于这个主人的变体。
        /// </summary>
        public Dictionary<string, object> TokenDef(string tokenId, object owner, Dictionary<string, object> inline = null)
        {
            if (inline != null) return SimData.NormalizeToken(tokenId, inline);
            if (data == null) return null;
            if (owner is Unit ou)
            {
                return data.GetToken(tokenId, ou.defId, LoadoutOfDef(ou.def));
            }
            return data.GetToken(tokenId, owner as string);
        }

        /// <summary>def.loadout（DataSource 写下的普通对象）→ BattleLoadout。</summary>
        static BattleLoadout LoadoutOfDef(Dictionary<string, object> def)
        {
            var lo = Get(def, "loadout") as Dictionary<string, object>;
            if (lo == null) return null;
            bool potDefault = Json.Truthy(Get(lo, "potentialIsDefault"));
            return new BattleLoadout
            {
                skillIndex = Get(lo, "skillIndex") is double si ? si : (double?)null,
                moduleId = Get(lo, "moduleId") as string,
                potential = !potDefault && Get(lo, "potential") is double po ? po : (double?)null,
            };
        }

        // =============================================================================================================
        // _makeAlly

        public Unit MakeAlly(PlayerState ps, Dictionary<string, object> def, string kind, double r, double c, AllyExtra extra = null)
        {
            var st = Get(def, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var baseStats = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["maxHp"] = SimData.Num(Get(st, "maxHp"), 0),
                ["atk"] = SimData.Num(Get(st, "atk"), 0),
                ["def"] = SimData.Num(Get(st, "def"), 0),
                ["res"] = SimData.Num(Get(st, "res"), 0),
                ["aspd"] = SimData.Num(Get(st, "aspd"), 0),
                ["bat"] = SimData.Num(Get(st, "bat"), 0),
                ["blockCnt"] = SimData.Num(Get(st, "blockCnt"), 0),
                ["moveSpeed"] = 0,
                ["spRecovery"] = SimData.Num(Get(st, "spRecovery"), 0),
                ["tauntLevel"] = SimData.Num(Get(st, "tauntLevel"), 0),
                ["massLevel"] = SimData.Num(Get(st, "massLevel"), 0),
                ["hpRecoveryPerSec"] = SimData.Num(Get(st, "hpRecoveryPerSec"), 0),
                ["cost"] = SimData.Num(Get(st, "cost"), 0),
                ["respawnTime"] = SimData.Num(Get(st, "respawnTime"), 0),
            };
            string dir = extra?.dir != null ? Dir.Norm(extra.dir)
                : extra?.facing != null ? Dir.Norm(Str(extra.facing))
                : ps != null ? ps.dir : Dir.DEFAULT;
            var u = new Unit(new UnitInit
            {
                id = ++_idSeq, side = "ally", kind = kind, def = def,
                defId = Str(Get(def, "id")), name = Str(Get(def, "name")),
                ownerId = ps?.playerId, uid = extra?.uid, ownerUnit = extra?.ownerUnit, skin = extra?.skin,
                x = c, y = r, tileR = (int)r, tileC = (int)c, dir = dir, baseStats = baseStats,
            });
            u.alive = false;
            u.deployed = false;
            u.items = new List<object>();
            // 引擎级逐棋子数据：内容层的战斗逻辑读它（不带上来那些回调永远读到 undefined）
            if (extra?.pieceData != null) u.pieceData = new Dictionary<string, object>(extra.pieceData, StringComparer.Ordinal);
            u.rangeGrid = Get(def, "rangeGrid");
            u.player = ps;
            units.Add(u);
            allyUnits.Add(u);
            ps?.units.Add(u);
            return u;
        }

        // =============================================================================================================
        // _setupUnit 在 Battle.Deploy.cs（kit / profile / skill 三段），这里不再保留占位说明。
    }
}
