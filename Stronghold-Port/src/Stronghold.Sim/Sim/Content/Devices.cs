// Stronghold.Sim / Content/Devices.cs
//
// 逐行移植自原工程 server/sim/content/devices.js：关卡装置与特殊地形。
//   阻隔工事 / 地图卡覆盖 / 气流 / 沼泽 / 烟雾 / 深水 / 活性源石 / “双眼皮” 炮台 / 盟约寒风。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Devices
    {
        // ---- 常量（devices.js 顶部）----

        public const string AIRFLOW = "terrain:airflow";
        public const string CRATE_KEY = "trap_1105_accrate";
        public const string TURRET_KEY = "trap_1104_aclasert";

        public const int Mire = 1, Smog = 2, Deepsea = 3, Infection = 4, Speedup = 5, DuelGrass = 6;
        static readonly string[] TERRAIN_NAME = { "", "mire", "smog", "deepsea", "infection", "speedup", "duelGrass" };
        static string BuffKey(int code) => "terrain:" + TERRAIN_NAME[code];

        /// <summary>地图格名 → 地形码（devices.js TERRAIN）。</summary>
        public static int TerrainCode(string name)
        {
            switch (name)
            {
                case "mire": return Mire;
                case "smog": return Smog;
                case "deepsea": return Deepsea;
                case "infection": return Infection;
                case "speedup": return Speedup;
                case "duelGrass": return DuelGrass;
                default: return 0;
            }
        }

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double N(object v, double d = 0) => KitShared.Num(v, d);

        static double AspdOf(double v) => Math.Abs(v) < 1 ? v * 100 : v;

        static readonly Regex RX_DUR = new Regex(@"持续(\d+(?:\.\d+)?)秒", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        static readonly Regex RX_MULTI = new Regex("multi_only", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        // ---- 状态 ----

        sealed class Flow
        {
            public double fx, fy;
            public string dir;
            public Dictionary<string, object> bb;
        }

        sealed class MireCfg
        {
            public double interval, aspdPer, movePer, max, heavyWeight;
        }

        sealed class DeepCfg
        {
            public double damage, aspd, moveMul;
        }

        sealed class InfCfg
        {
            public double damage, atk, aspd, duration;
        }

        sealed class SpeedCfg
        {
            public double aspd, moveMul;
        }

        sealed class GrassCfg
        {
            public double enemyStealthRestoreSec;
        }

        sealed class DeviceState
        {
            public Dictionary<object, Dictionary<string, bool>> byPlayer = new Dictionary<object, Dictionary<string, bool>>();
            public Dictionary<string, bool> global = new Dictionary<string, bool>(StringComparer.Ordinal);
            public byte[] terrain = new byte[Constants.ROWS * Constants.COLS];
            public bool hasTerrain;
            public Dictionary<int, Flow> flow = new Dictionary<int, Flow>();
            public Dictionary<string, Unit> turrets = new Dictionary<string, Unit>(StringComparer.Ordinal);
            public HashSet<int> platformOn = new HashSet<int>(), platformOff = new HashSet<int>(), crateOff = new HashSet<int>();
            public bool ticking, started;
            public MireCfg mire;
            public DeepCfg deepsea;
            public InfCfg infection;
            public SpeedCfg speedup;
            public GrassCfg duelGrass;
        }

        static readonly ConditionalWeakTable<Battle, DeviceState> STATE = new ConditionalWeakTable<Battle, DeviceState>();
        static DeviceState St(Battle b) => STATE.TryGetValue(b, out var s) ? s : null;

        // ---- 地图卡覆盖 ----

        static bool Truthy(object v)
        {
            if (v is bool b) return b;
            if (v is double d) return d != 0;
            if (v is string s) return s != "0" && s != "" && s != "false";
            return Json.Truthy(v);
        }

        static Dictionary<string, bool> AddOverrides(Dictionary<string, bool> m, object obj)
        {
            if (!(obj is Dictionary<string, object> d)) return m;
            foreach (var kv in d)
                if (kv.Key.Contains("#")) m[kv.Key] = Truthy(kv.Value);
            return m;
        }

        /// <summary>一位棋手的装置覆盖（战斗输入的 deviceOverrides + playerEffects 参数）。</summary>
        public static Dictionary<string, bool> PlayerDeviceOverrides(PlayerState ps)
        {
            var m = new Dictionary<string, bool>(StringComparer.Ordinal);
            if (ps == null) return m;
            AddOverrides(m, G(ps.input, "deviceOverrides"));
            foreach (var e in ps.playerEffects ?? new List<object>())
                AddOverrides(m, G(e, "params"));
            return m;
        }

        /// <summary>这场战斗的装置覆盖并集：alias → 是否启用。</summary>
        public static Dictionary<string, bool> DeviceOverridesOf(Battle battle)
        {
            var m = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var ps in battle.players ?? new List<PlayerState>())
                foreach (var kv in PlayerDeviceOverrides(ps)) m[kv.Key] = kv.Value;
            AddOverrides(m, G(battle.opts, "deviceOverrides"));
            return m;
        }

        static string AliasOf(Dictionary<string, object> d)
            => (G(O(d, "raw"), "alias") ?? G(d, "alias")) as string;

        static bool DataActive(Dictionary<string, object> d)
        {
            var raw = O(d, "raw");
            object active = G(raw, "active");
            if (active is bool ab) return ab;
            return !Json.Truthy(G(d, "hidden")) && !Equals(G(d, "active"), false);
        }

        static bool? OverrideOf(Battle battle, DeviceState st, Dictionary<string, object> d)
        {
            string a = AliasOf(d);
            if (a == null) return null;
            object owner = PlayerForCol(battle, (int)N(G(d, "col")));
            var mine = owner != null && st.byPlayer.TryGetValue(owner, out var mm) ? mm : null;
            if (mine != null && mine.TryGetValue(a, out var v)) return v;
            if (st.global.TryGetValue(a, out var gv)) return gv;
            return null;
        }

        static bool IsActive(Battle battle, DeviceState st, Dictionary<string, object> d)
        {
            var o = OverrideOf(battle, st, d);
            return o == null ? DataActive(d) : o.Value;
        }

        // ---- 盟约寒风（谢拉格 bond）----

        public sealed class ColdWind
        {
            public bool cancelled;
            public int gusts;
            public Sched timer;
            public void Cancel() { cancelled = true; timer?.Cancel(); }
        }

        /// <summary>每 `interval` 秒（首阵在 `first` 秒）全场敌人寒冷 `duration` 秒。</summary>
        public static ColdWind StartColdWind(Battle battle, object playerId, double interval, Func<double> duration,
            double? first = null, bool ownerOnly = false)
        {
            double iv = N(interval);
            if (!(iv > 0)) return null;
            double DurOf() => N(duration != null ? duration() : 0);
            var handle = new ColdWind();
            void Gust()
            {
                if (handle.cancelled || battle.finished) return;
                double dur = DurOf();
                if (!(dur > 0)) return;
                int n = 0;
                foreach (var e in battle.enemies)
                {
                    if (!e.alive || e.hidden) continue;
                    if (ownerOnly && playerId != null && !Equals(e.ownerId, playerId)) continue;
                    if (battle.ApplyStatus(e, "cold", new StatusOpts { duration = dur, source = null })) n++;
                }
                handle.gusts++;
                var R = battle.rect;
                battle.Fx("coldWind", KitShared.M("x", (R.c0 + R.c1) / 2.0, "y", (R.r0 + R.r1) / 2.0,
                    "playerId", playerId, "n", (double)n, "duration", dur));
            }
            double firstDelay = Math.Max(0, first ?? iv);
            handle.timer = battle.After(firstDelay, (b, __) =>
            {
                if (handle.cancelled) return;
                Gust();
                handle.timer = battle.Every(iv, (b2, s) => Gust());
            });
            return handle;
        }

        /// <summary>谢拉格 6 人的寒风（bond 效果黑板）。</summary>
        public static ColdWind KjeragColdWind(Battle battle, object playerId, Dictionary<string, object> bb,
            string bondId = "kjeragShip")
        {
            bb = bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double interval = N(G(bb, "bond_eff_kjerag[storm].interval"));
            double baseT = N(G(bb, "bond_eff_kjerag[storm].base_time"));
            double per = N(G(bb, "bond_eff_kjerag[storm].time_per_stack"));
            double Layers()
            {
                var ps = battle.GetPlayer(playerId);
                var bond = ps != null && ps.bonds != null && ps.bonds.TryGetValue(bondId, out var bv) ? bv : null;
                return N(G(bond, "layers"));
            }
            return StartColdWind(battle, playerId, interval, () => baseT + per * Layers());
        }

        // ---- 炮台（“双眼皮”）----

        static double TopLayers(Battle battle, object playerId)
        {
            var bonds = battle.GetPlayer(playerId)?.bonds;
            double L = 0;
            if (bonds != null)
                foreach (var kv in bonds) L = Math.Max(L, N(G(kv.Value, "layers")));
            return L;
        }

        static object PlayerForCol(Battle battle, int c)
        {
            if (battle.players.Count == 0) return null;
            if (battle.players.Count == 1) return battle.players[0].playerId;
            string half = c >= 11 ? "R" : "L";
            var ps = battle.players.FirstOrDefault(p => p.half == half) ?? battle.players[0];
            return ps.playerId;
        }

        static int[] DeviceTile(Battle battle, int r0, int c0)
        {
            var R = battle.rect;
            int[] best = null;
            double[] bs = null;
            for (int r = R.r0; r <= R.r1; r++)
                for (int c = R.c0; c <= R.c1; c++)
                {
                    if (battle.IsReservedTile(r, c)) continue;
                    bool exact = r == r0 && c == c0;
                    if (!exact && battle.grid.Tile(r, c).build != "NONE") continue;
                    int walk = !exact && battle.grid.GroundPassable(r, c, true) ? 1 : 0;
                    double[] s = { exact ? 0 : 1, walk, DetMath.Hypot(r - r0, c - c0), r * Constants.COLS + c };
                    bool less = bs == null;
                    if (!less)
                        for (int i = 0; i < s.Length; i++)
                        {
                            if (s[i] < bs[i] - 1e-9) { less = true; break; }
                            if (s[i] > bs[i] + 1e-9) break;
                        }
                    if (less) { best = new[] { r, c }; bs = s; }
                }
            return best;
        }

        static readonly UnitProfile TURRET_PROFILE = new UnitProfile
        {
            attack = "ranged", dmgType = "arts", projectile = "bolt", canHitFly = true, maxTargets = 1, atkScale = 1,
        };

        static Unit SpawnTurret(Battle battle, DeviceState st, Dictionary<string, object> d)
        {
            string alias = AliasOf(d) ?? (Convert.ToString(G(d, "key"), CultureInfo.InvariantCulture) + "@"
                + Convert.ToString(G(d, "row"), CultureInfo.InvariantCulture) + ","
                + Convert.ToString(G(d, "col"), CultureInfo.InvariantCulture));
            if (st.turrets.TryGetValue(alias, out var have)) return have;
            var tiles = (LA(O(d, "raw"), "rangeTiles") ?? new List<object>())
                .OfType<List<object>>()
                .Where(p => p.Count >= 2 && battle.grid.InRect((int)N(p[0]), (int)N(p[1])))
                .Select(p => new[] { (int)N(p[0]), (int)N(p[1]) }).ToList();
            if (tiles.Count == 0) return null; // 在这块场地上什么都打不到
            var tile = DeviceTile(battle, (int)N(G(d, "row")), (int)N(G(d, "col")));
            if (tile == null) return null;
            var stats = O(O(d, "raw"), "stats") ?? O(d, "stats") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string key = G(d, "key") as string;
            var u = battle.SpawnDevice(key, tile[0], tile[1], KitShared.M(
                "hp", N(G(stats, "maxHp"), 100), "blockCnt", 0.0,
                "name", G(d, "name") ?? G(O(d, "raw"), "name") ?? key,
                "atk", N(G(stats, "atk")), "def", N(G(stats, "def")), "res", N(G(stats, "res")),
                "bat", N(G(stats, "bat"), 1), "aspd", N(G(stats, "aspd"), 100)));
            if (u == null) return null;
            var skill = O(O(d, "raw"), "skill") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var bb = O(skill, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var m = RX_DUR.Match(Convert.ToString(G(skill, "desc") ?? G(skill, "description") ?? "",
                CultureInfo.InvariantCulture));
            u.ownerId = PlayerForCol(battle, (int)N(G(d, "col")));
            u.dir = u.ownerId != null ? battle.GetPlayer(u.ownerId)?.dir ?? "RIGHT" : "RIGHT";
            u.mem["turret"] = KitShared.M("alias", alias,
                "keys", tiles.Select(t => (object)(double)(t[0] * Constants.COLS + t[1])).ToList(),
                "baseAspd", u.@base["aspd"], "aspdPer", N(G(bb, "attack_speed_per_stack")),
                "aspdMax", N(G(bb, "max_attack_speed"), double.PositiveInfinity),
                "fragPer", N(G(bb, "damage_scale_per_stack")),
                "fragMax", N(G(bb, "max_damage_scale"), double.PositiveInfinity),
                "fragDur", m.Success ? N(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)) : 0.0,
                "cd", 0.0);
            st.turrets[alias] = u;
            battle.Fx("turretOnline", KitShared.M("x", u.x, "y", u.y, "id", (double)u.id, "alias", alias));
            return u;
        }

        static void TickTurret(Battle battle, Unit u, double dt)
        {
            var T = u.mem.TryGetValue("turret", out var tv) ? tv as Dictionary<string, object> : null;
            if (!u.alive || T == null) return;
            T["cd"] = Ai.AttackCountdown(N(T["cd"]), dt); // 引擎的攻击倒计时（整数 tick 恰好那么多）
            if (N(T["cd"]) > 0 || (u.s.flags.TryGetValue("stun", out var stn) && stn)) return;
            double L = u.ownerId != null ? TopLayers(battle, u.ownerId) : 0;
            double bonus = Math.Min(L * N(T["aspdPer"]), N(T["aspdMax"]));
            double baseAspd = N(T["baseAspd"]);
            if (Math.Abs(u.@base["aspd"] - (baseAspd + bonus)) > 1e-9)
            {
                u.@base["aspd"] = baseAspd + bonus;
                u.MarkDirty();
            }
            var keys = (T["keys"] as List<object> ?? new List<object>()).Select(k => (int)N(k)).ToList();
            var cands = battle.EnemiesInKeys(keys, u, TURRET_PROFILE);
            if (cands.Count == 0) { T["cd"] = 0.0; return; }
            Targeting.SortEnemyTargets(battle, u, cands, null);
            double frag = Math.Min(1 + L * N(T["fragPer"]), N(T["fragMax"])) - 1;
            var prof = TURRET_PROFILE.Clone();
            prof.afterHit = (b, src, target, _) =>
            {
                if (frag > 0 && N(T["fragDur"]) > 0 && target != null && target.alive)
                    battle.ApplyStatus(target, "fragile", new StatusOpts { duration = N(T["fragDur"]), value = frag, source = src });
                return null;
            };
            Ai.PerformAttack(battle, u, prof, new List<Unit> { cands[0] });
            T["cd"] = u.s.interval;
        }

        /// <summary>启用这块场地上的“双眼皮”炮台（默认全部已知 alias；幂等）。</summary>
        public static List<Unit> ActivateTurrets(Battle battle, IEnumerable<string> aliases = null)
        {
            var st = St(battle);
            var outp = new List<Unit>();
            if (st == null) return outp;
            var list = aliases?.ToList();
            foreach (var d in (LA(battle.stage, "devices") ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                string key = G(d, "key") as string;
                if (key != TURRET_KEY && (G(d, "role") as string) != "turret") continue;
                if (list != null && !list.Contains(AliasOf(d))) continue;
                var u = SpawnTurret(battle, st, d);
                if (u != null) outp.Add(u);
            }
            EnsureTick(battle, st);
            return outp;
        }

        // ---- 地形 ----

        static void BuildTerrain(Battle battle, DeviceState st)
        {
            var R = battle.rect;
            bool any = false;
            for (int r = R.r0; r <= R.r1; r++)
                for (int c = R.c0; c <= R.c1; c++)
                {
                    int code = TerrainCode(battle.grid.Tile(r, c).terrain);
                    if (code != 0) { st.terrain[r * Constants.COLS + c] = (byte)code; any = true; }
                }
            st.hasTerrain = any;
            var sp = O(battle.stage, "special") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var devs = (LA(battle.stage, "devices") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
            Dictionary<string, object> DevSkill(string role)
                => O(O(devs.FirstOrDefault(d => (G(d, "role") as string) == role), "raw"), "skill") is Dictionary<string, object> sk
                    ? O(sk, "bb") : null;
            // 沼泽
            var m = O(sp, "mire") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var mdev = DevSkill("mireController") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double mInterval = N(G(m, "intervalSec"), 1);
            st.mire = new MireCfg
            {
                interval = mInterval > 0 ? mInterval : 1,
                aspdPer = AspdOf(N(G(m, "aspdPerStack") ?? G(mdev, "attack_speed"), -0.05)),
                movePer = N(G(m, "moveMulPerStack") ?? G(mdev, "move_speed"), -0.05),
                max = Math.Max(1, Math.Floor(N(G(m, "maxStacks") ?? G(mdev, "max_stack_cnt"), 10))),
                heavyWeight = N(G(m, "heavyWeight") ?? G(mdev, "value"), 3),
            };
            // 深水
            var ds = O(O(sp, "deepsea"), "bb") ?? DevSkill("tideController") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            st.deepsea = new DeepCfg
            {
                damage = N(G(ds, "sea_drown[enemy].damage"), 40),
                aspd = AspdOf(N(G(ds, "sea_drown[enemy].attack_speed"), -0.6)),
                moveMul = N(G(ds, "sea_drown[enemy].move_speed"), 0.6),
            };
            // 活性源石
            var inf = O(O(sp, "infection"), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double infDur = N(G(inf, "duration"), 300);
            st.infection = new InfCfg
            {
                damage = N(G(inf, "damage"), 70),
                atk = N(G(inf, "atk"), 0.2),
                aspd = AspdOf(N(G(inf, "attack_speed"), 20)),
                duration = infDur > 0 ? infDur : 300,
            };
            // 加速（规程 tile_speedup）
            var su = O(sp, "speedup") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            st.speedup = new SpeedCfg
            {
                aspd = AspdOf(N(G(su, "attack_speed"), 25)),
                moveMul = N(G(su, "move_speed"), 1.5),
            };
            // 隐匿草地（规程 tile_duel_grassland；官方恢复秒数为 0）
            var grass = O(sp, "duelGrass") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            st.duelGrass = new GrassCfg { enemyStealthRestoreSec = N(G(grass, "enemyStealthRestoreSec"), 0) };
            // 气流
            foreach (var d in devs)
            {
                if ((G(d, "role") as string) != "blower" || !IsActive(battle, st, d)) continue;
                string rawDir = Convert.ToString(G(d, "dir") ?? G(O(d, "raw"), "dir") ?? "UP", CultureInfo.InvariantCulture)
                    .ToUpperInvariant();
                if (!Dir.IsDir(rawDir)) continue;
                var f = Dir.Vec(rawDir);
                string dir = Dir.Norm(rawDir);
                var bb = O(O(O(d, "raw"), "skill"), "bb") ?? O(O(sp, "blower"), "bb")
                         ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var p in LA(O(d, "raw"), "rangeTiles") ?? new List<object>())
                {
                    if (!(p is List<object> pp) || pp.Count < 2) continue;
                    int pr = (int)N(pp[0]), pc = (int)N(pp[1]);
                    if (!battle.grid.InRect(pr, pc)) continue;
                    // 世界向量：x = 列，y = 行
                    st.flow[pr * Constants.COLS + pc] = new Flow { fx = f.c, fy = f.r, dir = dir, bb = bb };
                }
            }
        }

        /// <summary>活性源石的每秒真实伤害：无来源、tag 'terrain'（环境伤害）。</summary>
        static BuffHook InfectionDamage(Battle battle, double amount) => (buff, b, unit) =>
        {
            if (amount > 0 && unit.alive)
                battle.DealDamage(null, unit, battle.MakeDamage(KitShared.M("amount", amount, "type", "true",
                    "canDodge", false, "tags", KitShared.Tags("terrain"))));
        };

        /// <summary>深水区的【水蚀】：无来源真实持续伤害（tag dot / periodic / deepsea，不是环境伤害，不回技力）。</summary>
        static BuffHook DeepWaterDamage(Battle battle, double amount) => (buff, b, unit) =>
        {
            if (amount > 0 && unit.alive)
                battle.DealDamage(null, unit, battle.MakeDamage(KitShared.M("amount", amount, "type", "true",
                    "canDodge", false, "sourceless", true, "noSp", true,
                    "tags", KitShared.Tags("dot", "periodic", "deepsea"))));
        };

        static double MemN(Unit u, string key, double d = 0)
            => u.mem.TryGetValue(key, out var v) ? N(v, d) : d;

        static void EnterTerrain(Battle battle, DeviceState st, Unit u, int code)
        {
            var m = u.mem;
            double cur = MemN(u, "terrain", 0);
            if (Math.Abs(cur - code) < 1e-9) return;
            // 离开一格结束它的效果 —— 活性源石的除外（它自己过期）
            if (cur != 0 && cur != Infection) battle.RemoveBuff(u, BuffKey((int)cur));
            m["terrain"] = (double)code;
            m["terrainSince"] = battle.time;
            m["mireStacks"] = 0.0;
            m["mireTriggers"] = 0.0;
            if (code == 0) return;
            if (code == Smog)
                battle.AddBuff(u, KitShared.M("key", BuffKey(code), "flags", KitShared.M("stealth", true)));
            else if (code == DuelGrass)
                battle.AddBuff(u, KitShared.M("key", BuffKey(code), "flags", KitShared.M("stealth", true),
                    "data", KitShared.M("stealthRestore", st.duelGrass.enemyStealthRestoreSec)));
            else if (code == Speedup)
                battle.AddBuff(u, KitShared.M("key", BuffKey(code),
                    "mods", KitShared.M("aspd", st.speedup.aspd, "moveMul", st.speedup.moveMul)));
            else if (code == Deepsea)
            {
                var D = st.deepsea;
                battle.AddBuff(u, KitShared.M("key", BuffKey(code),
                    "mods", KitShared.M("aspd", D.aspd, "moveMul", D.moveMul), "interval", 1.0,
                    "onTick", DeepWaterDamage(battle, D.damage)));
            }
            // 沼泽层由 tickMire 加，活性源石由 touchInfection 每 tick 加
        }

        static void TouchInfection(Battle battle, DeviceState st, Unit u)
        {
            var I = st.infection;
            string key = BuffKey(Infection);
            var b = u.FindBuff(key);
            if (b != null) { if (b.timeLeft < I.duration) b.timeLeft = I.duration; return; }
            battle.AddBuff(u, KitShared.M("key", key, "duration", I.duration,
                "mods", KitShared.M("atkPct", I.atk, "aspd", I.aspd), "interval", 1.0,
                "onTick", InfectionDamage(battle, I.damage)));
        }

        const int MIRE_HEAVY_LAYERS = 2;

        static void TickMire(Battle battle, DeviceState st, Unit u)
        {
            var M = st.mire;
            double due = 1 + Math.Floor((battle.time - MemN(u, "terrainSince", battle.time) + 1e-9) / M.interval);
            if (due <= MemN(u, "mireTriggers", 0)) return;
            bool enemy = u.side == "enemy";
            int per = enemy && N(u.s.massLevel, 0) >= M.heavyWeight ? MIRE_HEAVY_LAYERS : 1;
            double n = Math.Min(M.max, MemN(u, "mireStacks", 0) + per * (due - MemN(u, "mireTriggers", 0)));
            u.mem["mireTriggers"] = due;
            if (Math.Abs(n - MemN(u, "mireStacks", 0)) < 1e-9) return;
            u.mem["mireStacks"] = n;
            battle.AddBuff(u, KitShared.M("key", BuffKey(Mire), "refresh", "replace",
                "mods", enemy
                    ? KitShared.M("aspd", M.aspdPer * n, "moveMul", Math.Max(0, 1 + M.movePer * n))
                    : KitShared.M("aspd", M.aspdPer * n)));
        }

        static int TerrainFor(Battle battle, DeviceState st, Unit u)
        {
            if (u.hidden || u.isFlying) return 0;
            int k;
            if (u.side == "ally") k = u.tileR * Constants.COLS + u.tileC;
            else
            {
                int r = (int)Math.Floor(u.y + 0.5), c = (int)Math.Floor(u.x + 0.5);
                if (r < 0 || r >= Constants.ROWS || c < 0 || c >= Constants.COLS) return 0;
                k = r * Constants.COLS + c;
            }
            int code = st.terrain[k];
            if (code == Smog && u.side != "ally") code = 0;
            if (code == Deepsea && u.side == "ally") code = 0;
            return code;
        }

        static string AirflowRelation(double dot) => dot > 0.7 ? "equal" : dot < -0.7 ? "opposite" : "vertical";

        /// <summary>干员方向 ↔ 气流方向：同向 equal、反向 opposite、垂直 vertical。</summary>
        public static string AirflowRelationOf(string unitDir, string flowDir)
        {
            string u = Dir.Norm(unitDir), f = Dir.Norm(flowDir);
            return u == f ? "equal" : u == Dir.Opposite(f) ? "opposite" : "vertical";
        }

        static void TickAirflowAlly(Battle battle, DeviceState st, Unit u)
        {
            st.flow.TryGetValue(u.tileR * Constants.COLS + u.tileC, out var f);
            double atk = 0;
            if (f != null && u.motion != "FLY")
                atk = N(G(f.bb, "blower_s_character[" + AirflowRelationOf(u.dir, f.dir) + "].atk"));
            if (Math.Abs(atk - MemN(u, "airAtk", 0)) < 1e-9) return;
            u.mem["airAtk"] = atk;
            if (atk != 0) battle.AddBuff(u, KitShared.M("key", AIRFLOW, "refresh", "replace", "mods", KitShared.M("atkPct", atk)));
            else battle.RemoveBuff(u, AIRFLOW);
        }

        static void TickAirflowEnemy(Battle battle, DeviceState st, Unit e)
        {
            bool hasPx = e.mem.TryGetValue("airPx", out var pxv);
            bool hasPy = e.mem.TryGetValue("airPy", out var pyv);
            double px = hasPx ? N(pxv) : 0, py = hasPy ? N(pyv) : 0;
            e.mem["airPx"] = e.x;
            e.mem["airPy"] = e.y;
            double mul = 1;
            if (!e.hidden && hasPx)
            {
                int r = (int)Math.Floor(e.y + 0.5), c = (int)Math.Floor(e.x + 0.5);
                var f = r >= 0 && r < Constants.ROWS && c >= 0 && c < Constants.COLS
                        && st.flow.TryGetValue(r * Constants.COLS + c, out var ff) ? ff : null;
                double vx = e.x - px, vy = e.y - py;
                double v = DetMath.Hypot(vx, vy);
                if (f != null && v > 1e-6)
                {
                    string rel = AirflowRelation((vx * f.fx + vy * f.fy) / v);
                    if (rel != "vertical") mul = 1 + N(G(f.bb, "blower_s_enemy[" + rel + "].move_speed"));
                }
                else if (f != null && v <= 1e-6) mul = MemN(e, "airMul", 1); // 这一 tick 停住：保留上一次推力
            }
            if (!(mul >= 0)) mul = 0;
            if (Math.Abs(mul - MemN(e, "airMul", 1)) < 1e-9) return;
            e.mem["airMul"] = mul;
            if (mul != 1) battle.AddBuff(e, KitShared.M("key", AIRFLOW, "refresh", "replace", "mods", KitShared.M("moveMul", mul)));
            else battle.RemoveBuff(e, AIRFLOW);
        }

        static void RefreshUnit(Battle battle, DeviceState st, Unit u)
        {
            // 装置（地图的、以及官方实体类型是 装置 的召唤物 `mem.terrainImmune`：望的棋子）不在地形 / 气流规则内。
            if (!u.alive || !u.deployed || u.kind == "device" || u.mem.ContainsKey("terrainImmune")) return;
            if (st.hasTerrain)
            {
                EnterTerrain(battle, st, u, TerrainFor(battle, st, u));
                if (Math.Abs(MemN(u, "terrain") - Mire) < 1e-9) TickMire(battle, st, u);
                else if (Math.Abs(MemN(u, "terrain") - Infection) < 1e-9) TouchInfection(battle, st, u);
            }
            if (st.flow.Count > 0)
            {
                if (u.side == "ally") TickAirflowAlly(battle, st, u);
                else TickAirflowEnemy(battle, st, u);
            }
        }

        static void EnsureTick(Battle battle, DeviceState st)
        {
            if (st.ticking) return;
            if (!st.hasTerrain && st.flow.Count == 0 && st.turrets.Count == 0) return;
            st.ticking = true;
            battle.On("tick", (ctx, _) =>
            {
                double dt = ctx is Dictionary<string, object> cd && cd.TryGetValue("dt", out var dv) ? N(dv) : battle.dt;
                if (st.hasTerrain || st.flow.Count > 0)
                {
                    foreach (var u in battle.allyUnits) RefreshUnit(battle, st, u);
                    foreach (var e in battle.enemies) RefreshUnit(battle, st, e);
                }
                foreach (var u in st.turrets.Values) TickTurret(battle, u, dt);
            });
            // （再）部署 / 出现时从头开始（死亡会丢掉 buff）并立刻拿到脚下的地形
            battle.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = G(c, "unit") as Unit;
                if (u == null || u.kind == "device") return;
                if (!Json.Truthy(G(c, "move")))
                {
                    u.mem["terrain"] = 0.0;
                    u.mem["airAtk"] = 0.0;
                    u.mem["airMul"] = 1.0;
                    u.mem["airPx"] = null;
                    u.mem["airPy"] = null;
                }
                RefreshUnit(battle, st, u);
            }, 90);
        }

        /// <summary>某格的地形名（'mire' | 'smog' | 'deepsea' | 'infection' | null）。</summary>
        public static string TerrainAt(Battle battle, int r, int c)
        {
            var st = St(battle);
            int code = st != null && r >= 0 && r < Constants.ROWS && c >= 0 && c < Constants.COLS ? st.terrain[r * Constants.COLS + c] : 0;
            return code > 0 && code < TERRAIN_NAME.Length ? TERRAIN_NAME[code] : null;
        }

        // ---- install ----

        public static void Install(Battle battle)
        {
            var st = new DeviceState();
            foreach (var ps in battle.players ?? new List<PlayerState>()) st.byPlayer[ps.playerId] = PlayerDeviceOverrides(ps);
            AddOverrides(st.global, G(battle.opts, "deviceOverrides"));
            STATE.AddOrUpdate(battle, st);
            var devices = (LA(battle.stage, "devices") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
            BuildTerrain(battle, st); // 网格 / special / 覆盖在构造时已知
            EnsureTick(battle, st);

            // 与数据不同的覆盖（按半场归属）：箱子移除、平台增删
            foreach (var d in devices)
            {
                int dr = (int)N(G(d, "row")), dc = (int)N(G(d, "col"));
                if (!battle.grid.InRect(dr, dc)) continue;
                var on = OverrideOf(battle, st, d);
                if (on == null || on.Value == DataActive(d)) continue;
                int k = dr * Constants.COLS + dc;
                string role = G(d, "role") as string;
                if (role == "crate" && !on.Value) st.crateOff.Add(k);
                if (role == "platform" || role == "mound") (on.Value ? st.platformOn : st.platformOff).Add(k);
            }

            battle.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = G(c, "unit") as Unit;
                if (u == null || u.side != "ally") return;
                int k = u.tileR * Constants.COLS + u.tileC;
                if (u.kind == "device")
                {
                    // 被地图卡关掉的关卡箱子在任何人部署到它那格之前消失
                    if (u.defId == CRATE_KEY && st.crateOff.Contains(k) && !st.started)
                    {
                        u.mem["removedByOverride"] = true;
                        battle.Retreat(u, "removed", true);
                    }
                    return;
                }
                if (st.platformOn.Contains(k)) u.ground = false;
                else if (st.platformOff.Contains(k)) u.ground = battle.grid.IsLow(u.tileR, u.tileC);
            }, 100);

            // 被箱子挡住路的敌人破坏它（引擎让攻击者劈箱子；这里也覆盖不还手的）
            battle.On("blocked", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var blocker = G(c, "blocker") as Unit;
                var enemy = G(c, "enemy") as Unit;
                if (blocker == null || blocker.kind != "device" || blocker.defId != CRATE_KEY) return;
                double delay = Math.Max(0.1, Math.Min(10, enemy != null ? N(enemy.s.interval, 1) : 1));
                battle.After(delay, (b, __) =>
                {
                    if (blocker.alive && enemy != null && enemy.alive && ReferenceEquals(enemy.blockedBy, blocker))
                    {
                        b.Fx("crateBreak", KitShared.M("x", blocker.x, "y", blocker.y, "id", (double)blocker.id));
                        b.Kill(blocker, enemy);
                    }
                });
            });

            battle.On("battleStart", (_, __) =>
            {
                st.started = true;
                // 地图卡切换的平台（引擎已按数据状态应用过）
                foreach (var k in st.platformOn) battle.SetObstacle(k / Constants.COLS, k % Constants.COLS, true);
                foreach (var k in st.platformOff) battle.SetObstacle(k / Constants.COLS, k % Constants.COLS, false);
                // 覆盖打开的隐藏箱子
                foreach (var d in devices)
                {
                    if ((G(d, "role") as string) != "crate" || DataActive(d) || !IsActive(battle, st, d)) continue;
                    int dr = (int)N(G(d, "row")), dc = (int)N(G(d, "col"));
                    if (!battle.grid.InRect(dr, dc) || battle.UnitAt(dr, dc) != null) continue;
                    battle.SpawnDevice(G(d, "key") as string, dr, dc, KitShared.M(
                        "hp", N(G(O(d, "stats"), "maxHp") ?? G(O(O(d, "raw"), "stats"), "maxHp"), 100),
                        "obstacle", true, "name", G(d, "name")));
                }
                // “双眼皮”炮台（机械援助 / 覆盖）打开
                foreach (var d in devices)
                    if (((G(d, "key") as string) == TURRET_KEY || (G(d, "role") as string) == "turret")
                        && IsActive(battle, st, d))
                        SpawnTurret(battle, st, d);
                EnsureTick(battle, st);
            }, 50);
        }
    }
}
