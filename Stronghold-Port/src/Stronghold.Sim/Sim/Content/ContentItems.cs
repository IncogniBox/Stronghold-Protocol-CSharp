// Stronghold.Sim / Content/ContentItems.cs
//
// 逐行移植自原工程 server/sim/content/items/battle.js：装备的战斗侧效果。
//   数据参数 / 蒸汽之心锤运行时 / Scope / 通用 buff 行为 / 各装备行为 / 弱点化 / 护盾层 / 安装与借用。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class ContentItems
    {
        public const int PRIO_REVIVE = -100;
        public const int PRIO_UNDYING_HELD = PRIO_REVIVE + 1;
        public const int PRIO_RESPAWN = 13;
        const int PRIO_FREE_UNDYING = 20;
        public const string SHIELD_KEY = "item:shield_drone";
        const string STEAM_KEY = "chess_item_6_05_e";
        const string STEAM_BUFF = "act1autochess_equip_acarm079_global_buff";
        static readonly Regex ENEMY_RECORD = new Regex("^enemy_", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        static readonly HashSet<string> CC = new HashSet<string>(StringComparer.Ordinal)
        {
            "stun", "freeze", "sleep", "levitate", "palsy",
        };
        static readonly HashSet<string> STAT_BUFFS = new HashSet<string>(StringComparer.Ordinal)
        {
            "attr_common_global_buff", "act1autochess_equip_acarm056_global_buff", "act1autochess_equip_acarm050_global_buff",
            "magic_penetrate_global_buff", "act1autochess_equip_acarm054_global_buff",
        };

        // 版本数据（config.version）的装备按 effectId 分发（上游 DEFAULT_ITEM_KEYS / behaviourKey）；
        // 默认数据与插件内容集仍按装备 id（ItemKeyOf）。
        static readonly Dictionary<string, string> DEFAULT_KEY_BY_EFFECT = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["eff_acarm063"] = "chess_item_3_02_e", ["eff_acarm040"] = "chess_item_3_04_e", ["eff_acarm051"] = "chess_item_3_05_e",
            ["eff_acarm049"] = "chess_item_3_06_e", ["eff_acarm064"] = "chess_item_3_11_e", ["eff_acarm052"] = "chess_item_4_03_e",
            ["eff_acarm055"] = "chess_item_4_04_e", ["eff_acarm060"] = "chess_item_4_05_e", ["eff_acarm065"] = "chess_item_4_06_e",
            ["eff_acarm119"] = "chess_item_4_07_e", ["eff_acarm057"] = "chess_item_4_08_e", ["eff_acarm059"] = "chess_item_4_10_e",
            ["eff_acarm061"] = "chess_item_4_11_e", ["eff_acarm068"] = "chess_item_4_12_e", ["eff_acarm058"] = "chess_item_5_01_e",
            ["eff_acarm062"] = "chess_item_5_02_e", ["eff_acarm067"] = "chess_item_5_03_e", ["eff_acarm118"] = "chess_item_5_09_e",
            ["eff_acarm117"] = "chess_item_6_01_e", ["eff_acarm076"] = "chess_item_6_02_e", ["eff_acarm077"] = "chess_item_6_03_e",
            ["eff_acarm078"] = "chess_item_6_04_e", ["eff_acarm079"] = "chess_item_6_05_e", ["eff_acarm102"] = "chess_item_6_06_e",
            ["eff_acarm103"] = "chess_item_6_07_e", ["eff_acarm120"] = "chess_item_6_10_e", ["eff_acarm122"] = "chess_item_6_11_e",
        };

        /// <summary>BY_ITEM 的分发键：版本数据按效果 id（上游 itemEffectKey），默认数据按装备 id（ItemKeyOf）。</summary>
        static string BehaviourKey(Battle b, object id)
        {
            string sid = Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture);
            if (!(b?.data?.IsVersionData ?? false)) return ContentSupport.ItemKeyOf(b, id);
            var rec = ContentSupport.ItemRecord(b, sid);
            if (rec == null) return null;
            if (G(rec, "effectRef") is string er && er.Length > 0) rec = ContentSupport.ItemRecord(b, er);
            else if (sid.StartsWith("item_x_", StringComparison.Ordinal)) return null;
            if (rec != null && G(rec, "baseId") is string bid && bid.Length > 0
                && bid != Convert.ToString(G(rec, "id") ?? sid, System.Globalization.CultureInfo.InvariantCulture))
                rec = ContentSupport.ItemRecord(b, bid);
            string eff = rec != null ? G(rec, "effectId") as string : null;
            return eff != null && DEFAULT_KEY_BY_EFFECT.TryGetValue(eff, out var key) ? key : null;
        }

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        // ---- 数据参数 ----

        /// <summary>记录里 bbStr.key 为 bbKey 的那条 buff 的 `{...bb, ...bbStr}`。</summary>
        public static Dictionary<string, object> Bp(Dictionary<string, object> rec, string bbKey)
        {
            foreach (var b in ContentSupport.BuffsOf(rec)) if (Equals(b["bbKey"], bbKey)) return b["p"] as Dictionary<string, object>;
            return null;
        }

        static string PartnerOf(Battle b, Dictionary<string, object> p)
        {
            if (p == null) return null;
            if (G(p, "equip_chess_id") is string e && e.Length > 0) return ContentSupport.ItemKeyOf(b, e);
            if (G(p, "other_equip") is string o && o.Length > 0)
                return ContentSupport.ItemKeyOf(b, o.Split(',')[0].Trim());
            return null;
        }

        public static bool IsProc(DamageInfo dmg) => dmg != null && dmg.tags != null && dmg.tags.Contains("item");
        public static List<object> ProcTags(string k) => KitShared.Tags("item", "item:" + k);
        static bool Chance(Battle b, double p) => p > 0 && (p >= 1 || b.rng.Next() < p);

        static Dictionary<string, object> StatMods(Dictionary<string, object> p)
        {
            var m = new Dictionary<string, object>(StringComparer.Ordinal);
            bool any = false;
            void Set(string k, double v) { m[k] = v; any = true; }
            double hp = Num(G(p, "max_hp")) != 0 ? Math.Max(-0.99, Num(G(p, "max_hp"))) : 0;
            foreach (var kv in ContentSupport.DirectMods(Num(G(p, "atk")), Num(G(p, "def")), hp)) Set(kv.Key, Convert.ToDouble(kv.Value));
            if (Num(G(p, "attack_speed")) != 0) Set("aspd", Num(G(p, "attack_speed")));
            if (Num(G(p, "magic_resistance")) != 0) Set("resFlat", Num(G(p, "magic_resistance")));
            if (Num(G(p, "respawn_time")) != 0) Set("redeployMul", Math.Max(0, 1 + Num(G(p, "respawn_time"))));
            if (Num(G(p, "sp_recovery_per_sec")) != 0) Set("spRecoveryFlat", Num(G(p, "sp_recovery_per_sec")));
            if (Num(G(p, "magic_resist_penetrate")) != 0) Set("resIgnorePct", Num(G(p, "magic_resist_penetrate")));
            if (Num(G(p, "taunt_level")) != 0) Set("taunt", Num(G(p, "taunt_level")));
            return any ? m : null;
        }

        // ---- 蒸汽之心：锤 ----

        sealed class HammerInfo
        {
            public string type;
            public string bbKey;
        }

        static string HammerTypeOf(Dictionary<string, object> p)
        {
            if (p == null) return null;
            if (G(p, "damage_scale") != null) return "burn";
            if (G(p, "undeadable_duration") != null) return "undying";
            if (G(p, "disarmed_duration") != null) return "tremble";
            if (G(p, "attack_speed") != null) return "aspd";
            return null;
        }

        static Dictionary<string, object> SteamRecord(Battle b)
        {
            var heart = ContentSupport.ItemRecord(b, STEAM_KEY + "_a");
            if (heart != null && Bp(heart, STEAM_BUFF) != null) return heart;
            // 规程数据里 蒸汽之心 换了效果；改用任意携带同一 steam buff 的装备（终极维式重锤 eff_acarm155）。
            var raw = b.data != null ? b.data.rawItems : null;
            if (raw != null)
                foreach (var kv in raw)
                {
                    string id = kv.Key;
                    if (id.EndsWith("_b", StringComparison.Ordinal)) continue;
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || Convert.ToString(G(rec, "itemType"), System.Globalization.CultureInfo.InvariantCulture) != "EQUIP") continue;
                    if (ContentSupport.BuffsOf(rec).Any(x => Equals(x["bbKey"], STEAM_BUFF))) return rec;
                }
            return null;
        }

        static Dictionary<string, HammerInfo> HammerTable(Battle b)
        {
            var store = ContentSupport.BattleStore(b, "items:hammers", () => new Dictionary<string, HammerInfo>(StringComparer.Ordinal))
                as Dictionary<string, HammerInfo>;
            if (store.Count > 0) return store;
            var steam = SteamRecord(b);
            var sp = steam != null ? Bp(steam, STEAM_BUFF) : null;
            var keys = new List<string>();
            if (sp != null)
                foreach (var k in sp.Keys)
                    if (Regex.IsMatch(k, "^hammer_\\d+$")) keys.Add(ContentSupport.ItemKeyOf(b, sp[k]));
            foreach (var k in keys)
            {
                var rec = ContentSupport.ItemRecord(b, k + "_a");
                var bf = rec != null ? ContentSupport.BuffsOf(rec).FirstOrDefault(x =>
                    (x["p"] as Dictionary<string, object>) != null && G(x["p"], "big_hammer") != null) : null;
                string type = bf != null ? HammerTypeOf(bf["p"] as Dictionary<string, object>) : null;
                if (type != null) store[k] = new HammerInfo { type = type, bbKey = Convert.ToString(bf["bbKey"] ?? "", System.Globalization.CultureInfo.InvariantCulture) };
            }
            if (store.Count == 0) store["__none__"] = null;
            return store;
        }

        static HammerInfo HammerInfoOf(Battle b, string key)
        {
            var t = HammerTable(b);
            return key != null && t.TryGetValue(key, out var h) ? h : null;
        }

        // ---- 运行时 ----

        public sealed class ItemGrant
        {
            public string gid, id, key;
            public bool lent;
            public ItemScope scope;
            public Sched timer;
            public double? until;
            public Action dispose;
        }

        sealed class HammerState
        {
            public Dictionary<string, double> own = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["burn"] = 0, ["undying"] = 0, ["aspd"] = 0, ["tremble"] = 0,
            };
            public Dictionary<string, Dictionary<string, object>> pars = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            public double steam;
            public Dictionary<string, object> steamP;
            public bool regulation;
            public int refs;
            public ItemScope scope;
            public double aspdCur;
            public double atkCur;
            public string lockAt;
        }

        sealed class FieldCache
        {
            public double t;
            public HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
        }

        sealed class ItemRuntime
        {
            public Dictionary<Unit, Dictionary<string, ItemGrant>> grants = new Dictionary<Unit, Dictionary<string, ItemGrant>>();
            public Dictionary<Unit, HammerState> hammers = new Dictionary<Unit, HammerState>();
            public Dictionary<object, FieldCache> field = new Dictionary<object, FieldCache>();
            public Hook undyingHook;
        }

        static ItemRuntime Runtime(Battle b)
        {
            var rt = ContentSupport.BattleStore(b, "items:rt", () =>
            {
                var r = new ItemRuntime();
                r.undyingHook = b.On("fatal", (ctx, _) =>
                {
                    var c = (FatalCtx)ctx;
                    if (!c.prevented && HoldsUndying(b, c.unit)) c.prevented = true;
                }, PRIO_UNDYING_HELD);
                b.On("deploy", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (G(c, "unit") is Unit u && u.kind == "op") r.field.Clear();
                });
                b.On("death", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (G(c, "unit") is Unit u && u.kind == "op") r.field.Clear();
                });
                return r;
            }) as ItemRuntime;
            return rt;
        }

        static Dictionary<string, ItemGrant> GrantsOf(ItemRuntime rt, Unit u)
        {
            if (!rt.grants.TryGetValue(u, out var m)) { m = new Dictionary<string, ItemGrant>(StringComparer.Ordinal); rt.grants[u] = m; }
            return m;
        }

        public static bool Carries(Battle b, Unit u, string key)
        {
            if (string.IsNullOrEmpty(key) || u == null) return false;
            foreach (var id in ContentSupport.ItemsOf(u))
                if (ContentSupport.ItemKeyOf(b, id) == key) return true;
            var rt = Runtime(b);
            if (rt.grants.TryGetValue(u, out var g))
                foreach (var x in g.Values) if (x.lent && x.key == key) return true;
            return false;
        }

        // ---- Scope ----

        public sealed class ItemScope
        {
            public Battle b;
            public Unit u;
            public string tag;
            public List<Hook> hooks = new List<Hook>();
            public List<Sched> scheds = new List<Sched>();
            public List<(Unit target, string key)> buffs = new List<(Unit, string)>();
            public List<Action> fns = new List<Action>();
            public bool disposed;

            public string Key(string part) => tag + ":" + part;

            public Hook On(string name, Action<object, Battle> fn, double priority = 0)
            {
                var h = b.On(name, fn, priority, u);
                if (h != null) hooks.Add(h);
                return h;
            }

            public Sched Every(double sec, Action<Battle, Sched> fn, bool immediate = false)
            {
                var s = b.Every(sec, fn, u, immediate: immediate);
                scheds.Add(s);
                return s;
            }

            public Sched After(double sec, Action<Battle, Sched> fn)
            {
                var s = b.After(sec, fn, u);
                scheds.Add(s);
                return s;
            }

            public Buff Stat(string part, Dictionary<string, object> mods, Dictionary<string, object> extra = null)
            {
                var r = ContentSupport.PassiveBuff(b, u, Key(part), mods, extra) as Buff;
                if (r != null) Track(u, r.key);
                return r;
            }

            public Buff Buff(Unit target, Dictionary<string, object> desc)
            {
                var r = b.AddBuff(target, desc);
                if (r != null) Track(target, r.key);
                return r;
            }

            void Track(Unit target, string key)
            {
                if (!buffs.Any(x => ReferenceEquals(x.target, target) && x.key == key)) buffs.Add((target, key));
            }

            public void OnDispose(Action fn) => fns.Add(fn);

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                foreach (var h in hooks) b.Off(h);
                foreach (var s in scheds) s.Cancel();
                foreach (var (t, k) in buffs) b.RemoveBuff(t, k);
                foreach (var f in fns) { try { f(); } catch { } }
                hooks.Clear(); scheds.Clear(); buffs.Clear(); fns.Clear();
            }
        }

        // ---- 蒸汽之心运行时 ----

        static HashSet<string> FieldHammers(Battle b, ItemRuntime rt, object pid)
        {
            if (!rt.field.TryGetValue(pid ?? KitShared6.NULL_KEY, out var c))
            {
                c = new FieldCache { t = double.NegativeInfinity };
                rt.field[pid ?? KitShared6.NULL_KEY] = c;
            }
            if (b.time - c.t >= 0.5 - 1e-9)
            {
                c.t = b.time;
                c.set.Clear();
                foreach (var a in b.allyUnits)
                {
                    if (a.kind != "op" || !Equals(a.ownerId, pid) || !ContentSupport.OnField(a)) continue;
                    foreach (var id in ContentSupport.ItemsOf(a))
                    {
                        var h = HammerInfoOf(b, ContentSupport.ItemKeyOf(b, id));
                        if (h != null) c.set.Add(h.type);
                    }
                }
            }
            return c.set;
        }

        static HammerState HammerStateOf(ItemRuntime rt, Unit u)
        {
            if (!rt.hammers.TryGetValue(u, out var hs))
            {
                hs = new HammerState();
                rt.hammers[u] = hs;
            }
            return hs;
        }

        public static string DeploymentOf(Unit u) => Convert.ToString(u.deploySeq, System.Globalization.CultureInfo.InvariantCulture);

        public static bool ReviveNow(Battle b, Dictionary<string, object> c, string by)
        {
            var u = c != null ? G(c, "unit") as Unit : null;
            if (u == null || (G(c, "reason") as string) != "killed" || G(c, "revivedBy") != null
                || !ContentSupport.IsOp(u) || u.alive || u.removed) return false;
            if (!b.Redeploy(u, true)) return false;
            c["revivedBy"] = by;
            return true;
        }

        public static bool HoldsUndying(Battle b, Unit u)
        {
            if (u == null) return false;
            if (u.mem.TryGetValue("undyingAt", out var at) && at != null
                && b.time < KitShared.Num(u.mem.TryGetValue("undyingUntil", out var ut) ? ut : null)
                && Equals(Convert.ToString(at, System.Globalization.CultureInfo.InvariantCulture), DeploymentOf(u))) return true;
            return u.s.flags.TryGetValue("undying", out var hy) && hy;
        }

        static double HammerMul(Battle b, ItemRuntime rt, Unit u, HammerState hs, string type)
        {
            double own = hs.own.TryGetValue(type, out var ov) ? ov : 0;
            // 终极维式重锤（规程）：场上的每种特殊重锤各提供一份；自身已携带的类型不翻倍，也没有维多利亚门槛。
            if (hs.regulation && hs.steam > 0)
            {
                if (own > 0) return own;
                return FieldHammers(b, rt, u.ownerId).Contains(type) ? 1 : 0;
            }
            double steam = hs.steam > 0 && MemberOf(b, u, "victoriaShip")
                           && FieldHammers(b, rt, u.ownerId).Contains(type) ? 1 : 0;
            return own + steam;
        }

        static Dictionary<string, object> HammerParams(HammerState hs, string type)
            => hs.pars.TryGetValue(type, out var p) ? p : hs.steamP;

        static void HammerRefresh(Battle b, ItemRuntime rt, Unit u, HammerState hs)
        {
            if (hs.scope == null) return;
            var p = HammerParams(hs, "aspd");
            double v = p != null ? Num(G(p, "attack_speed")) * HammerMul(b, rt, u, hs, "aspd") : 0;
            // 每有一种带有特殊效果的维式重锤，攻击力 +atk_per_hammer；只有部署时生效。默认蒸汽之心没有该字段。
            double atk = 0;
            if (hs.regulation && hs.steam > 0 && ContentSupport.OnField(u))
            {
                double per = Num(G(hs.steamP, "atk_per_hammer"));
                if (per != 0) atk = per * FieldHammers(b, rt, u.ownerId).Count * hs.steam;
            }
            if (Math.Abs(v - hs.aspdCur) < 1e-12 && Math.Abs(atk - hs.atkCur) < 1e-12) return;
            hs.aspdCur = v;
            hs.atkCur = atk;
            string k = hs.scope.Key("aspd");
            var mods = new Dictionary<string, object>(StringComparer.Ordinal);
            if (v != 0) mods["aspd"] = v;
            if (atk != 0) foreach (var kv in ContentSupport.DirectMods(atk: atk)) mods[kv.Key] = kv.Value;
            if (mods.Count > 0) hs.scope.Stat("aspd", mods);
            else b.RemoveBuff(u, k);
        }

        static HammerState HammerAcquire(Battle b, ItemRuntime rt, Unit u)
        {
            var hs = HammerStateOf(rt, u);
            hs.refs++;
            if (hs.scope != null) return hs;
            Runtime(b); // 保证 undyingHook 已挂
            var S = new ItemScope { b = b, u = u, tag = "item:hammer#" + u.id };
            hs.scope = S;
            hs.aspdCur = 0;
            S.Every(0.5, (bb, __) => HammerRefresh(bb, rt, u, hs), true);
            S.On("damaged", (ctx, bb) =>
            {
                var c = (DamagedCtx)ctx;
                if (!ReferenceEquals(c.source, u) || c.type != "arts" || !(c.amount > 0) || IsProc(c.dmg)
                    || c.target == null || c.target.side != "enemy" || !Damage.HasHp(c.target)) return;
                var p = HammerParams(hs, "burn");
                if (p == null) return;
                double m = HammerMul(bb, rt, u, hs, "burn");
                if (m > 0)
                    bb.DealDamage(u, c.target, bb.MakeDamage(KitShared.M("type", "element", "element", "burn",
                        "amount", c.amount * Num(G(p, "damage_scale")) * m, "tags", ProcTags("hammer_burn"))));
            });
            S.On("attack", (ctx, bb) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (!ReferenceEquals(G(c, "attacker"), u) || !ContentSupport.IsGroundOp(u)) return;
                var p = HammerParams(hs, "tremble");
                if (p == null) return;
                double m = HammerMul(bb, rt, u, hs, "tremble");
                if (!(m > 0)) return;
                double pr = Math.Min(1, Num(G(p, "prob")) * m);
                foreach (var t in G(c, "targets") as List<Unit> ?? new List<Unit>())
                    if (t != null && t.side == "enemy" && t.alive && Chance(bb, pr))
                        bb.ApplyStatus(t, "tremble", new StatusOpts { duration = Num(G(p, "disarmed_duration"), 2), source = u });
            });
            S.On("fatal", (ctx, bb) =>
            {
                var c = (FatalCtx)ctx;
                if (!ReferenceEquals(c.unit, u) || c.prevented) return;
                string at = DeploymentOf(u);
                if (hs.lockAt == at) return;
                var p = HammerParams(hs, "undying");
                if (p == null) return;
                double m = HammerMul(bb, rt, u, hs, "undying");
                if (!(m > 0)) return;
                hs.lockAt = at;
                double dur = Num(G(p, "undeadable_duration"), 8) * m;
                u.mem["undyingUntil"] = bb.time + dur;
                u.mem["undyingAt"] = at;
                c.prevented = true;
                ContentSupport.FxOn(bb, "undying", u, "item:hammer", "chess_item_3_09_e", KitShared.M("duration", dur));
            }, PRIO_REVIVE);
            return hs;
        }

        static void HammerRelease(Battle b, ItemRuntime rt, Unit u, HammerState hs)
        {
            hs.refs = Math.Max(0, hs.refs - 1);
            if (hs.refs > 0 || hs.scope == null) { HammerRefresh(b, rt, u, hs); return; }
            hs.scope.Dispose();
            hs.scope = null;
            hs.aspdCur = 0;
        }

        // ---- 通用助手 ----

        static double Mitigated(double amount, string type, Unit target, Unit source, DamageInfo dmg)
        {
            var ss = source != null ? source.s : null;
            double elemental = type == "elemental" && target.def != null
                               && target.def.TryGetValue("epDamageResistance", out var er) ? Num(er) : 0;
            return Damage.MitigateIgn(amount, type, target.s,
                dmg.defIgnorePct + (ss != null ? ss.defIgnorePct : 0),
                dmg.defIgnoreFlat + (ss != null ? ss.defIgnoreFlat : 0),
                dmg.resIgnorePct + (ss != null ? ss.resIgnorePct : 0),
                dmg.resIgnoreFlat + (ss != null ? ss.resIgnoreFlat : 0), elemental);
        }

        static void OnAttackEnemies(ItemScope S, Unit u, Action<Unit, Dictionary<string, object>> fn)
        {
            S.On("attack", (ctx, b) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (!ReferenceEquals(G(c, "attacker"), u)) return;
                foreach (var t in G(c, "targets") as List<Unit> ?? new List<Unit>())
                    if (t != null && t.side == "enemy" && t.alive) fn(t, c);
            });
        }

        static void OnDamageEnemies(ItemScope S, Unit u, Action<Unit, DamagedCtx> fn)
        {
            S.On("damaged", (ctx, b) =>
            {
                var c = (DamagedCtx)ctx;
                if (!ReferenceEquals(c.source, u) || c.type == "element" || Damage.IsHpLoss(c.dmg) || !(c.amount > 0)
                    || c.target == null || c.target.side != "enemy" || !Damage.HasHp(c.target)) return;
                fn(c.target, c);
            });
        }

        /// <summary>成员资格（含调和）。</summary>
        public static bool MemberOf(Battle b, Unit u, string bondId)
        {
            if (!ContentSupport.IsOp(u) || string.IsNullOrEmpty(bondId)) return false;
            if (ContentSupport.UnitBonds(b, u).Contains(bondId)) return true;
            return ContentSupport.IsMember(b, u, bondId) && ContentSupport.BondActive(b, u.ownerId, bondId);
        }

        // ---- 通用 buff 行为 ----

        static void PeriodicDamageBehaviour(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double d = Num(G(p, "damage"));
            if (!(d > 0)) return;
            S.Stat("drain", null, KitShared.M("interval", 1.0, "onTick", (BuffHook)((buff, bobj, unit) =>
            {
                if (!unit.deployed) return;
                b.DealDamage(unit, unit, Damage.PeriodicDamage(d));
                foreach (var a in b.Allies())
                {
                    if (ReferenceEquals(a, unit) || a.defId == null || !ENEMY_RECORD.IsMatch(a.defId)) continue;
                    double last = a.mem.TryGetValue("solventAt", out var sv) ? Num(sv) : double.NegativeInfinity;
                    if (b.time - last < 1 - 1e-6) continue;
                    a.mem["solventAt"] = b.time;
                    b.DealDamage(null, a, Damage.PeriodicDamage(d));
                }
            })));
        }

        static void SilenceAttachment(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double d = Num(G(p, "silence"));
            if (!(d > 0)) return;
            OnAttackEnemies(S, u, (t, c) => b.ApplyStatus(t, "silence", new StatusOpts { duration = d, source = u }));
            S.On("damaged", (ctx, bb) =>
            {
                var c = (DamagedCtx)ctx;
                var a = c.source;
                var t = c.target;
                if (a == null || ReferenceEquals(a, u) || a.side != "ally" || a.defId == null || !ENEMY_RECORD.IsMatch(a.defId)
                    || t == null || t.side != "enemy" || !t.alive || !ContentSupport.OnField(u)) return;
                if (c.type == "element") return;
                if (c.dmg != null)
                {
                    if (c.dmg.arcaneSilence) return;
                    c.dmg.arcaneSilence = true;
                }
                bb.ApplyStatus(t, "silence", new StatusOpts { duration = d, source = a });
            });
        }

        static void HalfIdleBlock(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double v = Num(G(p, "value"));
            if (!(v > 0)) return;
            // 0.4：伤害减免是一条 `injury`（DEF/RES 之后、按 buff 顺序结算），不是 hit 阶段改 mul；
            // 这样在它之前登记的闪避等伤判效果仍会各掷一次骰。
            var buff = S.Buff(u, KitShared.M("key", S.Key("fixedReduction"), "persist", true, "allowDead", true));
            if (buff != null)
                buff.injury = (BuffInjuryHook)((bf, bo, ev) => { ev.amount = Math.Max(0, ev.amount - v); });
        }

        static void SirSide(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            double v = Num(G(p, "attack_speed"));
            if (v == 0) return;
            string key = S.Key("side");
            var mods = KitShared.M("aspd", v);
            var sides = new List<object> { KitShared.L(1.0, 0.0), KitShared.L(-1.0, 0.0) };
            S.Every(0.5, (bb, __) =>
            {
                if (!ContentSupport.OnField(u)) return;
                foreach (var a in ContentSupport.AlliesAround(bb, u, sides.Select(x => ((List<object>)x).Select(y => (int)Num(y)).ToArray())))
                    if (a.kind == "op")
                        S.Buff(a, KitShared.M("key", key, "duration", 0.6, "mods", mods, "refresh", "replace"));
            }, true);
        }

        static readonly Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope>> BY_BUFF =
            new Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope>>(StringComparer.Ordinal)
            {
                ["periodic_damage"] = PeriodicDamageBehaviour,
                ["silence_attachment"] = SilenceAttachment,
                ["halfidle_block_fixed_damage"] = HalfIdleBlock,
                ["act2autochess_equip_acarm121_ability"] = SirSide,
                ["act1autochess_equip_acarm059_global_buff"] = CcImmunity,
            };

        // 不退者之盾 / 浓缩嗅盐共用：生命比例高于 hp_ratio 时免疫晕眩、冻结等特殊状态。
        static void CcImmunity(Battle b, Unit u, Dictionary<string, object> p, ItemScope S)
        {
            if (p == null) return;
            double thr = Num(G(p, "hp_ratio"), 1);
            S.On("beforeStatus", (ctx, bb) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (ReferenceEquals(G(c, "target"), u)
                    && CC.Contains(Convert.ToString(G(c, "status") ?? "", System.Globalization.CultureInfo.InvariantCulture))
                    && u.hpRatio > thr) c["cancel"] = true;
            });
        }

        // ---- 弱点 / 护盾 ----

        public static void WeaknessRetype(DamageInfo dmg, Unit source, Unit target)
        {
            if (dmg == null || target == null || target.s == null || (dmg.type != "phys" && dmg.type != "arts")) return;
            double ph = Mitigated(dmg.amount, "phys", target, source, dmg);
            double ar = Mitigated(dmg.amount, "arts", target, source, dmg);
            string best = ar > ph + 1e-9 ? "arts" : ph > ar + 1e-9 ? "phys" : dmg.type;
            if (best != dmg.type) dmg.type = best;
        }

        public static bool AddShieldLayer(Battle b, Unit target, string key, double cap = 1)
        {
            if (target == null || !target.alive) return false;
            var cur = target.FindBuff(key);
            double have = cur != null ? cur.shieldHits : 0;
            if (have >= cap) return false;
            b.AddBuff(target, KitShared.M("key", key, "shieldHits", have + 1, "visible", true, "refresh", "replace"));
            return true;
        }

        // ---- 装备行为 ----

        static readonly Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope>> EXTRA_ITEMS =
            new Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope>>(StringComparer.Ordinal);
        static readonly Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope>> EXTRA_BUFFS =
            new Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope>>(StringComparer.Ordinal);

        static readonly Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope, ItemGrant>> BY_ITEM =
            new Dictionary<string, Action<Battle, Unit, Dictionary<string, object>, ItemScope, ItemGrant>>(StringComparer.Ordinal)
            {
                ["chess_item_3_02_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm063_global_buff");
                    if (p == null) return;
                    double r = Num(G(p, "radius"), 3), sc = Num(G(p, "damage_scale"), 1);
                    S.On("hit", (ctx, bb) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, u) || c.target == null || c.target.side != "enemy" || c.dmg.type == "element") return;
                        if (DetMath.Hypot(c.target.x - u.x, c.target.y - u.y) > r + 1e-6) c.dmg.mul *= sc;
                    });
                },
                ["chess_item_3_04_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1vautochess_equip_acarm024_global_buff");
                    if (p == null) return;
                    double n = 0;
                    double cap = Math.Max(1, Math.Floor(Num(G(p, "atk_buff_cnt"), 10)));
                    S.On("skillStart", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || n >= cap || !Chance(bb, Num(G(p, "prob"), 1))) return;
                        n++;
                        S.Stat("stacks", ContentSupport.DirectMods(Num(G(p, "atk")) * n));
                    });
                },
                ["chess_item_3_05_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm051_global_buff");
                    double each = p != null ? Num(G(p, "sp_each_person")) : 0;
                    if (!(each > 0)) return;
                    S.On("deploy", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || u.skill == null) return;
                        var mine = ContentSupport.UnitBonds(bb, u);
                        double n = 0;
                        if (mine.Count > 0)
                            foreach (var a in bb.allyUnits)
                            {
                                if (ReferenceEquals(a, u) || a.kind != "op" || !Equals(a.ownerId, u.ownerId) || a.removed) continue;
                                bool initial = Json.Truthy(G(c, "initial"));
                                if (!(initial ? !a.removed : ContentSupport.OnField(a))) continue;
                                if (ContentSupport.UnitBonds(bb, a).Any(x => mine.Contains(x))) n++;
                            }
                        u.skill.GainSp(each * (1 + n), "item");
                    });
                },
                ["chess_item_3_06_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm049_global_buff");
                    if (p == null) return;
                    if (Num(G(p, "init_max_hp")) != 0) S.Stat("hp", ContentSupport.DirectMods(0, 0, Num(G(p, "init_max_hp"))));
                    double ex = Num(G(p, "ex_max_hp"));
                    if (ex == 0) return;
                    string key = S.Key("front");
                    void Check(bool initial)
                    {
                        var f = ContentSupport.FrontTile(u);
                        bool occupied = false;
                        foreach (var a in b.allyUnits)
                        {
                            if (ReferenceEquals(a, u) || a.kind != "op" || a.removed) continue;
                            bool here = initial ? a.homeR == f.r && a.homeC == f.c
                                : ContentSupport.OnField(a) && a.tileR == f.r && a.tileC == f.c;
                            if (here) { occupied = true; break; }
                        }
                        if (!occupied) S.Buff(u, KitShared.M("key", key, "mods", ContentSupport.DirectMods(0, 0, ex), "refresh", "replace"));
                        else b.RemoveBuff(u, key);
                    }
                    S.On("deploy", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G(c, "unit"), u)) Check(Json.Truthy(G(c, "initial")));
                    });
                    if (ContentSupport.OnField(u)) Check(false);
                },
                ["chess_item_3_11_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm064_global_buff");
                    if (p == null) return;
                    double win = Num(G(p, "duration")), st = Num(G(p, "stun"));
                    if (!(win > 0 && st > 0)) return;
                    OnAttackEnemies(S, u, (t, c) =>
                    {
                        if (b.time - u.deployedAt <= win + 1e-9)
                            b.ApplyStatus(t, "stun", new StatusOpts { duration = st, source = u });
                    });
                },
                ["chess_item_4_03_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1vautochess_equip_acarm037_global_buff");
                    if (p == null || Num(G(p, "attack_speed")) == 0) return;
                    string key = S.Key("stacks");
                    double cap = Math.Max(1, Math.Floor(Num(G(p, "max_buff_cnt"), 60)));
                    var mods = KitShared.M("aspd", Num(G(p, "attack_speed")));
                    S.On("attack", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "attacker"), u)) return;
                        S.Buff(u, KitShared.M("key", key, "mods", mods, "refresh", "stack", "stacks", 1.0,
                            "maxStacks", cap, "persist", true, "allowDead", true));
                    });
                },
                ["chess_item_4_04_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm055_global_buff");
                    double d = p != null ? Num(G(p, "duration")) : 0;
                    if (!(d > 0)) return;
                    bool used = false;
                    S.On("damaged", (ctx, bb) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (used || !ReferenceEquals(c.target, u) || !(c.amount > 0) || !u.alive || Damage.IsHpLoss(c.dmg)) return;
                        used = true;
                        bb.ApplyStatus(u, "stealth", new StatusOpts { duration = d, source = u });
                        ContentSupport.FxOn(bb, "camouflage", u, "item:chess_item_4_04_e", G(rec, "id") as string,
                            KitShared.M("duration", d));
                    });
                },
                ["chess_item_4_05_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm060_global_buff");
                    if (p == null) return;
                    double sc = Num(G(p, "damage_scale"), 1);
                    S.On("hit", (ctx, bb) =>
                    {
                        var c = (HitCtx)ctx;
                        var src = c.source;
                        if (!ReferenceEquals(c.target, u) || u.blocking.Count == 0 || c.dmg.type == "element" || src == null || ReferenceEquals(src, u)) return;
                        if (u.blocking.Contains(src)) return;
                        c.dmg.mul *= sc;
                    });
                },
                ["chess_item_4_06_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1vautochess_equip_acarm025_global_buff");
                    double r = p != null ? Num(G(p, "hp_ratio")) : 0;
                    if (r > 0) OnAttackEnemies(S, u, (t, c) => b.Heal(u, u, u.s.maxHp * r, new HealOpts { self = true }));
                },
                ["chess_item_4_07_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm120_global_buff");
                    if (p == null) return;
                    double sc = Num(G(p, "damage_scale"), 1), win = Num(G(p, "interval"), 15);
                    double step = Math.Max(0.1, Num(G(p, "ex_interval"), 0.5)), minus = Num(G(p, "damage_scale_minus"));
                    S.On("hit", (ctx, bb) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, u) || c.dmg.type == "element") return;
                        double t = bb.time - u.deployedAt;
                        double m = sc;
                        if (t > win + 1e-9) m = minus < 0 ? Math.Max(1, sc + minus * Math.Ceiling((t - win) / step - 1e-9)) : 1;
                        if (Math.Abs(m - 1) > 1e-12) c.dmg.mul *= m;
                    });
                },
                ["chess_item_4_08_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm057_global_buff");
                    if (p == null) return;
                    double cap = Math.Floor(Num(G(p, "max_trigger_cnt"), 3));
                    int seq = -1;
                    double n = 0;
                    S.On("ammoUsed", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || Num(G(c, "left")) != 1 || G(c, "skill") == null) return;
                        if (u.deploySeq != seq) { seq = u.deploySeq; n = 0; }
                        if (n >= cap || !Chance(bb, Num(G(p, "prob")))) return;
                        n++;
                        ((SkillRuntime)G(c, "skill")).AddAmmo(Math.Max(1, Math.Ceiling(Num(G(p, "ammo_percent"))
                            * ((SkillRuntime)G(c, "skill")).ammo - 1e-9)));
                        ContentSupport.FxOn(bb, "buff", u, "item:chess_item_4_08_e", G(rec, "id") as string);
                    });
                },
                ["chess_item_4_10_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm059_global_buff");
                    if (p == null) return;
                    double thr = Num(G(p, "hp_ratio"), 1);
                    S.On("beforeStatus", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G(c, "target"), u) && CC.Contains(Convert.ToString(G(c, "status") ?? "",
                                System.Globalization.CultureInfo.InvariantCulture)) && u.hpRatio > thr)
                            c["cancel"] = true;
                    });
                },
                ["chess_item_4_11_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm061_global_buff");
                    if (p == null) return;
                    double pr = Num(G(p, "prob")), cap = Math.Max(1, Math.Floor(Num(G(p, "max_stack_cnt"), 1)));
                    S.On("heal", (ctx, bb) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!ReferenceEquals(c.source, u) || c.target == null
                            || (c.opts != null && (c.opts.regen || c.opts.self)) || !(c.amount > 0)) return;
                        var cur = c.target.FindBuff(SHIELD_KEY);
                        if (cur != null && cur.shieldHits >= cap) return;
                        if (!Chance(bb, pr)) return;
                        if (AddShieldLayer(bb, c.target, SHIELD_KEY, cap))
                            ContentSupport.FxOn(bb, "shield", c.target, "item:chess_item_4_11_e", G(rec, "id") as string);
                    });
                },
                ["chess_item_4_12_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm068_global_buff");
                    double max = p != null ? Math.Floor(Num(G(p, "max_respawn_cnt"), 1)) : 0;
                    if (!(max > 0)) return;
                    double used = 0;
                    S.On("death", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || used >= max || !ReviveNow(bb, c, "item")) return;
                        used++;
                        ContentSupport.FxOn(bb, "revive", u, "item:chess_item_4_12_e", G(rec, "id") as string,
                            KitShared.M("left", max - used));
                    }, PRIO_RESPAWN);
                },
                ["chess_item_5_01_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm058_global_buff");
                    double pr = p != null ? Num(G(p, "prob")) : 0;
                    if (pr > 0) OnDamageEnemies(S, u, (t, c) =>
                    {
                        if (Chance(b, pr)) b.ApplyStatus(t, "palsy", new StatusOpts { value = 1, source = u });
                    });
                },
                ["chess_item_5_02_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1vautochess_equip_acarm003_global_buff");
                    if (p == null) return;
                    double pr = Num(G(p, "prob")), d = Num(G(p, "cold"));
                    if (pr > 0 && d > 0) OnDamageEnemies(S, u, (t, c) =>
                    {
                        if (Chance(b, pr)) b.ApplyStatus(t, "cold", new StatusOpts { duration = d, source = u });
                    });
                },
                ["chess_item_5_03_e"] = (b, u, rec, S, g) =>
                {
                    S.On("hit", (ctx, bb) =>
                    {
                        var c = (HitCtx)ctx;
                        if (ReferenceEquals(c.source, u)) WeaknessRetype(c.dmg, u, c.target);
                    }, 5);
                },
                ["chess_item_5_09_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm118_global_buff");
                    string partner = PartnerOf(b, p);
                    double r = p != null ? Num(G(p, "hp_recovery_per_sec_by_max_hp_ratio")) : 0;
                    if (partner == null || !(r > 0)) return;
                    S.Stat("set", null, KitShared.M("interval", 1.0, "onTick", (BuffHook)((buff, bobj, unit) =>
                    {
                        if (unit.deployed && Carries(b, unit, partner)) b.Heal(unit, unit, unit.s.maxHp * r, new HealOpts { self = true });
                    })));
                },
                ["chess_item_6_01_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm117_global_buff");
                    string partner = PartnerOf(b, p);
                    double sc = p != null ? Num(G(p, "atk_scale")) : 0;
                    if (partner == null || !(sc > 0)) return;
                    S.On("damaged", (ctx, bb) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!ReferenceEquals(c.source, u) || IsProc(c.dmg) || c.type == "element"
                            || c.target == null || c.target.side != "enemy" || !c.target.alive) return;
                        if (!Carries(bb, u, partner)) return;
                        bb.DealDamage(u, c.target, bb.MakeDamage(KitShared.M("amount", u.s.atk * sc, "type", "true",
                            "attackType", "ADDITION", "applyWay", "NONE", "calculation", "precomputed",
                            "canDodge", false, "tags", ProcTags("pegasus"))));
                    });
                },
                ["chess_item_6_02_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm076_global_buff");
                    if (p == null) return;
                    string partner = PartnerOf(b, p);
                    S.On("attack", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var targets = G(c, "targets") as List<Unit> ?? new List<Unit>();
                        if (!ReferenceEquals(G(c, "attacker"), u) || !targets.Any(t => t != null && t.side == "enemy")
                            || !MemberOf(bb, u, "lateranoShip")) return;
                        if (!Chance(bb, Num(G(p, "prob")))) return;
                        var cands = bb.EnemiesInKeys(u.rangeKeys ?? new List<int>(), u, u.profile);
                        var t = bb.rng.Pick(cands);
                        if (t == null) return;
                        double sc = partner != null && Carries(bb, u, partner) ? Num(G(p, "atk_scale_2")) : Num(G(p, "atk_scale_1"));
                        bb.Fx("strike", KitShared.M("x", t.x, "y", t.y, "id", (double)t.id, "src", "item:chess_item_6_02_e",
                            "key", G(rec, "id"), "from", (double)u.id));
                        bb.DealDamage(u, t, bb.MakeDamage(KitShared.M("amount", u.s.atk * sc, "type", "phys",
                            "tags", ProcTags("gunknight"))));
                    });
                },
                ["chess_item_6_03_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm077_global_buff");
                    if (p == null || !MemberOf(b, u, "yanShip")) return;
                    double gained = Num(G(G(ContentSupport.ContentInfo(b, u.ownerId), "roundStats"), "gainedChess"));
                    double k = Math.Min(Math.Floor(Num(G(p, "max_cnt"), 3)), Math.Max(0, Math.Floor(gained)));
                    if (k > 0) S.Stat("yan", KitShared.M("aspd", Num(G(p, "attack_speed")) * k));
                },
                ["chess_item_6_04_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm078_global_buff");
                    if (p == null) return;
                    string partner = PartnerOf(b, p);
                    double cd = Num(G(p, "lock_duration"), 0.5), sc = Num(G(p, "atk_scale"));
                    double ready = double.NegativeInfinity;
                    S.On("damaged", (ctx, bb) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var src = c.source;
                        if (!ReferenceEquals(c.target, u) || src == null || src.side != "enemy" || !src.alive
                            || bb.time < ready || IsProc(c.dmg)) return;
                        if (!u.alive || !MemberOf(bb, u, "egirShip")) return;
                        ready = bb.time + cd;
                        int hits = partner != null && Carries(bb, u, partner) ? 2 : 1;
                        for (int i = 0; i < hits && src.alive; i++)
                            bb.DealDamage(u, src, bb.MakeDamage(KitShared.M("amount", u.s.atk * sc, "type", "arts",
                                "tags", ProcTags("trench"))));
                    });
                },
                ["chess_item_6_05_e"] = (b, u, rec, S, g) =>
                {
                    var rt = Runtime(b);
                    var hs = HammerAcquire(b, rt, u);
                    hs.steam++;
                    if (hs.steamP == null) hs.steamP = Bp(rec, STEAM_BUFF);
                    HammerRefresh(b, rt, u, hs);
                    S.OnDispose(() => { hs.steam = Math.Max(0, hs.steam - 1); HammerRelease(b, rt, u, hs); });
                },
                ["chess_item_6_06_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm102_ability");
                    if (p == null) return;
                    string partner = PartnerOf(b, p);
                    S.Every(Math.Max(0.1, Num(G(p, "interval"), 1)), (bb, __) =>
                    {
                        if (!ContentSupport.OnField(u) || !MemberOf(bb, u, "kjeragShip")) return;
                        double sc = partner != null && Carries(bb, u, partner) ? Num(G(p, "atk_scale_ex")) : Num(G(p, "atk_scale"));
                        foreach (var e in bb.EnemiesInKeys(u.rangeKeys ?? new List<int>(), u, new UnitProfile { canHitFly = true }))
                        {
                            var f = e.s.flags;
                            if (f.TryGetValue("cold", out var cd) && cd || f.TryGetValue("freeze", out var fz) && fz)
                                bb.DealDamage(u, e, bb.MakeDamage(KitShared.M("amount", u.s.atk * sc, "type", "arts",
                                    "canDodge", false, "tags", ProcTags("tears"))));
                        }
                    });
                },
                ["chess_item_6_07_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act1autochess_equip_acarm103_global_buff");
                    if (p == null) return;
                    string partner = PartnerOf(b, p);
                    double init = Num(G(p, "init_sp"));
                    if (init > 0)
                    {
                        S.On("deploy", (ctx, bb) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), u) && u.skill != null) u.skill.GainSp(init, "init");
                        });
                        if (ContentSupport.OnField(u) && u.skill != null) u.skill.GainSp(init, "init");
                    }
                    bool firstDone = false;
                    S.On("skillEnd", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || firstDone || (G(c, "reason") as string) == "death"
                            || !MemberOf(bb, u, "sargonShip")) return;
                        firstDone = true;
                        if (u.skill != null && u.alive) u.skill.GainSp(Num(G(p, "sp")), "item", false, true);
                    });
                    S.On("skillStart", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || partner == null || !MemberOf(bb, u, "sargonShip")
                            || !Carries(bb, u, partner)) return;
                        double n = Num(G(p, "addition_sp"));
                        if (!(n > 0)) return;
                        foreach (var a in bb.allyUnits)
                            if (a.kind == "op" && Equals(a.ownerId, u.ownerId) && ContentSupport.OnField(a) && a.skill != null
                                && MemberOf(bb, a, "sargonShip"))
                                a.skill.GainSp(n, "item", false, true);
                    });
                },
                ["chess_item_6_10_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm119_global_buff");
                    var a = Bp(rec, "act2autochess_equip_acarm119_ability");
                    if (p == null) return;
                    string partner = PartnerOf(b, p);
                    double win = Num(G(p, "duration"), 20);
                    double aspdMul = a != null ? Num(G(a, "attack_speed"), 1) : 1;
                    double moveMul = a != null ? Num(G(a, "move_speed"), 1) : 1;
                    string auraKey = S.Key("aura"), comboKey = S.Key("combo");
                    double until = double.NegativeInfinity;
                    bool combo = false, doomed = false;
                    S.On("skillStart", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || !MemberOf(bb, u, "kazimierzShip")) return;
                        until = bb.time + win;
                        var sk = G(c, "skill") as SkillRuntime;
                        if (partner != null && Carries(bb, u, partner) && sk != null && sk.isTimed)
                        {
                            combo = true;
                            doomed = false;
                            S.Buff(u, KitShared.M("key", comboKey, "mods", ContentSupport.DirectMods(Num(G(p, "atk")))));
                        }
                    });
                    S.On("skillEnd", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), u) || !combo) return;
                        combo = false;
                        bb.RemoveBuff(u, comboKey);
                        if (doomed && (G(c, "reason") as string) != "death")
                        {
                            doomed = false;
                            bb.After(0, (b2, __) => { if (u.alive) b2.Retreat(u, "retreat", false, true); });
                        }
                    });
                    S.On("fatal", (ctx, bb) =>
                    {
                        var c = (FatalCtx)ctx;
                        if (!ReferenceEquals(c.unit, u) || c.prevented || !combo) return;
                        c.prevented = true;
                        doomed = true;
                    }, PRIO_FREE_UNDYING);
                    S.Every(0.5, (bb, __) =>
                    {
                        if (bb.time >= until || !ContentSupport.OnField(u)) return;
                        foreach (var e in bb.EnemiesInKeys(u.rangeKeys ?? new List<int>(), u, new UnitProfile { canHitFly = true }))
                        {
                            double baseAspd = e.@base.TryGetValue("aspd", out var ba) && ba != 0 ? ba : 100;
                            S.Buff(e, KitShared.M("key", auraKey, "duration", 0.6, "refresh", "replace",
                                "mods", KitShared.M("aspd", -(1 - aspdMul) * baseAspd, "moveMul", moveMul)));
                        }
                    }, true);
                },
                ["chess_item_6_11_e"] = (b, u, rec, S, g) =>
                {
                    var p = Bp(rec, "act2autochess_equip_acarm122_global_buff");
                    if (p == null) return;
                    string partner = PartnerOf(b, p);
                    string key = S.Key("stealth");
                    double per = Num(G(p, "atk_per_sec")), max = Num(G(p, "max_atk"), 1);
                    double bonus = 0;
                    int seq = -1;
                    const double TICKS = 0.25;
                    S.Every(TICKS, (bb, __) =>
                    {
                        if (u.deploySeq != seq) { seq = u.deploySeq; bonus = 0; }
                        if (!ContentSupport.OnField(u) || !MemberOf(bb, u, "siracusaShip")) return;
                        bool stealth = u.s.flags.TryGetValue("stealth", out var st) && st;
                        if (stealth && bonus < max)
                        {
                            bonus = Math.Min(max, bonus + per * TICKS);
                            S.Buff(u, KitShared.M("key", key, "mods", ContentSupport.DirectMods(bonus), "refresh", "replace"));
                        }
                    });
                    S.On("damaged", (ctx, bb) =>
                    {
                        var c = (DamagedCtx)ctx;
                        bool stealth = u.s.flags.TryGetValue("stealth", out var st) && st;
                        if (!ReferenceEquals(c.source, u) || IsProc(c.dmg) || !(c.amount > 0) || bonus <= 0
                            || u.deploySeq != seq || !ContentSupport.OnField(u) || stealth) return;
                        bonus = 0;
                        if (partner != null && Carries(bb, u, partner) && c.target != null && c.target.alive && c.target.side == "enemy")
                        {
                            bb.DealDamage(u, c.target, bb.MakeDamage(KitShared.M("amount", u.s.atk * Num(G(p, "atk_scale")),
                                "type", "true", "canDodge", false, "tags", ProcTags("crest"))));
                            bb.Fx("strike", KitShared.M("x", c.target.x, "y", c.target.y, "id", (double)c.target.id,
                                "src", "item:chess_item_6_11_e", "key", G(rec, "id"), "from", (double)u.id));
                        }
                        bb.RemoveBuff(u, key);
                    });
                    S.On("death", (ctx, bb) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G(c, "unit"), u)) bonus = 0;
                    });
                },
            };

        public static bool HasBattleEffect(Battle b, Dictionary<string, object> rec)
        {
            if (rec == null || Convert.ToString(G(rec, "itemType"), System.Globalization.CultureInfo.InvariantCulture) != "EQUIP") return false;
            string key = ContentSupport.ItemKeyOf(b, G(rec, "id"));
            string behaviourKey = BehaviourKey(b, G(rec, "id"));
            if ((behaviourKey != null && BY_ITEM.ContainsKey(behaviourKey))
                || EXTRA_ITEMS.ContainsKey(key) || HammerInfoOf(b, key) != null) return true;
            return ContentSupport.BuffsOf(rec).Any(x =>
                STAT_BUFFS.Contains(Convert.ToString(x["bbKey"] ?? "", System.Globalization.CultureInfo.InvariantCulture))
                || Equals(x["bbKey"], STEAM_BUFF)
                || BY_BUFF.ContainsKey(Convert.ToString(x["bbKey"] ?? "", System.Globalization.CultureInfo.InvariantCulture))
                || EXTRA_BUFFS.ContainsKey(Convert.ToString(x["bbKey"] ?? "", System.Globalization.CultureInfo.InvariantCulture)));
        }

        public static void RegisterItemBehaviour(string key, Action<Battle, Unit, Dictionary<string, object>, ItemScope> fn)
        {
            if (fn == null || string.IsNullOrEmpty(key)) return;
            if (key.Contains("_e"))
            {
                if (!EXTRA_ITEMS.ContainsKey(key) && !BY_ITEM.ContainsKey(key))
                    EXTRA_ITEMS[key] = fn;
            }
            else if (!EXTRA_BUFFS.ContainsKey(key) && !BY_BUFF.ContainsKey(key)) EXTRA_BUFFS[key] = fn;
        }

        // ---- 缩放 ----

        static readonly ConditionalWeakTable<Battle, Dictionary<Unit, Dictionary<string, double>>> SCALES =
            new ConditionalWeakTable<Battle, Dictionary<Unit, Dictionary<string, double>>>();

        static Dictionary<string, object> ScaleParams(Dictionary<string, object> o, double f)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in o ?? new Dictionary<string, object>(StringComparer.Ordinal))
                outp[kv.Key] = kv.Value is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? (object)(d * f) : kv.Value;
            return outp;
        }

        static Dictionary<string, object> ScaledItemRecord(Dictionary<string, object> rec, double f)
        {
            if (rec == null || !(LA(rec, "buffs") is List<object> buffs)) return rec;
            var outp = new Dictionary<string, object>(rec, StringComparer.Ordinal);
            outp["buffs"] = buffs.Select(bv =>
            {
                if (!(bv is Dictionary<string, object> bd)) return bv;
                var nb = new Dictionary<string, object>(bd, StringComparer.Ordinal);
                nb["bb"] = ScaleParams(O(bd, "bb"), f);
                if (O(bd, "bbStr") is Dictionary<string, object> bs)
                {
                    var merged = new Dictionary<string, object>(bs, StringComparer.Ordinal);
                    foreach (var kv in ScaleParams(bs, f)) merged[kv.Key] = kv.Value;
                    nb["bbStr"] = merged;
                }
                return (object)nb;
            }).ToList();
            return outp;
        }

        // ---- 源石辅助仪继承缩放 ----
        // 基础版本数值 × 进阶系数 g（基础 1 / 进阶 2），再按继承比例 r 放大：
        //   常规数值（正向）：v * g * (1 + r) 线性最终乘区；负值（降低效果）保持不变。
        //   非常规离散数值（阻挡数、临时层数、复活次数等）：v * g * floor(r) 阶段性乘区（r < 100% 不增加）。
        //   倍率类数值（damage_scale / atk_scale > 1）：只放大超出 1 的部分。
        //   控制/标志/几何/代价类键不参与缩放。
        static readonly HashSet<string> INHERIT_NO_SCALE = new HashSet<string>(StringComparer.Ordinal)
        {
            "at_root", "can_double", "have_splash_damage", "ratio_bond", "key",
            "sp_cost_scale", "sp_cost_min", "hp_ratio_base", "damage",
            "radius", "range_radius", "splash_cd",
        };
        static readonly HashSet<string> INHERIT_DISCRETE = new HashSet<string>(StringComparer.Ordinal)
        {
            "block_cnt", "block_cnt_cell", "temp_stack_count_add", "temp_stack_count_max",
            "max_respawn_cnt", "max_stack_cnt", "layer", "layer_max", "max_layer",
            "atk_buff_cnt", "atk_speed_layer_max", "taunt_level", "double_damage",
            "count", "min", "max", "option_count", "select_count", "refresh_cnt",
            "choice_cnt", "merge_num", "n", "delta",
        };
        static readonly HashSet<string> INHERIT_MULTIPLIER = new HashSet<string>(StringComparer.Ordinal)
        {
            "damage_scale", "atk_scale",
        };

        static double InheritScaledValue(string key, double v, double g, double ratio)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || v == 0) return v;
            if (INHERIT_NO_SCALE.Contains(key)) return v;
            if (v < 0) return v;
            if (INHERIT_MULTIPLIER.Contains(key) && v > 1)
                return 1 + (v - 1) * g * (1 + ratio);
            if (INHERIT_DISCRETE.Contains(key))
                return v * g * Math.Floor(ratio + 1e-9);
            return v * g * (1 + ratio);
        }

        static Dictionary<string, object> InheritScaleMap(Dictionary<string, object> map, double g, double ratio)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in map ?? new Dictionary<string, object>(StringComparer.Ordinal))
                outp[kv.Key] = kv.Value is double d ? (object)InheritScaledValue(kv.Key, d, g, ratio) : kv.Value;
            return outp;
        }

        static Dictionary<string, object> InheritScaledRecord(Dictionary<string, object> baseRec, double g, double ratio)
        {
            if (baseRec == null) return null;
            var outp = new Dictionary<string, object>(baseRec, StringComparer.Ordinal);
            if (LA(baseRec, "buffs") is List<object> buffs)
            {
                outp["buffs"] = buffs.Select(bv =>
                {
                    if (!(bv is Dictionary<string, object> bd)) return bv;
                    var nb = new Dictionary<string, object>(bd, StringComparer.Ordinal);
                    nb["bb"] = InheritScaleMap(O(bd, "bb"), g, ratio);
                    if (O(bd, "bbStr") is Dictionary<string, object> bs)
                    {
                        var merged = new Dictionary<string, object>(bs, StringComparer.Ordinal);
                        foreach (var kv in InheritScaleMap(bs, g, ratio)) merged[kv.Key] = kv.Value;
                        nb["bbStr"] = merged;
                    }
                    return (object)nb;
                }).ToList();
            }
            if (O(baseRec, "params") is Dictionary<string, object> prm) outp["params"] = InheritScaleMap(prm, g, ratio);
            return outp;
        }

        /// <summary>取装备的基础版本记录（进阶装备也回到基础版本），并给出进阶系数（基础 1 / 进阶 2）。</summary>
        static Dictionary<string, object> InheritBaseRecord(Battle b, string sid, out double g)
        {
            var rec = ContentSupport.ItemRecord(b, sid);
            bool golden = (rec != null && Json.Truthy(G(rec, "isGolden"))) || ContentSupport.IsGoldenId(sid);
            string baseId = rec != null ? G(rec, "baseId") as string : null;
            if (string.IsNullOrEmpty(baseId) || baseId == sid)
            {
                if (golden && sid != null && sid.EndsWith("_b", StringComparison.Ordinal))
                {
                    string cand = sid.Substring(0, sid.Length - 2) + "_a";
                    if (ContentSupport.ItemRecord(b, cand) != null) baseId = cand;
                }
                else baseId = sid;
            }
            g = golden ? 2 : 1;
            return ContentSupport.ItemRecord(b, baseId) ?? rec;
        }

        /// <summary>源石辅助仪继承装备的战斗记录：以基础版本为准，按进阶系数与继承比例缩放。</summary>
        static Dictionary<string, object> DeviceInheritedRecord(Battle b, string sid, double ratio)
        {
            var baseRec = InheritBaseRecord(b, sid, out var g);
            if (baseRec == null) return null;
            return InheritScaledRecord(baseRec, g, Math.Max(0, ratio));
        }

        static double ItemScale(Battle b, Unit u, string key)
        {
            if (!SCALES.TryGetValue(b, out var perBattle)) return 1;
            if (!perBattle.TryGetValue(u, out var perUnit)) return 1;
            return perUnit.TryGetValue(key, out var f) && f >= 0 && Math.Abs(f - 1) > 1e-12 ? f : 1;
        }

        public static bool SetItemEffectScale(Battle b, Unit u, string key, double factor)
        {
            if (b == null || u == null || string.IsNullOrEmpty(key)) return false;
            double f = factor;
            if (double.IsNaN(f) || double.IsInfinity(f) || f < 0) return false;
            if (!SCALES.TryGetValue(b, out var perBattle))
            {
                perBattle = new Dictionary<Unit, Dictionary<string, double>>();
                SCALES.Add(b, perBattle);
            }
            if (!perBattle.TryGetValue(u, out var perUnit))
            {
                perUnit = new Dictionary<string, double>(StringComparer.Ordinal);
                perBattle[u] = perUnit;
            }
            double cur = perUnit.TryGetValue(key, out var cv) ? cv : 1;
            if (Math.Abs(cur - f) < 1e-12) return false;
            if (Math.Abs(f - 1) < 1e-12) perUnit.Remove(key); else perUnit[key] = f;
            var rt = Runtime(b);
            if (rt.grants.TryGetValue(u, out var gm))
                foreach (var g in gm.Values.Where(x => !x.lent && x.key == key).ToList())
                {
                    var id = g.id;
                    g.scope.Dispose();
                    InstallItem(b, u, id);
                }
            return true;
        }

        // ---- 安装 / 借用 ----

        public static ItemGrant InstallItem(Battle b, Unit u, object itemId, bool lent = false, double? inheritRatio = null)
        {
            var rec = ContentSupport.ItemRecord(b, Convert.ToString(itemId, System.Globalization.CultureInfo.InvariantCulture));
            if (!ContentSupport.IsOp(u) || !HasBattleEffect(b, rec)) return null;
            var rt = Runtime(b);
            var gm = GrantsOf(rt, u);
            string sid = Convert.ToString(itemId, System.Globalization.CultureInfo.InvariantCulture);
            string gid = lent ? "lend:" + sid : "own:" + sid + ":" + gm.Count;
            var S = new ItemScope
            {
                b = b, u = u,
                tag = "item:" + sid + (lent ? "@lend" : "") + (inheritRatio.HasValue ? "#" + gm.Count : ""),
            };
            string key = ContentSupport.ItemKeyOf(b, itemId);
            double scale = ItemScale(b, u, key);
            var eff = inheritRatio.HasValue
                ? (DeviceInheritedRecord(b, sid, inheritRatio.Value) ?? rec)
                : (Math.Abs(scale - 1) < 1e-12 ? rec : ScaledItemRecord(rec, scale));
            var grant = new ItemGrant { gid = gid, id = sid, key = key, lent = lent, scope = S };
            grant.dispose = () =>
            {
                if (S.disposed) return;
                S.Dispose();
                grant.timer?.Cancel();
                if (gm.TryGetValue(gid, out var cur) && ReferenceEquals(cur, grant)) gm.Remove(gid);
            };
            gm[gid] = grant;
            try
            {
                foreach (var bf in ContentSupport.BuffsOf(eff))
                {
                    string bk = Convert.ToString(bf["bbKey"] ?? "", System.Globalization.CultureInfo.InvariantCulture);
                    if (STAT_BUFFS.Contains(bk))
                    {
                        var mods = StatMods(bf["p"] as Dictionary<string, object>);
                        if (mods != null) S.Stat("stat:" + bk, mods);
                    }
                    else if (BY_BUFF.TryGetValue(bk, out var fn)) fn(b, u, bf["p"] as Dictionary<string, object>, S);
                    else if (EXTRA_BUFFS.TryGetValue(bk, out var fn2)) fn2(b, u, bf["p"] as Dictionary<string, object>, S);
                }
                var h = HammerInfoOf(b, key);
                if (h != null)
                {
                    var hs = HammerAcquire(b, rt, u);
                    hs.own[h.type] = (hs.own.TryGetValue(h.type, out var ov) ? ov : 0) + 1;
                    if (!hs.pars.ContainsKey(h.type)) hs.pars[h.type] = Bp(eff, h.bbKey);
                    HammerRefresh(b, rt, u, hs);
                    S.OnDispose(() =>
                    {
                        hs.own[h.type] = Math.Max(0, hs.own[h.type] - 1);
                        HammerRelease(b, rt, u, hs);
                    });
                }
                // 规程 终极维式重锤 自带蒸汽 buff（不是默认蒸汽之心）；默认数据走 BY_ITEM 的 chess_item_6_05_e。
                var steamBuff = Bp(eff, STEAM_BUFF);
                if (steamBuff != null && !string.Equals(key, STEAM_KEY, StringComparison.Ordinal))
                {
                    var hs = HammerAcquire(b, rt, u);
                    hs.regulation = true;
                    hs.steam++;
                    if (hs.steamP == null) hs.steamP = steamBuff;
                    HammerRefresh(b, rt, u, hs);
                    S.OnDispose(() =>
                    {
                        hs.steam = Math.Max(0, hs.steam - 1);
                        if (hs.steam <= 0) hs.regulation = false;
                        HammerRelease(b, rt, u, hs);
                    });
                }
                string behaviourKey = BehaviourKey(b, itemId);
                if (behaviourKey != null && BY_ITEM.TryGetValue(behaviourKey, out var itemFn)) itemFn(b, u, eff, S, grant);
                else if (EXTRA_ITEMS.TryGetValue(key, out var itemFn2)) itemFn2(b, u, eff, S);
            }
            catch (Exception err)
            {
                b.HandlerError("item:" + sid, u, err);
            }
            return grant;
        }

        public static void Install(Battle battle)
        {
            bool any = false;
            foreach (var u in battle.allyUnits)
                if (u.kind == "op" && ContentSupport.ItemsOf(u).Count > 0) { any = true; break; }
            if (!any) return;
            foreach (var u in battle.allyUnits)
            {
                if (u.kind != "op") continue;
                var ids = ContentSupport.ItemsOf(u).ToList();
                for (int i = 0; i < ids.Count; i++)
                {
                    bool inherited = u.deviceInheritedStart >= 0 && i >= u.deviceInheritedStart;
                    InstallItem(battle, u, ids[i], false, inherited ? (double?)u.deviceInheritedRatio : null);
                }
            }
        }

        public static int LendItemEffects(Battle b, Unit from, Unit to, double maxTier = 5, double duration = 60)
        {
            if (b == null || !ContentSupport.IsOp(from) || !ContentSupport.IsOp(to) || ReferenceEquals(from, to)) return 0;
            if (!to.alive || to.removed) return 0;
            double dur = Num(duration, 60);
            if (!(dur > 0)) return 0;
            var rt = Runtime(b);
            var gm = GrantsOf(rt, to);
            int n = 0;
            foreach (var id in ContentSupport.ItemsOf(from).ToList())
            {
                var rec = ContentSupport.ItemRecord(b, Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture));
                if (rec == null || Num(G(rec, "tier"), 99) > maxTier || !HasBattleEffect(b, rec)) continue;
                string sid = Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture);
                if (!gm.TryGetValue("lend:" + sid, out var g)) g = InstallItem(b, to, id, true);
                if (g == null) continue;
                g.timer?.Cancel();
                g.until = b.time + dur;
                g.timer = b.After(dur, (b2, __) => g.dispose());
                n++;
            }
            if (n > 0)
                ContentSupport.FxOn(b, "buff", to, "item:lend", "lend",
                    KitShared.M("from", (double)from.id, "n", (double)n, "duration", dur));
            return n;
        }

        public static List<Dictionary<string, object>> ItemGrants(Battle b, Unit u)
        {
            var rt = Runtime(b);
            if (!rt.grants.TryGetValue(u, out var g)) return new List<Dictionary<string, object>>();
            return g.Values.Select(x => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = x.id, ["key"] = x.key, ["lent"] = x.lent, ["until"] = x.until,
            }).ToList();
        }
    }
}
