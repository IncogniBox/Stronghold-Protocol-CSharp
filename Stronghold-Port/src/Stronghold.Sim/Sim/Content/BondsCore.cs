// Stronghold.Sim / Content/BondsCore.cs
//
// 逐行移植自原工程 server/sim/content/bonds/core.js（核心盟约的战斗侧）。
//   第一批：公共（bondBb / reached / yanyouShare / prdConstant / 层数刷新 / 命中与承伤分发）与
//           炎 / 萨尔贡 / 维多利亚 / 谢拉格 / 拉特兰 五条核心盟约。
//   阿戈尔 / 叙拉古 / 卡西米尔 与重构模拟紧随其后。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class BondsCore
    {
        static readonly Dictionary<string, string> BUFF_KEYS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["yanShip"] = "act1autochess_bond_eff_yan",
            ["sargonShip"] = "act1autochess_bond_eff_sargon",
            ["victoriaShip"] = "act1autochess_bond_eff_victoria",
            ["kjeragShip"] = "act1autochess_bond_eff_kjerag",
            ["lateranoShip"] = "act1autochess_bond_eff_laterano",
            ["egirShip"] = "act1autochess_bond_eff_egir",
            ["siracusaShip"] = "act2autochess_bond_eff_siracusa",
            ["kazimierzShip"] = "act2autochess_bond_eff_kazimierz",
        };
        const string SARGON_SHARE_KEY = "act2autochess_bond_eff_sargon[share]";

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        // ---- 公共 ----

        /// <summary>核心盟约的效果黑板 `{...bb, ...bbStr}`（记录缺失时 null）。</summary>
        public static Dictionary<string, object> BondBb(Battle b, string bondId, string key = null, object pid = null)
        {
            var rec = pid != null ? ContentSupport.PlayerBondRecord(b, pid, bondId) : ContentSupport.BondRecord(b, bondId);
            if (rec == null) return null;
            if (key == null) BUFF_KEYS.TryGetValue(bondId ?? "", out key);
            var hit = key != null ? ContentSupport.BuffParams(rec, key) : null;
            if (hit != null) return hit;
            var own = G(rec, "bbStr") is Dictionary<string, object> bs && G(bs, "key") is string ok && ok.Length > 0 ? ok : null;
            return own != null && own != key ? ContentSupport.BuffParams(rec, own) : hit;
        }

        /// <summary>玩家 pid 是否已达到需要 cnt 名成员的盟约档位。</summary>
        public static bool Reached(Battle b, object pid, string bondId, object cnt)
        {
            var st = ContentSupport.BondState(b, pid, bondId);
            if (st == null || !Json.Truthy(G(st, "active"))) return false;
            double need = Num(cnt);
            if (!(need > 0)) return true;
            if (Num(G(st, "count")) >= need) return true;
            var th = LA(ContentSupport.BondRecord(b, bondId), "thresholds");
            int idx = th != null ? th.FindIndex(x => Num(x) == need) : -1;
            return idx >= 0 && ContentSupport.BondTier(b, pid, bondId) >= idx + 1;
        }

        static readonly Regex RX_SHARE = new Regex(@"总和的\s*(\d+(?:\.\d+)?)\s*%", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>“总和的30%” → 0.3（炎佑的属性分摊）。</summary>
        public static double YanyouShare(Battle b)
        {
            var rec = ContentSupport.BondRecord(b, "yanShip");
            string text = Convert.ToString(G(rec, "effectDesc") ?? G(rec, "desc") ?? "", System.Globalization.CultureInfo.InvariantCulture);
            double raw = Professions.TextFinite(text, RX_SHARE, double.NaN);
            double v = raw / 100;
            return v > 0 && v <= 10 ? v : 0.3;
        }

        static readonly Dictionary<double, double> PRD = new Dictionary<double, double>();

        /// <summary>名义概率 p 的伪随机分布常数 C（长跑概率 = p）。</summary>
        public static double PrdConstant(double p)
        {
            if (!(p > 0)) return 0;
            if (p >= 1) return 1;
            if (PRD.TryGetValue(p, out var cached)) return cached;
            double Rate(double c)
            {
                double exp = 0, notYet = 1;
                double nMax = Math.Ceiling(1 / c) + 1;
                for (int n = 1; n <= nMax && notYet > 0; n++)
                {
                    double pn = Math.Min(1, n * c);
                    exp += n * notYet * pn;
                    notYet *= 1 - pn;
                }
                return exp > 0 ? 1 / exp : 1;
            }
            double lo = 0, hi = p;
            for (int i = 0; i < 50; i++)
            {
                double mid = (lo + hi) / 2;
                if (Rate(mid) < p) lo = mid; else hi = mid;
            }
            double cc = (lo + hi) / 2;
            PRD[p] = cc;
            return cc;
        }

        // ---- 每场管线 ----

        sealed class BondCoreState
        {
            public Dictionary<string, List<Action>> refreshers = new Dictionary<string, List<Action>>(StringComparer.Ordinal);
            public HashSet<string> pending = new HashSet<string>(StringComparer.Ordinal);
            public Dictionary<Unit, List<Action<HitCtx>>> hitFns = new Dictionary<Unit, List<Action<HitCtx>>>();
            public Dictionary<Unit, List<Action<DamagedCtx>>> dmgFns = new Dictionary<Unit, List<Action<DamagedCtx>>>();
            public HashSet<string> hooked = new HashSet<string>(StringComparer.Ordinal);
        }

        static BondCoreState CoreState(Battle b)
            => ContentSupport.BattleStore(b, "bonds:core", () => new BondCoreState()) as BondCoreState;

        public static void OnLayers(Battle b, object pid, string bondId, Action fn)
        {
            var st = CoreState(b);
            string k = Convert.ToString(pid, System.Globalization.CultureInfo.InvariantCulture) + "|" + bondId;
            if (!st.refreshers.TryGetValue(k, out var list)) { list = new List<Action>(); st.refreshers[k] = list; }
            list.Add(fn);
            if (!st.hooked.Add("layerGain")) return;
            b.On("layerGain", (ctx, bb) =>
            {
                var c = (Dictionary<string, object>)ctx;
                string key = Convert.ToString(G(c, "playerId"), System.Globalization.CultureInfo.InvariantCulture) + "|"
                             + Convert.ToString(G(c, "bondId"), System.Globalization.CultureInfo.InvariantCulture);
                if (!st.refreshers.TryGetValue(key, out var fns) || st.pending.Contains(key)) return;
                st.pending.Add(key);
                b.After(0, (b2, __) =>
                {
                    st.pending.Remove(key);
                    foreach (var f in fns) f();
                });
            }, -100);
        }

        static void OnUnitHit(Battle b, Unit unit, Action<HitCtx> fn)
        {
            var st = CoreState(b);
            if (!st.hitFns.TryGetValue(unit, out var list)) { list = new List<Action<HitCtx>>(); st.hitFns[unit] = list; }
            list.Add(fn);
            if (!st.hooked.Add("hit")) return;
            b.On("hit", (ctx, bb) =>
            {
                var c = (HitCtx)ctx;
                if (c.source != null && st.hitFns.TryGetValue(c.source, out var fns))
                    foreach (var f in fns) f(c);
            });
        }

        public static void OnUnitDamaged(Battle b, Unit unit, Action<DamagedCtx> fn)
        {
            var st = CoreState(b);
            if (!st.dmgFns.TryGetValue(unit, out var list)) { list = new List<Action<DamagedCtx>>(); st.dmgFns[unit] = list; }
            list.Add(fn);
            if (!st.hooked.Add("damaged")) return;
            b.On("damaged", (ctx, bb) =>
            {
                var c = (DamagedCtx)ctx;
                if (c.source != null && st.dmgFns.TryGetValue(c.source, out var fns))
                    foreach (var f in fns) f(c);
            });
        }

        public static bool IsEnemyTarget(Unit t) => t != null && t.side == "enemy" && t.alive;
        public static bool OwnTag(DamageInfo dmg, string tag) => dmg != null && dmg.tags != null && dmg.tags.Contains(tag);

        // ---- 炎 ----

        static void InstallYan(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            double L() => ContentSupport.BondLayers(b, pid, "yanShip");
            void Apply()
            {
                var mods = ContentSupport.DirectMods(Num(G(bb, "base_atk")) + Num(G(bb, "atk_per_stack")) * L());
                foreach (var u in members) ContentSupport.PassiveBuff(b, u, "bond:yan", mods);
            }
            Apply();
            OnLayers(b, pid, "yanShip", Apply);
            if (!Reached(b, pid, "yanShip", G(bb, "power_bond_char_cnt"))) return;
            bool ex = Reached(b, pid, "yanShip", G(bb, "ex_bond_char_cnt"));
            b.On("battleStart", (_, __) =>
            {
                double atk = 0, hp = 0;
                foreach (var u in ContentSupport.PlayerOps(b, pid, true))
                {
                    if (!ContentSupport.UnitBonds(b, u).Contains("yanShip")) continue;
                    atk += u.s.atk;
                    hp += u.s.maxHp;
                }
                if (!(hp > 0)) return;
                double share = YanyouShare(b);
                var outp = TokenKits.SpawnYanyou(b, pid, atk * share, hp * share,
                    ex ? Num(G(bb, "atk"), 1) : 1, ex ? Math.Max(0, 1 - Num(G(bb, "damage_resistance"))) : 1,
                    ex ? 2 : 1);
                foreach (var y in outp) y.mem["bondYan"] = true;
            }, 0, null, null, true);
        }

        // ---- 萨尔贡 ----

        static void InstallSargon(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            var memberSet = new HashSet<Unit>(members);
            var ps = ContentSupport.Player(b, pid);
            var share = ContentSupport.BuffParams(ContentSupport.BondRecord(b, "sargonShip"), SARGON_SHARE_KEY);
            string band = ps?.bandId != null ? Convert.ToString(ps.bandId, System.Globalization.CultureInfo.InvariantCulture) : null;
            bool narant = share != null && band != null && Equals(G(share, "valid_in_band"), band);
            var main = narant ? share : bb;
            bool six = Reached(b, pid, "sargonShip", Num(G(main, "power_bond_char_cnt"), 6));
            bool atkStacks = six && !narant && !(G(bb, "invalid_in_band") != null && Equals(G(bb, "invalid_in_band"), band));
            double maxStacks = Math.Max(1, Math.Floor(Num(G(main, "max_buff_stack_cnt"), 25)));
            double perAtk = Num(G(bb, "base_atk"));
            void SyncAtk(Unit u)
            {
                if (!atkStacks) return;
                int n = u.buffs.Count(x => x.key == "bond:sargon");
                if (n > 0 && u.alive)
                    b.AddBuff(u, KitShared.M("key", "bond:sargon:atk", "mods", ContentSupport.DirectMods(perAtk * n)));
                else b.RemoveBuff(u, "bond:sargon:atk");
            }
            b.On("skillStart", (ctx, bb2) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || !memberSet.Contains(unit)) return;
                double L = ContentSupport.BondLayers(b, pid, "sargonShip");
                double dur = Num(G(main, "base_time")) + Num(G(main, "time_per_stack")) * L;
                if (dur > 0)
                {
                    foreach (var m in members)
                    {
                        if (!ContentSupport.OnField(m)) continue;
                        b.AddBuff(m, KitShared.M("key", "bond:sargon", "duration", dur, "refresh", "independent",
                            "maxStacks", maxStacks, "mods", KitShared.M("aspd", Num(G(main, "base_attack_speed"))),
                            "onExpire", (BuffHook)((buff, bobj, unit2) => SyncAtk(unit2)),
                            "onRemove", (BuffHook)((buff, bobj, unit2) => SyncAtk(unit2))));
                        SyncAtk(m);
                    }
                }
                if (narant && six) LendAround(b, unit, share, L);
            });
        }

        static void LendAround(Battle b, Unit from, Dictionary<string, object> share, double L)
        {
            if (ContentSupport.ItemsOf(from).Count == 0) return;
            double duration = Num(G(share, "base_power_time")) + Num(G(share, "power_time_per_stack")) * L;
            if (!(duration > 0)) return;
            double maxTier = Num(G(share, "filter_item_level"), 5);
            int n = 0;
            foreach (var a in ContentSupport.AlliesAround(b, from, ContentSupport.N8))
            {
                if (!ContentSupport.IsOp(a)) continue;
                ContentItems.LendItemEffects(b, from, a, maxTier, duration);
                n++;
            }
            if (n > 0) ContentSupport.FxOn(b, "bondShare", from, "bond:sargonShip", "narant",
                KitShared.M("n", (double)n, "duration", duration));
        }

        // ---- 维多利亚 ----

        static void InstallVictoria(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            void Apply()
            {
                double mul = Num(G(bb, "base_damage_scale"), 1)
                             + Num(G(bb, "damage_scale_per_stack")) * ContentSupport.BondLayers(b, pid, "victoriaShip");
                foreach (var u in members)
                    if (ContentSupport.ItemsOf(u).Count >= 1)
                        ContentSupport.PassiveBuff(b, u, "bond:victoria", KitShared.M("dmgDealtMul", mul));
            }
            Apply();
            OnLayers(b, pid, "victoriaShip", Apply);
            if (!Reached(b, pid, "victoriaShip", G(bb, "power_bond_char_cnt"))) return;
            double normal = Num(G(bb, "atk_normal_equip")), golden = normal + Num(G(bb, "atk_golden_equip"));
            foreach (var u in members)
            {
                var ids = ContentSupport.ItemsOf(u);
                if (ids.Count == 0) continue;
                double add = 0;
                foreach (var id in ids) add += ContentSupport.IsGoldenId(id) ? golden : normal;
                if (add > 0) ContentSupport.PassiveBuff(b, u, "bond:victoria:atk", ContentSupport.DirectMods(add));
            }
        }

        // ---- 谢拉格 ----

        static void InstallKjerag(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            double baseSc = Num(G(bb, "base_damage_scale"), 1);
            foreach (var u in members) ContentSupport.PassiveBuff(b, u, "bond:kjerag", KitShared.M("dmgDealtMul", baseSc));
            double ex = Num(G(bb, "base_ex_damage_scale"), baseSc), per = Num(G(bb, "ex_damage_scale_per_stack"));
            void OnHit(HitCtx c)
            {
                var t = c.target;
                if (!IsEnemyTarget(t) || c.dmg == null) return;
                bool cold = t.s.flags.TryGetValue("cold", out var cd) && cd;
                bool freeze = t.s.flags.TryGetValue("freeze", out var fz) && fz;
                if (!cold && !freeze) return;
                double target = ex + per * ContentSupport.BondLayers(b, pid, "kjeragShip");
                if (baseSc > 0 && target > 0) c.dmg.mul *= target / baseSc;
            }
            foreach (var u in members) OnUnitHit(b, u, OnHit);
            if (Reached(b, pid, "kjeragShip", G(bb, "power_bond_char_cnt")))
                Devices.KjeragColdWind(b, pid, bb);
        }

        // ---- 拉特兰 ----

        static void InstallLaterano(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            var memberSet = new HashSet<Unit>(members);
            b.On("skillStart", (ctx, bb2) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                var skill = G(c, "skill") as SkillRuntime;
                if (unit == null || !memberSet.Contains(unit) || skill == null || skill.kind != "ammo" || !(skill.ammoLeft > 0)) return;
                double mul = 1 + Num(G(bb, "base_ammo_percent"))
                             + Num(G(bb, "ammo_percent_per_stack")) * ContentSupport.BondLayers(b, pid, "lateranoShip");
                double n = Math.Floor(skill.ammoLeft * mul + 1e-9);
                if (!double.IsNaN(n) && !double.IsInfinity(n) && n > skill.ammoLeft) skill.ammoLeft = n;
            }, -10);
            if (!Reached(b, pid, "lateranoShip", G(bb, "power_bond_char_cnt"))) return;
            double per = Num(G(bb, "atk_per_consume"));
            double cap = G(bb, "max_atk_for_consume") is double mc && !double.IsNaN(mc) ? mc : double.PositiveInfinity;
            if (!(per > 0)) return;
            double used = 0, bonus = 0;
            b.On("ammoUsed", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var unit = G(c, "unit") as Unit;
                if (unit == null || !memberSet.Contains(unit) || bonus >= cap) return;
                used++;
                bonus = Math.Min(cap, used * per);
                foreach (var m in members)
                    ContentSupport.PassiveBuff(b, m, "bond:laterano:ammo", ContentSupport.DirectMods(bonus));
            });
        }

        // ---- 注册表 ----

        public delegate void BondInstaller(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members);

        public static readonly Dictionary<string, BondInstaller> INSTALLERS = new Dictionary<string, BondInstaller>(StringComparer.Ordinal)
        {
            ["yanShip"] = InstallYan,
            ["sargonShip"] = InstallSargon,
            ["victoriaShip"] = InstallVictoria,
            ["kjeragShip"] = InstallKjerag,
            ["lateranoShip"] = InstallLaterano,
        };

        static readonly Dictionary<string, BondInstaller> EXTRA_INSTALLERS = new Dictionary<string, BondInstaller>(StringComparer.Ordinal);

        public static void RegisterBondInstaller(string bondId, BondInstaller fn)
        {
            if (fn != null && bondId != null && !EXTRA_INSTALLERS.ContainsKey(bondId) && !INSTALLERS.ContainsKey(bondId))
                EXTRA_INSTALLERS[bondId] = fn;
        }

        public static void Install(Battle b)
        {
            if (b?.players == null) return;
            StardustBonds.RegisterAll();
            StardustTraits.Install(b);
            foreach (var p in b.players)
            {
                if (p.bonds == null) continue;
                foreach (var kv in INSTALLERS.Concat(BondsCore2.INSTALLERS).Concat(EXTRA_INSTALLERS))
                {
                    if (!ContentSupport.BondActive(b, p.playerId, kv.Key)) continue;
                    var members = ContentSupport.BondMembers(b, p.playerId, kv.Key);
                    if (members.Count == 0) continue;
                    // 规程：按玩家盟约记录的效果 id 分发（炎/维多利亚/乌萨斯等换了 act3 效果）；
                    // 策略的指令可用 auto_chess_effect_replace 替换该玩家记录的效果。
                    var prec = ContentSupport.PlayerBondRecord(b, p.playerId, kv.Key);
                    string effectId = G(prec, "effectId") as string;
                    if (effectId != null && BondsRegulation.InstallEffect(b, p.playerId, kv.Key, effectId, members)) continue;
                    // 盟约记录仍带盟约键时以它为准（上半 炎没有 ex_bond_char_cnt）；换过指令时记录里拷来的赛季 buffs
                    // 少了那个键，就改用效果记录。再把炎佑的 spawn 并入缺少 power 的主 buff。
                    BUFF_KEYS.TryGetValue(kv.Key, out var legacyKey);
                    var effectRec = effectId != null ? ContentSupport.EffectRecord(b, effectId) : null;
                    var onBond = legacyKey != null ? ContentSupport.BuffParams(prec, legacyKey) : null;
                    var swapped = onBond ?? (legacyKey != null ? ContentSupport.BuffParams(effectRec, legacyKey) : null);
                    if (swapped != null && kv.Key == "yanShip" && !(Num(G(swapped, "power_bond_char_cnt")) > 0))
                    {
                        var spawn = ContentSupport.BuffParams(onBond != null ? prec : effectRec, "act1autochess_bond_eff_yan[spawn]");
                        if (spawn != null)
                        {
                            var merged = new Dictionary<string, object>(swapped, StringComparer.Ordinal);
                            foreach (var skv in spawn) merged[skv.Key] = skv.Value;
                            swapped = merged;
                        }
                    }
                    var bb = swapped ?? BondBb(b, kv.Key, null, p.playerId);
                    if (bb == null) continue;
                    try { kv.Value(b, p.playerId, bb, members); }
                    catch (Exception err) { b.HandlerError("bond:" + kv.Key, null, err); }
                }
            }
            BondsRegulation.InstallExtra(b);
        }

        // 旧版安装器入口（BondsRegulation 的 legacy 路径用）。
        internal static void InstallKjeragLegacy(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
            => InstallKjerag(b, pid, bb, members);
    }
}
