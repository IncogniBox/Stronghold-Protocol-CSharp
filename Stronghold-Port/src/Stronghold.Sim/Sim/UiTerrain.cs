// Stronghold.Sim / UiTerrain.cs
//
// 逐行移植自 public/js/ui/gameLogic/terrain.js：特殊地形与场地装置的点击提示。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class UiTerrain
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => GameLogicShared.IsObj(v);
        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static bool Truthy(object v) => Json.Truthy(v);

        static double NumProp(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? Num(v) : double.NaN;

        static double Num(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>Number.isFinite(Number(v)) ? Number(v) : d。</summary>
        static double Param(object v, double d)
        {
            var n = Num(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? d : n;
        }

        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        static string PctText(object v)
        {
            double p = Param(v, 0) * 100;
            double r = Math.Floor(p + 0.5);
            return (Param(v, 0) > 0 ? "+" : "−") + GameLogicShared.JsNum(Math.Abs(r)) + "%";
        }

        static double Round1(double v) => Math.Floor(v * 10 + 0.5) / 10;
        static double Round2(double v) => Math.Floor(v * 100 + 0.5) / 100;

        static readonly Dictionary<string, string> TIP_BY_TILEKEY = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tile_start"] = "start", ["tile_end"] = "end", ["tile_telin"] = "telin", ["tile_telout"] = "telout",
        };

        static readonly Dictionary<string, string> BUILDABILITY = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ALL"] = "可部署", ["MELEE"] = "仅近战位可部署", ["RANGED"] = "仅远程位可部署", ["NONE"] = "不可部署",
        };

        // ---- 特殊地形 -----------------------------------------------------------------------------------

        static Dictionary<string, object> TerrainTip(string key)
        {
            switch (key)
            {
                case "infection": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "活性源石", ["tag"] = "特殊地形", ["kind"] = "infection" };
                case "mire": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "沼泽", ["tag"] = "特殊地形", ["kind"] = "mire" };
                case "smog": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "排气格栅", ["tag"] = "特殊地形", ["kind"] = "smog" };
                case "deepsea": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "深水区", ["tag"] = "特殊地形", ["kind"] = "deepsea" };
                case "start": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "红门", ["tag"] = "敌方入口", ["kind"] = "start" };
                case "end": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "蓝门", ["tag"] = "保护目标", ["kind"] = "end" };
                case "telin": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "传送入口", ["tag"] = "特殊地形", ["kind"] = "telin" };
                case "telout": return new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "传送出口", ["tag"] = "特殊地形", ["kind"] = "telout" };
                default: return null;
            }
        }

        static List<object> TerrainLines(string kind, object special)
        {
            var outp = new List<object>();
            var st = special as Dictionary<string, object>;
            switch (kind)
            {
                case "infection":
                {
                    var bb = Get(st, "infection") is Dictionary<string, object> inf && IsObj(Get(inf, "bb"))
                        ? Get(inf, "bb") as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal);
                    var dmg = Param(NumProp(bb, "damage"), 0);
                    var mods = new List<string>();
                    if (Param(NumProp(bb, "atk"), 0) != 0)
                        mods.Add("攻击力 +" + GameLogicShared.JsNum(Math.Floor(Param(NumProp(bb, "atk"), 0) * 100 + 0.5)) + "%");
                    if (Param(NumProp(bb, "attack_speed"), 0) != 0)
                        mods.Add("攻击速度 +" + JsStr(Param(NumProp(bb, "attack_speed"), 0)));
                    outp.Add(dmg != 0
                        ? "部署于其上的我方单位、经过的敌方单位，每秒受到 " + JsStr(dmg) + " 点真实伤害（无来源）"
                        : "在其上的我方单位与经过的敌方单位持续受到伤害");
                    if (mods.Count > 0) outp.Add("同时获得：" + string.Join("、", mods));
                    if (Param(NumProp(bb, "duration"), 0) != 0)
                        outp.Add("效果持续 " + JsStr(Param(NumProp(bb, "duration"), 0)) + " 秒；离开地块后仍然保留，再次接触会重新计时");
                    break;
                }
                case "mire":
                {
                    var m = Get(st, "mire") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var per = Param(NumProp(m, "aspdPerStack"), -0.05);
                    var move = Param(NumProp(m, "moveMulPerStack"), -0.05);
                    var max = Param(NumProp(m, "maxStacks"), 10);
                    var heavy = Param(NumProp(m, "heavyWeight"), 3);
                    var sec = Param(NumProp(m, "intervalSec"), 1);
                    outp.Add(move != 0
                        ? "留在沼泽里的单位每 " + JsStr(sec) + " 秒获得 1 层「陷入沼泽」：攻击速度 " + PctText(per)
                          + "，敌方单位还有移动速度 " + PctText(move)
                        : "留在沼泽里的单位每 " + JsStr(sec) + " 秒获得 1 层「陷入沼泽」：攻击速度 " + PctText(per));
                    if (heavy != 0) outp.Add("重量 ≥ " + JsStr(heavy) + " 的敌人一次获得 2 层");
                    outp.Add("最多 " + JsStr(max) + " 层；离开沼泽后解除");
                    break;
                }
                case "smog":
                    outp.Add("站在排气格栅上的干员不会被敌方的远程攻击选中（效果相当于隐匿）");
                    outp.Add("但挡住敌人的干员仍会被它攻击到");
                    break;
                case "deepsea":
                {
                    var bb = Get(st, "deepsea") is Dictionary<string, object> ds && IsObj(Get(ds, "bb"))
                        ? Get(ds, "bb") as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal);
                    var dmg = Param(NumProp(bb, "sea_drown[enemy].damage"), 0);
                    var aspd = Param(NumProp(bb, "sea_drown[enemy].attack_speed"), 0);
                    var move = Param(NumProp(bb, "sea_drown[enemy].move_speed"), 0);
                    if (dmg != 0) outp.Add("敌人每秒受到 " + JsStr(dmg) + " 点伤害");
                    bool slowed = move != 0 && move != 1;
                    if (aspd != 0 && slowed) outp.Add("攻击速度 " + PctText(aspd) + "、移动速度 ×" + JsStr(move));
                    else if (aspd != 0) outp.Add("攻击速度 " + PctText(aspd));
                    else if (slowed) outp.Add("移动速度 ×" + JsStr(move));
                    outp.Add("溺水伤害属于无来源伤害（不吃干员的增伤、穿透与装备加成），也不归类为环境伤害");
                    outp.Add("拒绝部署（特制水上平台可以让这一格变得可部署）");
                    break;
                }
                case "start": outp.Add("敌方单位从这里出场"); break;
                case "end": outp.Add("敌人走进这里会扣你的目标生命值（LP），一回合至多 10 点"); break;
                case "telin": outp.Add("敌人走到这里会从场上消失"); break;
                case "telout": outp.Add("消失的敌人会从这里重新出现"); break;
            }
            return outp;
        }

        /// <summary>点棋盘格 (row, col) 打开的地形提示；普通格返回 null。</summary>
        public static Dictionary<string, object> TerrainInfo(Dictionary<string, object> stage, double row, double col)
        {
            var rows = Get(stage, "rows") as List<object>;
            string line = null;
            if (rows != null && Math.Floor(row) == row && row >= 0 && row < rows.Count) line = rows[(int)row] as string;
            if (line == null || Math.Floor(col) != col || col < 0 || col >= line.Length) return null;
            var tiles = IsObj(Get(stage, "tiles")) ? Get(stage, "tiles") as Dictionary<string, object> : null;
            var tile = tiles != null ? Get(tiles, line[(int)col].ToString()) as Dictionary<string, object> : null;
            if (!IsObj(tile)) return null;
            string key = Get(tile, "special") as string;
            if (key == null && Get(tile, "tileKey") is string tk && TIP_BY_TILEKEY.TryGetValue(tk, out var byKey)) key = byKey;
            var tip = key != null ? TerrainTip(key) : null;
            if (tip == null) return null;
            var facts = new List<object>();
            if (Get(tile, "buildable") is string build && BUILDABILITY.TryGetValue(build, out var buildText)) facts.Add(buildText);
            if (Equals(Get(tile, "height"), "HIGH")) facts.Add("高台");
            if (Equals(Get(tile, "groundPassable"), false)) facts.Add("只有空中单位能通过");
            else if (Equals(Get(tile, "groundPassable"), true)) facts.Add("地面单位可通过");
            var lines = TerrainLines((string)tip["kind"], Get(stage, "special"))
                .Where(s => s is string str && str.Length > 0).ToList();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = key, ["name"] = tip["name"], ["tag"] = tip["tag"],
                ["row"] = row, ["col"] = col, ["lines"] = lines, ["facts"] = facts,
            };
        }

        // ---- 场地装置 -----------------------------------------------------------------------------------

        public static readonly string[] DEVICE_TIP_ROLES = { "crate", "turret", "platform", "blower" };
        public static readonly string[] DEVICE_UNIT_ROLES = { "crate", "turret" };

        static readonly Dictionary<string, string> DIR_NAME = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["UP"] = "上", ["DOWN"] = "下", ["LEFT"] = "左", ["RIGHT"] = "右",
        };

        static List<object> DeviceLines(string role, object special, Dictionary<string, object> d)
        {
            var st = special as Dictionary<string, object>;
            var outp = new List<object>();
            switch (role)
            {
                case "crate":
                    outp.Add("挡在地面上的工事：地面敌人会绕开它走；只有无路可走时才会撞上来，把它摧毁后继续前进");
                    outp.Add("生命 " + JsStr(Param(NumProp(Get(d, "stats") as Dictionary<string, object>, "maxHp"), 100))
                        + " 点，被摧毁后从场上消失");
                    break;
                case "turret":
                {
                    var skill = Get(d, "skill") as Dictionary<string, object>;
                    var bb = IsObj(Get(skill, "bb")) ? Get(skill, "bb") as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal);
                    var m = Regex.Match(JsStr(Get(skill, "desc") ?? ""), "持续(\\d+(?:\\.\\d+)?)秒");
                    double aspdMax = Param(NumProp(bb, "max_attack_speed"), double.PositiveInfinity);
                    double fragMax = Param(NumProp(bb, "max_damage_scale"), double.PositiveInfinity);
                    string frag = JsStr(Round1(Param(NumProp(bb, "damage_scale_per_stack"), 0.001) * 100));
                    string fragMaxText = double.IsInfinity(fragMax) ? "∞" : JsStr(Round1((fragMax - 1) * 100));
                    outp.Add("自动攻击射程内的一名敌人，造成法术伤害，命中的敌人附加脆弱");
                    outp.Add("按当前层数最高的盟约计算：每 1 层，攻击速度 +"
                        + JsStr(Param(NumProp(bb, "attack_speed_per_stack"), 1))
                        + "（至多 +" + (double.IsInfinity(aspdMax) ? "∞" : JsStr(aspdMax)) + "），附加的脆弱 +"
                        + frag + "%（至多 +" + fragMaxText + "%）");
                    if (m.Success) outp.Add("脆弱持续 " + JsStr(Num(m.Groups[1].Value)) + " 秒");
                    break;
                }
                case "platform":
                    outp.Add("高台位装置：地面敌人不能走上这一格");
                    outp.Add("远程位干员可以部署在其上；站上去的干员在高位，不阻挡敌人");
                    break;
                case "blower":
                {
                    var skill = Get(d, "skill") as Dictionary<string, object>;
                    object bbRaw = IsObj(Get(skill, "bb")) ? Get(skill, "bb")
                        : Get(Get(st, "blower") as Dictionary<string, object>, "bb");
                    var bb = IsObj(bbRaw) ? bbRaw as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal);
                    var dirKey = JsStr(Get(d, "dir") is string ds && ds.Length > 0 ? ds : "UP").ToUpperInvariant();
                    var dir = DIR_NAME.TryGetValue(dirKey, out var dn) ? dn : "上";
                    var rangeTiles = Get(d, "rangeTiles") as List<object>;
                    int lane = rangeTiles != null && rangeTiles.Count > 1 ? rangeTiles.Count - 1 : 3;
                    outp.Add("向前方 " + GameLogicShared.JsNum(lane) + " 格吹出气流（这一台朝" + dir + "）");
                    double eq = Param(NumProp(bb, "blower_s_character[equal].atk"), 0);
                    double op = Param(NumProp(bb, "blower_s_character[opposite].atk"), 0);
                    var mods = new List<string>();
                    if (eq != 0) mods.Add("朝向与风向相同的攻击力 " + PctText(eq));
                    if (op != 0) mods.Add("相反的 " + PctText(op));
                    if (mods.Count > 0) outp.Add("部署在气流里的干员：" + string.Join("、", mods));
                    double eqM = Param(NumProp(bb, "blower_s_enemy[equal].move_speed"), 0);
                    double opM = Param(NumProp(bb, "blower_s_enemy[opposite].move_speed"), 0);
                    var em = new List<string>();
                    if (eqM != 0) em.Add("顺风移动速度 ×" + JsStr(Round2(1 + eqM)));
                    if (opM != 0) em.Add("逆风 ×" + JsStr(Round2(1 + opM)));
                    if (em.Count > 0) outp.Add("在气流里移动的敌人：" + string.Join("、", em));
                    break;
                }
            }
            return outp;
        }

        static List<object> DeviceFacts(string role)
        {
            switch (role)
            {
                case "crate": return new List<object> { BUILDABILITY["NONE"] };
                case "turret": return new List<object> { BUILDABILITY["NONE"] };
                case "platform": return new List<object> { BUILDABILITY["RANGED"] };
                default: return new List<object> { BUILDABILITY["NONE"] };
            }
        }

        static List<object> DeviceStats(Dictionary<string, object> d)
        {
            var s = Get(d, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var outp = new List<object>
            {
                new Dictionary<string, object>(StringComparer.Ordinal) { ["k"] = "生命上限", ["v"] = Param(NumProp(s, "maxHp"), 100) },
            };
            if (Param(NumProp(s, "atk"), 0) != 0)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["k"] = "攻击", ["v"] = Param(NumProp(s, "atk"), 0) });
            if (Param(NumProp(s, "def"), 0) != 0)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["k"] = "防御", ["v"] = Param(NumProp(s, "def"), 0) });
            double bat = Param(NumProp(s, "bat"), 0);
            double sec = bat > 0
                ? bat * 100 / (Param(NumProp(s, "aspd"), 100) > 0 ? Param(NumProp(s, "aspd"), 100) : 100)
                : 0;
            if (sec != 0)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["k"] = "攻击间隔", ["v"] = JsStr(Round1(sec)) + "s" });
            return outp;
        }

        static bool DeviceDrawn(Dictionary<string, object> d)
            => Get(d, "active") is bool a ? a : !Truthy(Get(d, "hidden"));

        static Dictionary<string, object> DeviceCard(Dictionary<string, object> stage, Dictionary<string, object> d,
            double row, double col)
        {
            var role = Get(d, "role") as string;
            var lines = DeviceLines(role, Get(stage, "special"), d)
                .Where(s => s is string str && str.Length > 0).ToList();
            var stats = role == "turret" ? DeviceStats(d) : null;
            var name = Get(d, "name") is string n && n.Length > 0 ? n : role;
            var card = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = role, ["name"] = name, ["tag"] = "场地装置",
                ["row"] = row, ["col"] = col, ["lines"] = lines,
                ["facts"] = DeviceFacts(role).Where(Truthy).ToList(),
            };
            if (stats != null && stats.Count > 0) card["stats"] = stats;
            return card;
        }

        /// <summary>站在 (row, col) 的场地装置卡片；没有则 null。</summary>
        public static Dictionary<string, object> DeviceInfo(Dictionary<string, object> stage, double row, double col,
            IEnumerable<string> roles = null)
        {
            var roleList = roles != null ? roles.ToList() : DEVICE_TIP_ROLES.ToList();
            var list = Get(stage, "devices") as List<object>;
            if (list == null || Math.Floor(row) != row || Math.Floor(col) != col) return null;
            foreach (var dRaw in list)
            {
                var d = dRaw as Dictionary<string, object>;
                if (d == null || !(Get(d, "pos") is List<object> pos) || pos.Count < 2) continue;
                if (!Equals(Num(pos[0]), row) || !Equals(Num(pos[1]), col)) continue;
                var role = Get(d, "role") as string;
                if (role == null || !roleList.Contains(role)) continue;
                if (Array.IndexOf(DEVICE_TIP_ROLES, role) < 0) continue;
                if (!DeviceDrawn(d)) continue;
                return DeviceCard(stage, d, row, col);
            }
            return null;
        }

        /// <summary>战斗中点 (row, col)：装置单位按站位找，平台 / 吹风按 stage 的 pos 找。</summary>
        public static Dictionary<string, object> DeviceTipAt(Dictionary<string, object> stage, double row, double col,
            List<object> units = null, Dictionary<object, object> snap = null)
        {
            if (Math.Floor(row) != row || Math.Floor(col) != col) return null;
            Dictionary<string, object> u = null;
            foreach (var xRaw in units ?? new List<object>())
            {
                var x = xRaw as Dictionary<string, object>;
                if (x == null || !Equals(Get(x, "kind"), "device")) continue;
                if (Math.Floor(Num(Get(x, "x")) + 0.5) == col && Math.Floor(Num(Get(x, "y")) + 0.5) == row) { u = x; break; }
            }
            if (u == null)
                return DeviceInfo(stage, row, col, DEVICE_TIP_ROLES.Where(r => !DEVICE_UNIT_ROLES.Contains(r)));
            if (snap != null && snap.Count > 0)
            {
                var id = Get(u, "id");
                if (id == null || !snap.TryGetValue(id, out var tupleRaw) || !(tupleRaw is List<object> tuple)
                    || tuple.Count < 4 || !(Num(tuple[3]) > 0)) return null;
            }
            var list = Get(stage, "devices") as List<object> ?? new List<object>();
            var defId = Get(u, "defId");
            var same = list.Where(x => x is Dictionary<string, object> xd && Equals(Get(xd, "key"), defId)
                && DEVICE_UNIT_ROLES.Contains(Get(xd, "role") as string))
                .Select(x => (Dictionary<string, object>)x).ToList();
            Dictionary<string, object> d = null;
            foreach (var x in same)
                if (Get(x, "pos") is List<object> pos && pos.Count >= 2 && Equals(Num(pos[0]), row) && Equals(Num(pos[1]), col))
                { d = x; break; }
            d = d ?? (same.Count > 0 ? same[0] : null);
            if (d == null) return null;
            var card = DeviceCard(stage, d, row, col);
            card["unitId"] = Get(u, "id");
            return card;
        }

        /// <summary>把战斗里出现的装置单位并进 map（id → UnitInfo）。</summary>
        public static Dictionary<object, object> NoteDeviceUnits(Dictionary<object, object> map,
            List<object> units = null, List<object> events = null)
        {
            foreach (var uRaw in units ?? new List<object>())
            {
                var u = uRaw as Dictionary<string, object>;
                if (u == null || !Equals(Get(u, "kind"), "device")) continue;
                var id = Get(u, "id");
                if (id != null) map[id] = u;
            }
            foreach (var eRaw in events ?? new List<object>())
            {
                if (!(eRaw is List<object> e) || e.Count < 2 || !Equals(e[0], "spawn")) continue;
                var u = e[1] as Dictionary<string, object>;
                if (u == null || !Equals(Get(u, "kind"), "device")) continue;
                var id = Get(u, "id");
                if (id != null) map[id] = u;
            }
            return map;
        }

        /// <summary>进入战场后的装置单位表（同一战场的空 meta 保留旧表）。</summary>
        public static Dictionary<object, object> DeviceUnitsForEntry(Dictionary<object, object> previous,
            Dictionary<object, object> noted, bool sameField)
        {
            if (noted == null) return new Dictionary<object, object>();
            if (noted.Count > 0 || !sameField) return noted;
            return previous != null && previous.Count > 0 ? previous : noted;
        }
    }
}
