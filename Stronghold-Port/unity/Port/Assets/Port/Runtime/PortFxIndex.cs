// unity/Port/Assets/Port/Runtime/PortFxIndex.cs
//
// 官方特效索引 `local/fx/index.json`（`local-fx.json` 的 `groups.fx.index` 指向它）的运行时读取：
// 给「战斗事件 → 官方特效」的接线提供按键 —— 单位某个模式的 attack 的 `cast` / `hit` 行、
// `generic.hit` 按伤害类型、`generic.die` 按敌我、`generic.birth`、`generic.status`、弹道与皮肤。
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public sealed class PortFxIndex
    {
        readonly Dictionary<string, object> _units;
        readonly Dictionary<string, object> _generic;
        readonly Dictionary<string, object> _skins;
        readonly Dictionary<string, object> _projectiles;
        /// <summary>整份索引（`VfxTalents.FormModes` 要按 units 查形态 → 模式的映射）。</summary>
        readonly Dictionary<string, object> _doc;
        /// <summary>单位 → 形态映射（talents 的 reborn / doll 规则），按需算一次。</summary>
        readonly Dictionary<string, Dictionary<string, object>> _formMaps
            = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);

        public PortFxIndex(Dictionary<string, object> tables)
        {
            string path = IndexPath(tables);
            var file = PortAssets.FileOf(path);
            if (file == null || !File.Exists(file)) return;
            try
            {
                var doc = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
                if (doc == null) return;
                _doc = doc;
                _units = doc.TryGetValue("units", out var u) ? u as Dictionary<string, object> : null;
                _generic = doc.TryGetValue("generic", out var g) ? g as Dictionary<string, object> : null;
                _skins = doc.TryGetValue("skins", out var s) ? s as Dictionary<string, object> : null;
                _projectiles = doc.TryGetValue("projectiles", out var pr) ? pr as Dictionary<string, object> : null;
                // index 版本决定挂点是否要套 skinShift（v2 起不需要）
                VfxMounts.SetIndexVersion(KitShared.Num(doc.TryGetValue("version", out var ver) ? ver : null, 1));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[fx-index] " + e.Message);
            }
        }

        public bool Available => _units != null;
        public int UnitCount => _units != null ? _units.Count : 0;
        /// <summary>整份索引（天赋 binding 之类的纯查询用）。</summary>
        public Dictionary<string, object> Document => _doc;

        /// <summary>一次攻击的一行：特效键 + 是否一次性（`oneshot=0` 是循环行，要定时停）。</summary>
        public sealed class FxRow
        {
            public string key;
            public bool oneshot;
            /// <summary>施放行朝向用单位四方向（JS `useFourDirectionalFace`）。</summary>
            public bool fourFace;
            /// <summary>命中行朝「攻击者→目标」方向（JS `useOwnerToTargetDirection`）。</summary>
            public bool aimTarget;
        }

        /// <summary>
        /// 单位某模式下 `cast` / `hit` 的**全部行**（每行按 JS `_rowKeys` 只出一个键：方向行按 `dir` 取槽位、
        /// `onlyOnce` 从第二次攻击起跳过、`hookEffectAfterFirstAttack` 从第二次攻击起替换）。
        /// `blocked`：被阻挡时用 `combat`（敌人的近战 blow）。`nth` 是这个单位的第几次攻击（0 起）。
        /// `mode`：当前模式记录（`Mode(...)`）；不给就退化为 Default。
        /// </summary>
        public List<FxRow> AttackRows(string unitKey, bool hit, bool blocked = false, string dir = null, int nth = 0,
            Dictionary<string, object> mode = null)
        {
            var outp = new List<FxRow>();
            var attack = AttackOf(unitKey, blocked, mode);
            if (attack != null) AddRows(attack, hit ? "hit" : "cast", dir, nth, outp);
            return outp;
        }

        /// <summary>
        /// 这次攻击打在**目标**身上的全部行（`castTarget` / `inputTarget`，JS `_casts` 的 onTarget 分支）。
        /// 索引里只有 14 条这样的行（如 `char_2015_dusk` 的两条 inputTarget、`char_1042_phatm2` 的 castTarget）。
        /// </summary>
        public List<FxRow> TargetRows(string unitKey, bool blocked = false, string dir = null, int nth = 0,
            Dictionary<string, object> mode = null)
        {
            var outp = new List<FxRow>();
            var attack = AttackOf(unitKey, blocked, mode);
            if (attack == null) return outp;
            AddRows(attack, "castTarget", dir, nth, outp);
            AddRows(attack, "inputTarget", dir, nth, outp);
            return outp;
        }

        /// <summary>第一行（没有返回 null；见 `AttackRows`）。</summary>
        public FxRow AttackRow(string unitKey, bool hit, bool blocked = false)
        {
            var rows = AttackRows(unitKey, hit, blocked);
            return rows.Count > 0 ? rows[0] : null;
        }

        /// <summary>第一行的键（见 `AttackRow`）。</summary>
        public string AttackKey(string unitKey, bool hit, bool blocked = false)
            => AttackRow(unitKey, hit, blocked)?.key;

        /// <summary>`generic.hit`：治疗 / 敌人造成 / 法术 / 物理。</summary>
        public string GenericHit(string damageType, bool fromEnemy)
        {
            if (_generic == null || !(_generic.TryGetValue("hit", out var raw)) || !(raw is Dictionary<string, object> hit))
                return null;
            string key = damageType == "heal" ? "heal" : fromEnemy ? "enemy" : damageType == "arts" ? "arts" : "phys";
            return hit.TryGetValue(key, out var v) ? v as string : null;
        }

        /// <summary>`generic.die`（单位自己的死亡特效优先；敌我用 `char` / `enemy`）。</summary>
        public string DieKey(string unitKey, bool isEnemy, Dictionary<string, object> mode = null)
        {
            var unit = Unit(unitKey);
            mode = mode ?? DefaultModeOf(unit);
            string key = Text(mode, "overrideDeadEffect") ?? Text(unit, "deadEffect");
            if (!string.IsNullOrEmpty(key)) return key;
            if (_generic == null || !_generic.TryGetValue("die", out var raw) || !(raw is Dictionary<string, object> die))
                return null;
            return die.TryGetValue(isEnemy ? "enemy" : "char", out var v) ? v as string : null;
        }

        /// <summary>`generic.birth` 的部署特效（模式的 overrideStartEffect → 单位的 startEffect → generic.birth.char）。</summary>
        public string BirthKey(string unitKey, Dictionary<string, object> mode = null)
        {
            var unit = Unit(unitKey);
            mode = mode ?? DefaultModeOf(unit);
            string key = Text(mode, "overrideStartEffect") ?? Text(unit, "startEffect");
            if (!string.IsNullOrEmpty(key)) return key;
            if (_generic == null || !_generic.TryGetValue("birth", out var raw) || !(raw is Dictionary<string, object> birth))
                return null;
            return birth.TryGetValue("char", out var v) ? v as string : null;
        }

        /// <summary>`generic.status` 的状态循环键（sim 的状态名 → prefab，如 `stun` → `buff_stun`）。</summary>
        public string StatusKey(string name)
        {
            if (_generic == null || string.IsNullOrEmpty(name)) return null;
            if (!_generic.TryGetValue("status", out var raw) || !(raw is Dictionary<string, object> st)) return null;
            return st.TryGetValue(name, out var v) ? v as string : null;
        }

        // ---- 模式 --------------------------------------------------------------------------------------------

        /// <summary>
        /// 当前该播哪个模式（JS `FxWiring.mode`）：技能开着时用技能切到的模式（`units[key].skills[skillId].mode`），
        /// 没有映射就用 `S<skillIndex>` 的方向分身；否则形态同名模式（talents 的 reborn / doll 映射或同名）；
        /// 最后 Default（含方向分身）。`facing` 是 UP / DOWN / LEFT / RIGHT。
        /// </summary>
        public Dictionary<string, object> Mode(string unitKey, string facing, bool skillOn, string skillId,
            int skillIndex, string form)
        {
            var unit = Unit(unitKey);
            var modes = unit != null && unit.TryGetValue("modes", out var mv) ? mv as List<object> : null;
            if (modes == null || modes.Count == 0) return null;
            string face = string.IsNullOrEmpty(facing) ? "RIGHT" : facing;
            if (skillOn)
            {
                string name = SkillModeName(unitKey, skillId);
                bool variantsOnly = false;
                if (string.IsNullOrEmpty(name) && skillIndex > 0) { name = "S" + skillIndex; variantsOnly = true; }
                if (!string.IsNullOrEmpty(name))
                {
                    var m = VfxWiring.ModeVariant(modes, name, face, variantsOnly);
                    if (m != null) return m;
                }
            }
            string fm = VfxSkillFx.FormMode(unit, form, FormMap(unitKey));
            if (!string.IsNullOrEmpty(fm))
            {
                var m = ModeNamed(modes, fm);
                if (m != null && (m.ContainsKey("attack") || m.ContainsKey("combat"))) return m;
            }
            return VfxWiring.ModeVariant(modes, "Default", face)
                ?? ModeNamed(modes, "Default")
                ?? modes[0] as Dictionary<string, object>;
        }

        /// <summary>技能切到的模式名（`units[key].skills[skillId].mode` → `modes[i].name`）；没有返回 null。</summary>
        public string SkillModeName(string unitKey, string skillId)
        {
            var unit = Unit(unitKey);
            if (unit == null || string.IsNullOrEmpty(skillId)) return null;
            if (!unit.TryGetValue("skills", out var raw) || !(raw is Dictionary<string, object> skills)) return null;
            if (!skills.TryGetValue(skillId, out var sv) || !(sv is Dictionary<string, object> skill)) return null;
            if (!skill.TryGetValue("mode", out var mv) || !(mv is double md)) return null;
            if (!unit.TryGetValue("modes", out var mm) || !(mm is List<object> modes)) return null;
            int i = (int)md;
            if (i < 0 || i >= modes.Count) return null;
            return Text(modes[i] as Dictionary<string, object>, "name");
        }

        /// <summary>形态 → 模式名（talents 的 reborn / doll 规则；没有返回空表）。</summary>
        Dictionary<string, object> FormMap(string unitKey)
        {
            if (_doc == null || string.IsNullOrEmpty(unitKey)) return null;
            if (_formMaps.TryGetValue(unitKey, out var hit)) return hit;
            var map = VfxTalents.FormModes(_doc, unitKey);
            _formMaps[unitKey] = map;
            return map;
        }

        /// <summary>
        /// 出生时要播的天赋行（JS `TalentFx.deployed` 的 `when: deploy` 部分）：binding 的 plan 里
        /// start / range / attacks 的 cast / range 一次性行（跳过 `hold: skill` 与 Reborn 后置行），
        /// 按朝向取槽位、按键去重。`modeName` 与 binding 的 `mode` / `modes` 不符时跳过。
        /// </summary>
        public List<string> DeployTalentKeys(string unitKey, string facing, string modeName,
            Dictionary<string, object> info = null, Dictionary<string, object> rec = null)
        {
            var outp = new List<string>();
            if (_doc == null || string.IsNullOrEmpty(unitKey)) return outp;
            foreach (var bRaw in VfxTalents.TalentBindings(_doc, unitKey, info, rec))
            {
                if (!(bRaw is Dictionary<string, object> b) || Text(b, "when") != "deploy") continue;
                if (!BindingModeOk(b, modeName)) continue;
                var plan = KitShared.Get(b, "plan") as Dictionary<string, object>;
                if (plan == null) continue;
                foreach (var e in PlanRows(plan))
                {
                    if (Text(e, "hold") == "skill") continue;
                    string from = Text(e, "from");
                    if (!string.IsNullOrEmpty(from) && PostRow.IsMatch(from)) continue;
                    string key = VfxSkillPlan.SlotKey(e, facing) as string;
                    if (!string.IsNullOrEmpty(key) && !outp.Contains(key)) outp.Add(key);
                }
            }
            return outp;
        }

        static readonly System.Text.RegularExpressions.Regex PostRow = new System.Text.RegularExpressions.Regex(
            @"^[A-Za-z0-9_]*RebornTalent\._buffs\b", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>binding 的 plan 里出生时会播的行（start / range / attacks 的 cast、range）。</summary>
        static List<Dictionary<string, object>> PlanRows(Dictionary<string, object> plan)
        {
            var outp = new List<Dictionary<string, object>>();
            Collect(plan, "start", outp);
            Collect(plan, "range", outp);
            if (plan.TryGetValue("attacks", out var av) && av is List<object> attacks)
                foreach (var a in attacks)
                {
                    if (!(a is Dictionary<string, object> atk)) continue;
                    Collect(atk, "cast", outp);
                    Collect(atk, "range", outp);
                }
            return outp;
        }

        static void Collect(Dictionary<string, object> rec, string field, List<Dictionary<string, object>> outp)
        {
            if (!rec.TryGetValue(field, out var raw) || !(raw is List<object> list)) return;
            foreach (var r in list)
                if (r is Dictionary<string, object> e) outp.Add(e);
        }

        /// <summary>binding 的 `mode` / `modes` 与当前模式名是否相容（JS `_modeOk`）。</summary>
        static bool BindingModeOk(Dictionary<string, object> b, string modeName)
        {
            string mode = Text(b, "mode");
            var modes = KitShared.Get(b, "modes") as List<object>;
            if (string.IsNullOrEmpty(mode) && modes == null) return true;
            if (modes != null)
            {
                foreach (var m in modes) if (Equals(m as string, modeName)) return true;
                return false;
            }
            return mode == modeName;
        }

        static Dictionary<string, object> ModeNamed(List<object> modes, string name)
        {
            foreach (var m in modes)
                if (m is Dictionary<string, object> rec && Text(rec, "name") == name) return rec;
            return null;
        }

        // ---- 内部 --------------------------------------------------------------------------------------------

        /// <summary>某模式的攻击（被阻挡且带 `combat` 时用 combat，与 JS `_attackSet` 一致）。</summary>
        Dictionary<string, object> AttackOf(string unitKey, bool blocked, Dictionary<string, object> mode = null)
        {
            mode = mode ?? DefaultModeOf(Unit(unitKey));
            if (mode == null) return null;
            var attack = mode.TryGetValue("attack", out var a) ? a as Dictionary<string, object> : null;
            var combat = mode.TryGetValue("combat", out var c) ? c as Dictionary<string, object> : null;
            if (combat != null && (attack == null || blocked)) attack = combat;
            return attack;
        }

        /// <summary>一个字段（`cast` / `hit` / `castTarget` / `inputTarget`）里的所有行。</summary>
        static void AddRows(Dictionary<string, object> attack, string field, string dir, int nth, List<FxRow> outp)
        {
            if (!attack.TryGetValue(field, out var raw) || !(raw is List<object> rows)) return;
            foreach (var r in rows)
                if (r is Dictionary<string, object> rec)
                {
                    var row = RowOf(rec, dir, nth);
                    if (row != null) outp.Add(row);
                }
        }

        /// <summary>
        /// 一行记录实际播的键（JS `_rowKeys`）：`onlyOnce` 从第二次攻击起跳过、`hookEffectAfterFirstAttack` 替换；
        /// 有 `directionType` + `slots` 的方向行按 `dir` 选槽，其余行取首个非空 `effects`。
        /// </summary>
        static FxRow RowOf(Dictionary<string, object> rec, string dir, int nth)
        {
            bool oneshot = OneshotOf(rec);
            bool fourFace = FlagOf(rec, "useFourDirectionalFace");
            bool aimTarget = FlagOf(rec, "useOwnerToTargetDirection");
            if (nth > 0)
            {
                if (rec.TryGetValue("onlyOnce", out var oo) && KitShared.Num(oo, 0) != 0) return null;
                if (rec.TryGetValue("hookEffectAfterFirstAttack", out var hook) && hook is string hs && hs.Length > 0)
                    return new FxRow { key = hs, oneshot = oneshot, fourFace = fourFace, aimTarget = aimTarget };
            }
            if (!rec.TryGetValue("effects", out var fx) || !(fx is List<object> keys)) return null;
            var list = new List<string>();
            foreach (var k in keys)
                if (k is string s && s.Length > 0) list.Add(s);
            if (list.Count == 0) return null;
            string key = list[0];
            double type = KitShared.Num(rec.TryGetValue("directionType", out var dt) ? dt : null, 0);
            if (type != 0 && rec.TryGetValue("slots", out var sv) && sv is List<object> slots)
            {
                int i = DirIndex((int)type, dir);
                if (i < 0 || i >= slots.Count) return null;
                key = slots[i] as string;
                if (string.IsNullOrEmpty(key)) return null;
            }
            return new FxRow { key = key, oneshot = oneshot, fourFace = fourFace, aimTarget = aimTarget };
        }

        /// <summary>行上的 0/1 开关（`useFourDirectionalFace` / `useOwnerToTargetDirection` 等）。</summary>
        static bool FlagOf(Dictionary<string, object> rec, string key)
            => rec.TryGetValue(key, out var v) && KitShared.Num(v, 0) != 0;

        /// <summary>行是否一次性（`oneshot` 缺省按 1 处理）。</summary>
        static bool OneshotOf(Dictionary<string, object> rec)
            => !(rec.TryGetValue("oneshot", out var os) && KitShared.Num(os, 1) == 0);

        /// <summary>方向行取槽位：1 = 左右、2 = 上下、3/4/5 = 四面（与 JS `_dirIndex` 同序：UP 0 / RIGHT 1 / DOWN 2 / LEFT 3）。</summary>
        static int DirIndex(int type, string dir)
        {
            string d = string.IsNullOrEmpty(dir) ? null : dir.ToUpperInvariant();
            bool left = d == "LEFT";
            bool back = d == "UP";
            if (type == 1) return left ? 3 : 1;
            if (type == 2) return back ? 0 : 2;
            int i = d != null ? Array.IndexOf(Dirs, d) : -1;
            if (i >= 0) return i;
            return back ? 0 : left ? 3 : 1;
        }

        static readonly string[] Dirs = { "UP", "RIGHT", "DOWN", "LEFT" };

        /// <summary>单位某模式攻击的弹道键（`attack.projectileKey`）；没有返回 null。</summary>
        public string ProjectileKey(string unitKey, bool blocked = false, Dictionary<string, object> mode = null)
        {
            var attack = AttackOf(unitKey, blocked, mode);
            return attack != null && attack.TryGetValue("projectileKey", out var v) ? v as string : null;
        }

        /// <summary>`projectiles[key]` 记录（`main` / `lifeTime` / `movement` / `onHit` / `onStop` / `onReached`）。</summary>
        public Dictionary<string, object> Projectile(string key)
        {
            if (_projectiles == null || string.IsNullOrEmpty(key)) return null;
            return _projectiles.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
        }

        /// <summary>弹道到达时在目标处播的键（`onHit` + `onStop` + `onReached`）。</summary>
        public List<string> ProjectileHitKeys(string key) => Keys(key, "onHit", "onStop", "onReached");

        /// <summary>弹道发射时在射手身上播的键（`onStart`）。</summary>
        public List<string> ProjectileOnStart(string key) => Keys(key, "onStart");

        /// <summary>HarpoonRenderer 的绳索效果（`behaviours[].fields._mainEffect`）；没有返回 null。</summary>
        public string ProjectileRope(string key) => PartEffect(key, "HarpoonRenderer");

        /// <summary>ChainLightningEffectBehaviour 的闪电线键；没有返回 null。</summary>
        public string ProjectileChain(string key) => PartEffect(key, "ChainLightningEffectBehaviour");

        string PartEffect(string key, string cls)
        {
            var proj = Projectile(key);
            if (proj == null || !proj.TryGetValue("behaviours", out var raw) || !(raw is List<object> list)) return null;
            foreach (var b in list)
            {
                if (!(b is Dictionary<string, object> rec)) continue;
                if (KitShared.Get(rec, "class") as string != cls) continue;
                var fields = KitShared.Get(rec, "fields") as Dictionary<string, object>;
                var fx = fields != null ? KitShared.Get(fields, "_mainEffect") as string : null;
                return string.IsNullOrEmpty(fx) ? null : fx;
            }
            return null;
        }

        List<string> Keys(string key, params string[] fields)
        {
            var outp = new List<string>();
            var proj = Projectile(key);
            if (proj == null) return outp;
            foreach (var field in fields)
            {
                if (!proj.TryGetValue(field, out var raw) || !(raw is List<object> list)) continue;
                foreach (var k in list)
                    if (k is string s && s.Length > 0) outp.Add(s);
            }
            return outp;
        }

        /// <summary>这个单位的皮肤记录（`skins[<模型 stem>]`：graphic 旋转 + 挂点）；没有返回 null。</summary>
        public Dictionary<string, object> Skin(string unitKey)
        {
            if (_skins == null || string.IsNullOrEmpty(unitKey)) return null;
            if (_skins.TryGetValue(unitKey, out var hit)) return hit as Dictionary<string, object>;
            foreach (var kv in _skins)
                if (string.Equals(kv.Key, unitKey, StringComparison.OrdinalIgnoreCase)) return kv.Value as Dictionary<string, object>;
            return null;
        }

        Dictionary<string, object> Unit(string key)
        {
            if (_units == null || string.IsNullOrEmpty(key)) return null;
            if (_units.TryGetValue(key, out var hit)) return hit as Dictionary<string, object>;
            foreach (var kv in _units)
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value as Dictionary<string, object>;
            return null;
        }

        /// <summary>没有技能 / 形态信息时的模式：优先 `Default`，否则第一条（索引里的第一条就是 Default）。</summary>
        static Dictionary<string, object> DefaultModeOf(Dictionary<string, object> unit)
        {
            if (unit == null || !unit.TryGetValue("modes", out var raw) || !(raw is List<object> modes)) return null;
            foreach (var m in modes)
                if (m is Dictionary<string, object> mode && string.Equals(Text(mode, "name"), "Default", StringComparison.OrdinalIgnoreCase))
                    return mode;
            return modes.Count > 0 ? modes[0] as Dictionary<string, object> : null;
        }

        static string Text(Dictionary<string, object> rec, string key)
        {
            if (rec == null || !rec.TryGetValue(key, out var v)) return null;
            return v as string;
        }

        /// <summary>`local-fx.json` 的 `groups.fx.index.path`。</summary>
        static string IndexPath(Dictionary<string, object> tables)
        {
            if (tables == null || !tables.TryGetValue("local-fx", out var raw)
                || !(raw is Dictionary<string, object> fx)
                || !fx.TryGetValue("groups", out var g) || !(g is Dictionary<string, object> groups)
                || !groups.TryGetValue("fx", out var f) || !(f is Dictionary<string, object> files)
                || !files.TryGetValue("index", out var idx) || !(idx is Dictionary<string, object> rec))
                return null;
            return Text(rec, "path");
        }
    }
}
