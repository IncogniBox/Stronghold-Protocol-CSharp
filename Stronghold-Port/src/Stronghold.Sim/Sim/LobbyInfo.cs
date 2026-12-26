// Stronghold.Sim / LobbyInfo.cs
//
// 逐行移植自 public/js/screens/lobby.js 的关卡与难度文案助手：MODÉ_TEXT / STAGE_POOL / modeIdFor /
// stageLabel / stageNote / difficultyInfo（数据查询 getStage / getMode 由宿主注入）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class LobbyInfo
    {
        static readonly Regex STAGE_NAME = new Regex("^(.*?#\\d+(?:\\s*[(（][^)）]*[)）])?)", RegexOptions.CultureInvariant);
        static readonly Regex STAGE_ID = new Regex("^act(\\d)autochess_m(\\d+)$", RegexOptions.CultureInvariant);
        static readonly Regex SPACES = new Regex("\\s+", RegexOptions.CultureInvariant);
        static readonly Regex LEAD_MARKS = new Regex("^[·•\\s]+", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);

        static List<object> Effects(params string[] items) => items.Cast<object>().ToList();

        /// <summary>官方模式文案（config.json 缺席时的兜底）。</summary>
        public static readonly Dictionary<string, object> MODE_TEXT = BuildModeText();

        static Dictionary<string, object> BuildModeText()
        {
            Dictionary<string, object> Row(string code, string desc, string e1, string e2)
                => KitShared.M("code", code, "desc", desc, "effects", Effects(e1, e2));
            var single = KitShared.M(
                "FUNNY", Row("AC-1", "时长较短的模拟训练", "可以快速完成作战", "常规奖励"),
                "NORMAL", Row("AC-2", "敌方攻击强度较高的模拟训练", "可使用盟约数增加", "大幅增加奖励"),
                "HARD", Row("AC-3", "敌方攻击强度极高的模拟训练", "作战环境困难", "出现更加危险的敌人"),
                "ABYSS", Row("AC-4", "敌方攻击强度到达极限的模拟训练", "作战环境无比困难", "出现极度危险的敌人"));
            var multi = KitShared.M(
                "FUNNY", Row("AC-1", "敌方攻击强度较低的模拟训练", "作战环境较为温和", "常规奖励"),
                "NORMAL", Row("AC-2", "敌方攻击强度较高的模拟训练", "可使用盟约数增加", "大幅增加奖励"),
                "HARD", Row("AC-3", "敌方攻击强度极高的模拟训练", "作战环境困难", "出现更加危险的敌人"),
                "ABYSS", Row("AC-4", "敌方攻击强度到达极限的模拟训练", "作战环境无比困难", "出现极度危险的敌人"));
            return KitShared.M("single", single, "multi", multi);
        }

        /// <summary>config.json 缺席时各难度的战场池（同一份给独立 / 同盟）。</summary>
        public static readonly Dictionary<string, object> STAGE_POOL = KitShared.M(
            "FUNNY", Effects("act1autochess_m01"), "NORMAL", 8.0, "HARD", 7.0, "ABYSS", 7.0);

        /// <summary>房间形态 + 难度 → config.json 的模式 id。</summary>
        public static string ModeIdFor(string roomMode, string difficulty)
            => "mode_" + (roomMode == "solo" ? "single" : "multi") + "_"
                + (difficulty ?? "").ToLowerInvariant();

        /// <summary>
        /// 关卡的显示名：stages.json 有就取名字里的「战场#NN（±半）」段，否则从 id 推（act1 m0N → 战场#0N，
        /// act2 m0N → 战场#0(N+4)）。
        /// </summary>
        public static string StageLabel(object id, Func<string, Dictionary<string, object>> getStage)
        {
            var rec = getStage != null && id is string sid ? getStage(sid) : null;
            object name = Get(rec, "name");
            if (name is string ns && ns.Length > 0)
            {
                var m = STAGE_NAME.Match(ns);
                if (m.Success) return m.Groups[1].Value;
                return SPACES.Split(ns)[0];
            }
            string text = id == null ? "null" : (id is string s ? s : DataUtils.JsString(id));
            var mm = STAGE_ID.Match(text);
            if (!mm.Success) return "";
            long no = long.Parse(mm.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)
                + (mm.Groups[1].Value == "2" ? 4 : 0);
            string padded = no.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (padded.Length < 2) padded = new string('0', 2 - padded.Length) + padded;
            return I18n.T("战场#{no}", KitShared.M("no", padded));
        }

        /// <summary>难度的战场说明：单张是「战场固定为 X」/「战场固定」，多张是「战场随机（共N张）」。</summary>
        public static string StageNote(object stages, Func<object, string> stageLabel)
        {
            if (stages is List<object> list)
            {
                var ids = list.Where(s => s is string x && x.Length > 0).ToList();
                if (ids.Count == 1)
                {
                    string name = stageLabel?.Invoke(ids[0]) ?? "";
                    return name.Length > 0 ? I18n.T("战场固定为 {name}", KitShared.M("name", name)) : I18n.T("战场固定");
                }
                return ids.Count > 1 ? I18n.T("战场随机（共{n}张）", KitShared.M("n", (double)ids.Count)) : "";
            }
            if (stages is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d > 1)
                return I18n.T("战场随机（共{stages}张）", KitShared.M("stages", d));
            return "";
        }

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>
        /// 难度卡的文案：优先 config.json 的模式记录（effectDescList / code / desc / lastRound / stages），
        /// 否则用 MODE_TEXT / STAGE_POOL 兜底。
        /// </summary>
        public static Dictionary<string, object> DifficultyInfo(string roomMode, string difficulty,
            Func<string, Dictionary<string, object>> getMode,
            Func<string, Dictionary<string, object>> getStage = null)
        {
            bool singleShape = roomMode == "single" || roomMode == "solo";
            var table = (Dictionary<string, object>)MODE_TEXT[singleShape ? "single" : "multi"];
            var fallback = difficulty != null ? Get(table, difficulty) as Dictionary<string, object> : null;
            if (fallback == null)
                fallback = KitShared.M("code", "", "desc", "", "effects", new List<object>());

            var m = ProtocolC2S.DIFFICULTIES.Contains(difficulty)
                ? getMode?.Invoke(ModeIdFor(roomMode, difficulty)) : null;

            object effectsRaw = Get(m, "effectDescList");
            List<object> effects;
            if (effectsRaw is List<object> rawList)
                effects = rawList.Select(e => (object)LEAD_MARKS.Replace(e == null ? "null" : DataUtils.JsString(e), ""))
                    .Where(s => ((string)s).Length > 0).ToList();
            else effects = (List<object>)Get(fallback, "effects");

            double rounds;
            {
                object last = Get(m, "lastRound");
                rounds = last is double ld && !double.IsNaN(ld) && !double.IsInfinity(ld) ? ld
                    : roomMode == "solo" && difficulty == "FUNNY" ? 9 : 14;
            }

            object code = Get(m, "code");
            object desc = Get(m, "desc");
            object stages = Get(m, "stages");
            object pool = stages is List<object> sl && sl.Count > 0 ? stages
                : difficulty != null ? Get(STAGE_POOL, difficulty) : null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["code"] = code is string ? code : Get(fallback, "code"),
                ["desc"] = desc is string ? desc : I18n.T(Get(fallback, "desc")),
                ["effects"] = effects,
                ["rounds"] = rounds,
                ["hidden"] = difficulty != "FUNNY",
                ["stageNote"] = StageNote(pool, id => StageLabel(id, getStage)),
            };
        }
    }
}
